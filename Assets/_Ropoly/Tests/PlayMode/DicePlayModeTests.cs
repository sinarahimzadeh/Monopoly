using System.Collections;
using NUnit.Framework;
using Ropoly.Core.Match;
using Ropoly.Presentation.Board;
using Ropoly.Presentation.Dice;
using Ropoly.Presentation.Lobby;
using Ropoly.Presentation.Navigation;
using Ropoly.Presentation.Players;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Ropoly.Tests.PlayMode
{
    public sealed class DicePlayModeTests
    {
        [UnityTest]
        public IEnumerator DiceRoll_AnimatesToAuthoritativeValuesAndAdvancesTurns()
        {
            SceneManager.LoadScene(AppSceneNames.Game, LoadSceneMode.Single);
            yield return null;
            yield return null;

            LocalLobbyController lobby = Object.FindFirstObjectByType<LocalLobbyController>();
            DiceController dice = Object.FindFirstObjectByType<DiceController>();
            BoardPreviewController board = Object.FindFirstObjectByType<BoardPreviewController>();
            Assert.That(lobby, Is.Not.Null);
            Assert.That(dice, Is.Not.Null);
            Assert.That(board, Is.Not.Null);
            Assert.That(dice.DiceRoot.activeSelf, Is.False);
            Assert.That(dice.SecondaryButton, Is.Not.Null);
            Assert.That(dice.SecondaryButton.gameObject.activeSelf, Is.False);

            lobby.SetPlayerCount(2);
            lobby.SelectPlayer(0);
            lobby.SelectCreature(lobby.CreatureChoices[0].Definition);
            lobby.SelectCreature(lobby.CreatureChoices[1].Definition);
            lobby.StartMatch();
            yield return null;

            Assert.That(dice.DiceRoot.activeSelf, Is.True);
            Assert.That(dice.PrimaryButton.interactable, Is.True);
            Assert.That(lobby.Session.State.Turn.Phase, Is.EqualTo(TurnPhase.AwaitingRoll));

            // Land on a property so random event cards cannot relocate the token
            // and invalidate this animation and purchase-flow assertion.
            Assert.That(dice.ApplyExternalDiceRoll(1, 2), Is.True);
            Assert.That(dice.IsRolling, Is.True);
            Assert.That(lobby.Session.State.Turn.Phase, Is.EqualTo(TurnPhase.AwaitingMovement));

            float timeoutAt = Time.time + 8f;
            while (dice.IsBusy && Time.time < timeoutAt)
            {
                yield return null;
            }

            Assert.That(dice.IsRolling, Is.False, "The dice animation exceeded its timeout.");
            Assert.That(dice.IsMoving, Is.False, "Player movement exceeded its timeout.");
            Assert.That(dice.LastCompletedRoll, Is.Not.Null);
            Assert.That(dice.LastCompletedRoll.FirstDie, Is.InRange(1, 6));
            Assert.That(dice.LastCompletedRoll.SecondDie, Is.InRange(1, 6));
            Assert.That(
                dice.FirstDie.IsShowingValue(dice.LastCompletedRoll.FirstDie),
                Is.True);
            Assert.That(
                dice.SecondDie.IsShowingValue(dice.LastCompletedRoll.SecondDie),
                Is.True);
            Assert.That(dice.FirstDie.Rigidbody, Is.Not.Null);
            Assert.That(dice.SecondDie.BodyCollider, Is.Not.Null);
            Assert.That(
                dice.FirstDie.BodyRenderer.sharedMaterial.shader.name,
                Is.EqualTo("Ropoly/Soft Toon Surface"));
            Assert.That(dice.FirstDie.GetComponentsInChildren<Collider2D>(true), Is.Empty);
            Assert.That(dice.SecondDie.GetComponentsInChildren<Rigidbody2D>(true), Is.Empty);
            if (lobby.Session.State.Turn.Phase == TurnPhase.AwaitingPropertyDecision)
            {
                PropertyPurchaseOffer offer = lobby.Session.CurrentPurchaseOffer;
                Assert.That(offer, Is.Not.Null);
                Assert.That(offer.CanAfford, Is.True);
                Assert.That(dice.SecondaryButton.gameObject.activeSelf, Is.True);
                int cashBeforePurchase = lobby.Session.State.Players[0].Cash;

                dice.HandlePrimaryAction();

                Assert.That(lobby.Session.State.Players[0].Cash, Is.EqualTo(
                    cashBeforePurchase - offer.PurchasePrice));
                Assert.That(
                    lobby.Session.TryGetPropertyAt(offer.TileIndex, out PropertyState property),
                    Is.True);
                Assert.That(property.OwnerPlayerIndex, Is.Zero);
                Assert.That(dice.SecondaryButton.gameObject.activeSelf, Is.False);
            }

            Assert.That(lobby.Session.State.Turn.Phase, Is.EqualTo(TurnPhase.AwaitingTurnEnd));
            Assert.That(
                lobby.Session.State.Players[0].BoardPosition,
                Is.EqualTo(dice.LastCompletedRoll.Total));
            CreatureTokenView movedToken = lobby.GetToken(0);
            Assert.That(movedToken, Is.Not.Null);
            Assert.That(movedToken.VisualRoot, Is.Not.Null);
            Assert.That(movedToken.BodySprite, Is.Not.Null);
            Assert.That(movedToken.GetComponentsInChildren<Collider2D>(true), Is.Empty);
            Assert.That(
                board.TryGetTokenPosition(
                    lobby.Session.State.Players[0].BoardPosition,
                    0,
                    out Vector3 expectedTokenPosition),
                Is.True);
            Assert.That(
                Vector3.Distance(movedToken.transform.position, expectedTokenPosition),
                Is.LessThan(0.01f));

            dice.AdvanceTurn();
            Assert.That(lobby.Session.State.Turn.CurrentPlayerIndex, Is.EqualTo(1));
            Assert.That(lobby.Session.State.Turn.TurnNumber, Is.EqualTo(2));
            Assert.That(lobby.Session.State.Turn.Phase, Is.EqualTo(TurnPhase.AwaitingRoll));
        }
    }
}
