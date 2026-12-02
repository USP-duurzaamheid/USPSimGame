using Microsoft.EntityFrameworkCore;
using USPSimGame.Data;
using USPSimGame.Data.Entities;
using USPSimGame.Data.Enums;
using USPSimGame.Services.Costing;
using USPSimGame.Services.Layers;
using USPSimGame.Utils;
using Npgsql;

namespace USPSimGame.Services.GameSessions;

public class GameSessionService : IGameSessionService
{
    private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
    private readonly IMapLayerService _mapLayerService;
    private readonly IGameSessionNotifierService _notifier;
    private readonly ITeamBudgetService _teamBudgetService;
    private readonly ILogger<GameSessionService> _logger;

    private readonly JoinCodeAllocator _joinCodeAllocator;
    private readonly IJoinAttemptLimiter _joinAttemptLimiter;

    public GameSessionService(
        IDbContextFactory<AppDbContext> dbContextFactory,
        IMapLayerService mapLayerService,
        IGameSessionNotifierService notifier,
        ITeamBudgetService teamBudgetService,
        ILogger<GameSessionService> logger,
        JoinCodeAllocator joinCodeAllocator,
        IJoinAttemptLimiter joinAttemptLimiter)
    {
        _dbContextFactory = dbContextFactory;
        _mapLayerService = mapLayerService;
        _notifier = notifier;
        _teamBudgetService = teamBudgetService;
        _logger = logger;
        _joinCodeAllocator = joinCodeAllocator;
        _joinAttemptLimiter = joinAttemptLimiter;
    }

    public async Task<List<GameSession>> GetGameSessionsAsync()
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync();
        return await db.GameSessions
            .Include(s => s.MapLayers)
                .ThenInclude(l => l.LayerDefinition)
            .Include(s => s.Teams)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();
    }

    public async Task<GameSession> CreateGameSessionAsync(GameSession session)
    {
        session.CreatedAt = DateTime.UtcNow;
        session.State = GameState.Setup;

        await _joinCodeAllocator.AllocateAsync(async code =>
        {
            await using var db = await _dbContextFactory.CreateDbContextAsync();
            session.Id = 0;
            session.JoinCode = code;
            db.GameSessions.Add(session);
            try
            {
                await db.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateException ex) when (IsJoinCodeCollision(ex))
            {
                return false;
            }
        });

        // Slow part only runs after the code is secured and the row exists
        try { await _mapLayerService.PreFetchAndSaveSessionLayersAsync(session.Id, session.CenterLatLong); }
        catch (Exception ex) { _logger.LogError(ex, "GameSessionService: Error with pre-fetching map layers for session {Id}", session.Id); }

        return session;
    }

    public async Task<GameSession?> GetByJoinCodeAsync(string joinCode)
    {
        if (!JoinCodeFormat.TryNormalize(joinCode, out var code))
        {
            return null;
        }

        await using var db = await _dbContextFactory.CreateDbContextAsync();
        return await db.GameSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.JoinCode == code);
    }

    public async Task<(bool Success, string? ErrorMessage, GameSession? GameSession)> FindJoinableByJoinCodeAsync(string joinCode, string clientKey)
    {
        if (_joinAttemptLimiter.IsBlocked(clientKey))
        {
            return (false, JoinCodeMessages.TooManyAttempts, null);
        }

        var session = await GetByJoinCodeAsync(joinCode);
        if (session == null || !session.State.IsJoinable())
        {
            _joinAttemptLimiter.RecordFailure(clientKey);
            return (false, JoinCodeMessages.NotFound, null);
        }

        return (true, null, session);
    }

    private static bool IsJoinCodeCollision(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg
        && pg.ConstraintName == "IX_GameSessions_JoinCode";

    public async Task<bool> DeleteGameSessionAsync(int sessionId)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync();
        var session = await db.GameSessions.FindAsync(sessionId);
        if (session == null)
        {
            return false;
        }

        // KPI outputs and plans also reference a team, and those foreign keys block deleting that team.
        // They are removed explicitly so EF deletes them before the teams; the database cascades the rest.
        db.SimulationKpiOutputs.RemoveRange(await db.SimulationKpiOutputs.Where(k => k.GameSessionId == sessionId).ToListAsync());
        db.Plans.RemoveRange(await db.Plans.Where(p => p.GameSessionId == sessionId).ToListAsync());
        db.Teams.RemoveRange(await db.Teams.Where(t => t.GameSessionId == sessionId).ToListAsync());

        db.GameSessions.Remove(session);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task UpdateGameSessionStateAsync(int sessionId, GameState newState)
    {
        await UpdateGameSessionStateWithTimerAsync(sessionId, newState, 120);
    }

    public async Task UpdateGameSessionStateWithTimerAsync(int sessionId, GameState newState, int monthDurationSeconds)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync();
        var session = await db.GameSessions.FindAsync(sessionId);
        if (session != null)
        {
            var oldState = session.State;
            session.State = newState;
            session.MonthDurationSeconds = monthDurationSeconds > 0 ? monthDurationSeconds : 120;

            if (newState == GameState.Play)
            {
                if (oldState == GameState.Play)
                {
                    session.TargetMonthEndUtc = DateTime.UtcNow.AddSeconds(session.MonthDurationSeconds);
                    session.RemainingSecondsOnPause = null;
                }
                else if (session.RemainingSecondsOnPause.HasValue && session.RemainingSecondsOnPause > 0)
                {
                    session.TargetMonthEndUtc = DateTime.UtcNow.AddSeconds(session.RemainingSecondsOnPause.Value);
                    session.RemainingSecondsOnPause = null;
                }
                else
                {
                    session.TargetMonthEndUtc = DateTime.UtcNow.AddSeconds(session.MonthDurationSeconds);
                }
            }
            else if (newState == GameState.Pause)
            {
                if (session.TargetMonthEndUtc.HasValue)
                {
                    int remaining = (int)(session.TargetMonthEndUtc.Value - DateTime.UtcNow).TotalSeconds;
                    session.RemainingSecondsOnPause = remaining > 0 ? remaining : 0;
                    session.TargetMonthEndUtc = null;
                }
            }
            else if (newState == GameState.Setup)
            {
                session.CurrentMonth = 0;
                session.TargetMonthEndUtc = null;
                session.RemainingSecondsOnPause = null;
            }

            await db.SaveChangesAsync();

            if (newState == GameState.Play)
            {
                // Gives teams their budget when the game starts. Must run before the notification below,
                // because clients reload their balance on it. Pays nothing if this year was already paid.
                await _teamBudgetService.ApplyAnnualBudgetRefillAsync(sessionId, session.CurrentMonth);
            }

            _logger.LogInformation("GameSessionService: Session #{Id} state changed from {OldState} to {NewState}", sessionId, oldState, newState);

            await NotifyGameStateChangedAsync(sessionId, newState);
        }
    }

    public async Task NotifyGameStateChangedAsync(int sessionId, GameState newState)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync();
        var session = await db.GameSessions.FindAsync(sessionId);
        if (session != null)
        {
            await _notifier.NotifyGameStateChangedAsync(session);
        }
    }
}
