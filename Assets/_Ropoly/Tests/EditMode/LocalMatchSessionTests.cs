using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using Ropoly.Core.Board;
using Ropoly.Core.Match;

namespace Ropoly.Tests.EditMode
{
    public sealed class LocalMatchSessionTests
    {
        private static readonly string[] CreatureIds =
        {
            "pip", "bubu", "sunny", "peach", "mochi", "nibi", "poppy", "bean",
        };

        [Test]
        public void NewSession_CreatesSerializableLobbyPlayersFromRules()
        {
            LocalMatchSession session = new LocalMatchSession(4, 1500, CreatureIds);

            Assert.That(session.State.Phase, Is.EqualTo(MatchPhase.Lobby));
            Assert.That(session.State.Players, Has.Count.EqualTo(4));
            Assert.That(session.State.Players.Select(player => player.Cash), Is.All.EqualTo(1500));
            Assert.That(session.State.Players.Select(player => player.BoardPosition), Is.All.Zero);
            Assert.That(session.CanStart, Is.False);
        }

        [Test]
        public void CreatureSelection_IsExclusiveAcrossPlayers()
        {
            LocalMatchSession session = new LocalMatchSession(2, 1500, CreatureIds);

            Assert.That(
                session.TrySelectCreature(0, "pip"),
                Is.EqualTo(CreatureSelectionResult.Success));
            Assert.That(
                session.TrySelectCreature(1, "pip"),
                Is.EqualTo(CreatureSelectionResult.CreatureAlreadySelected));
            Assert.That(session.State.Players[1].IsReady, Is.False);
        }

        [Test]
        public void MatchStartsOnlyAfterEveryIncludedPlayerChooses()
        {
            LocalMatchSession session = new LocalMatchSession(2, 900, CreatureIds);

            Assert.That(session.TryStartMatch(), Is.False);
            session.TrySelectCreature(0, "pip");
            session.TrySelectCreature(1, "bubu");

            Assert.That(session.CanStart, Is.True);
            Assert.That(session.TryStartMatch(), Is.True);
            Assert.That(session.State.Phase, Is.EqualTo(MatchPhase.InProgress));
            Assert.That(
                session.TrySelectCreature(0, "sunny"),
                Is.EqualTo(CreatureSelectionResult.MatchAlreadyStarted));
        }

        [Test]
        public void PlayerCount_CanChangeOnlyWithinLobbyLimits()
        {
            LocalMatchSession session = new LocalMatchSession(4, 1500, CreatureIds);
            session.TrySelectCreature(3, "peach");

            Assert.That(session.TrySetPlayerCount(2), Is.True);
            Assert.That(session.State.Players, Has.Count.EqualTo(2));
            Assert.That(session.TrySetPlayerCount(1), Is.False);
            Assert.That(session.TrySetPlayerCount(5), Is.False);
            Assert.That(session.TrySetPlayerCount(4), Is.True);
            Assert.That(session.State.Players[3].IsReady, Is.False);
        }

        [Test]
        public void AuthoritativeDiceRoll_RecordsValuesAndControlsTurnOrder()
        {
            LocalMatchSession session = CreateStartedTwoPlayerSession();

            Assert.That(session.State.Turn, Is.Not.Null);
            Assert.That(session.State.Turn.CurrentPlayerIndex, Is.Zero);
            Assert.That(session.State.Turn.TurnNumber, Is.EqualTo(1));
            Assert.That(session.State.Turn.Phase, Is.EqualTo(TurnPhase.AwaitingRoll));

            Assert.That(
                session.TryRollDice(new FixedDiceRollSource(3, 5), out DiceRoll roll),
                Is.True);
            Assert.That(roll.FirstDie, Is.EqualTo(3));
            Assert.That(roll.SecondDie, Is.EqualTo(5));
            Assert.That(roll.Total, Is.EqualTo(8));
            Assert.That(roll.IsDouble, Is.False);
            Assert.That(session.State.Turn.LastRoll, Is.SameAs(roll));
            Assert.That(session.State.Turn.Phase, Is.EqualTo(TurnPhase.AwaitingMovement));
            Assert.That(
                session.TryRollDice(new FixedDiceRollSource(1, 1), out _),
                Is.False,
                "A player cannot roll twice before the turn advances.");

            Assert.That(session.TryAdvanceTurn(), Is.False);
            Assert.That(session.TryBeginMovement(out PlayerMovement movement), Is.True);
            Assert.That(movement.FromIndex, Is.Zero);
            Assert.That(movement.DestinationIndex, Is.EqualTo(8));
            Assert.That(session.State.Players[0].BoardPosition, Is.EqualTo(8));
            Assert.That(session.State.Turn.Phase, Is.EqualTo(TurnPhase.Moving));
            Assert.That(session.TryAdvanceTurn(), Is.False);
            Assert.That(session.TryCompleteMovement(), Is.True);
            Assert.That(session.TryAdvanceTurn(), Is.True);
            Assert.That(session.State.Turn.CurrentPlayerIndex, Is.EqualTo(1));
            Assert.That(session.State.Turn.TurnNumber, Is.EqualTo(2));
            Assert.That(session.State.Turn.Phase, Is.EqualTo(TurnPhase.AwaitingRoll));
            Assert.That(session.State.Turn.LastRoll, Is.Null);

            Assert.That(
                session.TryRollDice(new FixedDiceRollSource(6, 6), out DiceRoll doubleRoll),
                Is.True);
            Assert.That(doubleRoll.IsDouble, Is.True);
            Assert.That(session.TryBeginMovement(out _), Is.True);
            Assert.That(session.TryCompleteMovement(), Is.True);
            Assert.That(session.TryAdvanceTurn(), Is.True);
            Assert.That(session.State.Turn.CurrentPlayerIndex, Is.Zero);
            Assert.That(session.State.Turn.TurnNumber, Is.EqualTo(3));
        }

