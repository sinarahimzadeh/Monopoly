using System;
using System.Collections.Generic;
using Ropoly.Core.Auctions;
using Ropoly.Core.Board;
using Ropoly.Core.Trading;

namespace Ropoly.Core.Match
{
    public enum BotActionKind
    {
        None = 0,
        RollDice,
        PurchaseProperty,
        DeclineProperty,
        UpgradeProperty,
        UseDetentionWaiver,
        PayDetentionBail,
        MortgageProperty,
        SellProperty,
        DeclareBankruptcy,
        AdvanceTurn,
        PlaceAuctionBid,
        PassAuction,
        AcceptTrade,
        RejectTrade,
    }

    public readonly struct BotDecision
    {
        public static readonly BotDecision None = new(BotActionKind.None, -1, -1);

        public BotDecision(BotActionKind kind, int playerIndex, int intValue = -1)
        {
            Kind = kind;
            PlayerIndex = playerIndex;
            IntValue = intValue;
        }

        public BotActionKind Kind { get; }
        public int PlayerIndex { get; }
        public int IntValue { get; }
    }

    /// <summary>
    /// Simple deterministic heuristics for bot turns, auctions, debt liquidation, and incoming trades.
    /// </summary>
    public static class SimpleBotBrain
    {
        private const int MinimumBuyCashReserve = 100;
        private const int MinimumUpgradeCashReserve = 220;
        private const int MinimumBailCashThreshold = 250;
        private const int MinimumAuctionReserve = 80;

        public static BotDecision DecideNextAction(LocalMatchSession session, int pendingUpgradeTileIndex = -1)
        {
            if (session == null || session.State.Phase != MatchPhase.InProgress)
            {
                return BotDecision.None;
            }

            // 1. Incoming pending trade targeted at a bot
            TradeOffer trade = session.ActiveTradeOffer;
            if (trade != null &&
                trade.Status == TradeOfferStatus.Pending &&
                trade.TargetPlayerIndex >= 0 &&
                trade.TargetPlayerIndex < session.State.Players.Count)
            {
                PlayerState target = session.State.Players[trade.TargetPlayerIndex];
                if (target.IsBot && !target.IsEliminated)
                {
                    return DecideTradeResponse(session, trade);
                }
            }

            // 2. Active auction participant bots
            PropertyAuctionState auction = session.ActiveAuction;
            if (auction != null &&
                auction.IsActive &&
                session.State.Turn?.Phase == TurnPhase.Auction)
            {
                return DecideAuctionAction(session, auction);
            }

            // 3. Active turn bot
            TurnState turn = session.State.Turn;
            if (turn == null ||
                turn.CurrentPlayerIndex < 0 ||
                turn.CurrentPlayerIndex >= session.State.Players.Count)
            {
                return BotDecision.None;
            }

            int botIndex = turn.CurrentPlayerIndex;
            PlayerState active = session.State.Players[botIndex];
            if (!active.IsBot || active.IsEliminated)
            {
                return BotDecision.None;
            }

            switch (turn.Phase)
            {
                case TurnPhase.AwaitingRoll:
                    if (active.IsInDetention)
                    {
                        if (active.HeldDetentionWaivers > 0)
                        {
                            return new BotDecision(BotActionKind.UseDetentionWaiver, botIndex);
                        }

                        int bailCost = session.DetentionBailAmount;
                        int bailThreshold = Math.Max(MinimumBailCashThreshold, bailCost + 100);
                        if (active.Cash >= bailThreshold)
                        {
                            return new BotDecision(BotActionKind.PayDetentionBail, botIndex);
                        }
                    }

                    return new BotDecision(BotActionKind.RollDice, botIndex);

                case TurnPhase.AwaitingPropertyDecision:
                    PropertyPurchaseOffer offer = session.CurrentPurchaseOffer;
                    if (offer != null && ShouldPurchaseProperty(session, active, offer))
                    {
                        return new BotDecision(BotActionKind.PurchaseProperty, botIndex, offer.TileIndex);
                    }

                    return new BotDecision(BotActionKind.DeclineProperty, botIndex, offer?.TileIndex ?? -1);

                case TurnPhase.DebtResolution:
                    return DecideDebtAction(session, botIndex);

                case TurnPhase.AwaitingTurnEnd:
                    if (pendingUpgradeTileIndex >= 0 &&
                        session.CanUpgradeProperty(pendingUpgradeTileIndex, out _) &&
                        session.TryGetPropertyAt(pendingUpgradeTileIndex, out PropertyState upgradeProp) &&
                        active.Cash - upgradeProp.UpgradeCost >= MinimumUpgradeCashReserve)
                    {
                        return new BotDecision(BotActionKind.UpgradeProperty, botIndex, pendingUpgradeTileIndex);
                    }

                    if (turn.CanRollAgain)
                    {
                        return new BotDecision(BotActionKind.RollDice, botIndex);
                    }

                    return new BotDecision(BotActionKind.AdvanceTurn, botIndex);

                default:
                    return BotDecision.None;
            }
        }

