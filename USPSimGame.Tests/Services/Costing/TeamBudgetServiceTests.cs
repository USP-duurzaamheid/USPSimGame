using Microsoft.EntityFrameworkCore;
using USPSimGame.Data.Entities;
using USPSimGame.Services.Costing;
using USPSimGame.Tests.Helpers;

namespace USPSimGame.Tests.Services.Costing;

public class TeamBudgetServiceTests
{
    private const int SessionId = 1;

    private static async Task<(TestDbContextFactory DbFactory, TeamBudgetService Service)> CreateWithTeamsAsync(params Team[] teams)
    {
        var dbFactory = new TestDbContextFactory();
        await using (var db = await dbFactory.CreateDbContextAsync())
        {
            db.Teams.AddRange(teams);
            await db.SaveChangesAsync();
        }

        // ApplyMonthlyIncomeAsync does not calculate plan costs, so null! is safe here.
        return (dbFactory, new TeamBudgetService(dbFactory, null!));
    }

    private static async Task<Dictionary<string, double>> GetBalancesAsync(TestDbContextFactory dbFactory)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Teams.AsNoTracking().ToDictionaryAsync(t => t.Name, t => t.InvestmentPointsBalance);
    }

    [Fact]
    public async Task ApplyMonthlyIncome_PaysConfiguredAmountToEachTeamInSession()
    {
        //Arrange
        var (dbFactory, service) = await CreateWithTeamsAsync(
            new Team { Name = "UU", GameSessionId = SessionId, InvestmentPointsBalance = 50, MonthlyIncome = 10 },
            new Team { Name = "HU", GameSessionId = SessionId, InvestmentPointsBalance = 0, MonthlyIncome = 25 },
            new Team { Name = "Other", GameSessionId = 2, InvestmentPointsBalance = 0, MonthlyIncome = 10 });

        //Act
        var paid = await service.ApplyMonthlyIncomeAsync(SessionId, simulatedMonth: 0);

        //Assert
        Assert.True(paid);
        var balances = await GetBalancesAsync(dbFactory);
        Assert.Equal(60, balances["UU"]);
        Assert.Equal(25, balances["HU"]);
        Assert.Equal(0, balances["Other"]);
    }

    [Fact]
    public async Task ApplyMonthlyIncome_CalledTwiceForSameMonth_PaysOnlyOnce()
    {
        //Arrange
        var (dbFactory, service) = await CreateWithTeamsAsync(
            new Team { Name = "UU", GameSessionId = SessionId, InvestmentPointsBalance = 0, MonthlyIncome = 10 });

        //Act
        await service.ApplyMonthlyIncomeAsync(SessionId, simulatedMonth: 3);
        var paidAgain = await service.ApplyMonthlyIncomeAsync(SessionId, simulatedMonth: 3);

        //Assert
        Assert.False(paidAgain);
        Assert.Equal(10, (await GetBalancesAsync(dbFactory))["UU"]);
    }

    [Fact]
    public async Task ApplyMonthlyIncome_EachNewMonth_PaysAgain()
    {
        //Arrange
        var (dbFactory, service) = await CreateWithTeamsAsync(
            new Team { Name = "UU", GameSessionId = SessionId, InvestmentPointsBalance = 0, MonthlyIncome = 10 });

        //Act
        await service.ApplyMonthlyIncomeAsync(SessionId, simulatedMonth: 0);
        await service.ApplyMonthlyIncomeAsync(SessionId, simulatedMonth: 1);
        await service.ApplyMonthlyIncomeAsync(SessionId, simulatedMonth: 2);

        //Assert
        Assert.Equal(30, (await GetBalancesAsync(dbFactory))["UU"]);
    }
}