        [Test]
        public void Movement_WrapsBoardAndAwardsConfiguredPassStartCash()
        {
            LocalMatchSession session = new LocalMatchSession(
                2,
                1500,
                CreatureIds,
                boardTileCount: 10,
                passStartCash: 225);
            session.TrySelectCreature(0, "pip");
            session.TrySelectCreature(1, "bubu");
            session.TryStartMatch();
            session.TryRollDice(new FixedDiceRollSource(6, 6), out _);

            Assert.That(session.TryBeginMovement(out PlayerMovement movement), Is.True);
            Assert.That(movement.DestinationIndex, Is.EqualTo(2));
            Assert.That(movement.CompletedLaps, Is.EqualTo(1));
            Assert.That(movement.PassedStart, Is.True);
            Assert.That(movement.CashAward, Is.EqualTo(225));
            Assert.That(session.State.Players[0].BoardPosition, Is.EqualTo(2));
            Assert.That(session.State.Players[0].Cash, Is.EqualTo(1725));
        }

        [Test]
        public void AuthoritativeDiceRoll_RejectsInvalidSourceValues()
        {
            LocalMatchSession session = CreateStartedTwoPlayerSession();

            Assert.That(
                session.TryRollDice(new FixedDiceRollSource(0, 7), out DiceRoll roll),
                Is.False);
            Assert.That(roll, Is.Null);
            Assert.That(session.State.Turn.Phase, Is.EqualTo(TurnPhase.AwaitingRoll));
        }

        [Test]
        public void UnownedProperty_CanBePurchasedByTheCurrentPlayer()
        {
            LocalMatchSession session = CreateStartedTwoPlayerSession(CreatePurchaseBoard(), 1500);
            session.TryRollDice(new FixedDiceRollSource(1, 1), out _);
            session.TryBeginMovement(out PlayerMovement movement);

            Assert.That(movement.DestinationIndex, Is.EqualTo(2));
            Assert.That(session.TryCompleteMovement(), Is.True);
            Assert.That(session.State.Turn.Phase, Is.EqualTo(TurnPhase.AwaitingPropertyDecision));
            Assert.That(session.CurrentPurchaseOffer, Is.Not.Null);
            Assert.That(session.CurrentPurchaseOffer.DisplayName, Is.EqualTo("Test City"));
            Assert.That(session.CurrentPurchaseOffer.PurchasePrice, Is.EqualTo(400));
            Assert.That(session.CurrentPurchaseOffer.CanAfford, Is.True);

            Assert.That(
                session.TryPurchaseCurrentProperty(),
                Is.EqualTo(PropertyPurchaseResult.Success));
            Assert.That(session.State.Players[0].Cash, Is.EqualTo(1100));
            Assert.That(session.State.Turn.Phase, Is.EqualTo(TurnPhase.AwaitingTurnEnd));
            Assert.That(session.CurrentPurchaseOffer, Is.Null);
            Assert.That(session.TryGetPropertyAt(2, out PropertyState property), Is.True);
            Assert.That(property.IsOwned, Is.True);
            Assert.That(property.OwnerPlayerIndex, Is.Zero);
        }

        [Test]
        public void PropertyDecision_CanBeDeclinedWithoutChangingCashOrOwnership()
        {
            LocalMatchSession session = CreateStartedTwoPlayerSession(CreatePurchaseBoard(), 1500);
            session.TryRollDice(new FixedDiceRollSource(1, 1), out _);
            session.TryBeginMovement(out _);
            session.TryCompleteMovement();

            Assert.That(session.TryDeclineCurrentProperty(), Is.True);
            Assert.That(session.State.Players[0].Cash, Is.EqualTo(1500));
            Assert.That(session.State.Turn.Phase, Is.EqualTo(TurnPhase.AwaitingTurnEnd));
            Assert.That(session.TryGetPropertyAt(2, out PropertyState property), Is.True);
            Assert.That(property.IsOwned, Is.False);
        }