        private static bool ShouldPurchaseProperty(
            LocalMatchSession session,
            PlayerState player,
            PropertyPurchaseOffer offer)
        {
            if (!offer.CanAfford)
            {
                return false;
            }

            if (player.Cash - offer.PurchasePrice >= MinimumBuyCashReserve)
            {
                return true;
            }

            // Willing to stretch budget slightly if we already own a matching country tile
            if (session.TryGetPropertyAt(offer.TileIndex, out PropertyState property) &&
                !string.IsNullOrEmpty(property.CountryId) &&
                OwnsAnyPropertyInCountry(session, offer.PlayerIndex, property.CountryId))
            {
                return player.Cash - offer.PurchasePrice >= 20;
            }

            return false;
        }

        private static BotDecision DecideDebtAction(LocalMatchSession session, int botIndex)
        {
            IReadOnlyList<PropertyState> owned = session.GetPropertiesOwnedBy(botIndex);

            // 1. Sell buildings first
            for (int i = 0; i < owned.Count; i++)
            {
                if (owned[i].UpgradeLevel > 0)
                {
                    return new BotDecision(BotActionKind.SellProperty, botIndex, owned[i].TileIndex);
                }
            }

            // 2. Mortgage unmortgaged properties if allowed
            if (session.MortgageEnabled)
            {
                for (int i = 0; i < owned.Count; i++)
                {
                    if (!owned[i].IsMortgaged && owned[i].UpgradeLevel == 0)
                    {
                        return new BotDecision(BotActionKind.MortgageProperty, botIndex, owned[i].TileIndex);
                    }
                }
            }

            // 3. Sell remaining properties to the bank
            for (int i = 0; i < owned.Count; i++)
            {
                if (!owned[i].IsMortgaged)
                {
                    return new BotDecision(BotActionKind.SellProperty, botIndex, owned[i].TileIndex);
                }
            }

            // 4. Last resort: declare bankruptcy
            return new BotDecision(BotActionKind.DeclareBankruptcy, botIndex);
        }

        private static BotDecision DecideAuctionAction(LocalMatchSession session, PropertyAuctionState auction)
        {
            int count = session.State.Players.Count;
            bool hasCountrySynergy = session.TryGetPropertyAt(auction.TileIndex, out PropertyState property) &&
                                     !string.IsNullOrEmpty(property.CountryId);

            for (int i = 0; i < count; i++)
            {
                PlayerState player = session.State.Players[i];
                if (!player.IsBot ||
                    player.IsEliminated ||
                    auction.DroppedOutPlayerIndices.Contains(i) ||
                    auction.HighestBidderPlayerIndex == i)
                {
                    continue;
                }

                double multiplier = hasCountrySynergy && OwnsAnyPropertyInCountry(session, i, property.CountryId)
                    ? 1.15
                    : 0.85;
                int valuation = Math.Max(40, (int)Math.Round(auction.BasePrice * multiplier));
                int maxAffordable = Math.Max(0, player.Cash - MinimumAuctionReserve);
                int maxBid = Math.Min(valuation, maxAffordable);

                int nextBid = auction.CurrentBid <= 0
                    ? Math.Min(maxBid, Math.Max(10, auction.BasePrice / 3))
                    : auction.CurrentBid + 10;

                if (nextBid > maxBid && auction.CurrentBid + 1 <= maxBid)
                {
                    nextBid = auction.CurrentBid + 1;
                }

                if (nextBid >= 1 && nextBid <= maxBid && nextBid <= player.Cash)
                {
                    return new BotDecision(BotActionKind.PlaceAuctionBid, i, nextBid);
                }

                return new BotDecision(BotActionKind.PassAuction, i);
            }

            return BotDecision.None;
        }

