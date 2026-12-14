using Microsoft.EntityFrameworkCore;
using USPSimGame.Data;
using USPSimGame.Data.Enums;
using USPSimGame.Data.Models;
using USPSimGame.Data.Preview;
using USPSimGame.Services.Installations;

namespace USPSimGame.Services.Dilemmas;

// A dilemma (challenge) that is not completed by its deadline costs its fine at the start of every month after it,
// until the team completes it. The dilemmas follow the same schedule as on the players' screens (DilemmaSchedule).
public class DilemmaFineService : IDilemmaFineService
{
    private readonly IDbContextFactory<AppDbContext> _dbContextFactory;
    private readonly IInstallationService _installationService;
    private readonly ILogger<DilemmaFineService> _logger;

    public DilemmaFineService(
        IDbContextFactory<AppDbContext> dbContextFactory,
        IInstallationService installationService,
        ILogger<DilemmaFineService> logger)
    {
        _dbContextFactory = dbContextFactory;
        _installationService = installationService;
        _logger = logger;
    }

    // Run after this month's construction is finished: a dilemma completed in the same month is not fined.
    public async Task ApplyMonthlyFinesAsync(int gameSessionId, int month)
    {
        var installations = await _installationService.GetInstallationsAsync(gameSessionId);

        await using var context = await _dbContextFactory.CreateDbContextAsync();
        var teams = await context.Teams
            .Where(t => t.GameSessionId == gameSessionId && t.LastFineMonth < month)
            .ToListAsync();

        foreach (var team in teams)
        {
            var dilemmas = DilemmaSchedule.Build(
                GamePreviewData.PreviewMvpDilemmas(),
                gameStarted: true,
                currentMonth: month,
                installations.Where(i => i.TeamId == team.Id).ToList());

            int fine = dilemmas.Where(d => d.Status == DilemmaStatus.Missed).Sum(d => d.FineCredits);
            team.InvestmentPointsBalance -= fine;
            team.LastFineMonth = month;

            if (fine > 0)
            {
                _logger.LogInformation("DilemmaFineService: Team #{TeamId} pays {Fine} CC in fines for month {Month}.", team.Id, fine, month);
            }
        }

        await context.SaveChangesAsync();
    }
}
