using System.Collections.Generic;
using NUnit.Framework;
using Ropoly.Core.Board;
using Ropoly.Core.Match;
using Ropoly.Core.Trading;

namespace Ropoly.Tests.EditMode
{
    public sealed class BotTests
    {
        private static readonly string[] CreatureIds = { "pip", "bubu", "sunny", "peach" };

        [Test]
        public void TrySetPlayerBot_WorksInLobbyAndLocksOnceMatchStarts()
        {
            var session = new LocalMatchSession(2, 1500, CreatureIds);

            Assert.That(session.TrySetPlayerBot(1, true), Is.True);
            Assert.That(session.State.Players[0].IsBot, Is.False);
            Assert.That(session.State.Players[1].IsBot, Is.True);

            session.TrySelectCreature(0, "pip");
            session.TrySelectCreature(1, "bubu");
            Assert.That(session.TryStartMatch(), Is.True);

            Assert.That(session.TrySetPlayerBot(1, false), Is.False);
            Assert.That(session.State.Players[1].IsBot, Is.True);
        }

        [Test]
        public void SimpleBotBrain_ReturnsNoneOnHumanTurnAndRollsOnBotTurn()
        {
            var session = CreateStartedBoardSession(startingCash: 1500, p0Bot: false, p1Bot: true);

            // Player 0 is human -> bot does nothing
            Assert.That(SimpleBotBrain.DecideNextAction(session).Kind, Is.EqualTo(BotActionKind.None));

            // Advance to player 1 (bot)
            session.TryRollDice(new FixedDiceRollSource(1, 2), out _);
            session.TryBeginMovement(out _);
            session.TryCompleteMovement();
            session.TryAdvanceTurn();

            BotDecision decision = SimpleBotBrain.DecideNextAction(session);
            Assert.That(decision.Kind, Is.EqualTo(BotActionKind.RollDice));
            Assert.That(decision.PlayerIndex, Is.EqualTo(1));
        }

        [Test]
        public void SimpleBotBrain_PurchasesAffordablePropertyAndDeclinesWhenReserveWouldDropTooLow()
        {
            // High cash -> buys $200 property
            var richSession = CreateStartedBoardSession(startingCash: 500, p0Bot: true, p1Bot: false, propertyPrice: 200);
            richSession.TryRollDice(new FixedDiceRollSource(1, 1), out _);
            richSession.TryBeginMovement(out _);
            richSession.TryCompleteMovement();

            BotDecision richDecision = SimpleBotBrain.DecideNextAction(richSession);
            Assert.That(richDecision.Kind, Is.EqualTo(BotActionKind.PurchaseProperty));

            // Tight cash ($220 - $200 = $20 < $100 reserve) -> declines property
            var tightSession = CreateStartedBoardSession(startingCash: 220, p0Bot: true, p1Bot: false, propertyPrice: 200);
            tightSession.TryRollDice(new FixedDiceRollSource(1, 1), out _);
            tightSession.TryBeginMovement(out _);
            tightSession.TryCompleteMovement();

            BotDecision tightDecision = SimpleBotBrain.DecideNextAction(tightSession);
            Assert.That(tightDecision.Kind, Is.EqualTo(BotActionKind.DeclineProperty));
        }