        [Test]
        public void PropertyPurchase_RejectsInsufficientCashButKeepsSkipAvailable()
        {
            LocalMatchSession session = CreateStartedTwoPlayerSession(CreatePurchaseBoard(), 100);
            session.TryRollDice(new FixedDiceRollSource(1, 1), out _);
            session.TryBeginMovement(out _);
            session.TryCompleteMovement();

            Assert.That(session.CurrentPurchaseOffer.CanAfford, Is.False);
            Assert.That(
                session.TryPurchaseCurrentProperty(),
                Is.EqualTo(PropertyPurchaseResult.InsufficientCash));
            Assert.That(session.State.Players[0].Cash, Is.EqualTo(100));
            Assert.That(session.State.Turn.Phase, Is.EqualTo(TurnPhase.AwaitingPropertyDecision));
            Assert.That(session.TryDeclineCurrentProperty(), Is.True);
        }

        [Test]
        public void OwnedProperty_DoesNotCreateAnotherPurchaseOffer()
        {
            LocalMatchSession session = CreateStartedTwoPlayerSession(CreatePurchaseBoard(), 1500);
            session.TryRollDice(new FixedDiceRollSource(1, 1), out _);
            session.TryBeginMovement(out _);
            session.TryCompleteMovement();
            session.TryPurchaseCurrentProperty();
            session.TryAdvanceTurn();

            session.TryRollDice(new FixedDiceRollSource(1, 1), out _);
            session.TryBeginMovement(out _);
            session.TryCompleteMovement();

            Assert.That(session.CurrentPurchaseOffer, Is.Null);
            Assert.That(session.State.Turn.Phase, Is.EqualTo(TurnPhase.AwaitingTurnEnd));
            Assert.That(session.TryGetPropertyAt(2, out PropertyState property), Is.True);
            Assert.That(property.OwnerPlayerIndex, Is.Zero);
        }

        [Test]
        public void OwnedCity_TransfersBaseRentExactlyOnce()
        {
            LocalMatchSession session = CreateStartedTwoPlayerSession(
                CreateSinglePropertyBoard(BoardTileKind.City, 400, new[] { 20 }),
                1500);
            PurchaseTileTwoForPlayerOne(session);
            MovePlayerTwoToTileTwo(session);

            RentPayment payment = session.State.Turn.RentPayment;
            Assert.That(payment, Is.Not.Null);
            Assert.That(payment.Status, Is.EqualTo(RentPaymentStatus.Paid));
            Assert.That(payment.Amount, Is.EqualTo(20));
            Assert.That(payment.PayerPlayerIndex, Is.EqualTo(1));
            Assert.That(payment.OwnerPlayerIndex, Is.Zero);
            Assert.That(session.State.Players[0].Cash, Is.EqualTo(1120));
            Assert.That(session.State.Players[1].Cash, Is.EqualTo(1480));
            Assert.That(session.State.Turn.Phase, Is.EqualTo(TurnPhase.AwaitingTurnEnd));

            Assert.That(session.TryCompleteMovement(), Is.False);
            Assert.That(session.State.Players[0].Cash, Is.EqualTo(1120));
            Assert.That(session.State.Players[1].Cash, Is.EqualTo(1480));
        }

        [Test]
        public void OwnedAirport_UsesTheConfiguredOwnedCountRent()
        {
            LocalMatchSession session = CreateStartedTwoPlayerSession(
                CreateSinglePropertyBoard(
                    BoardTileKind.Airport,
                    200,
                    new[] { 25, 50, 100, 200 }),
                1500);
            PurchaseTileTwoForPlayerOne(session);
            MovePlayerTwoToTileTwo(session);

            Assert.That(session.State.Turn.RentPayment.Amount, Is.EqualTo(25));
            Assert.That(session.State.Players[0].Cash, Is.EqualTo(1325));
            Assert.That(session.State.Players[1].Cash, Is.EqualTo(1475));
        }

        [Test]
        public void OwnedUtility_MultipliesRentByTheLandingDiceTotal()
        {
            LocalMatchSession session = CreateStartedTwoPlayerSession(
                CreateSinglePropertyBoard(BoardTileKind.Utility, 150, new[] { 4, 10 }),
                1500);
            PurchaseTileTwoForPlayerOne(session);
            MovePlayerTwoToTileTwo(session);

            Assert.That(session.State.Turn.RentPayment.Amount, Is.EqualTo(8));
            Assert.That(session.State.Players[0].Cash, Is.EqualTo(1358));
            Assert.That(session.State.Players[1].Cash, Is.EqualTo(1492));
        }

        [Test]
        public void UnaffordableRent_BlocksTheTurnInDebtResolution()
        {
            LocalMatchSession session = CreateStartedTwoPlayerSession(
                CreateSinglePropertyBoard(BoardTileKind.City, 25, new[] { 75 }),
                50);
            PurchaseTileTwoForPlayerOne(session);
            MovePlayerTwoToTileTwo(session);

            RentPayment payment = session.State.Turn.RentPayment;
            Assert.That(payment, Is.Not.Null);
            Assert.That(payment.Status, Is.EqualTo(RentPaymentStatus.AwaitingFunds));
            Assert.That(payment.Amount, Is.EqualTo(75));
            Assert.That(session.State.Players[0].Cash, Is.EqualTo(25));
            Assert.That(session.State.Players[1].Cash, Is.EqualTo(50));
            Assert.That(session.State.Turn.Phase, Is.EqualTo(TurnPhase.DebtResolution));
            Assert.That(session.TryAdvanceTurn(), Is.False);
            Assert.That(
                session.TryRollDice(new FixedDiceRollSource(1, 1), out _),
                Is.False);
            Assert.That(
                session.TryPayCurrentDebt(),
                Is.EqualTo(RentPaymentResult.InsufficientCash));
            Assert.That(session.State.Turn.Phase, Is.EqualTo(TurnPhase.DebtResolution));
        }

