namespace USPSimGame.Services.Dilemmas;

public interface IDilemmaFineService
{
    // Charges every team the monthly fine of each dilemma that is past its deadline and still not completed.
    Task ApplyMonthlyFinesAsync(int gameSessionId, int month);
}