        private static BotDecision DecideTradeResponse(LocalMatchSession session, TradeOffer trade)
        {
            double offeredValue = trade.OfferedCash + (trade.OfferedWaivers * 50.0);
            for (int i = 0; i < trade.OfferedPropertyTileIndices.Count; i++)
            {
                int tile = trade.OfferedPropertyTileIndices[i];
                if (session.TryGetPropertyAt(tile, out PropertyState prop))
                {
                    double propValue = prop.IsMortgaged ? prop.PurchasePrice * 0.5 : prop.PurchasePrice;
                    if (!string.IsNullOrEmpty(prop.CountryId) &&
                        OwnsAnyPropertyInCountry(session, trade.TargetPlayerIndex, prop.CountryId))
                    {
                        propValue *= 1.35;
                    }

                    offeredValue += propValue;
                }
            }

            double requestedValue = trade.RequestedCash + (trade.RequestedWaivers * 50.0);
            for (int i = 0; i < trade.RequestedPropertyTileIndices.Count; i++)
            {
                int tile = trade.RequestedPropertyTileIndices[i];
                if (session.TryGetPropertyAt(tile, out PropertyState prop))
                {
                    double propValue = prop.IsMortgaged ? prop.PurchasePrice * 0.5 : prop.PurchasePrice;
                    if (!string.IsNullOrEmpty(prop.CountryId) &&
                        OwnsAnyPropertyInCountry(session, trade.TargetPlayerIndex, prop.CountryId))
                    {
                        propValue *= 1.35;
                    }

                    requestedValue += propValue;
                }
            }

            bool accept = offeredValue >= requestedValue * 0.95;
            return new BotDecision(
                accept ? BotActionKind.AcceptTrade : BotActionKind.RejectTrade,
                trade.TargetPlayerIndex);
        }

        private static bool OwnsAnyPropertyInCountry(LocalMatchSession session, int playerIndex, string countryId)
        {
            if (string.IsNullOrEmpty(countryId))
            {
                return false;
            }

            IReadOnlyList<PropertyState> countryProperties = session.GetPropertiesInCountry(countryId);
            for (int i = 0; i < countryProperties.Count; i++)
            {
                if (countryProperties[i].OwnerPlayerIndex == playerIndex)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Shared pacing helper so local and online-host bot drivers apply consistent action delays without duplicating timer logic.
    /// </summary>
    public sealed class BotTurnPacer
    {
        private float _delayTimer;
        private BotDecision _lastCandidate;

        public void Reset()
        {
            _delayTimer = 0f;
            _lastCandidate = BotDecision.None;
        }

        public BotDecision Tick(LocalMatchSession session, int pendingUpgradeTileIndex, float deltaTime)
        {
            BotDecision decision = SimpleBotBrain.DecideNextAction(session, pendingUpgradeTileIndex);
            if (decision.Kind == BotActionKind.None)
            {
                Reset();
                return BotDecision.None;
            }

            if (decision.Kind != _lastCandidate.Kind ||
                decision.PlayerIndex != _lastCandidate.PlayerIndex ||
                decision.IntValue != _lastCandidate.IntValue)
            {
                _delayTimer = 0f;
                _lastCandidate = decision;
            }

            float requiredDelay = decision.Kind == BotActionKind.PlaceAuctionBid ||
                                  decision.Kind == BotActionKind.PassAuction ||
                                  decision.Kind == BotActionKind.AcceptTrade ||
                                  decision.Kind == BotActionKind.RejectTrade
                ? 0.85f
                : 0.60f;
            _delayTimer += deltaTime;
            if (_delayTimer < requiredDelay)
            {
                return BotDecision.None;
            }

            Reset();
            return decision;
        }
    }
}