        [Test]
        public void DebtResolution_MortgageRaisesCashAndAllowsRentPayment()
        {
            LocalMatchSession session = CreateDebtResolutionSession(playerCount: 2);

            Assert.That(
                session.TryMortgageProperty(2),
                Is.EqualTo(AssetLiquidationResult.Success));
            Assert.That(session.TryGetPropertyAt(2, out PropertyState property), Is.True);
            Assert.That(property.IsMortgaged, Is.True);
            Assert.That(property.OwnerPlayerIndex, Is.EqualTo(1));
            Assert.That(session.State.Players[1].Cash, Is.EqualTo(100));
            Assert.That(
                session.TryPayCurrentDebt(),
                Is.EqualTo(RentPaymentResult.Success));
            Assert.That(session.State.Players[1].Cash, Is.EqualTo(10));
            Assert.That(session.State.Players[0].Cash, Is.EqualTo(215));
            Assert.That(session.State.Turn.Phase, Is.EqualTo(TurnPhase.AwaitingTurnEnd));
        }

        [Test]
        public void DebtResolution_SaleReturnsPropertyToBankAndAllowsPayment()
        {
            LocalMatchSession session = CreateDebtResolutionSession(playerCount: 2);

            Assert.That(
                session.TrySellPropertyToBank(2),
                Is.EqualTo(AssetLiquidationResult.Success));
            Assert.That(session.TryGetPropertyAt(2, out PropertyState property), Is.True);
            Assert.That(property.IsOwned, Is.False);
            Assert.That(property.IsMortgaged, Is.False);
            Assert.That(session.State.Players[1].Cash, Is.EqualTo(100));
            Assert.That(
                session.TryPayCurrentDebt(),
                Is.EqualTo(RentPaymentResult.Success));
        }

        [Test]
        public void Bankruptcy_EliminatesPlayerReturnsAssetsAndFinishesTwoPlayerMatch()
        {
            LocalMatchSession session = CreateDebtResolutionSession(playerCount: 2);

            Assert.That(session.TryDeclareCurrentPlayerBankruptcy(), Is.True);
            Assert.That(session.State.Players[1].IsEliminated, Is.True);
            Assert.That(session.State.Players[1].Cash, Is.Zero);
            Assert.That(session.TryGetPropertyAt(2, out PropertyState property), Is.True);
            Assert.That(property.IsOwned, Is.False);
            Assert.That(
                session.State.Turn.RentPayment.Status,
                Is.EqualTo(RentPaymentStatus.CancelledByBankruptcy));
            Assert.That(session.State.Phase, Is.EqualTo(MatchPhase.Finished));
            Assert.That(session.State.WinnerPlayerIndex, Is.Zero);
        }

        [Test]
        public void Bankruptcy_SkipsEliminatedPlayerWhenMatchContinues()
        {
            LocalMatchSession session = CreateDebtResolutionSession(playerCount: 3);

            Assert.That(session.TryDeclareCurrentPlayerBankruptcy(), Is.True);
            Assert.That(session.State.Phase, Is.EqualTo(MatchPhase.InProgress));
            Assert.That(session.State.Turn.CurrentPlayerIndex, Is.EqualTo(2));
            Assert.That(session.State.Turn.Phase, Is.EqualTo(TurnPhase.AwaitingRoll));
        }

        [Test]
        public void MortgageRule_CanDisableMortgagingWithoutDisablingBankSale()
        {
            LocalMatchSession session = CreateDebtResolutionSession(
                playerCount: 2,
                mortgageEnabled: false);

            Assert.That(
                session.TryMortgageProperty(2),
                Is.EqualTo(AssetLiquidationResult.MortgageDisabled));
            Assert.That(
                session.TrySellPropertyToBank(2),
                Is.EqualTo(AssetLiquidationResult.Success));
        }

