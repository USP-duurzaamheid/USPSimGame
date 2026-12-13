using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using USPSimGame.Data;
using USPSimGame.Data.Entities;
using USPSimGame.Data.Enums;
using USPSimGame.Data.Models;
using USPSimGame.Services.Costing;
using USPSimGame.Services.Layers;
using USPSimGame.Services.PlayerSessions;

namespace USPSimGame.Services.Installations;

// An installation placed on the map is saved as a plan with one point, so the existing plan lifecycle
// builds it and charges its Campus Credits. All ground is shared: every other team has to accept it first.
public class InstallationService : IInstallationService
{
    private static readonly Dictionary<InstallationType, string> LayerKeys = new()
    {
        [InstallationType.SolarPanel] = "solar-panel",
        [InstallationType.ChargingPoint] = "charging-point"
    };

    // Plans that put an installation on the map: proposed, under construction or ready.
    private static readonly PlanState[] OnMapStates = [PlanState.Requested, PlanState.Approved, PlanState.Implementing, PlanState.Implemented];

    private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
    private readonly IPlanNotifierService _planNotifier;
    private readonly ICostCalculationService _costCalculationService;
    private readonly IMapLayerService _mapLayerService;
    private readonly ITeamPresenceTracker _teamPresence;
    private readonly ILogger<InstallationService> _logger;

    public InstallationService(
        IDbContextFactory<AppDbContext> dbContextFactory,
        IPlanNotifierService planNotifier,
        ICostCalculationService costCalculationService,
        IMapLayerService mapLayerService,
        ITeamPresenceTracker teamPresence,
        ILogger<InstallationService> logger)
    {
        _dbContextFactory = dbContextFactory;
        _planNotifier = planNotifier;
        _costCalculationService = costCalculationService;
        _mapLayerService = mapLayerService;
        _teamPresence = teamPresence;
        _logger = logger;
    }

    // Placed installations carry their type in the feature properties; drawn development plans don't.
    public static bool IsInstallationPlan(Plan plan) => ReadInstallation(plan) != null;

    public async Task<InstallationProposalResult> ProposeInstallationAsync(int gameSessionId, int teamId, InstallationOption option, double longitude, double latitude)
    {
        await using var context = await _dbContextFactory.CreateDbContextAsync();
        var session = await context.GameSessions.FindAsync(gameSessionId);
        var definition = await context.PlannableLayerDefinitions.FirstOrDefaultAsync(d => d.Key == LayerKeys[option.Type]);
        if (session == null || definition == null) return InstallationProposalResult.Failed;

        var teamPlans = await context.Plans.AsNoTracking()
            .Include(p => p.Features)
            .Where(p => p.GameSessionId == gameSessionId && p.TeamId == teamId && OnMapStates.Contains(p.State))
            .ToListAsync();
        if (teamPlans.Count(p => ReadInstallation(p)?.Type == option.Type) >= option.MaxPerTeam) return InstallationProposalResult.LimitReached;

        // Sessions made before an installation's layer existed don't have it yet.
        await _mapLayerService.AttachPlannableLayerToSessionAsync(gameSessionId, definition.Id);
        var layer = await context.GameSessionPlannableLayers
            .FirstAsync(l => l.GameSessionId == gameSessionId && l.PlannableLayerDefinitionId == definition.Id);

        var plan = new Plan { GameSessionId = gameSessionId, TeamId = teamId, Name = option.Name, State = PlanState.Requested };
        plan.Features.Add(new PlanFeature
        {
            GameSessionPlannableLayerId = layer.Id,
            GeoJsonGeometry = JsonSerializer.Serialize(new { type = "Point", coordinates = new[] { longitude, latitude } }),
            PropertiesJson = JsonSerializer.Serialize(new { installationType = option.Type.ToString() })
        });
        context.Plans.Add(plan);

        await ApplyVotesAsync(context, plan, definition, session.CurrentMonth);
        await context.SaveChangesAsync();
        _logger.LogInformation("InstallationService: Team #{TeamId} proposed {Type} as Plan #{PlanId}.", teamId, option.Type, plan.Id);
        await _planNotifier.NotifyPlansChangedAsync(gameSessionId);
        return InstallationProposalResult.Proposed;
    }

