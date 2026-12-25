# Ropoly — Known Bugs

Last reviewed: 2026-12-25

This file records confirmed problems in the multiplayer, trade, and match-ending implementation and their resolution status.

## BUG-001 — Any online player can control match-ending actions

- **Severity:** Critical
- **Status:** Resolved (2026-12-25)
- **Area:** Multiplayer / match results
- **Problem:** `Play Again` and `Change Players` requests were accepted without verifying that the sender is the room host or that the match is actually in the results phase.
- **Fix:** `OnlineGameSceneController` now verifies `IsHostClient(senderClientId)` and `MatchPhase.Finished` before executing `RequestRematch` or `ReturnToLobby`. `MatchResultsView` also hides host-only match-end actions (`PLAY AGAIN`, `CHANGE PLAYERS`) for non-host online guests.

## BUG-002 — `Change Players` does not return everyone to one shared online lobby

- **Severity:** Critical
- **Status:** Resolved (2026-12-25)
- **Area:** Multiplayer / lobby flow
- **Problem:** The online results screen called the local-lobby flow, leaving peers in isolated local setup screens while the online session stayed locked.
- **Fix:** Added `OnlineGameService.ReturnMatchToLobbyAsync()` / `HandleReturnedToLobbyFromHost()` and auto-opening of the online lobby panel in `OnlineMenuPresenter`. Returning to lobby now resets ready states, prunes disconnected peers, unlocks the Relay session, broadcasts `ReturnedToLobby` + fresh lobby state, and returns all peers to the shared online room lobby.

## BUG-003 — A third player can become stuck when another trade is active

- **Severity:** High
- **Status:** Resolved (2026-12-25)
- **Area:** Trading / multiplayer UI
- **Problem:** While two players already had an active trade, another player could open the trade screen and submit a proposal, opening a waiting modal while the host silently dropped the rejected proposal.
- **Fix:** `TradeDialogView` now blocks opening/proposing a new trade when an active trade is pending and closes stale modals when another trade starts. `OnlineGameSceneController` sends `OnlineMatchEventKind.TradeProposalRejected` back to the proposer (or notifies the local host) so the waiting modal recovers cleanly with the rejection reason.

## BUG-004 — Four newly added EditMode tests are invalid and failing

- **Severity:** High
- **Status:** Resolved (2026-12-25)
- **Area:** Automated tests / test setup
- **Problem:** `MatchEndingTests` and `TradeTests` constructed `LocalMatchSession` without a `BoardSnapshot`, and older fixtures in `LocalMatchSessionTests`, `MatchTimeoutTests`, `PropertyUpgradeTests`, and `SpecialSpaceTests` relied on outdated tile indices, invalid die value `0`, or overlapping turn/disconnect timeouts.
- **Fix:** Updated `MatchEndingTests` and `TradeTests` to pass `ClassicWorldBoard` snapshots and repaired the outdated dice/tile/timeout test setups across the EditMode suite.

