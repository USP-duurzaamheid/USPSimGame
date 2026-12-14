using USPSimGame.Data.Enums;
using USPSimGame.Data.Models;

namespace USPSimGame.Data.Preview;

public static partial class GamePreviewData
{
    // The three MVP challenges from the Game Journey design document (v5.1), in the order they arrive (see DilemmaSchedule).
    // I-01 runs 2 months, I-02 3 months; a missed one costs 15 CC. Points from the challenge catalogue (I-01 +100, I-02 +150).
    // I-01 asks for two solar panels instead of the document's one (team decision). M-03 is not playable yet.
    public static List<DilemmaModel> PreviewMvpDilemmas() => new()
    {
        new()
        {
            Code = "I-01",
            Title = "Place two solar panels",
            Assignment = "Agree with the other organizations and place two solar panels.",
            Category = DilemmaCategory.Guided,
            DurationMonths = 2,
            RewardPoints = 100,
            FineCredits = 15,
            RequiredInstallation = InstallationType.SolarPanel,
            RequiredCount = 2
        },
        new()
        {
            Code = "I-02",
            Title = "Place two charging points",
            Assignment = "Agree with the other organizations and place two charging points.",
            Category = DilemmaCategory.Guided,
            DurationMonths = 3,
            RewardPoints = 150,
            FineCredits = 15,
            RequiredInstallation = InstallationType.ChargingPoint,
            RequiredCount = 2
        },
        new()
        {
            Code = "M-03",
            Title = "Shared solar field",
            Assignment = "Together agree on a shared solar field and reach 25% renewable electricity across campus.",
            Category = DilemmaCategory.Medium,
            IsCollaborative = true,
            Status = DilemmaStatus.ComingSoon
        }
    };
}