    public async Task<List<InstallationModel>> GetInstallationsAsync(int gameSessionId)
    {
        await using var context = await _dbContextFactory.CreateDbContextAsync();
        var plans = await context.Plans.AsNoTracking()
            .Include(p => p.Team)
            .Include(p => p.Features)
            .Where(p => p.GameSessionId == gameSessionId && OnMapStates.Contains(p.State))
            .ToListAsync();

        return plans
            .Select(p => ReadInstallation(p) is { } installation ? new InstallationModel
            {
                Type = installation.Type,
                Status = p.State switch
                {
                    PlanState.Requested => InstallationStatus.Proposed,
                    PlanState.Implemented => InstallationStatus.Ready,
                    _ => InstallationStatus.UnderConstruction
                },
                Longitude = installation.Longitude,
                Latitude = installation.Latitude,
                TeamId = p.TeamId,
                TeamName = p.Team.Name,
                TeamColor = p.Team.Color,
                ReadyMonth = p.StartMonth
            } : null)
            .OfType<InstallationModel>()
            .ToList();
    }

    public async Task<List<BuildRequestModel>> GetOpenBuildRequestsAsync(int gameSessionId, int teamId)
    {
        await using var context = await _dbContextFactory.CreateDbContextAsync();
        var plans = await context.Plans.AsNoTracking()
            .Include(p => p.Team)
            .Include(p => p.Features)
            .Where(p => p.GameSessionId == gameSessionId && p.State == PlanState.Requested && p.TeamId != teamId
                        && !p.Judgments.Any(j => j.TeamId == teamId))
            .OrderBy(p => p.CreatedAt)
            .ToListAsync();

        return ToBuildRequests(plans, p => p.Team.Name);
    }

    public async Task<List<BuildRequestModel>> GetDeclinedProposalsAsync(int gameSessionId, int teamId, DateTime sinceUtc)
    {
        await using var context = await _dbContextFactory.CreateDbContextAsync();
        var plans = await context.Plans.AsNoTracking()
            .Include(p => p.Features)
            .Include(p => p.Judgments).ThenInclude(j => j.Team)
            .AsSplitQuery()
            .Where(p => p.GameSessionId == gameSessionId && p.State == PlanState.Archived && p.TeamId == teamId
                        && p.Judgments.Any(j => j.Judgment == PlanJudgmentType.Reject && j.UpdatedAt >= sinceUtc))
            .OrderBy(p => p.UpdatedAt)
            .ToListAsync();

        return ToBuildRequests(plans, p => p.Judgments.First(j => j.Judgment == PlanJudgmentType.Reject).Team.Name);
    }

    public async Task VoteAsync(int planId, int teamId, bool accept)
    {
        await using var context = await _dbContextFactory.CreateDbContextAsync();
        var plan = await context.Plans
            .Include(p => p.Judgments)
            .Include(p => p.Features).ThenInclude(f => f.GameSessionPlannableLayer).ThenInclude(l => l.PlannableLayerDefinition)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == planId);

        // Votes only count while the proposal is open, and a team does not vote on its own proposal.
        if (plan == null || plan.State != PlanState.Requested || plan.TeamId == teamId || !IsInstallationPlan(plan)) return;

        var judgment = plan.Judgments.FirstOrDefault(j => j.TeamId == teamId);
        if (judgment == null)
        {
            judgment = new PlanTeamJudgment { TeamId = teamId };
            plan.Judgments.Add(judgment);
        }
        judgment.Judgment = accept ? PlanJudgmentType.Approve : PlanJudgmentType.Reject;
        judgment.UpdatedAt = plan.UpdatedAt = DateTime.UtcNow;

