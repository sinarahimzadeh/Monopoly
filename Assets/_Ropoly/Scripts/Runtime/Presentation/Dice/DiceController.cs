using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ropoly.Core.Auctions;
using Ropoly.Core.Board;
using Ropoly.Core.Cards;
using Ropoly.Core.Match;
using Ropoly.Core.Trading;
using Ropoly.Presentation.Auctions;
using Ropoly.Presentation.Board;
using Ropoly.Presentation.Lobby;
using Ropoly.Presentation.Localization;
using Ropoly.Presentation.Navigation;
using Ropoly.Presentation.Players;
using Ropoly.Presentation.Properties;
using Ropoly.Presentation.Results;
using Ropoly.Presentation.Trading;
using Ropoly.Presentation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Ropoly.Presentation.Dice
{
    public enum ExternalTurnAction
    {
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
        PassAuction
    }

    [DisallowMultipleComponent]
    public sealed class DiceController : MonoBehaviour
    {
        [Header("Match")]
        [SerializeField]
        private LocalLobbyController _lobby;

        [SerializeField]
        private BoardPreviewController _boardPreview;

        [Header("Dice")]
        [SerializeField]
        private DicePresentationSettings _settings;

        [SerializeField]
        private GameObject _diceRoot;

        [SerializeField]
        private DieView _firstDie;

        [SerializeField]
        private DieView _secondDie;

        [Header("Player Movement Pacing & Dynamics")]
        [Tooltip("Base step duration used to scale transit speed across tiles.")]
        [SerializeField]
        [Range(0.04f, 0.50f)]
        private float _moveStepDuration = 0.18f;

        [Tooltip("Rhythmic bound hop height of the token while moving across houses.")]
        [SerializeField]
        [Range(0f, 2f)]
        private float _moveHopHeight = 0.48f;

        [Tooltip("Minimum transit duration (seconds) for short moves.")]
        [SerializeField]
        [Range(0.10f, 1f)]
        private float _moveMinDuration = 0.25f;

        [Tooltip("Maximum transit duration (seconds) for long moves across the board.")]
        [SerializeField]
        [Range(0.50f, 3f)]
        private float _moveMaxDuration = 1.35f;

        [Tooltip("Bounce strength applied to the origin tile when beginning movement.")]
        [SerializeField]
        [Range(0f, 2f)]
        private float _movePushOffStrength = 0.45f;

        [Tooltip("Bounce strength applied to each intermediate house passed over.")]
        [SerializeField]
        [Range(0.1f, 2f)]
        private float _movePassBounceStrength = 0.92f;

        [Tooltip("Bounce strength applied to the final destination house when landing.")]
        [SerializeField]
        [Range(0.5f, 3f)]
        private float _moveLandingBounceStrength = 1.10f;

        [Tooltip("Brief cushion delay (seconds) after landing before showing outcome labels.")]
        [SerializeField]
        [Range(0f, 0.5f)]
        private float _moveLandingSettleDuration = 0.10f;

        [Header("Interface")]
        [SerializeField]
        private Button _primaryButton;

        [SerializeField]
        private TMP_Text _primaryButtonLabel;

        [SerializeField]
        private Button _secondaryButton;

        [SerializeField]
        private TMP_Text _secondaryButtonLabel;

        [SerializeField]
        [Min(1f)]
        private float _singleButtonWidth = 250f;

        [SerializeField]
        [Min(1f)]
        private float _decisionButtonWidth = 120f;

        [SerializeField]
        [Min(0f)]
        private float _decisionButtonGap = 10f;

        [SerializeField]
        private TMP_Text _turnLabel;

        [SerializeField]
        private TMP_Text _resultLabel;

        [SerializeField]
        private DebtResolutionView _debtResolutionView;

        [SerializeField]
        private TradeDialogView _tradeDialogView;

        [SerializeField]
        private MatchResultsView _matchResultsView;

        [SerializeField]
        private AuctionDialogView _auctionDialogView;

        private PropertyDetailDialogView _propertyDetailDialogView;

        private readonly SystemDiceRollSource _rollSource = new SystemDiceRollSource();
        private Coroutine _rollRoutine;
        private Coroutine _movementRoutine;
        private DiceRoll _lastCompletedRoll;
        private float _firstYaw;
        private float _secondYaw;
        private PropertyPurchaseOffer _pendingOffer;
        private int _pendingUpgradeTileIndex = -1;
        private Action<ExternalTurnAction, int, string> _externalCommandHandler;
        private bool _externalInputAllowed = true;
        private bool _externalAuthorityConfigured;
        private bool _externalSimulationAuthority;
        private int _localSeatIndex = -1;
        private readonly BotTurnPacer _botPacer = new BotTurnPacer();

        public int PendingUpgradeTileIndex => _pendingUpgradeTileIndex;
        public bool IsCurrentPlayerBot
        {
            get
            {
                TurnState turn = _lobby?.Session?.State?.Turn;
                if (turn == null)
                {
                    return false;
                }

                IReadOnlyList<PlayerState> players = _lobby.Session.State.Players;
                return turn.CurrentPlayerIndex >= 0 &&
                       turn.CurrentPlayerIndex < players.Count &&
                       players[turn.CurrentPlayerIndex].IsBot;
            }
        }

        public bool IsRolling => _rollRoutine != null;
        public bool IsMoving => _movementRoutine != null;
        public bool IsBusy => IsRolling || IsMoving;
        public DiceRoll LastCompletedRoll => _lastCompletedRoll;
        public GameObject DiceRoot => _diceRoot;
        public DieView FirstDie => _firstDie;
        public DieView SecondDie => _secondDie;
        public Button PrimaryButton => _primaryButton;
        public Button SecondaryButton => _secondaryButton;
        public BoardPreviewController BoardPreview => _boardPreview;
        public DebtResolutionView DebtResolutionView => _debtResolutionView;
        public TradeDialogView TradeDialogView => _tradeDialogView;
        public MatchResultsView MatchResultsView => _matchResultsView;
        public AuctionDialogView AuctionDialogView => _auctionDialogView;
        public PropertyDetailDialogView PropertyDetailDialogView => _propertyDetailDialogView;

        public bool CanLocalPlayerManageProperties()
        {
            return _externalCommandHandler == null || _externalInputAllowed;
        }

        private void Awake()
        {
            _diceRoot.SetActive(false);
            _primaryButton.interactable = false;
            SetDecisionMode(false);
            _primaryButtonLabel.text = "WAITING FOR PLAYERS";
            _turnLabel.text = "LOCAL MATCH";
            _resultLabel.text = "CHOOSE CREATURES TO BEGIN";
        }

        private void Start()
        {
            _lobby.MatchStarted += HandleMatchStarted;
            _primaryButton.onClick.RemoveAllListeners();
            _primaryButton.onClick.AddListener(HandlePrimaryAction);
            _secondaryButton.onClick.RemoveAllListeners();
            _secondaryButton.onClick.AddListener(HandleSecondaryAction);
            StyleControls();

            if (_tradeDialogView == null)
            {
                _tradeDialogView = GetComponentInChildren<TradeDialogView>(true);
            }

            if (_tradeDialogView == null)
            {
                _tradeDialogView = TradeDialogView.Install(
                    _lobby,
                    this,
                    _boardPreview,
                    onPropose: HandleTradeProposedByLocal,
                    onAccept: HandleTradeAcceptedByLocal,
                    onReject: HandleTradeRejectedByLocal,
                    onCancel: HandleTradeCancelledByLocal);
            }

            if (_matchResultsView == null)
            {
                _matchResultsView = GetComponentInChildren<MatchResultsView>(true);
            }

            if (_matchResultsView == null)
            {
                _matchResultsView = MatchResultsView.Install(
                    _lobby,
                    this,
                    _boardPreview,
                    onRematch: HandleRematchAction,
                    onReturnToLobby: HandleReturnToLobbyAction,
                    onReturnToMainMenu: HandleReturnToMainMenuAction);
            }

            if (_auctionDialogView == null)
            {
                _auctionDialogView = GetComponentInChildren<AuctionDialogView>(true);
            }

            if (_auctionDialogView == null)
            {
                _auctionDialogView = AuctionDialogView.Install(
                    _lobby,
                    this,
                    _boardPreview,
                    onBid: HandleAuctionBidByLocal,
                    onPass: HandleAuctionPassByLocal);
            }

            if (_propertyDetailDialogView == null)
            {
                _propertyDetailDialogView = PropertyDetailDialogView.Install(_lobby, this, _boardPreview);
            }

            if (_boardPreview != null)
            {
                _boardPreview.TileClicked -= HandleBoardTileClicked;
                _boardPreview.TileClicked += HandleBoardTileClicked;
            }

            if (_lobby.Session != null && _lobby.Session.State.Phase == MatchPhase.InProgress)
            {
                HandleMatchStarted(_lobby.Session);
            }
        }

        private void Update()
        {
            if (_lobby == null || _lobby.Session == null || _lobby.Session.State.Phase != MatchPhase.InProgress)
            {
                return;
            }

            if (!_externalAuthorityConfigured || _externalSimulationAuthority)
            {
                _lobby.Session.Tick();
            }

            if (_lobby.Session.State.Phase == MatchPhase.Finished || IsBusy)
            {
                _botPacer.Reset();
                return;
            }

            UpdateTurnTimerDisplay();
            if (!_externalAuthorityConfigured)
            {
                BotDecision decision = _botPacer.Tick(_lobby.Session, _pendingUpgradeTileIndex, Time.deltaTime);
                if (decision.Kind != BotActionKind.None)
                {
                    ExecuteLocalBotDecision(decision);
                }
            }
        }

        private void ExecuteLocalBotDecision(BotDecision decision)
        {
            switch (decision.Kind)
            {
                case BotActionKind.RollDice:
                    RollDice();
                    break;
                case BotActionKind.PurchaseProperty:
                    PurchaseCurrentProperty();
                    break;
                case BotActionKind.DeclineProperty:
                    ApplyExternalPropertyDecline();
                    break;
                case BotActionKind.UpgradeProperty:
                    ApplyExternalPropertyUpgrade(decision.IntValue);
                    break;
                case BotActionKind.UseDetentionWaiver:
                    ApplyExternalDetentionWaiver();
                    break;
                case BotActionKind.PayDetentionBail:
                    ApplyExternalDetentionBail();
                    break;
                case BotActionKind.MortgageProperty:
                    ApplyExternalMortgageProperty(decision.IntValue);
                    break;
                case BotActionKind.SellProperty:
                    ApplyExternalSellProperty(decision.IntValue);
                    break;
                case BotActionKind.DeclareBankruptcy:
                    ApplyExternalBankruptcy();
                    break;
                case BotActionKind.AdvanceTurn:
                    AdvanceTurn();
                    break;
                case BotActionKind.PlaceAuctionBid:
                    _lobby.Session.TryPlaceAuctionBid(decision.PlayerIndex, decision.IntValue);
                    break;
                case BotActionKind.PassAuction:
                    _lobby.Session.TryPassAuction(decision.PlayerIndex);
                    break;
                case BotActionKind.AcceptTrade:
                    ApplyExternalAcceptTrade(decision.PlayerIndex);
                    break;
                case BotActionKind.RejectTrade:
                    ApplyExternalRejectTrade(decision.PlayerIndex);
                    break;
            }
        }

        private void UpdateTurnTimerDisplay()
        {
            TimeSpan? remaining = _lobby.Session.CurrentTurnRemainingTime;
            if (!remaining.HasValue)
            {
                return;
            }

            int remainingSeconds = Mathf.CeilToInt((float)remaining.Value.TotalSeconds);
            TurnState turn = _lobby.Session.State.Turn;
            if (turn == null)
            {
                return;
            }

            PlayerState player = _lobby.Session.State.Players[turn.CurrentPlayerIndex];
            if (turn.Phase == TurnPhase.DebtResolution)
            {
                _debtResolutionView?.UpdateCountdown(remainingSeconds);
            }
            else if (turn.Phase == TurnPhase.AwaitingRoll ||
                     turn.Phase == TurnPhase.AwaitingPropertyDecision ||
                     turn.Phase == TurnPhase.AwaitingTurnEnd)
            {
                _turnLabel.text = $"TURN {turn.TurnNumber}  •  {player.DisplayName}  ({remainingSeconds}s)";
            }
        }

        private void OnDestroy()
        {
            if (_boardPreview != null)
            {
                _boardPreview.TileClicked -= HandleBoardTileClicked;
            }

            if (_lobby != null)
            {
                _lobby.MatchStarted -= HandleMatchStarted;
                if (_lobby.Session != null)
                {
                    _lobby.Session.PlayerEliminated -= HandlePlayerEliminated;
                    _lobby.Session.MatchEnded -= HandleMatchEnded;
                }
            }
        }

        public void HandlePrimaryAction()
        {
            if (_lobby.Session == null || IsBusy || !_externalInputAllowed || IsCurrentPlayerBot)
            {
                return;
            }

            TurnState turn = _lobby.Session.State.Turn;
            if (turn == null)
            {
                return;
            }

            if (turn.Phase == TurnPhase.AwaitingRoll)
            {
                if (TrySendExternalCommand(ExternalTurnAction.RollDice))
                {
                    return;
                }

                RollDice();
            }
            else if (turn.Phase == TurnPhase.AwaitingTurnEnd)
            {
                if (_externalCommandHandler != null)
                {
                    if (_pendingUpgradeTileIndex >= 0)
                    {
                        TrySendExternalCommand(
                            ExternalTurnAction.UpgradeProperty,
                            _pendingUpgradeTileIndex);
                    }
                    else
                    {
                        TrySendExternalCommand(
                            turn.CanRollAgain
                                ? ExternalTurnAction.RollDice
                                : ExternalTurnAction.AdvanceTurn);
                    }
                }
                else if (_pendingUpgradeTileIndex >= 0)
                {
                    UpgradePendingProperty();
                }
                else if (turn.CanRollAgain)
                {
                    RollDice();
                }
                else
                {
                    AdvanceTurn();
                }
            }
            else if (turn.Phase == TurnPhase.AwaitingPropertyDecision)
            {
                if (TrySendExternalCommand(ExternalTurnAction.PurchaseProperty))
                {
                    return;
                }

                PurchaseCurrentProperty();
            }
        }

        public void HandleSecondaryAction()
        {
            if (_lobby.Session == null || IsBusy || !_externalInputAllowed || IsCurrentPlayerBot)
            {
                return;
            }

            TurnState turn = _lobby.Session.State.Turn;
            if (_externalCommandHandler != null)
            {
                if (turn != null && turn.Phase == TurnPhase.AwaitingRoll)
                {
                    PlayerState player = _lobby.Session.State.Players[turn.CurrentPlayerIndex];
                    if (player.IsInDetention && player.HeldDetentionWaivers > 0)
                    {
                        TrySendExternalCommand(ExternalTurnAction.UseDetentionWaiver);
                    }
                    else if (player.IsInDetention && player.Cash >= _lobby.Session.DetentionBailAmount)
                    {
                        TrySendExternalCommand(ExternalTurnAction.PayDetentionBail);
                    }
                }
                else if (turn != null && turn.Phase == TurnPhase.AwaitingPropertyDecision)
                {
                    TrySendExternalCommand(ExternalTurnAction.DeclineProperty);
                }
                else if (turn != null && turn.Phase == TurnPhase.AwaitingTurnEnd)
                {
                    TrySendExternalCommand(ExternalTurnAction.AdvanceTurn);
                }

                return;
            }

            if (turn != null && turn.Phase == TurnPhase.AwaitingRoll)
            {
                PlayerState player = _lobby.Session.State.Players[turn.CurrentPlayerIndex];
                if (player.IsInDetention)
                {
                    if (player.HeldDetentionWaivers > 0 && ApplyExternalDetentionWaiver())
                    {
                        return;
                    }

                    if (player.Cash >= _lobby.Session.DetentionBailAmount && ApplyExternalDetentionBail())
                    {
                        return;
                    }
                }
            }

            if (_pendingUpgradeTileIndex >= 0)
            {
                _pendingUpgradeTileIndex = -1;
                AdvanceTurn();
                return;
            }

            ApplyExternalPropertyDecline();
        }

        public void RollDice()
        {
            if (_lobby.Session == null ||
                IsBusy ||
                !_lobby.Session.TryRollDice(_rollSource, out DiceRoll roll))
            {
                return;
            }

            _rollRoutine = StartCoroutine(AnimateRoll(roll));
        }

        public void AdvanceTurn()
        {
            if (IsBusy ||
                _lobby.Session == null ||
                !_lobby.Session.TryAdvanceTurn())
            {
                return;
            }

            RefreshAwaitingRoll();
        }

        public void ShowPreGameWaiting(string ownerDisplayName, bool isOwner)
        {
            string owner = string.IsNullOrWhiteSpace(ownerDisplayName)
                ? "PLAYER 1"
                : ownerDisplayName.ToUpperInvariant();
            _diceRoot.SetActive(false);
            SetDecisionMode(false);
            _primaryButton.interactable = false;
            _primaryButtonLabel.text = isOwner ? "CONFIGURE RULES" : "WAITING FOR OWNER";
            _turnLabel.text = "PRE-GAME SETUP";
            _resultLabel.text = $"WAITING FOR THE OWNER ({owner}) TO START THE GAME";
        }

        public void ConfigureExternalAuthority(
            Action<ExternalTurnAction, int, string> commandHandler,
            bool simulationAuthority)
        {
            _externalCommandHandler = commandHandler;
            _externalAuthorityConfigured = commandHandler != null;
            _externalSimulationAuthority = simulationAuthority;
            _externalInputAllowed = false;
            RefreshExternalButtonAvailability();
        }

        public void ConfigureExternalAuthority(
            Action<ExternalTurnAction, int> commandHandler,
            bool simulationAuthority)
        {
            ConfigureExternalAuthority(
                commandHandler != null ? (action, intVal, _) => commandHandler(action, intVal) : null,
                simulationAuthority);
        }

        public void ClearExternalAuthority()
        {
            _externalCommandHandler = null;
            _externalAuthorityConfigured = false;
            _externalSimulationAuthority = false;
            _externalInputAllowed = true;
            RefreshExternalButtonAvailability();
        }

        public void SetExternalInputAllowed(bool allowed)
        {
            if (_externalCommandHandler == null || _externalInputAllowed == allowed)
            {
                return;
            }

            _externalInputAllowed = allowed;
            RefreshExternalButtonAvailability();
        }

        public bool ApplyExternalDiceRoll(int firstDie, int secondDie)
        {
            if (_lobby.Session == null || IsBusy)
            {
                return false;
            }

            var source = new FixedDiceRollSource(firstDie, secondDie);
            if (!_lobby.Session.TryRollDice(source, out DiceRoll roll))
            {
                return false;
            }

            _rollRoutine = StartCoroutine(AnimateRoll(roll));
            return true;
        }

        public bool ApplyExternalAdvanceTurn()
        {
            if (IsBusy || _lobby.Session == null || !_lobby.Session.TryAdvanceTurn())
            {
                return false;
            }

            _pendingUpgradeTileIndex = -1;
            RefreshAwaitingRoll();
            return true;
        }

        public bool ApplyExternalPropertyPurchase()
        {
            return PurchaseCurrentProperty();
        }

        public bool ApplyExternalPropertyDecline()
        {
            PropertyPurchaseOffer offer = _pendingOffer;
            if (_lobby.Session == null || !_lobby.Session.TryDeclineCurrentProperty())
            {
                return false;
            }

            _pendingOffer = null;
            string displayName = offer == null
                ? GameDialogCatalog.Get(GameDialogKeys.NounProperty)
                : offer.DisplayName;
            string statusMessage = GameDialogCatalog.Format(
                GameDialogKeys.SkippedProperty,
                ("property", displayName.ToUpperInvariant()));

            FinishPropertyDecision(statusMessage);
            return true;
        }

        public bool ApplyExternalPropertyUpgrade(int tileIndex)
        {
            PropertyUpgradeResult result = _lobby.Session.TryUpgradeProperty(tileIndex);
            if (result != PropertyUpgradeResult.Success)
            {
                _resultLabel.text = $"UPGRADE FAILED ({result})";
                _boardPreview.SetStatusText(GameDialogCatalog.Format(
                    GameDialogKeys.CannotUpgrade,
                    ("reason", result)));
                return false;
            }

            if (_lobby.Session.TryGetPropertyAt(tileIndex, out PropertyState property))
            {
                _boardPreview.SetTileUpgradeLevel(tileIndex, property.UpgradeLevel);
                _lobby.RefreshMatchHud();
                string tileName = _boardPreview.GetTileDisplayName(tileIndex);
                string buildingName = property.UpgradeLevel >= 5
                    ? GameDialogCatalog.Get(GameDialogKeys.NounHotel)
                    : GameDialogCatalog.Format(GameDialogKeys.NounHouseLevel, ("level", property.UpgradeLevel));
                _resultLabel.text = $"{tileName.ToUpperInvariant()}  •  {buildingName}";

                string ownerName = property.OwnerPlayerIndex >= 0 &&
                    property.OwnerPlayerIndex < _lobby.Session.State.Players.Count
                    ? _lobby.Session.State.Players[property.OwnerPlayerIndex].DisplayName
                    : string.Empty;
                _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                    GameDialogKeys.ReportUpgradedProperty,
                    ("player", ownerName),
                    ("building", buildingName),
                    ("property", tileName)));

                if (_lobby.Session.State.Turn?.Phase == TurnPhase.AwaitingRoll)
                {
                    _pendingUpgradeTileIndex = -1;
                    _boardPreview.SetStatusText(GameDialogCatalog.Format(
                        GameDialogKeys.BuiltUpgradeMore,
                        ("building", buildingName),
                        ("property", tileName.ToUpperInvariant())));
                    RefreshAwaitingRoll();
                    return true;
                }

                if (_lobby.Session.CanUpgradeProperty(tileIndex, out _))
                {
                    _pendingUpgradeTileIndex = tileIndex;
                    _primaryButtonLabel.text = $"UPGRADE ${property.UpgradeCost:N0}";
                    _boardPreview.SetStatusText(GameDialogCatalog.Format(
                        GameDialogKeys.BuiltUpgradeMore,
                        ("building", buildingName),
                        ("property", tileName.ToUpperInvariant())));
                    return true;
                }
            }

            _pendingUpgradeTileIndex = -1;
            if (_lobby.Session.State.Turn?.Phase == TurnPhase.AwaitingTurnEnd)
            {
                SetDecisionMode(false);
                _primaryButtonLabel.text = "END ROUND";
                _primaryButton.interactable = true;
                _boardPreview.SetStatusText(GameDialogCatalog.Get(GameDialogKeys.UpgradeComplete));
                EnforceBotButtonLock();
            }
            return true;
        }

        private void EnforceBotButtonLock()
        {
            if (!IsCurrentPlayerBot)
            {
                return;
            }

            _primaryButton.interactable = false;
            _secondaryButton.interactable = false;
            if (_lobby?.Session?.State?.Turn?.Phase == TurnPhase.AwaitingRoll)
            {
                _primaryButtonLabel.text = "BOT TURN";
            }
        }

        public bool ApplyExternalDetentionWaiver()
        {
            if (_lobby.Session == null || !_lobby.Session.TryUseDetentionWaiver())
            {
                return false;
            }

            PlayerState player = _lobby.Session.State.Players[
                _lobby.Session.State.Turn.CurrentPlayerIndex];
            _lobby.RefreshMatchHud();
            RefreshAwaitingRoll();
            _resultLabel.text = "USED WAIVER • READY TO ROLL";
            _boardPreview.SetStatusText(GameDialogCatalog.Format(
                GameDialogKeys.DetentionUsedWaiver,
                ("player", player.DisplayName)));
            _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                GameDialogKeys.ReportEscapedDetentionWaiver,
                ("player", player.DisplayName)));
            return true;
        }

        public bool ApplyExternalDetentionBail()
        {
            if (_lobby.Session == null || !_lobby.Session.TryPayDetentionBail())
            {
                return false;
            }

            int bailAmount = _lobby.Session.DetentionBailAmount;
            PlayerState player = _lobby.Session.State.Players[
                _lobby.Session.State.Turn.CurrentPlayerIndex];
            _lobby.RefreshMatchHud();
            RefreshAwaitingRoll();
            _resultLabel.text = $"PAID ${bailAmount} BAIL • READY TO ROLL";
            _boardPreview.SetStatusText(GameDialogCatalog.Format(
                GameDialogKeys.DetentionPaidBail,
                ("player", player.DisplayName),
                ("amount", bailAmount)));
            _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                GameDialogKeys.ReportEscapedDetentionBail,
                ("player", player.DisplayName),
                ("amount", bailAmount)));
            return true;
        }

        private bool PurchaseCurrentProperty()
        {
            PropertyPurchaseOffer offer = _pendingOffer;
            if (offer == null)
            {
                return false;
            }

            PropertyPurchaseResult result = _lobby.Session.TryPurchaseCurrentProperty();
            if (result == PropertyPurchaseResult.InsufficientCash)
            {
                _resultLabel.text = "NOT ENOUGH CASH";
                _boardPreview.SetStatusText(GameDialogCatalog.Get(GameDialogKeys.CannotAffordSkip));
                return false;
            }

            if (result != PropertyPurchaseResult.Success)
            {
                _resultLabel.text = "PURCHASE ERROR";
                return false;
            }

            _pendingOffer = null;
            var creature = _lobby.GetPlayerCreature(offer.PlayerIndex);
            Color popupColor = new Color(0.28f, 0.94f, 0.68f, 1f);
            if (creature != null)
            {
                _boardPreview.SetTileOwnerColor(offer.TileIndex, creature.BodyColor);
                popupColor = Color.Lerp(creature.BodyColor, Color.white, 0.24f);
            }

            _boardPreview.SpawnFloatingFeedback(offer.TileIndex, $"-${offer.PurchasePrice:N0}  OWNED", popupColor);

            _lobby.RefreshMatchHud();
            string buyerName = _lobby.Session.State.Players[offer.PlayerIndex].DisplayName;
            _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                GameDialogKeys.ReportBoughtProperty,
                ("player", buyerName),
                ("property", offer.DisplayName),
                ("amount", $"{offer.PurchasePrice:N0}")));
            FinishPropertyDecision(GameDialogCatalog.Format(
                GameDialogKeys.BoughtProperty,
                ("property", offer.DisplayName.ToUpperInvariant())));
            return true;
        }

        private bool TrySendExternalCommand(ExternalTurnAction action, int intValue = -1, string stringValue = null)
        {
            if (_externalCommandHandler == null)
            {
                return false;
            }

            _primaryButton.interactable = false;
            _secondaryButton.interactable = false;
            _externalCommandHandler.Invoke(action, intValue, stringValue);
            return true;
        }

        private void RefreshExternalButtonAvailability()
        {
            if (_externalCommandHandler == null || _lobby?.Session?.State?.Turn == null || IsBusy)
            {
                return;
            }

            if (!_externalInputAllowed || IsCurrentPlayerBot)
            {
                _primaryButton.interactable = false;
                _secondaryButton.interactable = false;
                return;
            }

            TurnState turn = _lobby.Session.State.Turn;
            _primaryButton.interactable = turn.Phase switch
            {
                TurnPhase.AwaitingRoll => true,
                TurnPhase.AwaitingPropertyDecision => _pendingOffer?.CanAfford == true,
                TurnPhase.AwaitingTurnEnd => true,
                _ => false
            };
            _secondaryButton.interactable = _secondaryButton.gameObject.activeSelf &&
                                            (turn.Phase == TurnPhase.AwaitingRoll ||
                                             turn.Phase == TurnPhase.AwaitingPropertyDecision ||
                                             turn.Phase == TurnPhase.AwaitingTurnEnd);
        }

        private sealed class FixedDiceRollSource : IDiceRollSource
        {
            private readonly int _first;
            private readonly int _second;
            private int _readCount;

            public FixedDiceRollSource(int first, int second)
            {
                _first = Mathf.Clamp(first, 1, 6);
                _second = Mathf.Clamp(second, 1, 6);
            }

            public int NextDieValue()
            {
                return _readCount++ == 0 ? _first : _second;
            }
        }

        private void HandleMatchStarted(LocalMatchSession session)
        {
            if (session != null)
            {
                session.PlayerEliminated -= HandlePlayerEliminated;
                session.PlayerEliminated += HandlePlayerEliminated;
                session.MatchEnded -= HandleMatchEnded;
                session.MatchEnded += HandleMatchEnded;
                session.AuctionCompleted -= HandleAuctionCompleted;
                session.AuctionCompleted += HandleAuctionCompleted;
            }

            _boardPreview.ClearRoundReport();
            _debtResolutionView?.Hide();
            _matchResultsView?.Hide();
            _auctionDialogView?.Close();
            _diceRoot.SetActive(true);
            _firstDie.ApplySettings(_settings);
            _secondDie.ApplySettings(_settings);
            _firstYaw = 0f;
            _secondYaw = 90f;
            _firstDie.CompleteRoll(1, GetHomePosition(first: true), _firstYaw);
            _secondDie.CompleteRoll(6, GetHomePosition(first: false), _secondYaw);
            _lastCompletedRoll = null;
            RefreshAwaitingRoll();
        }

        private void HandleAuctionCompleted(PropertyAuctionState auction)
        {
            if (auction == null || _lobby?.Session == null)
            {
                return;
            }

            if (auction.WinnerPlayerIndex >= 0 &&
                auction.WinnerPlayerIndex < _lobby.Session.State.Players.Count)
            {
                var winnerCreature = _lobby.GetPlayerCreature(auction.WinnerPlayerIndex);
                Color popupColor = new Color(0.28f, 0.94f, 0.68f, 1f);
                if (winnerCreature != null)
                {
                    _boardPreview.SetTileOwnerColor(auction.TileIndex, winnerCreature.BodyColor);
                    popupColor = Color.Lerp(winnerCreature.BodyColor, Color.white, 0.24f);
                }

                _boardPreview.SpawnFloatingFeedback(auction.TileIndex, $"-${auction.WinningBid:N0}  WON", popupColor);
                string winnerName = _lobby.Session.State.Players[auction.WinnerPlayerIndex].DisplayName;
                _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                    GameDialogKeys.ReportAuctionWon,
                    ("winner", winnerName),
                    ("property", auction.PropertyDisplayName),
                    ("amount", $"{auction.WinningBid:N0}")));
            }
            else
            {
                _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                    GameDialogKeys.ReportAuctionUnowned,
                    ("property", auction.PropertyDisplayName)));
            }
        }

        private IEnumerator AnimateRoll(DiceRoll roll)
        {
            _primaryButton.interactable = false;
            _primaryButtonLabel.text = "ROLLING...";
            _resultLabel.text = "DICE IN THE AIR";
            _boardPreview.SetStatusText(GameDialogCatalog.Get(GameDialogKeys.RollingDice));

            Vector3 firstStartPosition = _firstDie.transform.position;
            Vector3 secondStartPosition = _secondDie.transform.position;
            Quaternion firstStartRotation = _firstDie.transform.rotation;
            Quaternion secondStartRotation = _secondDie.transform.rotation;
            Vector3 firstTargetPosition = GetHomePosition(first: true);
            Vector3 secondTargetPosition = GetHomePosition(first: false);
            _firstYaw = Random.Range(0, 4) * 90f;
            _secondYaw = Random.Range(0, 4) * 90f;
            Quaternion firstTargetRotation = DieView.GetRotationForValue(roll.FirstDie, _firstYaw);
            Quaternion secondTargetRotation = DieView.GetRotationForValue(roll.SecondDie, _secondYaw);
            int firstSpin = Random.Range(_settings.MinimumSpinTurns, _settings.MaximumSpinTurns + 1);
            int secondSpin = Random.Range(_settings.MinimumSpinTurns, _settings.MaximumSpinTurns + 1);

            float elapsed = 0f;
            while (elapsed < _settings.RollDuration)
            {
                elapsed += Time.deltaTime;
                float time = Mathf.Clamp01(elapsed / _settings.RollDuration);
                float eased = 1f - Mathf.Pow(1f - time, 3f);
                float arc = Mathf.Sin(time * Mathf.PI) * _settings.ThrowHeight;

                UpdateAnimatedDie(
                    _firstDie,
                    firstStartPosition,
                    firstTargetPosition,
                    firstStartRotation,
                    firstTargetRotation,
                    time,
                    eased,
                    arc,
                    firstSpin,
                    direction: 1f);
                UpdateAnimatedDie(
                    _secondDie,
                    secondStartPosition,
                    secondTargetPosition,
                    secondStartRotation,
                    secondTargetRotation,
                    time,
                    eased,
                    arc * 0.92f,
                    secondSpin,
                    direction: -1f);
                yield return null;
            }

            _firstDie.CompleteRoll(roll.FirstDie, firstTargetPosition, _firstYaw);
            _secondDie.CompleteRoll(roll.SecondDie, secondTargetPosition, _secondYaw);
            _lastCompletedRoll = roll;
            _rollRoutine = null;
            _resultLabel.text = roll.IsDouble
                ? $"DOUBLE {roll.FirstDie}  •  TOTAL {roll.Total}"
                : $"{roll.FirstDie} + {roll.SecondDie}  •  TOTAL {roll.Total}";

            TurnState turn = _lobby.Session.State.Turn;
            PlayerState currentPlayer = _lobby.Session.State.Players[turn.CurrentPlayerIndex];

            if (turn.Phase == TurnPhase.AwaitingTurnEnd && currentPlayer.IsInDetention && roll.IsDouble)
            {
                _resultLabel.text = "3 CONSECUTIVE DOUBLES • TO DETENTION";
                _boardPreview.SetStatusText(GameDialogCatalog.Format(
                    GameDialogKeys.DetentionThreeDoubles,
                    ("player", currentPlayer.DisplayName)));
                _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                    GameDialogKeys.ReportSentToDetention,
                    ("player", currentPlayer.DisplayName)));
                _movementRoutine = StartCoroutine(AnimateFlyToDetention(turn.CurrentPlayerIndex, currentPlayer.BoardPosition));
                yield break;
            }

            if (turn.Phase == TurnPhase.AwaitingTurnEnd && currentPlayer.IsInDetention && !roll.IsDouble)
            {
                _resultLabel.text = $"NO DOUBLES ({currentPlayer.DetentionTurns}/3)";
                _boardPreview.SetStatusText(GameDialogCatalog.Format(
                    GameDialogKeys.DetentionRemains,
                    ("player", currentPlayer.DisplayName),
                    ("turn", currentPlayer.DetentionTurns)));
                _primaryButtonLabel.text = "END ROUND";
                _primaryButton.interactable = true;
                SetDecisionMode(false);
                _lobby.RefreshMatchHud();
                yield break;
            }

            if (turn.Phase == TurnPhase.DebtResolution)
            {
                RentPayment payment = turn.RentPayment;
                if (payment != null)
                {
                    PresentRentPayment(payment, string.Empty);
                    yield break;
                }
            }

            BeginMovement();
        }

        private IEnumerator AnimateFlyToDetention(int playerIndex, int detentionTileIndex)
        {
            _primaryButton.interactable = false;
            _primaryButtonLabel.text = "TO DETENTION...";

            CreatureTokenView token = _lobby.GetToken(playerIndex);
            if (token != null &&
                _boardPreview.TryGetTokenPosition(detentionTileIndex, playerIndex, out Vector3 targetPos))
            {
                Vector3 startPos = token.transform.position;
                token.LookTowards(targetPos - startPos);
                float elapsed = 0f;
                const float flyDuration = 0.85f;
                while (elapsed < flyDuration)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / flyDuration);
                    float eased = t * t * (3f - (2f * t));
                    float arc = Mathf.Sin(t * Mathf.PI) * 1.6f;
                    token.transform.position = Vector3.Lerp(startPos, targetPos, eased) + (Vector3.up * arc);
                    yield return null;
                }

                token.transform.position = targetPos;
                _boardPreview.SetPlayerTile(playerIndex, detentionTileIndex);
                _lobby.RefreshRestingTokenPositions();
                _boardPreview.BounceTile(detentionTileIndex, _moveLandingBounceStrength);
                if (_moveLandingSettleDuration > 0f)
                {
                    yield return new WaitForSeconds(_moveLandingSettleDuration);
                }
            }

            _movementRoutine = null;
            _lobby.RefreshMatchHud();
            _resultLabel.text = "IN DETENTION";
            _primaryButtonLabel.text = "END ROUND";
            _primaryButton.interactable = true;
            SetDecisionMode(false);
        }

        private void BeginMovement()
        {
            if (_lobby.Session == null ||
                !_lobby.Session.TryBeginMovement(out PlayerMovement movement))
            {
                _primaryButtonLabel.text = "MOVEMENT ERROR";
                _boardPreview.SetStatusText(GameDialogCatalog.Get(GameDialogKeys.MovementErrorStart));
                return;
            }

            _primaryButton.interactable = false;
            _primaryButtonLabel.text = "MOVING...";
            PlayerState player = _lobby.Session.State.Players[movement.PlayerIndex];
            if (_lobby.Session.State.Turn.RolledDoublesToEscapeDetention)
            {
                _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                    GameDialogKeys.ReportEscapedDetentionDoubles,
                    ("player", player.DisplayName)));
            }

            _boardPreview.SetStatusText(GameDialogCatalog.Format(
                GameDialogKeys.PlayerMoving,
                ("player", player.DisplayName),
                ("spaces", movement.Spaces)));
            _movementRoutine = StartCoroutine(AnimateMovement(movement));
        }

        private IEnumerator AnimateMovement(PlayerMovement movement)
        {
            // Ensure StartCoroutine has assigned the handle before any early completion path.
            yield return null;
            CreatureTokenView token = _lobby.GetToken(movement.PlayerIndex);
            if (token == null)
            {
                Debug.LogError($"Player {movement.PlayerIndex + 1} has no spawned creature token.", this);
                CompleteMovement(movement);
                yield break;
            }

            int tileCount = _boardPreview.TileCount;
            int totalSpaces = movement.Spaces;
            if (totalSpaces <= 0)
            {
                CompleteMovement(movement);
                yield break;
            }

            Vector3[] waypoints = new Vector3[totalSpaces + 1];
            int[] tileIndices = new int[totalSpaces + 1];

            for (int i = 0; i <= totalSpaces; i++)
            {
                int tileIdx = (movement.FromIndex + i) % tileCount;
                tileIndices[i] = tileIdx;
                if (i == 0)
                {
                    waypoints[i] = token.transform.position;
                }
                else if (i < totalSpaces)
                {
                    // Intermediate tiles: always sprint directly down the CENTER of the house!
                    if (!_boardPreview.TryGetTokenCenterPosition(tileIdx, out waypoints[i]))
                    {
                        waypoints[i] = token.transform.position;
                    }
                }
                else
                {
                    // Destination tile: landing position (center if alone, or sliced if sharing)
                    if (!_boardPreview.TryGetTokenPosition(tileIdx, movement.PlayerIndex, out waypoints[i]))
                    {
                        Debug.LogError("The board could not provide a token movement path.", _boardPreview);
                        CompleteMovement(movement);
                        yield break;
                    }
                }
            }

            // Initial push-off impulse on the start tile
            _boardPreview.BounceTile(tileIndices[0], _movePushOffStrength);

            // Faster, energetic continuous traversal without intermediate stops
            float stepPacing = Mathf.Max(0.04f, _moveStepDuration * 0.50f);
            float totalDuration = Mathf.Clamp(0.16f + (totalSpaces * stepPacing), _moveMinDuration, _moveMaxDuration);
            float elapsed = 0f;
            int lastBouncedStep = 0;

            while (elapsed < totalDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / totalDuration);
                float easedT = t * t * (3f - (2f * t));
                float currentProgress = easedT * totalSpaces;

                int segIndex = Mathf.Clamp(Mathf.FloorToInt(currentProgress), 0, totalSpaces - 1);
                float segFraction = currentProgress - segIndex;

                Vector3 segFrom = waypoints[segIndex];
                Vector3 segTo = waypoints[segIndex + 1];
                Vector3 moveDir = segTo - segFrom;
                if (moveDir.sqrMagnitude > 0.0001f)
                {
                    token.LookTowards(moveDir);
                }

                // Lively rhythmic bounding hop over each house
                float hop = Mathf.Abs(Mathf.Sin(currentProgress * Mathf.PI)) * _moveHopHeight;
                token.transform.position = Vector3.Lerp(segFrom, segTo, segFraction) + (Vector3.up * hop);

                // As the token crosses each house, trigger that house's reactive bounce one by one
                int stepThreshold = Mathf.FloorToInt(currentProgress);
                while (lastBouncedStep < stepThreshold && lastBouncedStep < totalSpaces)
                {
                    lastBouncedStep++;
                    bool isLanding = (lastBouncedStep == totalSpaces);
                    _boardPreview.BounceTile(
                        tileIndices[lastBouncedStep],
                        isLanding ? _moveLandingBounceStrength : _movePassBounceStrength);
                }

                yield return null;
            }

            token.transform.position = waypoints[totalSpaces];
            while (lastBouncedStep < totalSpaces)
            {
                lastBouncedStep++;
                bool isLanding = (lastBouncedStep == totalSpaces);
                _boardPreview.BounceTile(
                    tileIndices[lastBouncedStep],
                    isLanding ? _moveLandingBounceStrength : _movePassBounceStrength);
            }

            // Brief landing cushion settle
            if (_moveLandingSettleDuration > 0f)
            {
                yield return new WaitForSeconds(_moveLandingSettleDuration);
            }

            CompleteMovement(movement);
        }

        private void CompleteMovement(PlayerMovement movement)
        {
            _movementRoutine = null;
            if (!_lobby.Session.TryCompleteMovement())
            {
                _primaryButtonLabel.text = "MOVEMENT ERROR";
                _boardPreview.SetStatusText(GameDialogCatalog.Get(GameDialogKeys.MovementErrorComplete));
                return;
            }

            _lobby.RefreshMatchHud();
            PlayerState player = _lobby.Session.State.Players[movement.PlayerIndex];
            int currentTile = player.BoardPosition;
            int initialDestination = movement.DestinationIndex;
            if (currentTile != initialDestination)
            {
                // Anchor visually on the drawn-card tile before walking smoothly to currentTile.
                _boardPreview.SetPlayerTile(movement.PlayerIndex, initialDestination);
                _lobby.RefreshRestingTokenPositions();
                _movementRoutine = StartCoroutine(AnimateRelocation(movement, initialDestination, currentTile));
                return;
            }

            _boardPreview.SetPlayerTile(movement.PlayerIndex, currentTile);
            _lobby.RefreshRestingTokenPositions();
            PresentLandingOutcome(movement.PlayerIndex, currentTile, movement.PassedStart, movement.CashAward, wasRelocated: false);
        }

        private IEnumerator AnimateRelocation(
            PlayerMovement originalMovement,
            int initialTile,
            int targetTile)
        {
            _primaryButton.interactable = false;
            _primaryButtonLabel.text = "RELOCATING...";
            SetDecisionMode(false);
            _pendingOffer = null;
            _pendingUpgradeTileIndex = -1;

            PlayerState player = _lobby.Session.State.Players[originalMovement.PlayerIndex];
            CardSnapshot card = _lobby.Session.State.Turn.DrawnCard;
            if (card != null)
            {
                _resultLabel.text = card.Title.ToUpperInvariant();
                _boardPreview.SetStatusText(GameDialogCatalog.Format(
                    GameDialogKeys.CardDrawn,
                    ("player", player.DisplayName),
                    ("description", card.Description),
                    ("reward", string.Empty)));
                _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                    GameDialogKeys.ReportCardDrawn,
                    ("player", player.DisplayName),
                    ("card", card.Title),
                    ("description", card.Description)));
            }
            else if (player.IsInDetention)
            {
                _resultLabel.text = "GO TO DETENTION";
                _boardPreview.SetStatusText(GameDialogCatalog.Format(
                    GameDialogKeys.DetentionGoDirectly,
                    ("player", player.DisplayName)));
                _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                    GameDialogKeys.ReportSentToDetention,
                    ("player", player.DisplayName)));
            }

            yield return new WaitForSeconds(card != null ? 0.95f : 0.70f);

            CreatureTokenView token = _lobby.GetToken(originalMovement.PlayerIndex);
            int tileCount = _boardPreview.TileCount;

            if (player.IsInDetention || (card != null && card.EffectKind == CardEffectKind.GoToDetention))
            {
                if (token != null &&
                    _boardPreview.TryGetTokenPosition(initialTile, originalMovement.PlayerIndex, out Vector3 startPos) &&
                    _boardPreview.TryGetTokenPosition(targetTile, originalMovement.PlayerIndex, out Vector3 targetPos))
                {
                    token.LookTowards(targetPos - startPos);
                    float elapsed = 0f;
                    const float flyDuration = 0.85f;
                    while (elapsed < flyDuration)
                    {
                        elapsed += Time.deltaTime;
                        float t = Mathf.Clamp01(elapsed / flyDuration);
                        float eased = t * t * (3f - (2f * t));
                        float arc = Mathf.Sin(t * Mathf.PI) * 1.6f;
                        token.transform.position = Vector3.Lerp(startPos, targetPos, eased) + (Vector3.up * arc);
                        yield return null;
                    }

                    token.transform.position = targetPos;
                    _boardPreview.SetPlayerTile(originalMovement.PlayerIndex, targetTile);
                    _lobby.RefreshRestingTokenPositions();
                    _boardPreview.BounceTile(targetTile, _moveLandingBounceStrength);
                    if (_moveLandingSettleDuration > 0f)
                    {
                        yield return new WaitForSeconds(_moveLandingSettleDuration);
                    }
                }
            }
            else if (card != null && card.EffectKind == CardEffectKind.MoveRelative && card.RelativeSteps < 0)
            {
                int stepsBack = Mathf.Abs(card.RelativeSteps);
                Vector3[] waypoints = new Vector3[stepsBack + 1];
                int[] tileIndices = new int[stepsBack + 1];
                bool pathValid = true;

                for (int i = 0; i <= stepsBack; i++)
                {
                    int tileIdx = (initialTile - i + tileCount) % tileCount;
                    tileIndices[i] = tileIdx;
                    if (i == 0)
                    {
                        waypoints[i] = token.transform.position;
                    }
                    else if (i < stepsBack)
                    {
                        if (!_boardPreview.TryGetTokenCenterPosition(tileIdx, out waypoints[i]))
                        {
                            pathValid = false;
                            break;
                        }
                    }
                    else
                    {
                        if (!_boardPreview.TryGetTokenPosition(tileIdx, originalMovement.PlayerIndex, out waypoints[i]))
                        {
                            pathValid = false;
                            break;
                        }
                    }
                }

                if (pathValid && token != null)
                {
                    _boardPreview.BounceTile(tileIndices[0], _movePushOffStrength);
                    float stepPacing = Mathf.Max(0.04f, _moveStepDuration * 0.50f);
                    float totalDuration = Mathf.Clamp(0.16f + (stepsBack * stepPacing), _moveMinDuration, _moveMaxDuration);
                    float elapsed = 0f;
                    int lastBouncedStep = 0;

                    while (elapsed < totalDuration)
                    {
                        elapsed += Time.deltaTime;
                        float t = Mathf.Clamp01(elapsed / totalDuration);
                        float easedT = t * t * (3f - (2f * t));
                        float currentProgress = easedT * stepsBack;

                        int segIndex = Mathf.Clamp(Mathf.FloorToInt(currentProgress), 0, stepsBack - 1);
                        float segFraction = currentProgress - segIndex;

                        Vector3 segFrom = waypoints[segIndex];
                        Vector3 segTo = waypoints[segIndex + 1];
                        Vector3 moveDir = segTo - segFrom;
                        if (moveDir.sqrMagnitude > 0.0001f)
                        {
                            token.LookTowards(moveDir);
                        }

                        float hop = Mathf.Abs(Mathf.Sin(currentProgress * Mathf.PI)) * _moveHopHeight;
                        token.transform.position = Vector3.Lerp(segFrom, segTo, segFraction) + (Vector3.up * hop);

                        int stepThreshold = Mathf.FloorToInt(currentProgress);
                        while (lastBouncedStep < stepThreshold && lastBouncedStep < stepsBack)
                        {
                            lastBouncedStep++;
                            bool isLanding = (lastBouncedStep == stepsBack);
                            _boardPreview.BounceTile(
                                tileIndices[lastBouncedStep],
                                isLanding ? _moveLandingBounceStrength : _movePassBounceStrength);
                        }

                        yield return null;
                    }

                    token.transform.position = waypoints[stepsBack];
                    _boardPreview.SetPlayerTile(originalMovement.PlayerIndex, targetTile);
                    _lobby.RefreshRestingTokenPositions();
                    while (lastBouncedStep < stepsBack)
                    {
                        lastBouncedStep++;
                        bool isLanding = (lastBouncedStep == stepsBack);
                        _boardPreview.BounceTile(
                            tileIndices[lastBouncedStep],
                            isLanding ? _moveLandingBounceStrength : _movePassBounceStrength);
                    }

                    if (_moveLandingSettleDuration > 0f)
                    {
                        yield return new WaitForSeconds(_moveLandingSettleDuration);
                    }
                }
            }
            else
            {
                int forwardSteps = (targetTile - initialTile + tileCount) % tileCount;
                if (forwardSteps == 0)
                {
                    forwardSteps = tileCount;
                }

                Vector3[] waypoints = new Vector3[forwardSteps + 1];
                int[] tileIndices = new int[forwardSteps + 1];
                bool pathValid = true;

                for (int i = 0; i <= forwardSteps; i++)
                {
                    int tileIdx = (initialTile + i) % tileCount;
                    tileIndices[i] = tileIdx;
                    if (i == 0)
                    {
                        waypoints[i] = token.transform.position;
                    }
                    else if (i < forwardSteps)
                    {
                        if (!_boardPreview.TryGetTokenCenterPosition(tileIdx, out waypoints[i]))
                        {
                            pathValid = false;
                            break;
                        }
                    }
                    else
                    {
                        if (!_boardPreview.TryGetTokenPosition(tileIdx, originalMovement.PlayerIndex, out waypoints[i]))
                        {
                            pathValid = false;
                            break;
                        }
                    }
                }

                if (pathValid && token != null)
                {
                    _boardPreview.BounceTile(tileIndices[0], _movePushOffStrength);
                    float stepPacing = Mathf.Max(0.055f, _moveStepDuration * 0.55f);
                    float durationCap = forwardSteps > 14 ? Mathf.Max(_moveMaxDuration, 2.10f) : _moveMaxDuration;
                    float totalDuration = Mathf.Clamp(0.20f + (forwardSteps * stepPacing), _moveMinDuration, durationCap);
                    float elapsed = 0f;
                    int lastBouncedStep = 0;

                    while (elapsed < totalDuration)
                    {
                        elapsed += Time.deltaTime;
                        float t = Mathf.Clamp01(elapsed / totalDuration);
                        float easedT = t * t * (3f - (2f * t));
                        float currentProgress = easedT * forwardSteps;

                        int segIndex = Mathf.Clamp(Mathf.FloorToInt(currentProgress), 0, forwardSteps - 1);
                        float segFraction = currentProgress - segIndex;

                        Vector3 segFrom = waypoints[segIndex];
                        Vector3 segTo = waypoints[segIndex + 1];
                        Vector3 moveDir = segTo - segFrom;
                        if (moveDir.sqrMagnitude > 0.0001f)
                        {
                            token.LookTowards(moveDir);
                        }

                        float hop = Mathf.Abs(Mathf.Sin(currentProgress * Mathf.PI)) * _moveHopHeight;
                        token.transform.position = Vector3.Lerp(segFrom, segTo, segFraction) + (Vector3.up * hop);

                        int stepThreshold = Mathf.FloorToInt(currentProgress);
                        while (lastBouncedStep < stepThreshold && lastBouncedStep < forwardSteps)
                        {
                            lastBouncedStep++;
                            bool isLanding = (lastBouncedStep == forwardSteps);
                            _boardPreview.BounceTile(
                                tileIndices[lastBouncedStep],
                                isLanding ? _moveLandingBounceStrength : _movePassBounceStrength);
                        }

                        yield return null;
                    }

                    token.transform.position = waypoints[forwardSteps];
                    _boardPreview.SetPlayerTile(originalMovement.PlayerIndex, targetTile);
                    _lobby.RefreshRestingTokenPositions();
                    while (lastBouncedStep < forwardSteps)
                    {
                        lastBouncedStep++;
                        bool isLanding = (lastBouncedStep == forwardSteps);
                        _boardPreview.BounceTile(
                            tileIndices[lastBouncedStep],
                            isLanding ? _moveLandingBounceStrength : _movePassBounceStrength);
                    }

                    if (_moveLandingSettleDuration > 0f)
                    {
                        yield return new WaitForSeconds(_moveLandingSettleDuration);
                    }
                }
            }

            _movementRoutine = null;
            _lobby.RefreshMatchHud();
            PresentLandingOutcome(originalMovement.PlayerIndex, targetTile, originalMovement.PassedStart, originalMovement.CashAward, wasRelocated: true);
        }

        private void PresentLandingOutcome(int playerIndex, int currentTile, bool passedStart, int cashAward, bool wasRelocated)
        {
            PlayerState player = _lobby.Session.State.Players[playerIndex];
            string tileName = _boardPreview.GetTileDisplayName(currentTile);
            string startReward = (passedStart && !wasRelocated)
                ? GameDialogCatalog.Format(GameDialogKeys.PassedStartSuffix, ("amount", $"{cashAward:N0}"))
                : string.Empty;

            RentPayment rentPayment = _lobby.Session.State.Turn.RentPayment;
            if (rentPayment != null)
            {
                PresentRentPayment(rentPayment, startReward);
                return;
            }

            PropertyPurchaseOffer offer = _lobby.Session.CurrentPurchaseOffer;
            if (offer != null)
            {
                _pendingOffer = offer;
                SetDecisionMode(true);
                _resultLabel.text = $"{offer.DisplayName.ToUpperInvariant()}  •  ${offer.PurchasePrice:N0}";
                _primaryButtonLabel.text = offer.CanAfford
                    ? $"BUY ${offer.PurchasePrice:N0}"
                    : "CAN'T AFFORD";
                _primaryButton.interactable = offer.CanAfford;
                _secondaryButtonLabel.text = "SKIP";
                _secondaryButton.interactable = true;
                _boardPreview.SetStatusText(GameDialogCatalog.Format(
                    GameDialogKeys.UnownedPropertyPrompt,
                    ("property", offer.DisplayName.ToUpperInvariant()),
                    ("reward", startReward)));
                return;
            }

            _resultLabel.text = $"LANDED ON {tileName.ToUpperInvariant()}";
            _primaryButtonLabel.text = "END ROUND";
            _primaryButton.interactable = true;
            SetDecisionMode(false);

            if (_lobby.Session.TryGetPropertyAt(
                    currentTile,
                    out PropertyState property) &&
                property.IsOwned)
            {
                string ownerName = _lobby.Session.State.Players[property.OwnerPlayerIndex].DisplayName;
                _resultLabel.text = $"{tileName.ToUpperInvariant()}  •  {ownerName}";

                if (property.OwnerPlayerIndex == playerIndex &&
                    property.Kind == BoardTileKind.City &&
                    _lobby.Session.CanUpgradeProperty(currentTile, out _))
                {
                    _pendingUpgradeTileIndex = currentTile;
                    string buildingInfo = property.UpgradeLevel > 0
                        ? $"LEVEL {property.UpgradeLevel}"
                        : "UNIMPROVED";
                    _resultLabel.text = $"{tileName.ToUpperInvariant()}  •  {buildingInfo}";
                    _primaryButtonLabel.text = $"UPGRADE ${property.UpgradeCost:N0}";
                    _primaryButton.interactable = true;
                    _secondaryButtonLabel.text = "END ROUND";
                    _secondaryButton.interactable = true;
                    SetDecisionMode(true);
                    _boardPreview.SetStatusText(GameDialogCatalog.Format(
                        GameDialogKeys.OwnPropertyUpgradePrompt,
                        ("player", ownerName),
                        ("property", tileName.ToUpperInvariant()),
                        ("cost", $"{property.UpgradeCost:N0}"),
                        ("reward", startReward)));
                    return;
                }
            }

            if (player.IsInDetention)
            {
                _resultLabel.text = "IN DETENTION";
                _boardPreview.SetStatusText(GameDialogCatalog.Format(
                    GameDialogKeys.DetentionNowIn,
                    ("player", player.DisplayName)));
                if (!wasRelocated)
                {
                    _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                        GameDialogKeys.ReportSentToDetention,
                        ("player", player.DisplayName)));
                }
            }
            else if (_lobby.Session.State.Turn.DrawnCard != null)
            {
                CardSnapshot drawn = _lobby.Session.State.Turn.DrawnCard;
                _resultLabel.text = $"{drawn.Title.ToUpperInvariant()}";
                _boardPreview.SetStatusText(GameDialogCatalog.Format(
                    GameDialogKeys.CardDrawn,
                    ("player", player.DisplayName),
                    ("description", drawn.Description),
                    ("reward", startReward)));
                if (!wasRelocated)
                {
                    _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                        GameDialogKeys.ReportCardDrawn,
                        ("player", player.DisplayName),
                        ("card", drawn.Title),
                        ("description", drawn.Description)));
                }
            }
            else if (_lobby.Session.State.Turn.VacationRewardAwarded > 0)
            {
                int bonus = _lobby.Session.State.Turn.VacationRewardAwarded;
                _resultLabel.text = $"VACATION REWARD +${bonus:N0}";
                _boardPreview.SetStatusText(GameDialogCatalog.Format(
                    GameDialogKeys.VacationReward,
                    ("player", player.DisplayName),
                    ("amount", $"{bonus:N0}"),
                    ("reward", startReward)));
                _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                    GameDialogKeys.ReportVacationBonus,
                    ("player", player.DisplayName),
                    ("amount", $"{bonus:N0}")));
                _boardPreview.SpawnFloatingFeedback(player.BoardPosition, $"+${bonus:N0}", new Color(0.32f, 0.92f, 0.78f, 1f));
            }
            else
            {
                _boardPreview.SetStatusText(GameDialogCatalog.Format(
                    GameDialogKeys.LandedOnTile,
                    ("tile", tileName.ToUpperInvariant()),
                    ("reward", startReward)));
                if (passedStart && !wasRelocated && cashAward > 0)
                {
                    _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                        GameDialogKeys.ReportPassedStart,
                        ("player", player.DisplayName),
                        ("amount", $"{cashAward:N0}")));
                    _boardPreview.SpawnFloatingFeedback(0, $"+${cashAward:N0}", new Color(0.26f, 0.90f, 0.58f, 1f));
                }
            }

            if (_lobby.Session.State.Turn.CanRollAgain)
            {
                _primaryButtonLabel.text = "ROLL AGAIN";
            }

            EnforceBotButtonLock();
        }

        private void UpgradePendingProperty()
        {
            if (_pendingUpgradeTileIndex < 0)
            {
                return;
            }

            ApplyExternalPropertyUpgrade(_pendingUpgradeTileIndex);
        }

        private void PresentRentPayment(RentPayment payment, string startReward)
        {
            PlayerState payer = _lobby.Session.State.Players[payment.PayerPlayerIndex];
            bool isPlayerOwner = payment.OwnerPlayerIndex >= 0 &&
                payment.OwnerPlayerIndex < _lobby.Session.State.Players.Count;
            string ownerName = isPlayerOwner
                ? _lobby.Session.State.Players[payment.OwnerPlayerIndex].DisplayName
                : GameDialogCatalog.Get(GameDialogKeys.NounTheBank);
            SetDecisionMode(false);

            if (!payment.IsPaid)
            {
                _resultLabel.text = $"OWES {ownerName}  •  ${payment.Amount:N0}";
                _primaryButtonLabel.text = "RESOLVE DEBT";
                _primaryButton.interactable = false;
                _boardPreview.SetStatusText(GameDialogCatalog.Format(
                    GameDialogKeys.DebtNeeded,
                    ("player", payer.DisplayName),
                    ("amount", $"{payment.Amount:N0}"),
                    ("property", payment.PropertyDisplayName.ToUpperInvariant()),
                    ("reward", startReward)));
                if (!payer.IsBot)
                {
                    _debtResolutionView?.Show(
                        _lobby.Session,
                        MortgageProperty,
                        SellProperty,
                        DeclareBankruptcy);
                }
                return;
            }

            _debtResolutionView?.Hide();
            _resultLabel.text = isPlayerOwner
                ? $"PAID ${payment.Amount:N0} RENT"
                : $"PAID ${payment.Amount:N0} FEE";
            _primaryButtonLabel.text = _lobby.Session.State.Turn.CanRollAgain ? "ROLL AGAIN" : "END ROUND";
            _primaryButton.interactable = true;
            _boardPreview.SetStatusText(GameDialogCatalog.Format(
                GameDialogKeys.RentPaid,
                ("player", payer.DisplayName),
                ("owner", ownerName),
                ("amount", $"{payment.Amount:N0}"),
                ("property", payment.PropertyDisplayName.ToUpperInvariant()),
                ("reward", startReward)));

            if (isPlayerOwner)
            {
                _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                    GameDialogKeys.ReportPaidRent,
                    ("player", payer.DisplayName),
                    ("amount", $"{payment.Amount:N0}"),
                    ("owner", ownerName),
                    ("property", payment.PropertyDisplayName)));
            }
            else
            {
                _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                    GameDialogKeys.ReportPaidFee,
                    ("player", payer.DisplayName),
                    ("amount", $"{payment.Amount:N0}"),
                    ("property", payment.PropertyDisplayName)));
            }

            _boardPreview.SpawnFloatingFeedback(
                payer.BoardPosition,
                $"-${payment.Amount:N0}",
                new Color(0.98f, 0.42f, 0.52f, 1f));
            EnforceBotButtonLock();
        }

        private void FinishPropertyDecision(string message)
        {
            _debtResolutionView?.Hide();
            SetDecisionMode(false);
            _resultLabel.text = message;
            _primaryButtonLabel.text = "END ROUND";
            _primaryButton.interactable = true;
            _boardPreview.SetStatusText(message);
            EnforceBotButtonLock();
        }

        private void UpdateAnimatedDie(
            DieView die,
            Vector3 startPosition,
            Vector3 targetPosition,
            Quaternion startRotation,
            Quaternion targetRotation,
            float time,
            float eased,
            float arc,
            int spinTurns,
            float direction)
        {
            Vector3 lateral = new Vector3(
                Mathf.Sin(time * Mathf.PI * 2f) * _settings.SidewaysMotion * direction,
                0f,
                Mathf.Sin(time * Mathf.PI) * _settings.SidewaysMotion * 0.55f);
            Vector3 position = Vector3.Lerp(startPosition, targetPosition, eased) +
                               (Vector3.up * arc) +
                               (lateral * (1f - time));
            Quaternion settledRotation = Quaternion.Slerp(startRotation, targetRotation, eased);
            Quaternion spin = Quaternion.Euler(
                spinTurns * 360f * time,
                (spinTurns + 1) * 360f * time * direction,
                (spinTurns + 2) * 360f * time);
            die.SetPose(position, settledRotation * spin);
        }

        private void RefreshAwaitingRoll()
        {
            _debtResolutionView?.Hide();
            _lobby?.RefreshMatchHud();
            TurnState turn = _lobby.Session.State.Turn;
            PlayerState player = _lobby.Session.State.Players[turn.CurrentPlayerIndex];
            _turnLabel.text = $"TURN {turn.TurnNumber}  •  {player.DisplayName}";
            _pendingOffer = null;
            _pendingUpgradeTileIndex = -1;

            if (player.IsInDetention)
            {
                _resultLabel.text = $"IN DETENTION ({player.DetentionTurns + 1}/3)";
                _primaryButtonLabel.text = "ROLL DOUBLES";
                _primaryButton.interactable = true;

                if (player.HeldDetentionWaivers > 0)
                {
                    _secondaryButtonLabel.text = "USE WAIVER";
                    _secondaryButton.interactable = true;
                    SetDecisionMode(true);
                    _boardPreview.SetStatusText(GameDialogCatalog.Format(
                        GameDialogKeys.DetentionWaiverOrDoubles,
                        ("player", player.DisplayName)));
                }
                else if (player.Cash >= _lobby.Session.DetentionBailAmount)
                {
                    int bailAmount = _lobby.Session.DetentionBailAmount;
                    _secondaryButtonLabel.text = $"PAY ${bailAmount} BAIL";
                    _secondaryButton.interactable = true;
                    SetDecisionMode(true);
                    _boardPreview.SetStatusText(GameDialogCatalog.Format(
                        GameDialogKeys.DetentionBailOrDoubles,
                        ("player", player.DisplayName),
                        ("amount", bailAmount)));
                }
                else
                {
                    SetDecisionMode(false);
                    _boardPreview.SetStatusText(GameDialogCatalog.Format(
                        GameDialogKeys.DetentionDoublesOnly,
                        ("player", player.DisplayName)));
                }
            }
            else
            {
                _resultLabel.text = "READY TO ROLL";
                _primaryButtonLabel.text = "ROLL DICE";
                _primaryButton.interactable = true;
                SetDecisionMode(false);
                _boardPreview.SetStatusText(GameDialogCatalog.Format(
                    GameDialogKeys.PlayerRollTurn,
                    ("player", player.DisplayName)));
            }

            EnforceBotButtonLock();
        }

        public void RequestBuildUpgrade(int tileIndex)
        {
            if (TrySendExternalCommand(ExternalTurnAction.UpgradeProperty, tileIndex))
            {
                return;
            }

            ApplyExternalPropertyUpgrade(tileIndex);
        }

        public void RequestMortgageProperty(int tileIndex)
        {
            MortgageProperty(tileIndex);
        }

        public void RequestUnmortgageProperty(int tileIndex)
        {
            UnmortgageProperty(tileIndex);
        }

        public void RequestSellOrDowngradeProperty(int tileIndex)
        {
            SellProperty(tileIndex);
        }

        private void MortgageProperty(int tileIndex)
        {
            if (TrySendExternalCommand(ExternalTurnAction.MortgageProperty, tileIndex))
            {
                return;
            }

            ApplyExternalMortgageProperty(tileIndex);
        }

        public bool ApplyExternalMortgageProperty(int tileIndex)
        {
            AssetLiquidationResult result = _lobby.Session.TryMortgageProperty(tileIndex);
            if (result != AssetLiquidationResult.Success)
            {
                _boardPreview.SetStatusText(GameDialogCatalog.Format(
                    GameDialogKeys.MortgageFailed,
                    ("reason", result)));
                _debtResolutionView?.Refresh();
                return false;
            }

            _boardPreview.SetTileMortgaged(tileIndex, true);
            string tileName = _boardPreview.GetTileDisplayName(tileIndex);
            PlayerState actingPlayer = _lobby.Session.State.Players[_lobby.Session.State.Turn.CurrentPlayerIndex];
            _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                GameDialogKeys.ReportPropertyMortgaged,
                ("player", actingPlayer.DisplayName),
                ("property", tileName)));
            _lobby.RefreshMatchHud();
            FinishAssetAction(GameDialogCatalog.Get(GameDialogKeys.ActionPropertyMortgaged));
            return true;
        }

        private void UnmortgageProperty(int tileIndex)
        {
            if (TrySendExternalCommand(ExternalTurnAction.UnmortgageProperty, tileIndex))
            {
                return;
            }

            ApplyExternalUnmortgageProperty(tileIndex);
        }

        public bool ApplyExternalUnmortgageProperty(int tileIndex)
        {
            int unmortgageCost = _lobby.Session.TryGetPropertyAt(tileIndex, out PropertyState prop)
                ? prop.UnmortgageCost
                : 0;
            AssetLiquidationResult result = _lobby.Session.TryUnmortgageProperty(tileIndex);
            if (result != AssetLiquidationResult.Success)
            {
                _boardPreview.SetStatusText(GameDialogCatalog.Format(
                    GameDialogKeys.UnmortgageFailed,
                    ("reason", result)));
                return false;
            }

            _boardPreview.SetTileMortgaged(tileIndex, false);
            string tileName = _boardPreview.GetTileDisplayName(tileIndex);
            PlayerState actingPlayer = _lobby.Session.State.Players[_lobby.Session.State.Turn.CurrentPlayerIndex];
            _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                GameDialogKeys.ReportPropertyUnmortgaged,
                ("player", actingPlayer.DisplayName),
                ("property", tileName),
                ("amount", $"{unmortgageCost:N0}")));
            _lobby.RefreshMatchHud();
            _boardPreview.SetStatusText(GameDialogCatalog.Get(GameDialogKeys.ActionPropertyUnmortgaged));
            RefreshInteractiveButtonsAfterAssetChange();
            return true;
        }

        private void SellProperty(int tileIndex)
        {
            if (TrySendExternalCommand(ExternalTurnAction.SellProperty, tileIndex))
            {
                return;
            }

            ApplyExternalSellProperty(tileIndex);
        }

        public bool ApplyExternalSellProperty(int tileIndex)
        {
            string tileName = _boardPreview.GetTileDisplayName(tileIndex);
            PlayerState actingPlayer = _lobby.Session.State.Players[_lobby.Session.State.Turn.CurrentPlayerIndex];

            if (_lobby.Session.TryGetPropertyAt(tileIndex, out PropertyState property) && property.UpgradeLevel > 0)
            {
                PropertyDowngradeResult downgradeResult = _lobby.Session.TryDowngradeProperty(tileIndex, out int refund);
                if (downgradeResult != PropertyDowngradeResult.Success)
                {
                    _boardPreview.SetStatusText(GameDialogCatalog.Format(
                        GameDialogKeys.DowngradeFailed,
                        ("reason", downgradeResult)));
                    _debtResolutionView?.Refresh();
                    return false;
                }

                _boardPreview.SetTileUpgradeLevel(tileIndex, property.UpgradeLevel);
                _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                    GameDialogKeys.ReportBuildingSold,
                    ("player", actingPlayer.DisplayName),
                    ("property", tileName),
                    ("amount", $"{refund:N0}")));
                _lobby.RefreshMatchHud();
                FinishAssetAction(GameDialogCatalog.Format(
                    GameDialogKeys.ActionBuildingSold,
                    ("amount", $"{refund:N0}")));
                return true;
            }

            AssetLiquidationResult result = _lobby.Session.TrySellPropertyToBank(tileIndex);
            if (result != AssetLiquidationResult.Success)
            {
                _boardPreview.SetStatusText(GameDialogCatalog.Format(
                    GameDialogKeys.SaleFailed,
                    ("reason", result)));
                _debtResolutionView?.Refresh();
                return false;
            }

            _boardPreview.ClearTileOwner(tileIndex);
            _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                GameDialogKeys.ReportPropertySold,
                ("player", actingPlayer.DisplayName),
                ("property", tileName)));
            _lobby.RefreshMatchHud();
            FinishAssetAction(GameDialogCatalog.Get(GameDialogKeys.ActionPropertySoldToBank));
            return true;
        }

        private void FinishAssetAction(string actionMessage)
        {
            if (_lobby.Session?.State?.Turn?.Phase == TurnPhase.DebtResolution)
            {
                TryFinishDebtAfterAssetAction(actionMessage);
                return;
            }

            _boardPreview.SetStatusText(actionMessage);
            RefreshInteractiveButtonsAfterAssetChange();
        }

        private void RefreshInteractiveButtonsAfterAssetChange()
        {
            TurnState turn = _lobby?.Session?.State?.Turn;
            if (turn == null)
            {
                return;
            }

            if (turn.Phase == TurnPhase.AwaitingRoll)
            {
                RefreshAwaitingRoll();
            }
            else if (turn.Phase == TurnPhase.AwaitingPropertyDecision && _pendingOffer != null)
            {
                int buyerCash = _lobby.Session.State.Players[_pendingOffer.PlayerIndex].Cash;
                bool canAfford = buyerCash >= _pendingOffer.PurchasePrice;
                _primaryButtonLabel.text = canAfford ? $"BUY ${_pendingOffer.PurchasePrice:N0}" : "CAN'T AFFORD";
                _primaryButton.interactable = canAfford && (_externalCommandHandler == null || _externalInputAllowed);
                EnforceBotButtonLock();
            }
            else if (turn.Phase == TurnPhase.AwaitingTurnEnd && _pendingUpgradeTileIndex >= 0 &&
                     _lobby.Session.TryGetPropertyAt(_pendingUpgradeTileIndex, out PropertyState upgradeProp))
            {
                if (_lobby.Session.CanUpgradeProperty(_pendingUpgradeTileIndex, out _))
                {
                    _primaryButtonLabel.text = $"UPGRADE ${upgradeProp.UpgradeCost:N0}";
                    _primaryButton.interactable = _externalCommandHandler == null || _externalInputAllowed;
                }
                else
                {
                    _pendingUpgradeTileIndex = -1;
                    SetDecisionMode(false);
                    _primaryButtonLabel.text = "END ROUND";
                    _primaryButton.interactable = _externalCommandHandler == null || _externalInputAllowed;
                }

                EnforceBotButtonLock();
            }
        }

        private void TryFinishDebtAfterAssetAction(string actionMessage)
        {
            RentPaymentResult paymentResult = _lobby.Session.TryPayCurrentDebt();
            if (paymentResult == RentPaymentResult.Success)
            {
                _lobby.RefreshMatchHud();
                PresentRentPayment(_lobby.Session.State.Turn.RentPayment, string.Empty);
                return;
            }

            _resultLabel.text = actionMessage;
            _boardPreview.SetStatusText(GameDialogCatalog.Format(
                GameDialogKeys.MoreCashNeeded,
                ("action", actionMessage)));
            _debtResolutionView?.Refresh();
        }

        private void DeclareBankruptcy()
        {
            if (TrySendExternalCommand(ExternalTurnAction.DeclareBankruptcy))
            {
                return;
            }

            ApplyExternalBankruptcy();
        }

        public bool ApplyExternalBankruptcy()
        {
            return _lobby.Session?.TryDeclareCurrentPlayerBankruptcy() == true;
        }

        private void HandlePlayerEliminated(int playerIndex, EliminationReason reason)
        {
            for (int tileIndex = 0; tileIndex < _boardPreview.TileCount; tileIndex++)
            {
                if (_lobby.Session.TryGetPropertyAt(tileIndex, out PropertyState prop) && !prop.IsOwned)
                {
                    _boardPreview.ClearTileOwner(tileIndex);
                }
            }

            _lobby.HidePlayerToken(playerIndex);
            _lobby.RefreshMatchHud();
            _debtResolutionView?.Hide();
            SetDecisionMode(false);

            if (_lobby.Session.State.Phase == MatchPhase.Finished)
            {
                HandleMatchEnded(_lobby.Session.GetMatchResult());
                return;
            }

            string reasonText = GameDialogCatalog.Get(reason switch
            {
                EliminationReason.DebtTimeout => GameDialogKeys.ReasonDebtTimeout,
                EliminationReason.InactivityTimeout => GameDialogKeys.ReasonInactivityTimeout,
                EliminationReason.DisconnectTimeout => GameDialogKeys.ReasonDisconnectTimeout,
                _ => GameDialogKeys.ReasonBankruptcy
            });

            PlayerState player = _lobby.Session.State.Players[playerIndex];
            _boardPreview.SetStatusText(GameDialogCatalog.Format(
                GameDialogKeys.PlayerEliminated,
                ("player", player.DisplayName),
                ("reason", reasonText)));
            _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                GameDialogKeys.ReportPlayerEliminated,
                ("player", player.DisplayName),
                ("reason", reasonText)));

            if (!IsBusy)
            {
                RefreshAwaitingRoll();
            }
        }

        private void HandleBoardTileClicked(int tileIndex)
        {
            if (_lobby?.Session == null || _lobby.Session.State.Phase != MatchPhase.InProgress)
            {
                return;
            }

            if ((_tradeDialogView != null && _tradeDialogView.IsModalOpen) ||
                (_auctionDialogView != null && _auctionDialogView.IsOpen) ||
                (_lobby != null && _lobby.IsAnySettingsModalOpen))
            {
                return;
            }

            _propertyDetailDialogView?.Open(tileIndex);
        }

        private void StyleControls()
        {
            _singleButtonWidth = 264f;
            _decisionButtonWidth = 127f;
            _decisionButtonGap = 10f;

            Transform controlsTransform = _primaryButton != null ? _primaryButton.transform.parent : null;
            if (controlsTransform is RectTransform controlsRect)
            {
                controlsRect.anchorMin = new Vector2(0.5f, 0f);
                controlsRect.anchorMax = new Vector2(0.5f, 0f);
                controlsRect.pivot = new Vector2(0.5f, 0f);
                controlsRect.anchoredPosition = new Vector2(0f, 12f);
                controlsRect.sizeDelta = new Vector2(298f, 234f);

                Image controlsImage = controlsTransform.GetComponent<Image>();
                if (controlsImage == null)
                {
                    controlsImage = controlsTransform.gameObject.AddComponent<Image>();
                    controlsImage.raycastTarget = false;
                }

                RopolyUiTheme.ApplyCard(controlsImage, RopolyUiTheme.SubPanelBackground);
            }

            if (_turnLabel != null && _turnLabel.transform is RectTransform turnRect)
            {
                turnRect.anchorMin = new Vector2(0.5f, 1f);
                turnRect.anchorMax = new Vector2(0.5f, 1f);
                turnRect.pivot = new Vector2(0.5f, 0.5f);
                turnRect.anchoredPosition = new Vector2(0f, -20f);
                turnRect.sizeDelta = new Vector2(272f, 24f);
            }

            if (_resultLabel != null && _resultLabel.transform is RectTransform resultRect)
            {
                resultRect.anchorMin = new Vector2(0.5f, 1f);
                resultRect.anchorMax = new Vector2(0.5f, 1f);
                resultRect.pivot = new Vector2(0.5f, 0.5f);
                resultRect.anchoredPosition = new Vector2(0f, -44f);
                resultRect.sizeDelta = new Vector2(272f, 22f);
            }

            ConfigureActionButtonRect(_primaryButton, 84f);
            ConfigureActionButtonRect(_secondaryButton, 84f);

            RopolyUiTheme.ApplyButton(_primaryButton, RopolyUiTheme.PrimaryActionColor);
            RopolyUiTheme.ApplyButton(_secondaryButton, RopolyUiTheme.SecondaryActionColor);
            SetDecisionMode(_secondaryButton != null && _secondaryButton.gameObject.activeSelf);
        }

        private static void ConfigureActionButtonRect(Button button, float anchoredY)
        {
            if (button != null && button.transform is RectTransform rect)
            {
                rect.anchorMin = new Vector2(0.5f, 0f);
                rect.anchorMax = new Vector2(0.5f, 0f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, anchoredY);
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, 46f);
            }
        }

        private void SetDecisionMode(bool decisionMode)
        {
            if (_secondaryButton == null)
            {
                return;
            }

            bool isPurchaseAction = decisionMode &&
                _primaryButtonLabel != null &&
                (_primaryButtonLabel.text.StartsWith("BUY", StringComparison.OrdinalIgnoreCase) ||
                 _primaryButtonLabel.text.StartsWith("UPGRADE", StringComparison.OrdinalIgnoreCase));

            RopolyUiTheme.ApplyButton(
                _primaryButton,
                isPurchaseAction ? RopolyUiTheme.PositiveActionColor : RopolyUiTheme.PrimaryActionColor);

            RectTransform primaryRect = _primaryButton.transform as RectTransform;
            if (primaryRect != null)
            {
                primaryRect.sizeDelta = new Vector2(
                    decisionMode ? _decisionButtonWidth : _singleButtonWidth,
                    primaryRect.sizeDelta.y);
                primaryRect.anchoredPosition = new Vector2(
                    decisionMode ? -((_decisionButtonWidth + _decisionButtonGap) * 0.5f) : 0f,
                    primaryRect.anchoredPosition.y);
            }

            RectTransform secondaryRect = _secondaryButton.transform as RectTransform;
            if (secondaryRect != null)
            {
                secondaryRect.sizeDelta = new Vector2(
                    _decisionButtonWidth,
                    secondaryRect.sizeDelta.y);
                secondaryRect.anchoredPosition = new Vector2(
                    (_decisionButtonWidth + _decisionButtonGap) * 0.5f,
                    secondaryRect.anchoredPosition.y);
            }

            _secondaryButton.gameObject.SetActive(decisionMode);
        }

        public int GetCurrentLocalPlayerSeat()
        {
            if (_localSeatIndex >= 0)
            {
                return _localSeatIndex;
            }

            if (_lobby?.Session?.State?.Turn != null)
            {
                return _lobby.Session.State.Turn.CurrentPlayerIndex;
            }

            return 0;
        }

        public void SetLocalSeatIndex(int seatIndex)
        {
            _localSeatIndex = seatIndex;
            _auctionDialogView?.SetLocalSeatIndex(seatIndex);
        }

        public void RefreshMatchHud()
        {
            _lobby?.RefreshMatchHud();
        }

        [Serializable]
        private sealed class TradePayloadData
        {
            public string TradeId;
            public int ProposerSeat;
            public int TargetSeat;
            public int OfferedCash;
            public int[] OfferedPropertyTileIndices;
            public int OfferedWaivers;
            public int RequestedCash;
            public int[] RequestedPropertyTileIndices;
            public int RequestedWaivers;
        }

        private void HandleTradeProposedByLocal(TradeOffer offer)
        {
            if (_externalCommandHandler != null)
            {
                var data = new TradePayloadData
                {
                    TradeId = offer.TradeId,
                    ProposerSeat = offer.ProposerPlayerIndex,
                    TargetSeat = offer.TargetPlayerIndex,
                    OfferedCash = offer.OfferedCash,
                    OfferedPropertyTileIndices = offer.OfferedPropertyTileIndices != null
                        ? offer.OfferedPropertyTileIndices.ToArray()
                        : Array.Empty<int>(),
                    OfferedWaivers = offer.OfferedWaivers,
                    RequestedCash = offer.RequestedCash,
                    RequestedPropertyTileIndices = offer.RequestedPropertyTileIndices != null
                        ? offer.RequestedPropertyTileIndices.ToArray()
                        : Array.Empty<int>(),
                    RequestedWaivers = offer.RequestedWaivers
                };
                string json = JsonUtility.ToJson(data);
                TrySendExternalCommand(ExternalTurnAction.ProposeTrade, -1, json);
            }
            else
            {
                ApplyExternalProposeTrade(offer);
            }
        }

        private void HandleTradeAcceptedByLocal(int playerIndex)
        {
            if (_externalCommandHandler != null)
            {
                TrySendExternalCommand(ExternalTurnAction.AcceptTrade, playerIndex);
            }
            else
            {
                ApplyExternalAcceptTrade(playerIndex);
            }
        }

        private void HandleTradeRejectedByLocal(int playerIndex)
        {
            if (_externalCommandHandler != null)
            {
                TrySendExternalCommand(ExternalTurnAction.RejectTrade, playerIndex);
            }
            else
            {
                ApplyExternalRejectTrade(playerIndex);
            }
        }

        private void HandleTradeCancelledByLocal(int playerIndex)
        {
            if (_externalCommandHandler != null)
            {
                TrySendExternalCommand(ExternalTurnAction.CancelTrade, playerIndex);
            }
            else
            {
                ApplyExternalCancelTrade(playerIndex);
            }
        }

        public bool ApplyExternalProposeTrade(TradeOffer offer)
        {
            if (_lobby?.Session == null || offer == null)
            {
                return false;
            }

            return _lobby.Session.TryProposeTrade(offer, out _);
        }

        public bool ApplyExternalAcceptTrade(int playerIndex)
        {
            if (_lobby?.Session == null)
            {
                return false;
            }

            TradeOffer active = _lobby.Session.ActiveTradeOffer;
            bool success = _lobby.Session.TryAcceptActiveTrade(playerIndex, out _);
            if (success && active != null)
            {
                RefreshBoardPropertyOwnersAfterTrade(active);
                _lobby.RefreshMatchHud();
            }

            return success;
        }

        public bool ApplyExternalRejectTrade(int playerIndex)
        {
            if (_lobby?.Session == null)
            {
                return false;
            }

            return _lobby.Session.TryRejectActiveTrade(playerIndex, out _);
        }

        public bool ApplyExternalCancelTrade(int playerIndex)
        {
            if (_lobby?.Session == null)
            {
                return false;
            }

            return _lobby.Session.TryCancelActiveTrade(playerIndex, out _);
        }

        private void RefreshBoardPropertyOwnersAfterTrade(TradeOffer offer)
        {
            var targetCreature = _lobby.GetPlayerCreature(offer.TargetPlayerIndex);
            if (targetCreature != null && offer.OfferedPropertyTileIndices != null)
            {
                foreach (int tile in offer.OfferedPropertyTileIndices)
                {
                    _boardPreview.SetTileOwnerColor(tile, targetCreature.BodyColor);
                }
            }

            var proposerCreature = _lobby.GetPlayerCreature(offer.ProposerPlayerIndex);
            if (proposerCreature != null && offer.RequestedPropertyTileIndices != null)
            {
                foreach (int tile in offer.RequestedPropertyTileIndices)
                {
                    _boardPreview.SetTileOwnerColor(tile, proposerCreature.BodyColor);
                }
            }
        }

        private void HandleMatchEnded(MatchResult result)
        {
            if (result == null)
            {
                return;
            }

            _turnLabel.text = "MATCH COMPLETE";
            _resultLabel.text = $"{result.WinnerDisplayName} WINS";
            _primaryButtonLabel.text = "GAME OVER";
            _primaryButton.interactable = false;
            _secondaryButton.gameObject.SetActive(false);
            _boardPreview.SetStatusText(GameDialogCatalog.Format(
                GameDialogKeys.MatchWinner,
                ("winner", result.WinnerDisplayName)));
            _boardPreview.AddRoundReport(GameDialogCatalog.Format(
                GameDialogKeys.ReportMatchWinner,
                ("winner", result.WinnerDisplayName)));
            _tradeDialogView?.CloseAllModals();
            _debtResolutionView?.Hide();
            _auctionDialogView?.Close();
            _matchResultsView?.Show(result);
        }

        private void HandleAuctionBidByLocal(int bidderSeat, int amount)
        {
            if (_externalCommandHandler != null)
            {
                TrySendExternalCommand(ExternalTurnAction.PlaceAuctionBid, amount);
            }
            else
            {
                _lobby.Session.TryPlaceAuctionBid(bidderSeat, amount);
            }
        }

        private void HandleAuctionPassByLocal(int playerSeat)
        {
            if (_externalCommandHandler != null)
            {
                TrySendExternalCommand(ExternalTurnAction.PassAuction, playerSeat);
            }
            else
            {
                _lobby.Session.TryPassAuction(playerSeat);
            }
        }

        public bool ApplyExternalAuctionBid(int bidderSeat, int amount)
        {
            if (_lobby?.Session == null)
            {
                return false;
            }

            _lobby.Session.ApplyAuthoritativeAuctionBid(bidderSeat, amount);
            return true;
        }

        public bool ApplyExternalAuctionPass(int playerSeat)
        {
            if (_lobby?.Session == null)
            {
                return false;
            }

            _lobby.Session.ApplyAuthoritativeAuctionPass(playerSeat);
            return true;
        }

        public bool ApplyExternalAuctionCompleted(int winnerSeat, int winningBid)
        {
            if (_lobby?.Session == null)
            {
                return false;
            }

            _lobby.Session.ApplyAuthoritativeAuctionCompleted(winnerSeat, winningBid);
            _lobby.RefreshMatchHud();
            return true;
        }

        private void HandleRematchAction()
        {
            if (_externalCommandHandler != null)
            {
                TrySendExternalCommand(ExternalTurnAction.RequestRematch);
            }
            else
            {
                _matchResultsView?.Hide();
                _lobby.Rematch();
            }
        }

        private void HandleReturnToLobbyAction()
        {
            if (_externalCommandHandler != null)
            {
                TrySendExternalCommand(ExternalTurnAction.ReturnToLobby);
            }
            else
            {
                _matchResultsView?.Hide();
                _lobby.ReturnToLobby();
            }
        }

        private void HandleReturnToMainMenuAction()
        {
            _matchResultsView?.Hide();
            UnityEngine.SceneManagement.SceneManager.LoadScene(AppSceneNames.MainMenu);
        }

        public void ApplyExternalRematch()
        {
            _matchResultsView?.Hide();
            _lobby.Rematch();
        }

        public void ApplyExternalReturnToLobby()
        {
            _matchResultsView?.Hide();
            _lobby.ReturnToLobby();
        }

        private Vector3 GetHomePosition(bool first)
        {
            float offset = _settings.DieSeparation * 0.5f;
            return _settings.BoardCenter + (Vector3.right * (first ? -offset : offset));
        }
    }
}
