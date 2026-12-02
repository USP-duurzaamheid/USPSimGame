using System.ComponentModel.DataAnnotations.Schema;

namespace USPSimGame.Data.Entities;

public class Team
{
    public int Id { get; set; }
    public int GameSessionId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;

    public string? AreaDefinition { get; set; }
    public string? LockedBySessionId { get; set; }
    public DateTime? LockedAt { get; set; }

    public double InvestmentPointsBalance { get; set; } = 0;
    public double AnnualBudgetAllowance { get; set; } = 100;
    public double MonthlyIncome { get; set; } = 10;

    // Simulated month for which MonthlyIncome was last paid. Guards against paying the same month twice.
    public int LastIncomePaidMonth { get; set; } = -1;

    // Game year (0 = first year) for which AnnualBudgetAllowance was last paid. Guards against paying the same year twice.
    public int LastBudgetRefillYear { get; set; } = -1;

    [NotMapped]
    public string? LockedByUserName { get; set; }
}