        [Test]
        public void SimpleBotBrain_AuctionBidsWithinValuationAndPassesAbove()
        {
            var session = CreateStartedBoardSession(
                startingCash: 1500,
                p0Bot: false,
                p1Bot: true,
                propertyPrice: 200,
                auctionsEnabled: true);

            session.TryRollDice(new FixedDiceRollSource(1, 1), out _);
            session.TryBeginMovement(out _);
            session.TryCompleteMovement();
            session.TryDeclineCurrentProperty();

            Assert.That(session.ActiveAuction, Is.Not.Null);
            Assert.That(session.ActiveAuction.IsActive, Is.True);

            BotDecision firstBid = SimpleBotBrain.DecideNextAction(session);
            Assert.That(firstBid.Kind, Is.EqualTo(BotActionKind.PlaceAuctionBid));
            Assert.That(firstBid.PlayerIndex, Is.EqualTo(1));
            Assert.That(session.TryPlaceAuctionBid(firstBid.PlayerIndex, firstBid.IntValue), Is.True);

            // Human bids $300 (> $200 * 0.85 valuation) -> Bot passes
            Assert.That(session.TryPlaceAuctionBid(0, 300), Is.True);
            BotDecision passDecision = SimpleBotBrain.DecideNextAction(session);
            Assert.That(passDecision.Kind, Is.EqualTo(BotActionKind.PassAuction));
            Assert.That(passDecision.PlayerIndex, Is.EqualTo(1));
        }

        [Test]
        public void SimpleBotBrain_EvaluatesIncomingTradeOffersByValue()
        {
            var session = CreateStartedBoardSession(startingCash: 1500, p0Bot: false, p1Bot: true, propertyPrice: 200);

            // Favorable offer ($120 cash from P0 for nothing from P1) -> Accept
            var goodOffer = new TradeOffer("good", 0, 1, 120, null, 0, 0, null, 0);
            Assert.That(session.TryProposeTrade(goodOffer, out _), Is.True);
            Assert.That(SimpleBotBrain.DecideNextAction(session).Kind, Is.EqualTo(BotActionKind.AcceptTrade));
            Assert.That(session.TryRejectActiveTrade(1, out _), Is.True);

            // Lopsided offer ($0 from P0 for $200 cash from P1) -> Reject
            var badOffer = new TradeOffer("bad", 0, 1, 0, null, 0, 200, null, 0);
            Assert.That(session.TryProposeTrade(badOffer, out _), Is.True);
            Assert.That(SimpleBotBrain.DecideNextAction(session).Kind, Is.EqualTo(BotActionKind.RejectTrade));
        }

        private static LocalMatchSession CreateStartedBoardSession(
            int startingCash,
            bool p0Bot,
            bool p1Bot,
            int propertyPrice = 200,
            bool auctionsEnabled = false)
        {
            BoardSnapshot board = new BoardSnapshot(
                schemaVersion: 1,
                boardId: "bot-test",
                displayName: "Bot Test",
                countries: new CountrySnapshot[0],
                cities: new[]
                {
                    new CitySnapshot("test-city", "Test City", propertyPrice, propertyPrice / 2, 100, new[] { 20 }),
                },
                airports: new AirportSnapshot[0],
                utilities: new UtilitySnapshot[0],
                specialSpaces: new[]
                {
                    new SpecialSpaceSnapshot("start", "Start", SpecialSpaceKind.Start, string.Empty, 0),
                    new SpecialSpaceSnapshot("rest", "Rest", SpecialSpaceKind.Vacation, string.Empty, 0),
                },
                tiles: new[]
                {
                    new BoardTileSnapshot(0, BoardTileKind.Special, "start"),
                    new BoardTileSnapshot(1, BoardTileKind.Special, "rest"),
                    new BoardTileSnapshot(2, BoardTileKind.City, "test-city"),
                    new BoardTileSnapshot(3, BoardTileKind.Special, "rest"),
                });

            var session = new LocalMatchSession(
                playerCount: 2,
                startingCash: startingCash,
                availableCreatureIds: CreatureIds,
                board: board,
                auctionsEnabled: auctionsEnabled);

            session.TrySetPlayerBot(0, p0Bot);
            session.TrySetPlayerBot(1, p1Bot);
            session.TrySelectCreature(0, "pip");
            session.TrySelectCreature(1, "bubu");
            session.TryStartMatch();
            return session;
        }

        private sealed class FixedDiceRollSource : IDiceRollSource
        {
            private readonly Queue<int> _values;

            public FixedDiceRollSource(params int[] values)
            {
                _values = new Queue<int>(values);
            }

            public int NextDieValue() => _values.Dequeue();
        }
    }
}
