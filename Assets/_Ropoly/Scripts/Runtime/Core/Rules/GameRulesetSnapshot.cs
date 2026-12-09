using System;

namespace Ropoly.Core.Rules
{
    /// <summary>
    /// Provider-neutral, versioned values used to start a match.
    /// It deliberately contains no Unity object references.
    /// </summary>
    [Serializable]
    public sealed class GameRulesetSnapshot
    {
        public GameRulesetSnapshot(
            int schemaVersion,
            string rulesetId,
            string displayName,
            int playerCount,
            int startingCash,
            int passStartCash,
            int turnDurationSeconds,
            int disconnectGraceSeconds,
            bool mortgageEnabled,
            bool auctionsEnabled,
            int fullSetRentMultiplier,
            bool vacationRewardEnabled,
            int vacationReward,
            int auctionBidTimeoutSeconds = 15,
            bool doublesRollAgain = true,
            bool threeDoublesToPrison = true,
            bool doubleStartLandingCash = false,
            bool evenBuildRule = true,
            bool rentWhileInPrison = true,
            int detentionBailAmount = 50)
        {
            SchemaVersion = schemaVersion;
            RulesetId = rulesetId;
            DisplayName = displayName;
            PlayerCount = playerCount;
            StartingCash = startingCash;
            PassStartCash = passStartCash;
            TurnDurationSeconds = turnDurationSeconds;
            DisconnectGraceSeconds = disconnectGraceSeconds;
            MortgageEnabled = mortgageEnabled;
            AuctionsEnabled = auctionsEnabled;
            FullSetRentMultiplier = fullSetRentMultiplier;
            VacationRewardEnabled = vacationRewardEnabled;
            VacationReward = vacationReward;
            AuctionBidTimeoutSeconds = auctionBidTimeoutSeconds > 0 ? auctionBidTimeoutSeconds : 15;
            DoublesRollAgain = doublesRollAgain;
            ThreeDoublesToPrison = threeDoublesToPrison;
            DoubleStartLandingCash = doubleStartLandingCash;
            EvenBuildRule = evenBuildRule;
            RentWhileInPrison = rentWhileInPrison;
            DetentionBailAmount = detentionBailAmount > 0 ? detentionBailAmount : 50;
        }

        public int SchemaVersion { get; }

        public string RulesetId { get; }

        public string DisplayName { get; }

        public int PlayerCount { get; }

        public int StartingCash { get; }

        public int PassStartCash { get; }

        public int TurnDurationSeconds { get; }

        public int DisconnectGraceSeconds { get; }

        public bool MortgageEnabled { get; }

        public bool AuctionsEnabled { get; }

        public int FullSetRentMultiplier { get; }

        public bool VacationRewardEnabled { get; }

        public int VacationReward { get; }

        public int AuctionBidTimeoutSeconds { get; }

        public bool DoublesRollAgain { get; }

        public bool ThreeDoublesToPrison { get; }

        public bool DoubleStartLandingCash { get; }

        public bool EvenBuildRule { get; }

        public bool RentWhileInPrison { get; }

        public int DetentionBailAmount { get; }
    }
}