        [Test]
        public void ActiveTurn_MortgageAndUnmortgage_UpdatesCashAndMortgageState()
        {
            BoardSnapshot board = new BoardSnapshot(
                BoardContentLimits.CurrentSchemaVersion,
                "mortgage-board",
                "Mortgage Board",
                new[]
                {
                    new CountrySnapshot("country-a", "Country A", 2, 1000, 2024, "Test", "#336699", new[] { "city-1", "city-2" }),
                },
                new[]
                {
                    new CitySnapshot("city-1", "City 1", 100, 50, 50, new[] { 10, 30, 60, 120, 200, 300 }),
                    new CitySnapshot("city-2", "City 2", 120, 60, 50, new[] { 12, 36, 72, 140, 240, 350 }),
                },
                System.Array.Empty<AirportSnapshot>(),
                System.Array.Empty<UtilitySnapshot>(),
                new[]
                {
                    new SpecialSpaceSnapshot("space-start", "Start", SpecialSpaceKind.Start, string.Empty, 0),
                },
                new[]
                {
                    new BoardTileSnapshot(0, BoardTileKind.Special, "space-start"),
                    new BoardTileSnapshot(1, BoardTileKind.City, "city-1"),
                    new BoardTileSnapshot(2, BoardTileKind.City, "city-2"),
                });

            LocalMatchSession session = CreateStartedTwoPlayerSession(board, startingCash: 200);
            Assert.That(session.TryRollDice(new FixedDiceRollSource(1, 1), out _), Is.True);
            Assert.That(session.TryBeginMovement(out _), Is.True);
            Assert.That(session.TryCompleteMovement(), Is.True);
            Assert.That(session.TryPurchaseCurrentProperty(), Is.EqualTo(PropertyPurchaseResult.Success));
            Assert.That(session.State.Players[0].Cash, Is.EqualTo(80));

            Assert.That(session.TryMortgageProperty(2), Is.EqualTo(AssetLiquidationResult.Success));
            Assert.That(session.TryGetPropertyAt(2, out PropertyState property), Is.True);
            Assert.That(property.IsMortgaged, Is.True);
            Assert.That(session.State.Players[0].Cash, Is.EqualTo(80 + property.MortgageValue));

            Assert.That(session.TryUnmortgageProperty(2), Is.EqualTo(AssetLiquidationResult.Success));
            Assert.That(property.IsMortgaged, Is.False);
            Assert.That(session.State.Players[0].Cash, Is.EqualTo(80 + property.MortgageValue - property.UnmortgageCost));
        }

        private static LocalMatchSession CreateStartedTwoPlayerSession()
        {
            LocalMatchSession session = new LocalMatchSession(2, 1500, CreatureIds);
            session.TrySelectCreature(0, "pip");
            session.TrySelectCreature(1, "bubu");
            Assert.That(session.TryStartMatch(), Is.True);
            return session;
        }

        private static LocalMatchSession CreateStartedTwoPlayerSession(
            BoardSnapshot board,
            int startingCash)
        {
            LocalMatchSession session = new LocalMatchSession(
                2,
                startingCash,
                CreatureIds,
                board,
                passStartCash: 200);
            session.TrySelectCreature(0, "pip");
            session.TrySelectCreature(1, "bubu");
            Assert.That(session.TryStartMatch(), Is.True);
            return session;
        }

        private static LocalMatchSession CreateDebtResolutionSession(
            int playerCount,
            bool mortgageEnabled = true)
        {
            LocalMatchSession session = new LocalMatchSession(
                playerCount,
                150,
                CreatureIds,
                CreateDebtResolutionBoard(),
                passStartCash: 0,
                mortgageEnabled: mortgageEnabled);
            session.TrySelectCreature(0, "pip");
            session.TrySelectCreature(1, "bubu");
            if (playerCount == 3)
            {
                session.TrySelectCreature(2, "sunny");
            }

            Assert.That(session.TryStartMatch(), Is.True);

            // Player 1 buys the rent property on tile 4.
            session.TryRollDice(new FixedDiceRollSource(2, 2), out _);
            session.TryBeginMovement(out _);
            session.TryCompleteMovement();
            Assert.That(
                session.TryPurchaseCurrentProperty(),
                Is.EqualTo(PropertyPurchaseResult.Success));
            session.TryAdvanceTurn();

            // Player 2 buys the rescue asset on tile 2.
            session.TryRollDice(new FixedDiceRollSource(1, 1), out _);
            session.TryBeginMovement(out _);
            session.TryCompleteMovement();
            Assert.That(
                session.TryPurchaseCurrentProperty(),
                Is.EqualTo(PropertyPurchaseResult.Success));
            session.TryAdvanceTurn();

            if (playerCount == 3)
            {
                // Player 3 takes an ordinary turn so play returns to Player 1.
                session.TryRollDice(new FixedDiceRollSource(1, 2), out _);
                session.TryBeginMovement(out _);
                session.TryCompleteMovement();
                session.TryAdvanceTurn();
            }

            // Player 1 takes an ordinary turn, then Player 2 lands on tile 4.
            session.TryRollDice(new FixedDiceRollSource(1, 1), out _);
            session.TryBeginMovement(out _);
            session.TryCompleteMovement();
            session.TryAdvanceTurn();
            session.TryRollDice(new FixedDiceRollSource(1, 1), out _);
            session.TryBeginMovement(out _);
            session.TryCompleteMovement();

            Assert.That(session.State.Turn.CurrentPlayerIndex, Is.EqualTo(1));
            Assert.That(session.State.Turn.Phase, Is.EqualTo(TurnPhase.DebtResolution));
            Assert.That(session.State.Turn.RentPayment.Amount, Is.EqualTo(90));
            return session;
        }