        var session = await context.GameSessions.FindAsync(plan.GameSessionId);
        await ApplyVotesAsync(context, plan, plan.Features.First().GameSessionPlannableLayer.PlannableLayerDefinition, session?.CurrentMonth ?? 0);
        await context.SaveChangesAsync();
        _logger.LogInformation("InstallationService: Team #{TeamId} voted {Vote} on Plan #{PlanId}, now {State}.", teamId, judgment.Judgment, planId, plan.State);
        await _planNotifier.NotifyPlansChangedAsync(plan.GameSessionId);
    }

    public async Task RecheckProposalsAsync(int gameSessionId)
    {
        await using var context = await _dbContextFactory.CreateDbContextAsync();
        var session = await context.GameSessions.FindAsync(gameSessionId);
        var plans = await context.Plans
            .Include(p => p.Judgments)
            .Include(p => p.Features).ThenInclude(f => f.GameSessionPlannableLayer).ThenInclude(l => l.PlannableLayerDefinition)
            .AsSplitQuery()
            .Where(p => p.GameSessionId == gameSessionId && p.State == PlanState.Requested)
            .ToListAsync();

        foreach (var plan in plans.Where(IsInstallationPlan))
        {
            await ApplyVotesAsync(context, plan, plan.Features.First().GameSessionPlannableLayer.PlannableLayerDefinition, session?.CurrentMonth ?? 0);
        }
        await context.SaveChangesAsync();
    }

    // One decline cancels the proposal. It is approved once at least one other team accepted and so did every other
    // team that someone plays right now: with two players one vote is enough, with three players two votes.
    // A team that is the only one in the game has nobody to ask.
    private async Task ApplyVotesAsync(AppDbContext context, Plan plan, PlannableLayerDefinition definition, int currentMonth)
    {
        if (plan.Judgments.Any(j => j.Judgment == PlanJudgmentType.Reject))
        {
            plan.State = PlanState.Archived;
            return;
        }

        var otherTeamIds = await context.Teams
            .Where(t => t.GameSessionId == plan.GameSessionId && t.Id != plan.TeamId)
            .Select(t => t.Id)
            .ToListAsync();
        bool Accepted(int teamId) => plan.Judgments.Any(j => j.TeamId == teamId && j.Judgment is PlanJudgmentType.Approve or PlanJudgmentType.Join);
        bool approved = otherTeamIds.Count == 0
            || (otherTeamIds.Any(Accepted) && otherTeamIds.Where(_teamPresence.HasPlayer).All(Accepted));

        // StartMonth is the month construction is finished; the game loop builds the plan until then.
        plan.State = approved ? PlanState.Approved : PlanState.Requested;
        plan.StartMonth = currentMonth + _costCalculationService.CalculateFeatureConstructionTimeMonths(definition, plan.Features.First().GeoJsonGeometry);

        // Once the other teams accept it, placing it costs the team its Campus Credits (Game Journey design v5.1).
        // Only open proposals come here, so this happens once; the game loop does not charge installations again.
        if (approved)
        {
            plan.TotalCalculatedInvestmentPoints = _costCalculationService.CalculateFeatureCost(definition, plan.Features.First().GeoJsonGeometry).TotalInvestmentPoints;
            var team = await context.Teams.FindAsync(plan.TeamId);
            if (team != null)
            {
                team.InvestmentPointsBalance -= plan.TotalCalculatedInvestmentPoints;
            }
        }
    }

    private static List<BuildRequestModel> ToBuildRequests(List<Plan> plans, Func<Plan, string> otherTeamName) => plans
        .Select(p => ReadInstallation(p) is { } installation ? new BuildRequestModel
        {
            PlanId = p.Id,
            Type = installation.Type,
            TeamName = otherTeamName(p),
            Longitude = installation.Longitude,
            Latitude = installation.Latitude
        } : null)
        .OfType<BuildRequestModel>()
        .ToList();

    // The installation a plan holds: the type from its feature properties and its point on the map.
    private static (InstallationType Type, double Longitude, double Latitude)? ReadInstallation(Plan plan)
    {
        foreach (var feature in plan.Features)
        {
            try
            {
                using var properties = JsonDocument.Parse(feature.PropertiesJson ?? "{}");
                using var geometry = JsonDocument.Parse(feature.GeoJsonGeometry ?? "{}");
                if (properties.RootElement.TryGetProperty("installationType", out var type)
                    && Enum.TryParse(type.GetString(), out InstallationType installationType)
                    && geometry.RootElement.TryGetProperty("coordinates", out var point))
                {
                    return (installationType, point[0].GetDouble(), point[1].GetDouble());
                }
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or IndexOutOfRangeException)
            {
                // Not an installation: a development plan feature with other properties or geometry.
            }
        }
        return null;
    }
}
