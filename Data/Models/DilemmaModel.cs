using USPSimGame.Data.Enums;

namespace USPSimGame.Data.Models;

public class DilemmaModel
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Assignment { get; set; } = string.Empty;
    public DilemmaCategory Category { get; set; } = DilemmaCategory.Medium;
    public bool IsCollaborative { get; set; } = false;

    // How long the team has once the dilemma arrives, counting the month it arrives in.
    public int DurationMonths { get; set; }

    // Set by DilemmaSchedule. DeadlineMonth is the last game month in which the dilemma can still be completed.
    public int ArrivalMonth { get; set; }
    public int DeadlineMonth { get; set; } = 0;
    public int? CompletedMonth { get; set; }
    public int RewardPoints { get; set; } = 0;
    public int FineCredits { get; set; } = 0;
    public DilemmaStatus Status { get; set; } = DilemmaStatus.Active;

    // What the team has to place to complete it.
    public InstallationType? RequiredInstallation { get; set; }
    public int RequiredCount { get; set; }

    // Counts the current month too: a 2-month dilemma has 2 months left in the month it arrives.
    public int MonthsLeft(int currentMonth) => DeadlineMonth - currentMonth + 1;

    public bool IsMissed(int currentMonth) =>
        Status == DilemmaStatus.Missed || (Status == DilemmaStatus.Active && currentMonth > DeadlineMonth);

    public bool IsDueThisMonth(int currentMonth) =>
        Status == DilemmaStatus.Active && currentMonth == DeadlineMonth;

    public bool NeedsAttention(int currentMonth) => IsMissed(currentMonth) || IsDueThisMonth(currentMonth);

    // Only a dilemma completed in time earns its points.
    public bool CompletedOnTime => CompletedMonth is int completedMonth && completedMonth <= DeadlineMonth;

    // The fine is paid at the start of every month after the deadline until the dilemma is completed; the month it is
    // completed in is not fined (see DilemmaFineService).
    public int FinedMonths(int currentMonth) => Status == DilemmaStatus.ComingSoon
        ? 0
        : Math.Max(0, (CompletedMonth ?? currentMonth + 1) - (DeadlineMonth + 1));

    // The fine as the fines panel shows it, or null when the dilemma was never late.
    public FineModel? ToFine(int currentMonth)
    {
        int months = FinedMonths(currentMonth);
        if (months == 0) return null;

        return new FineModel
        {
            DilemmaCode = Code,
            DilemmaTitle = Title,
            Reason = $"{months} {(months == 1 ? "month" : "months")} late: -{months * FineCredits} CC paid so far.",
            AmountCredits = FineCredits,
            StartedMonth = DeadlineMonth + 1,
            EndedMonth = CompletedMonth
        };
    }

    // An installation counts once it is built. The dilemma is completed in the month the last one it needs was
    // finished, but never before it arrived.
    public int? FindCompletedMonth(IEnumerable<InstallationModel> teamInstallations)
    {
        if (RequiredInstallation is not InstallationType type) return null;

        var readyMonths = teamInstallations
            .Where(i => i.Type == type && i.Status == InstallationStatus.Ready)
            .Select(i => i.ReadyMonth)
            .Order()
            .ToList();
        return readyMonths.Count >= RequiredCount ? Math.Max(ArrivalMonth, readyMonths[RequiredCount - 1]) : null;
    }
}