        private static BoardSnapshot CreateDebtResolutionBoard()
        {
            return new BoardSnapshot(
                schemaVersion: 1,
                boardId: "debt-resolution-test",
                displayName: "Debt Resolution Test",
                countries: new CountrySnapshot[0],
                cities: new[]
                {
                    new CitySnapshot("rescue", "Rescue Asset", 100, 50, 100, new[] { 10 }),
                    new CitySnapshot("rent", "Rent Property", 25, 12, 100, new[] { 90 }),
                },
                airports: new AirportSnapshot[0],
                utilities: new UtilitySnapshot[0],
                specialSpaces: new[]
                {
                    new SpecialSpaceSnapshot(
                        "start",
                        "Start",
                        SpecialSpaceKind.Start,
                        string.Empty,
                        0),
                    new SpecialSpaceSnapshot(
                        "rest",
                        "Rest",
                        SpecialSpaceKind.Vacation,
                        string.Empty,
                        0),
                },
                tiles: new[]
                {
                    new BoardTileSnapshot(0, BoardTileKind.Special, "start"),
                    new BoardTileSnapshot(1, BoardTileKind.Special, "rest"),
                    new BoardTileSnapshot(2, BoardTileKind.City, "rescue"),
                    new BoardTileSnapshot(3, BoardTileKind.Special, "rest"),
                    new BoardTileSnapshot(4, BoardTileKind.City, "rent"),
                    new BoardTileSnapshot(5, BoardTileKind.Special, "rest"),
                    new BoardTileSnapshot(6, BoardTileKind.Special, "rest"),
                    new BoardTileSnapshot(7, BoardTileKind.Special, "rest"),
                });
        }

        private static BoardSnapshot CreatePurchaseBoard()
        {
            return new BoardSnapshot(
                schemaVersion: 1,
                boardId: "purchase-test",
                displayName: "Purchase Test",
                countries: new CountrySnapshot[0],
                cities: new[]
                {
                    new CitySnapshot("test-city", "Test City", 400, 200, 100, new[] { 20 }),
                },
                airports: new[]
                {
                    new AirportSnapshot("test-airport", "Test Airport", 200, 100, new[] { 25 }),
                },
                utilities: new[]
                {
                    new UtilitySnapshot("test-utility", "Test Utility", 150, 75, new[] { 4 }),
                },
                specialSpaces: new[]
                {
                    new SpecialSpaceSnapshot(
                        "start",
                        "Start",
                        SpecialSpaceKind.Start,
                        string.Empty,
                        0),
                },
                tiles: new[]
                {
                    new BoardTileSnapshot(0, BoardTileKind.Special, "start"),
                    new BoardTileSnapshot(1, BoardTileKind.Airport, "test-airport"),
                    new BoardTileSnapshot(2, BoardTileKind.City, "test-city"),
                    new BoardTileSnapshot(3, BoardTileKind.Utility, "test-utility"),
                });
        }

        private static BoardSnapshot CreateSinglePropertyBoard(
            BoardTileKind kind,
            int purchasePrice,
            int[] rentValues)
        {
            string contentId;
            switch (kind)
            {
                case BoardTileKind.City:
                    contentId = "test-city";
                    break;
                case BoardTileKind.Airport:
                    contentId = "test-airport";
                    break;
                case BoardTileKind.Utility:
                    contentId = "test-utility";
                    break;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(kind));
            }

            return new BoardSnapshot(
                schemaVersion: 1,
                boardId: "rent-test",
                displayName: "Rent Test",
                countries: new CountrySnapshot[0],
                cities: new[]
                {
                    new CitySnapshot(
                        "test-city",
                        "Test City",
                        purchasePrice,
                        purchasePrice / 2,
                        100,
                        kind == BoardTileKind.City ? rentValues : new[] { 1 }),
                },
                airports: new[]
                {
                    new AirportSnapshot(
                        "test-airport",
                        "Test Airport",
                        purchasePrice,
                        purchasePrice / 2,
                        kind == BoardTileKind.Airport ? rentValues : new[] { 1 }),
                },
                utilities: new[]
                {
                    new UtilitySnapshot(
                        "test-utility",
                        "Test Utility",
                        purchasePrice,
                        purchasePrice / 2,
                        kind == BoardTileKind.Utility ? rentValues : new[] { 1 }),
                },
                specialSpaces: new[]
                {
                    new SpecialSpaceSnapshot(
                        "start",
                        "Start",
                        SpecialSpaceKind.Start,
                        string.Empty,
                        0),
                    new SpecialSpaceSnapshot(
                        "rest",
                        "Rest",
                        SpecialSpaceKind.Vacation,
                        string.Empty,
                        0),
                },
                tiles: new[]
                {
                    new BoardTileSnapshot(0, BoardTileKind.Special, "start"),
                    new BoardTileSnapshot(1, BoardTileKind.Special, "rest"),
                    new BoardTileSnapshot(2, kind, contentId),
                    new BoardTileSnapshot(3, BoardTileKind.Special, "rest"),
                });
        }

        private static void PurchaseTileTwoForPlayerOne(LocalMatchSession session)
        {
            Assert.That(
                session.TryRollDice(new FixedDiceRollSource(1, 1), out _),
                Is.True);
            Assert.That(session.TryBeginMovement(out _), Is.True);
            Assert.That(session.TryCompleteMovement(), Is.True);
            Assert.That(
                session.TryPurchaseCurrentProperty(),
                Is.EqualTo(PropertyPurchaseResult.Success));
        }

