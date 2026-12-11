namespace USPSimGame.Services.Costing;

public interface ITeamBudgetService
{
    Task ApplyStartingBudgetAsync(int gameSessionId);
    Task<bool> ApplyMonthlyIncomeAsync(int gameSessionId, int simulatedMonth);
    Task ProcessMonthlySimulationTickAsync(int gameSessionId, int currentYear, int currentMonth);
    Task ExecutePlanImplementationCostsAsync(int planId);
    Task<double> GetTeamMonthlyExpenseBurdenAsync(int teamId);
    Task RecordInvestmentPointsSnapshotAsync(int gameSessionId, int simulatedMonth);
}
