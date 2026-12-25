using System;

namespace Ropoly.Multiplayer.Protocol
{
    public enum OnlineConnectionState
    {
        Offline,
        Initializing,
        Authenticating,
        CreatingRoom,
        JoiningRoom,
        InLobby,
        StartingMatch,
        InMatch,
        Leaving,
        Failed
    }

    public enum OnlineLobbyCommandKind
    {
        RequestState,
        SelectCreature,
        SetReady,
        StartMatch,
        UpdateRules,
        AddBot,
        RemoveBot
    }

    public enum OnlineMatchCommandKind
    {
        SceneReady,
        RollDice,
        AdvanceTurn,
        PurchaseProperty,
        DeclineProperty,
        UpgradeProperty,
        UseDetentionWaiver,
        PayDetentionBail,
        MortgageProperty,
        UnmortgageProperty,
        SellProperty,
        DeclareBankruptcy,
        ProposeTrade,
        AcceptTrade,
        RejectTrade,
        CancelTrade,
        RequestRematch,
        ReturnToLobby,
        PlaceAuctionBid,
        PassAuction,
        UpdatePreGameRules,
        OwnerStartGame,
        SendChatMessage
    }

    public enum OnlineMatchEventKind
    {
        MatchReady,
        PreGameRulesUpdated,
        OwnerStartedGame,
        ChatMessageReceived,
        DiceRolled,
        TurnAdvanced,
        PropertyPurchased,
        PropertyDeclined,
        PropertyUpgraded,
        DetentionWaiverUsed,
        DetentionBailPaid,
        PropertyMortgaged,
        PropertyUnmortgaged,
        PropertySold,
        BankruptcyDeclared,
        PlayerEliminated,
        TradeProposed,
        TradeAccepted,
        TradeRejected,
        TradeCancelled,
        RematchStarted,
        ReturnedToLobby,
        AuctionStarted,
        AuctionBidPlaced,
        AuctionPlayerPassed,
        AuctionCompleted,
        TradeProposalRejected
    }

    [Serializable]
    public sealed class OnlineLobbyPlayerData
    {
        public string ClientId;
        public int SeatIndex;
        public string DisplayName;
        public string CreatureId;
        public bool IsReady;
        public bool IsHost;
        public bool IsBot;
    }

    [Serializable]
    public sealed class OnlineLobbyStateData
    {
        public string JoinCode;
        public bool MatchStarted;
        public string RulesJson;
        public OnlineLobbyPlayerData[] Players = Array.Empty<OnlineLobbyPlayerData>();
    }

    [Serializable]
    public sealed class OnlineLobbyCommandData
    {
        public OnlineLobbyCommandKind Kind;
        public string StringValue;
        public bool BoolValue;
    }

    [Serializable]
    public sealed class OnlineMatchCommandData
    {
        public OnlineMatchCommandKind Kind;
        public int IntValue;
        public string StringValue;
    }

    [Serializable]
    public sealed class OnlineMatchEventData
    {
        public OnlineMatchEventKind Kind;
        public int FirstDie;
        public int SecondDie;
        public int IntValue;
        public int SecondaryIntValue;
        public string StringValue;
    }

    [Serializable]
    public sealed class OnlineTradePayload
    {
        public string TradeId;
        public int ProposerSeat;
        public int TargetSeat;
        public int OfferedCash;
        public int[] OfferedPropertyTileIndices = Array.Empty<int>();
        public int OfferedWaivers;
        public int RequestedCash;
        public int[] RequestedPropertyTileIndices = Array.Empty<int>();
        public int RequestedWaivers;
    }
}