        private static void MovePlayerTwoToTileTwo(LocalMatchSession session)
        {
            Assert.That(session.TryAdvanceTurn(), Is.True);
            Assert.That(
                session.TryRollDice(new FixedDiceRollSource(1, 1), out _),
                Is.True);
            Assert.That(session.TryBeginMovement(out _), Is.True);
            Assert.That(session.TryCompleteMovement(), Is.True);
        }

        private sealed class FixedDiceRollSource : IDiceRollSource
        {
            private readonly Queue<int> _values;

            public FixedDiceRollSource(params int[] values)
            {
                _values = new Queue<int>(values);
            }

            public int NextDieValue()
            {
                return _values.Dequeue();
            }
        }

        [Test]
        public void DoubleStartLandingCash_AwardsDoubleSalaryOnExactLanding()
        {
            BoardSnapshot board = CreateSinglePropertyBoard(BoardTileKind.City, 100, new[] { 10 });
            LocalMatchSession session = new LocalMatchSession(
                2,
                1500,
                CreatureIds,
                board,
                passStartCash: 200,
                doubleStartLandingCash: true);
            session.TrySelectCreature(0, "pip");
            session.TrySelectCreature(1, "bubu");
            session.TryStartMatch();

            // Board has 4 tiles: rolling 2 + 2 = 4 lands directly on Start (index 0) after 1 lap
            Assert.That(session.TryRollDice(new FixedDiceRollSource(2, 2), out _), Is.True);
            Assert.That(session.TryBeginMovement(out PlayerMovement movement), Is.True);

            Assert.That(movement.DestinationIndex, Is.Zero);
            Assert.That(movement.CashAward, Is.EqualTo(400));
            Assert.That(session.State.Players[0].Cash, Is.EqualTo(1900));
        }

        [Test]
        public void DoublesRollAgainDisabled_PreventsExtraRollOnDoubles()
        {
            LocalMatchSession session = new LocalMatchSession(
                2,
                1500,
                CreatureIds,
                doublesRollAgain: false);
            session.TrySelectCreature(0, "pip");
            session.TrySelectCreature(1, "bubu");
            session.TryStartMatch();

            Assert.That(session.TryRollDice(new FixedDiceRollSource(2, 2), out _), Is.True);
            Assert.That(session.TryBeginMovement(out _), Is.True);
            Assert.That(session.TryCompleteMovement(), Is.True);

            Assert.That(session.State.Turn.CanRollAgain, Is.False);
            Assert.That(session.TryRollDice(new FixedDiceRollSource(1, 3), out _), Is.False);
        }

        [Test]
        public void ThreeDoublesToPrisonDisabled_DoesNotSendToDetention()
        {
            LocalMatchSession session = new LocalMatchSession(
                2,
                1500,
                CreatureIds,
                threeDoublesToPrison: false);
            session.TrySelectCreature(0, "pip");
            session.TrySelectCreature(1, "bubu");
            session.TryStartMatch();

            for (int i = 0; i < 3; i++)
            {
                Assert.That(session.TryRollDice(new FixedDiceRollSource(1, 1), out _), Is.True);
                Assert.That(session.TryBeginMovement(out _), Is.True);
                Assert.That(session.TryCompleteMovement(), Is.True);
            }

            Assert.That(session.State.Players[0].IsInDetention, Is.False);
        }

