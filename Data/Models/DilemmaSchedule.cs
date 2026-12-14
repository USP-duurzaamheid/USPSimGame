using USPSimGame.Data.Enums;

namespace USPSimGame.Data.Models;

// The challenges arrive one at a time: the first when the game starts, the next as soon as the previous one is
// completed or its deadline has passed. It all follows from the game month and the team's built installations,
// so a player who joins again sees exactly the same challenges.
public static class DilemmaSchedule
{
    // Returns the dilemmas the team has received so far (plus the ones that are coming soon), with their status.
    public static List<DilemmaModel> Build(IEnumerable<DilemmaModel> dilemmas, bool gameStarted, int currentMonth, IReadOnlyList<InstallationModel> teamInstallations)
    {
        var received = new List<DilemmaModel>();
        int? nextArrivalMonth = gameStarted ? 0 : null;

        foreach (var dilemma in dilemmas)
        {
            if (dilemma.Status == DilemmaStatus.ComingSoon)
            {
                received.Add(dilemma);
                continue;
            }

            if (nextArrivalMonth is not int arrivalMonth || arrivalMonth > currentMonth)
            {
                nextArrivalMonth = null;
                continue;
            }

            dilemma.ArrivalMonth = arrivalMonth;
            dilemma.DeadlineMonth = arrivalMonth + dilemma.DurationMonths - 1;
            dilemma.CompletedMonth = dilemma.FindCompletedMonth(teamInstallations);
            dilemma.Status = dilemma.CompletedMonth != null ? DilemmaStatus.Completed
                : currentMonth > dilemma.DeadlineMonth ? DilemmaStatus.Missed
                : DilemmaStatus.Active;
            received.Add(dilemma);

            // A missed dilemma stays in the list until it is completed after all, but the next one arrives anyway.
            nextArrivalMonth = dilemma.CompletedMonth is int completedMonth && completedMonth <= dilemma.DeadlineMonth ? completedMonth
                : currentMonth > dilemma.DeadlineMonth ? dilemma.DeadlineMonth + 1
                : null;
        }

        return received;
    }
}