        [Test]
        public void CustomDetentionBailAmount_ChargesConfiguredFeeAndBlocksRentWhenDisabled()
        {
            BoardSnapshot board = new BoardSnapshot(
                schemaVersion: 1,
                boardId: "prison-rule-test",
                displayName: "Prison Rule Test",
                countries: new CountrySnapshot[0],
                cities: new[]
                {
                    new CitySnapshot("test-city", "Test City", 100, 50, 50, new[] { 20 }),
                },
                airports: new AirportSnapshot[0],
                utilities: new UtilitySnapshot[0],
                specialSpaces: new[]
                {
                    new SpecialSpaceSnapshot("start", "Start", SpecialSpaceKind.Start, string.Empty, 0),
                    new SpecialSpaceSnapshot("go-prison", "GoToPrison", SpecialSpaceKind.GoToDetention, string.Empty, 0),
                    new SpecialSpaceSnapshot("rest", "Rest", SpecialSpaceKind.Vacation, string.Empty, 0),
                },
                tiles: new[]
                {
                    new BoardTileSnapshot(0, BoardTileKind.Special, "start"),
                    new BoardTileSnapshot(1, BoardTileKind.Special, "go-prison"),
                    new BoardTileSnapshot(2, BoardTileKind.City, "test-city"),
                    new BoardTileSnapshot(3, BoardTileKind.Special, "rest"),
                });

            LocalMatchSession session = new LocalMatchSession(
                2,
                1500,
                CreatureIds,
                board,
                doublesRollAgain: false,
                rentWhileInPrison: false,
                detentionBailAmount: 100);
            session.TrySelectCreature(0, "pip");
            session.TrySelectCreature(1, "bubu");
            session.TryStartMatch();

            // Player 0 buys tile 2
            PurchaseTileTwoForPlayerOne(session);
            // Player 1 lands on rest (tile 3)
            Assert.That(session.TryAdvanceTurn(), Is.True);
            Assert.That(session.TryRollDice(new FixedDiceRollSource(1, 2), out _), Is.True);
            Assert.That(session.TryBeginMovement(out _), Is.True);
            Assert.That(session.TryCompleteMovement(), Is.True);
            Assert.That(session.TryAdvanceTurn(), Is.True);

            // Player 0 rolls 1+2 = 3 from tile 2 -> (2 + 3) % 4 = tile 1 (GoToDetention)
            Assert.That(session.TryRollDice(new FixedDiceRollSource(1, 2), out _), Is.True);
            Assert.That(session.TryBeginMovement(out _), Is.True);
            Assert.That(session.TryCompleteMovement(), Is.True);
            Assert.That(session.State.Players[0].IsInDetention, Is.True);
            Assert.That(session.TryAdvanceTurn(), Is.True);

            // Player 1 rolls 1+2 = 3 from tile 3 -> (3 + 3) % 4 = tile 2 while Player 0 is in prison and RentWhileInPrison == false
            Assert.That(session.TryRollDice(new FixedDiceRollSource(1, 2), out _), Is.True);
            Assert.That(session.TryBeginMovement(out _), Is.True);
            Assert.That(session.TryCompleteMovement(), Is.True);
            Assert.That(session.State.Turn.RentPayment, Is.Null);
            Assert.That(session.State.Players[0].Cash, Is.EqualTo(1600));
            Assert.That(session.TryAdvanceTurn(), Is.True);

            // Player 0 pays configured $100 bail
            Assert.That(session.TryPayDetentionBail(), Is.True);
            Assert.That(session.State.Players[0].IsInDetention, Is.False);
            Assert.That(session.State.Players[0].Cash, Is.EqualTo(1500)); // 1600 - 100 bail
        }

        [Test]
        public void EvenBuildRuleDisabled_AllowsUpgradingOneCityUnevenly()
        {
            BoardSnapshot board = new BoardSnapshot(
                schemaVersion: 1,
                boardId: "even-build-test",
                displayName: "Even Build Test",
                countries: new[]
                {
                    new CountrySnapshot(
                        "country-a",
                        "Country A",
                        2,
                        10000,
                        2024,
                        "Test",
                        "#FF0000",
                        new[] { "city-1", "city-2" }),
                },
                cities: new[]
                {
                    new CitySnapshot("city-1", "City 1", 100, 50, 50, new[] { 10, 30, 90, 160, 250, 400 }),
                    new CitySnapshot("city-2", "City 2", 100, 50, 50, new[] { 10, 30, 90, 160, 250, 400 }),
                },
                airports: new AirportSnapshot[0],
                utilities: new UtilitySnapshot[0],
                specialSpaces: new[]
                {
                    new SpecialSpaceSnapshot("start", "Start", SpecialSpaceKind.Start, string.Empty, 0),
                },
                tiles: new[]
                {
                    new BoardTileSnapshot(0, BoardTileKind.Special, "start"),
                    new BoardTileSnapshot(1, BoardTileKind.City, "city-1"),
                    new BoardTileSnapshot(2, BoardTileKind.City, "city-2"),
                });

            LocalMatchSession session = new LocalMatchSession(
                2,
                1500,
                CreatureIds,
                board,
                evenBuildRule: false);
            session.TrySelectCreature(0, "pip");
            session.TrySelectCreature(1, "bubu");
            session.TryStartMatch();

            // Roll 1+1=2 to buy city-2
            PurchaseTileTwoForPlayerOne(session);
            // Next round wrap to tile 1 (city-1)
            Assert.That(session.TryAdvanceTurn(), Is.True);
            Assert.That(session.TryRollDice(new FixedDiceRollSource(1, 2), out _), Is.True);
            Assert.That(session.TryBeginMovement(out _), Is.True);
            Assert.That(session.TryCompleteMovement(), Is.True);
            Assert.That(session.TryAdvanceTurn(), Is.True);

            // Player 0 rolls 1+1 = 2 from tile 2 -> (2+2)%3 = tile 1 (city-1)
            Assert.That(session.TryRollDice(new FixedDiceRollSource(1, 1), out _), Is.True);
            Assert.That(session.TryBeginMovement(out _), Is.True);
            Assert.That(session.TryCompleteMovement(), Is.True);
            Assert.That(session.TryPurchaseCurrentProperty(), Is.EqualTo(PropertyPurchaseResult.Success));

            // Upgrade tile 1 twice without upgrading tile 2
            Assert.That(session.TryUpgradeProperty(1), Is.EqualTo(PropertyUpgradeResult.Success));
            Assert.That(session.TryUpgradeProperty(1), Is.EqualTo(PropertyUpgradeResult.Success));
        }
    }
}
