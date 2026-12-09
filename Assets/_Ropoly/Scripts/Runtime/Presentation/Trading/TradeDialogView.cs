using System;
using System.Collections.Generic;
using System.Linq;
using Ropoly.Core.Board;
using Ropoly.Core.Match;
using Ropoly.Core.Trading;
using Ropoly.Infrastructure.Content.Players;
using Ropoly.Presentation.Board;
using Ropoly.Presentation.Dice;
using Ropoly.Presentation.Lobby;
using Ropoly.Presentation.Localization;
using Ropoly.Presentation.Players;
using Ropoly.Presentation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ropoly.Presentation.Trading
{
    [DisallowMultipleComponent]
    public sealed class TradeDialogView : MonoBehaviour
    {
        private static readonly Color BackdropColor = new(0.032f, 0.018f, 0.075f, 0.90f);
        private static readonly Color PanelColor = new(0.082f, 0.052f, 0.165f, 0.95f);
        private static readonly Color CardColor = new(0.128f, 0.088f, 0.248f, 0.96f);
        private static readonly Color CardSelectedColor = new(0.218f, 0.152f, 0.405f, 1f);
        private static readonly Color PurpleColor = new(0.427f, 0.231f, 0.878f, 1f);
        private static readonly Color MintColor = new(0.360f, 0.895f, 0.835f, 1f);
        private static readonly Color CoralColor = new(0.784f, 0.137f, 0.282f, 1f);
        private static readonly Color GreenColor = new(0.071f, 0.561f, 0.580f, 1f);

        private LocalMatchSession _session;
        private LocalLobbyController _lobby;
        private BoardPreviewController _boardPreview;
        private DiceController _diceController;
        private TMP_FontAsset _font;

        private GameObject _overlay;
        private GameObject _proposalPanel;
        private GameObject _incomingPanel;
        private GameObject _waitingPanel;

        // Proposal state
        private int _proposerSeat;
        private int _targetSeat = -1;
        private int _offeredCash;
        private int _requestedCash;
        private int _offeredWaivers;
        private int _requestedWaivers;
        private readonly HashSet<int> _offeredProperties = new();
        private readonly HashSet<int> _requestedProperties = new();

        // UI references - Proposal
        private Transform _targetButtonsContainer;
        private TMP_Text _offeredHeaderText;
        private TMP_Text _requestedHeaderText;
        private AvatarSlot _proposerAvatar;
        private AvatarSlot _targetAvatar;
        private TMP_Text _offeredCashText;
        private TMP_Text _requestedCashText;
        private TMP_Text _offeredWaiversText;
        private TMP_Text _requestedWaiversText;
        private Transform _offeredPropertiesContainer;
        private Transform _requestedPropertiesContainer;
        private TMP_Text _validationText;
        private Button _proposeButton;

        // UI references - Incoming
        private TMP_Text _incomingHeadingText;
        private AvatarSlot _incomingProposerAvatar;
        private AvatarSlot _incomingTargetAvatar;
        private TMP_Text _incomingOfferedSummary;
        private TMP_Text _incomingRequestedSummary;
        private Button _acceptButton;
        private Button _rejectButton;
        private Button _counterButton;

        // UI references - Waiting
        private TMP_Text _waitingText;
        private Button _cancelButton;

        // HUD Trade Button
        private Button _hudTradeButton;
        private TMP_Text _hudTradeButtonLabel;

        // Action dispatchers
        private Action<TradeOffer> _onProposeAction;
        private Action<int> _onAcceptAction;
        private Action<int> _onRejectAction;
        private Action<int> _onCancelAction;

        public static TradeDialogView Install(
            LocalLobbyController lobby,
            DiceController diceController,
            BoardPreviewController boardPreview,
            Action<TradeOffer> onPropose,
            Action<int> onAccept,
            Action<int> onReject,
            Action<int> onCancel)
        {
            if (lobby == null || diceController == null)
            {
                return null;
            }

            Canvas canvas = diceController.PrimaryButton != null
                ? diceController.PrimaryButton.GetComponentInParent<Canvas>()
                : UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                return null;
            }

            var dialogObj = new GameObject("TradeDialogView", typeof(RectTransform));
            dialogObj.transform.SetParent(canvas.transform, false);
            var rect = dialogObj.GetComponent<RectTransform>();
            if (rect != null)
            {
                Stretch(rect);
            }

            var view = dialogObj.AddComponent<TradeDialogView>();
            view.Initialize(lobby, diceController, boardPreview, onPropose, onAccept, onReject, onCancel);
            return view;
        }

        private void Initialize(
            LocalLobbyController lobby,
            DiceController diceController,
            BoardPreviewController boardPreview,
            Action<TradeOffer> onPropose,
            Action<int> onAccept,
            Action<int> onReject,
            Action<int> onCancel)
        {
            _lobby = lobby;
            _diceController = diceController;
            _boardPreview = boardPreview;
            _session = lobby.Session;
            _onProposeAction = onPropose;
            _onAcceptAction = onAccept;
            _onRejectAction = onReject;
            _onCancelAction = onCancel;
            _font = diceController.PrimaryButton.GetComponentInChildren<TMP_Text>(true)?.font;

            BuildHudButton();
            BuildModals();

            if (_session != null)
            {
                SubscribeSessionEvents(_session);
            }

            _lobby.MatchStarted += HandleMatchStarted;
            RefreshHudButton();
        }

        private void OnDestroy()
        {
            if (_lobby != null)
            {
                _lobby.MatchStarted -= HandleMatchStarted;
            }

            if (_session != null)
            {
                UnsubscribeSessionEvents(_session);
            }
        }

        private void HandleMatchStarted(LocalMatchSession session)
        {
            if (_session != null)
            {
                UnsubscribeSessionEvents(_session);
            }

            _session = session;
            if (_session != null)
            {
                SubscribeSessionEvents(_session);
            }

            CloseAllModals();
            RefreshHudButton();
        }

        private void SubscribeSessionEvents(LocalMatchSession session)
        {
            session.TradeProposed += HandleTradeProposed;
            session.TradeCompleted += HandleTradeCompleted;
            session.TradeRejected += HandleTradeRejected;
            session.TradeCancelled += HandleTradeCancelled;
            session.PlayerEliminated += HandlePlayerEliminated;
        }

        private void UnsubscribeSessionEvents(LocalMatchSession session)
        {
            session.TradeProposed -= HandleTradeProposed;
            session.TradeCompleted -= HandleTradeCompleted;
            session.TradeRejected -= HandleTradeRejected;
            session.TradeCancelled -= HandleTradeCancelled;
            session.PlayerEliminated -= HandlePlayerEliminated;
        }

        public bool IsModalOpen => _overlay != null && _overlay.activeSelf;

        private void BuildHudButton()
        {
            Transform parent = _diceController.PrimaryButton != null
                ? _diceController.PrimaryButton.transform.parent
                : transform;
            _hudTradeButton = CreateButton("TradeButton", parent, "TRADE",
                new Vector2(0f, 34f), new Vector2(264f, 40f), RopolyUiTheme.TradeActionColor, 15f, out _hudTradeButtonLabel);
            if (_hudTradeButton.transform is RectTransform tradeRect)
            {
                tradeRect.anchorMin = new Vector2(0.5f, 0f);
                tradeRect.anchorMax = new Vector2(0.5f, 0f);
                tradeRect.pivot = new Vector2(0.5f, 0.5f);
                tradeRect.anchoredPosition = new Vector2(0f, 34f);
                tradeRect.sizeDelta = new Vector2(264f, 40f);
            }

            RopolyUiTheme.ApplyButton(_hudTradeButton, RopolyUiTheme.TradeActionColor);
            _hudTradeButton.onClick.AddListener(OnHudTradeClicked);
            _hudTradeButton.gameObject.SetActive(true);
        }

        private void BuildModals()
        {
            _overlay = CreatePanel("TradeOverlay", transform, BackdropColor);
            Stretch(_overlay.GetComponent<RectTransform>());
            _overlay.transform.SetAsLastSibling();

            GameObject shell = CreatePanel("TradeShell", _overlay.transform, RopolyUiTheme.PanelBackground);
            SetRect(shell.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 680f));
            RopolyUiTheme.ApplyPanel(shell.GetComponent<Image>(), RopolyUiTheme.PanelBackground);

            BuildProposalPanel(shell.transform);
            BuildIncomingPanel(shell.transform);
            BuildWaitingPanel(shell.transform);

            _overlay.SetActive(false);
        }

        private void BuildProposalPanel(Transform parent)
        {
            _proposalPanel = CreatePanel("ProposalPanel", parent, Color.clear);
            Stretch(_proposalPanel.GetComponent<RectTransform>());

            CreateText("Title", _proposalPanel.transform, "PROPOSE A DEAL", 28f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(0f, 298f), new Vector2(540f, 40f), Color.white);

            Button closeButton = CreateButton("CloseButton", _proposalPanel.transform, "CANCEL",
                new Vector2(-396f, 298f), new Vector2(108f, 36f), RopolyUiTheme.SecondaryActionColor, 14f, out _);
            closeButton.onClick.AddListener(CloseAllModals);

            // Target selector row
            CreateText("TargetLabel", _proposalPanel.transform, "TRADE WITH:", 14.5f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(-366f, 246f), new Vector2(148f, 30f), MintColor);
            GameObject targetContainer = CreatePanel("TargetButtons", _proposalPanel.transform, Color.clear);
            SetRect(targetContainer.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                new Vector2(82f, 246f), new Vector2(700f, 38f));
            _targetButtonsContainer = targetContainer.transform;

            // Two columns: Left (Offer), Right (Receive)
            BuildOfferColumn(_proposalPanel.transform, isOffered: true, xPos: -228f);
            BuildOfferColumn(_proposalPanel.transform, isOffered: false, xPos: 228f);

            // Bottom bar
            _validationText = CreateText("Validation", _proposalPanel.transform, "SELECT ITEMS TO TRADE", 14f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(0f, -264f), new Vector2(760f, 26f), MintColor);

            _proposeButton = CreateButton("ProposeButton", _proposalPanel.transform, "SEND OFFER",
                new Vector2(0f, -304f), new Vector2(250f, 44f), GreenColor, 17f, out _);
            _proposeButton.onClick.AddListener(SubmitProposal);
        }

        private void BuildOfferColumn(Transform parent, bool isOffered, float xPos)
        {
            string prefix = isOffered ? "Offer" : "Request";
            string title = isOffered ? "YOU GIVE" : "YOU RECEIVE";
            Color titleColor = isOffered ? CoralColor : MintColor;

            GameObject col = CreatePanel($"{prefix}Col", parent, CardColor);
            SetRect(col.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                new Vector2(xPos, -14f), new Vector2(436f, 452f));

            AvatarSlot headerAvatar = CreateCreatureAvatar($"{prefix}Avatar", col.transform, new Vector2(-156f, 194f), 34f);
            TMP_Text headerTitle = CreateText($"{prefix}Title", col.transform, title, 18.5f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(28f, 196f), new Vector2(320f, 30f), titleColor);
            if (isOffered)
            {
                _proposerAvatar = headerAvatar;
                _offeredHeaderText = headerTitle;
            }
            else
            {
                _targetAvatar = headerAvatar;
                _requestedHeaderText = headerTitle;
            }

            // Cash row
            CreateText($"{prefix}CashLabel", col.transform, "CASH:", 14f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(-166f, 152f), new Vector2(68f, 28f), Color.white);

            TMP_Text cashText = CreateText($"{prefix}CashVal", col.transform, "$0", 17f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(24f, 152f), new Vector2(76f, 28f), MintColor);
            if (isOffered) _offeredCashText = cashText;
            else _requestedCashText = cashText;

            Button minus50 = CreateButton($"{prefix}Minus50", col.transform, "-50", new Vector2(-94f, 152f), new Vector2(46f, 30f), PurpleColor, 12.5f, out _);
            Button minus10 = CreateButton($"{prefix}Minus10", col.transform, "-10", new Vector2(-44f, 152f), new Vector2(46f, 30f), PurpleColor, 12.5f, out _);
            Button plus10 = CreateButton($"{prefix}Plus10", col.transform, "+10", new Vector2(94f, 152f), new Vector2(46f, 30f), PurpleColor, 12.5f, out _);
            Button plus50 = CreateButton($"{prefix}Plus50", col.transform, "+50", new Vector2(144f, 152f), new Vector2(46f, 30f), PurpleColor, 12.5f, out _);

            minus50.onClick.AddListener(() => AdjustCash(isOffered, -50));
            minus10.onClick.AddListener(() => AdjustCash(isOffered, -10));
            plus10.onClick.AddListener(() => AdjustCash(isOffered, 10));
            plus50.onClick.AddListener(() => AdjustCash(isOffered, 50));

            // Waivers row
            CreateText($"{prefix}WaiverLabel", col.transform, "WAIVERS:", 14f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(-154f, 112f), new Vector2(92f, 26f), Color.white);
            TMP_Text waiverText = CreateText($"{prefix}WaiverVal", col.transform, "0", 16f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(24f, 112f), new Vector2(76f, 26f), MintColor);
            if (isOffered) _offeredWaiversText = waiverText;
            else _requestedWaiversText = waiverText;

            Button minusW = CreateButton($"{prefix}MinusW", col.transform, "-", new Vector2(-44f, 112f), new Vector2(46f, 28f), PurpleColor, 15f, out _);
            Button plusW = CreateButton($"{prefix}PlusW", col.transform, "+", new Vector2(94f, 112f), new Vector2(46f, 28f), PurpleColor, 15f, out _);
            minusW.onClick.AddListener(() => AdjustWaivers(isOffered, -1));
            plusW.onClick.AddListener(() => AdjustWaivers(isOffered, 1));

            // Properties label & container (kept strictly centered inside the 436px column)
            CreateText($"{prefix}PropLabel", col.transform, "PROPERTIES (CLICK TO SELECT)", 12.5f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(0f, 72f), new Vector2(400f, 22f), new Color(0.76f, 0.72f, 0.86f));

            GameObject propContainer = CreatePanel($"{prefix}Props", col.transform, RopolyUiTheme.SubPanelBackground);
            SetRect(propContainer.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -80f), new Vector2(404f, 266f));

            if (isOffered) _offeredPropertiesContainer = propContainer.transform;
            else _requestedPropertiesContainer = propContainer.transform;
        }

        private void BuildIncomingPanel(Transform parent)
        {
            _incomingPanel = CreatePanel("IncomingPanel", parent, Color.clear);
            Stretch(_incomingPanel.GetComponent<RectTransform>());

            _incomingHeadingText = CreateText("IncomingTitle", _incomingPanel.transform, "INCOMING TRADE OFFER", 30f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(0f, 280f), new Vector2(760f, 44f), MintColor);

            GameObject offerBox = CreatePanel("TheyOfferBox", _incomingPanel.transform, CardColor);
            SetRect(offerBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(-224f, 16f), new Vector2(412f, 430f));
            _incomingProposerAvatar = CreateCreatureAvatar("TheyOfferAvatar", offerBox.transform, new Vector2(-152f, 188f), 32f);
            CreateText("TheyOfferTitle", offerBox.transform, "THEY OFFER YOU:", 18f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(24f, 188f), new Vector2(300f, 30f), GreenColor);
            _incomingOfferedSummary = CreateText("TheyOfferSummary", offerBox.transform, "", 16f, FontStyles.Normal,
                TextAlignmentOptions.TopLeft, new Vector2(0f, -20f), new Vector2(360f, 360f), Color.white);

            GameObject requestBox = CreatePanel("TheyWantBox", _incomingPanel.transform, CardColor);
            SetRect(requestBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(224f, 16f), new Vector2(412f, 430f));
            _incomingTargetAvatar = CreateCreatureAvatar("TheyWantAvatar", requestBox.transform, new Vector2(-152f, 188f), 32f);
            CreateText("TheyWantTitle", requestBox.transform, "THEY REQUEST FROM YOU:", 18f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(24f, 188f), new Vector2(300f, 30f), CoralColor);
            _incomingRequestedSummary = CreateText("TheyWantSummary", requestBox.transform, "", 16f, FontStyles.Normal,
                TextAlignmentOptions.TopLeft, new Vector2(0f, -20f), new Vector2(360f, 360f), Color.white);

            _acceptButton = CreateButton("AcceptBtn", _incomingPanel.transform, "ACCEPT DEAL",
                new Vector2(-250f, -274f), new Vector2(220f, 48f), GreenColor, 17f, out _);
            _acceptButton.onClick.AddListener(AcceptIncomingTrade);

            _counterButton = CreateButton("CounterBtn", _incomingPanel.transform, "COUNTER-OFFER",
                new Vector2(0f, -274f), new Vector2(220f, 48f), PurpleColor, 17f, out _);
            _counterButton.onClick.AddListener(CounterIncomingTrade);

            _rejectButton = CreateButton("RejectBtn", _incomingPanel.transform, "REJECT DEAL",
                new Vector2(250f, -274f), new Vector2(220f, 48f), CoralColor, 17f, out _);
            _rejectButton.onClick.AddListener(RejectIncomingTrade);

            _incomingPanel.SetActive(false);
        }

        private void BuildWaitingPanel(Transform parent)
        {
            _waitingPanel = CreatePanel("WaitingPanel", parent, Color.clear);
            Stretch(_waitingPanel.GetComponent<RectTransform>());

            CreateText("WaitTitle", _waitingPanel.transform, "OFFER SENT", 34f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(0f, 120f), new Vector2(700f, 50f), MintColor);

            _waitingText = CreateText("WaitSub", _waitingPanel.transform, "Waiting for other player to review the offer...", 20f, FontStyles.Normal,
                TextAlignmentOptions.Center, new Vector2(0f, 40f), new Vector2(700f, 60f), Color.white);

            _cancelButton = CreateButton("CancelOfferBtn", _waitingPanel.transform, "CANCEL OFFER",
                new Vector2(0f, -80f), new Vector2(240f, 50f), CoralColor, 18f, out _);
            _cancelButton.onClick.AddListener(CancelActiveTrade);

            _waitingPanel.SetActive(false);
        }

        public void OpenTradeDialog(int currentLocalPlayerSeat, int preferredTargetSeat = -1)
        {
            if (_session == null || _session.State.Phase != MatchPhase.InProgress)
            {
                return;
            }

            // Check if there is an active trade offer
            TradeOffer active = _session.ActiveTradeOffer;
            if (active != null && active.Status == TradeOfferStatus.Pending)
            {
                if (active.TargetPlayerIndex == currentLocalPlayerSeat)
                {
                    ShowIncomingTrade(active);
                    return;
                }

                if (active.ProposerPlayerIndex == currentLocalPlayerSeat)
                {
                    ShowWaitingModal(active);
                    return;
                }
            }

            _proposerSeat = currentLocalPlayerSeat;
            _offeredCash = 0;
            _requestedCash = 0;
            _offeredWaivers = 0;
            _requestedWaivers = 0;
            _offeredProperties.Clear();
            _requestedProperties.Clear();

            _targetSeat = -1;
            if (preferredTargetSeat >= 0 &&
                preferredTargetSeat != _proposerSeat &&
                preferredTargetSeat < _session.State.Players.Count &&
                !_session.State.Players[preferredTargetSeat].IsEliminated)
            {
                _targetSeat = preferredTargetSeat;
            }
            else
            {
                for (int i = 0; i < _session.State.Players.Count; i++)
                {
                    if (i != _proposerSeat && !_session.State.Players[i].IsEliminated)
                    {
                        _targetSeat = i;
                        break;
                    }
                }
            }

            if (_targetSeat < 0)
            {
                _diceController.BoardPreview.SetStatusText(
                    GameDialogCatalog.Get(GameDialogKeys.TradeNoOpponents));
                return;
            }

            ShowProposalModal();
        }

        private void ShowProposalModal()
        {
            _overlay.SetActive(true);
            _proposalPanel.SetActive(true);
            _incomingPanel.SetActive(false);
            _waitingPanel.SetActive(false);

            RefreshTargetButtons();
            RefreshProposalUI();
        }

        private void ShowIncomingTrade(TradeOffer offer)
        {
            _overlay.SetActive(true);
            _proposalPanel.SetActive(false);
            _incomingPanel.SetActive(true);
            _waitingPanel.SetActive(false);

            string proposerName = _session.State.Players[offer.ProposerPlayerIndex].DisplayName;
            _incomingHeadingText.text = $"TRADE OFFER FROM {proposerName.ToUpperInvariant()}";
            BindCreatureAvatar(_incomingProposerAvatar, offer.ProposerPlayerIndex);
            BindCreatureAvatar(_incomingTargetAvatar, offer.TargetPlayerIndex);
            _incomingOfferedSummary.text = BuildAssetListString(offer.OfferedCash, offer.OfferedPropertyTileIndices, offer.OfferedWaivers);
            _incomingRequestedSummary.text = BuildAssetListString(offer.RequestedCash, offer.RequestedPropertyTileIndices, offer.RequestedWaivers);
        }

        private void ShowWaitingModal(TradeOffer offer)
        {
            _overlay.SetActive(true);
            _proposalPanel.SetActive(false);
            _incomingPanel.SetActive(false);
            _waitingPanel.SetActive(true);

            string targetName = _session.State.Players[offer.TargetPlayerIndex].DisplayName;
            _waitingText.text = $"Offer sent to {targetName}.\nWaiting for their response...";
        }

        public void CloseAllModals()
        {
            if (_overlay != null)
            {
                _overlay.SetActive(false);
            }
        }

        private void RefreshTargetButtons()
        {
            foreach (Transform child in _targetButtonsContainer)
            {
                Destroy(child.gameObject);
            }

            float buttonWidth = 190f;
            float gap = 12f;
            int count = 0;
            for (int i = 0; i < _session.State.Players.Count; i++)
            {
                if (i == _proposerSeat || _session.State.Players[i].IsEliminated)
                {
                    continue;
                }

                int seatIndex = i;
                PlayerState player = _session.State.Players[i];
                Color btnColor = (seatIndex == _targetSeat) ? MintColor : CardColor;
                float x = (count * (buttonWidth + gap)) - 246f;
                string displayName = player.IsBot
                    ? $"{player.DisplayName.ToUpperInvariant()} (BOT)"
                    : player.DisplayName.ToUpperInvariant();

                Button btn = CreateButton($"TargetBtn_{seatIndex}", _targetButtonsContainer, displayName,
                    new Vector2(x, 0f), new Vector2(buttonWidth, 38f), btnColor, 12f, out TMP_Text lbl);
                if (lbl.transform is RectTransform lblRect)
                {
                    lblRect.anchoredPosition = new Vector2(14f, 0f);
                    lblRect.sizeDelta = new Vector2(132f, 34f);
                }
                lbl.alignment = TextAlignmentOptions.MidlineLeft;
                if (seatIndex == _targetSeat)
                {
                    lbl.color = Color.black;
                }

                AvatarSlot btnAvatar = CreateCreatureAvatar($"Avatar_{seatIndex}", btn.transform, new Vector2(-70f, -1f), 24f);
                BindCreatureAvatar(btnAvatar, seatIndex);

                btn.onClick.AddListener(() =>
                {
                    _targetSeat = seatIndex;
                    _requestedProperties.Clear();
                    _requestedCash = 0;
                    _requestedWaivers = 0;
                    RefreshTargetButtons();
                    RefreshProposalUI();
                });
                count++;
            }
        }

        private void RefreshProposalUI()
        {
            if (_session == null || _proposerSeat < 0 || _targetSeat < 0)
            {
                return;
            }

            PlayerState proposer = _session.State.Players[_proposerSeat];
            PlayerState target = _session.State.Players[_targetSeat];

            BindCreatureAvatar(_proposerAvatar, _proposerSeat);
            BindCreatureAvatar(_targetAvatar, _targetSeat);
            if (_offeredHeaderText != null)
            {
                _offeredHeaderText.text = $"YOU GIVE  •  {proposer.DisplayName.ToUpperInvariant()}";
            }
            if (_requestedHeaderText != null)
            {
                string botTag = target.IsBot ? " (BOT)" : string.Empty;
                _requestedHeaderText.text = $"YOU RECEIVE  •  {target.DisplayName.ToUpperInvariant()}{botTag}";
            }

            _offeredCash = Mathf.Clamp(_offeredCash, 0, proposer.Cash);
            _requestedCash = Mathf.Clamp(_requestedCash, 0, target.Cash);
            _offeredWaivers = Mathf.Clamp(_offeredWaivers, 0, proposer.HeldDetentionWaivers);
            _requestedWaivers = Mathf.Clamp(_requestedWaivers, 0, target.HeldDetentionWaivers);

            _offeredCashText.text = $"${_offeredCash:N0}";
            _requestedCashText.text = $"${_requestedCash:N0}";
            _offeredWaiversText.text = $"{_offeredWaivers}";
            _requestedWaiversText.text = $"{_requestedWaivers}";

            RebuildPropertyList(_offeredPropertiesContainer, _proposerSeat, _offeredProperties, isOffered: true);
            RebuildPropertyList(_requestedPropertiesContainer, _targetSeat, _requestedProperties, isOffered: false);

            TradeOffer candidate = new TradeOffer(
                null,
                _proposerSeat,
                _targetSeat,
                _offeredCash,
                _offeredProperties.ToList(),
                _offeredWaivers,
                _requestedCash,
                _requestedProperties.ToList(),
                _requestedWaivers);

            bool canPropose = _session.CanProposeTrade(candidate, out TradeOfferResult error);
            _proposeButton.interactable = canPropose;
            _validationText.text = canPropose
                ? "VALID DEAL  •  READY TO PROPOSE"
                : FormatTradeError(error);
            _validationText.color = canPropose ? MintColor : CoralColor;
        }

        private void RebuildPropertyList(Transform container, int playerIndex, HashSet<int> selectedSet, bool isOffered)
        {
            foreach (Transform child in container)
            {
                Destroy(child.gameObject);
            }

            IReadOnlyList<PropertyState> owned = _session.GetPropertiesOwnedBy(playerIndex);
            float startY = 106f;
            float stepY = 36f;
            int rowIndex = 0;

            foreach (PropertyState prop in owned)
            {
                if (prop.UpgradeLevel > 0 ||
                    (!string.IsNullOrEmpty(prop.CountryId) && _session.HasUpgradesInCountrySet(prop.CountryId)))
                {
                    continue; // cannot trade built properties
                }

                int tileIndex = prop.TileIndex;
                bool isSelected = selectedSet.Contains(tileIndex);
                string tileName = _boardPreview != null ? _boardPreview.GetTileDisplayName(tileIndex) : prop.DisplayName;
                string label = isSelected ? $"[+] {tileName.ToUpperInvariant()}" : tileName.ToUpperInvariant();
                if (prop.IsMortgaged) label += " (MORTGAGED)";

                Color btnColor = isSelected ? CardSelectedColor : PanelColor;
                float y = startY - (rowIndex * stepY);
                if (rowIndex >= 7) break; // visible limit per column

                Button btn = CreateButton($"Prop_{tileIndex}", container, label,
                    new Vector2(0f, y), new Vector2(376f, 32f), btnColor, 12.5f, out TMP_Text text);

                Sprite badgeSprite = _boardPreview != null ? _boardPreview.GetTileBadgeSprite(tileIndex) : null;
                if (badgeSprite != null)
                {
                    GameObject badgeFrame = CreatePanel($"FlagFrame_{tileIndex}", btn.transform, new Color(0.05f, 0.03f, 0.10f, 0.92f));
                    RectTransform frameRect = badgeFrame.GetComponent<RectTransform>();
                    frameRect.anchoredPosition = new Vector2(-162f, 0f);
                    frameRect.sizeDelta = new Vector2(30f, 20f);
                    badgeFrame.GetComponent<Image>().raycastTarget = false;

                    GameObject badgeObj = new GameObject($"Flag_{tileIndex}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    badgeObj.transform.SetParent(badgeFrame.transform, false);
                    RectTransform badgeRect = badgeObj.GetComponent<RectTransform>();
                    badgeRect.anchorMin = Vector2.zero;
                    badgeRect.anchorMax = Vector2.one;
                    badgeRect.offsetMin = new Vector2(1.5f, 1.5f);
                    badgeRect.offsetMax = new Vector2(-1.5f, -1.5f);
                    Image badgeImg = badgeObj.GetComponent<Image>();
                    badgeImg.sprite = badgeSprite;
                    badgeImg.preserveAspect = true;
                    badgeImg.raycastTarget = false;

                    if (text.transform is RectTransform textRect)
                    {
                        textRect.anchoredPosition = new Vector2(18f, 0f);
                        textRect.sizeDelta = new Vector2(316f, 30f);
                    }
                    text.alignment = TextAlignmentOptions.MidlineLeft;
                }

                if (isSelected)
                {
                    text.color = MintColor;
                }

                btn.onClick.AddListener(() =>
                {
                    if (selectedSet.Contains(tileIndex)) selectedSet.Remove(tileIndex);
                    else selectedSet.Add(tileIndex);
                    RefreshProposalUI();
                });
                rowIndex++;
            }

            if (rowIndex == 0)
            {
                CreateText("NoProps", container, "NO UNIMPROVED PROPERTIES", 14f, FontStyles.Normal,
                    TextAlignmentOptions.Center, Vector2.zero, new Vector2(360f, 30f), new Color(0.6f, 0.6f, 0.7f));
            }
        }

        private void AdjustCash(bool isOffered, int delta)
        {
            if (isOffered) _offeredCash = Mathf.Max(0, _offeredCash + delta);
            else _requestedCash = Mathf.Max(0, _requestedCash + delta);
            RefreshProposalUI();
        }

        private void AdjustWaivers(bool isOffered, int delta)
        {
            if (isOffered) _offeredWaivers = Mathf.Max(0, _offeredWaivers + delta);
            else _requestedWaivers = Mathf.Max(0, _requestedWaivers + delta);
            RefreshProposalUI();
        }

        private void SubmitProposal()
        {
            TradeOffer offer = new TradeOffer(
                Guid.NewGuid().ToString("N"),
                _proposerSeat,
                _targetSeat,
                _offeredCash,
                _offeredProperties.ToList(),
                _offeredWaivers,
                _requestedCash,
                _requestedProperties.ToList(),
                _requestedWaivers);

            _onProposeAction?.Invoke(offer);
            ShowWaitingModal(offer);
        }

        private void AcceptIncomingTrade()
        {
            TradeOffer active = _session.ActiveTradeOffer;
            if (active != null)
            {
                _onAcceptAction?.Invoke(active.TargetPlayerIndex);
            }

            CloseAllModals();
        }

        private void RejectIncomingTrade()
        {
            TradeOffer active = _session.ActiveTradeOffer;
            if (active != null)
            {
                _onRejectAction?.Invoke(active.TargetPlayerIndex);
            }

            CloseAllModals();
        }

        private void CounterIncomingTrade()
        {
            TradeOffer active = _session.ActiveTradeOffer;
            if (active == null)
            {
                CloseAllModals();
                return;
            }

            TradeOffer counter = active.CreateCounterOffer();
            _onRejectAction?.Invoke(active.TargetPlayerIndex);

            // Open proposal pre-filled with swapped offer
            _proposerSeat = counter.ProposerPlayerIndex;
            _targetSeat = counter.TargetPlayerIndex;
            _offeredCash = counter.OfferedCash;
            _requestedCash = counter.RequestedCash;
            _offeredWaivers = counter.OfferedWaivers;
            _requestedWaivers = counter.RequestedWaivers;
            _offeredProperties.Clear();
            foreach (int t in counter.OfferedPropertyTileIndices) _offeredProperties.Add(t);
            _requestedProperties.Clear();
            foreach (int t in counter.RequestedPropertyTileIndices) _requestedProperties.Add(t);

            ShowProposalModal();
        }

        private void CancelActiveTrade()
        {
            TradeOffer active = _session.ActiveTradeOffer;
            if (active != null)
            {
                _onCancelAction?.Invoke(active.ProposerPlayerIndex);
            }

            CloseAllModals();
        }

        private void OnHudTradeClicked()
        {
            int localSeat = _diceController.GetCurrentLocalPlayerSeat();
            OpenTradeDialog(localSeat);
        }

        public void RefreshHudButton()
        {
            if (_hudTradeButton == null || _session == null)
            {
                return;
            }

            bool inGame = _session.State.Phase == MatchPhase.InProgress;
            _hudTradeButton.gameObject.SetActive(inGame);
        }

        private void HandleTradeProposed(TradeOffer offer)
        {
            int localSeat = _diceController.GetCurrentLocalPlayerSeat();
            if (offer.TargetPlayerIndex == localSeat)
            {
                ShowIncomingTrade(offer);
            }
            else if (offer.ProposerPlayerIndex == localSeat)
            {
                ShowWaitingModal(offer);
            }

            string proposerName = _session.State.Players[offer.ProposerPlayerIndex].DisplayName;
            string targetName = _session.State.Players[offer.TargetPlayerIndex].DisplayName;
            _diceController.BoardPreview.SetStatusText(GameDialogCatalog.Format(
                GameDialogKeys.TradeProposed,
                ("proposer", proposerName),
                ("target", targetName)));
        }

        private void HandleTradeCompleted(TradeOffer offer)
        {
            CloseAllModals();
            _diceController.RefreshMatchHud();
            string proposerName = _session.State.Players[offer.ProposerPlayerIndex].DisplayName;
            string targetName = _session.State.Players[offer.TargetPlayerIndex].DisplayName;
            _diceController.BoardPreview.SetStatusText(GameDialogCatalog.Format(
                GameDialogKeys.TradeCompleted,
                ("proposer", proposerName),
                ("target", targetName)));
            _diceController.BoardPreview.AddRoundReport(GameDialogCatalog.Format(
                GameDialogKeys.ReportTradeCompleted,
                ("proposer", proposerName),
                ("target", targetName)));
        }

        private void HandleTradeRejected(TradeOffer offer)
        {
            CloseAllModals();
            string targetName = _session.State.Players[offer.TargetPlayerIndex].DisplayName;
            _diceController.BoardPreview.SetStatusText(GameDialogCatalog.Format(
                GameDialogKeys.TradeRejected,
                ("target", targetName)));
        }

        private void HandleTradeCancelled(TradeOffer offer)
        {
            CloseAllModals();
            _diceController.BoardPreview.SetStatusText(
                GameDialogCatalog.Get(GameDialogKeys.TradeCancelled));
        }

        private void HandlePlayerEliminated(int playerIndex, EliminationReason reason)
        {
            CloseAllModals();
            RefreshHudButton();
        }

        private string BuildAssetListString(int cash, IReadOnlyList<int> tileIndices, int waivers)
        {
            var lines = new List<string>();
            if (cash > 0)
            {
                lines.Add($"•  Cash:  ${cash:N0}");
            }

            if (waivers > 0)
            {
                lines.Add($"•  Detention Waiver:  {waivers}");
            }

            if (tileIndices != null && tileIndices.Count > 0)
            {
                foreach (int tile in tileIndices)
                {
                    string name = _boardPreview != null ? _boardPreview.GetTileDisplayName(tile) : $"Property {tile}";
                    lines.Add($"•  {name}");
                }
            }

            return lines.Count > 0 ? string.Join("\n\n", lines) : "•  Nothing";
        }

        private static string FormatTradeError(TradeOfferResult error)
        {
            return error switch
            {
                TradeOfferResult.EmptyTrade => "SELECT AT LEAST ONE ASSET TO TRADE",
                TradeOfferResult.InsufficientCash => "INSUFFICIENT CASH",
                TradeOfferResult.InsufficientWaivers => "INSUFFICIENT WAIVERS",
                TradeOfferResult.PropertyNotOwned => "PROPERTY NOT OWNED",
                TradeOfferResult.PropertyHasBuildings => "PROPERTIES WITH BUILDINGS CANNOT BE TRADED",
                TradeOfferResult.PlayerEliminated => "PLAYER IS ELIMINATED",
                TradeOfferResult.TradeAlreadyActive => "ANOTHER TRADE IS ALREADY PENDING",
                _ => "CANNOT PROPOSE TRADE"
            };
        }

        private GameObject CreatePanel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            if (color.a > 0.05f && !name.EndsWith("Overlay", StringComparison.Ordinal))
            {
                RopolyUiTheme.ApplyCard(img, color);
            }
            return go;
        }

        private TMP_Text CreateText(
            string name,
            Transform parent,
            string content,
            float fontSize,
            FontStyles fontStyle,
            TextAlignmentOptions alignment,
            Vector2 anchoredPosition,
            Vector2 size,
            Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            var text = go.GetComponent<TextMeshProUGUI>();
            if (_font != null) text.font = _font;
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = fontStyle;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        private Button CreateButton(
            string name,
            Transform parent,
            string label,
            Vector2 position,
            Vector2 size,
            Color buttonColor,
            float fontSize,
            out TMP_Text labelComponent)
        {
            GameObject go = CreatePanel(name, parent, buttonColor);
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var img = go.GetComponent<Image>();
            var button = go.AddComponent<Button>();
            button.targetGraphic = img;
            labelComponent = CreateText("Label", go.transform, label, fontSize, FontStyles.Bold,
                TextAlignmentOptions.Center, Vector2.zero, size, Color.white);
            RopolyUiTheme.ApplyButton(button, buttonColor, usePill: size.y <= 38f);
            return button;
        }

        private sealed class AvatarSlot
        {
            public GameObject Root;
            public Image Body;
            public Image LeftEye;
            public Image RightEye;
            public CreatureUiAvatar Avatar;
        }

        private AvatarSlot CreateCreatureAvatar(string name, Transform parent, Vector2 position, float size)
        {
            var bodyObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bodyObj.transform.SetParent(parent, false);
            RectTransform bodyRect = bodyObj.GetComponent<RectTransform>();
            SetRect(bodyRect, new Vector2(0.5f, 0.5f), position, new Vector2(size, size));

            Image bodyImg = bodyObj.GetComponent<Image>();
            bodyImg.sprite = CreatureArtwork.BodySprite;
            bodyImg.preserveAspect = true;
            bodyImg.raycastTarget = false;

            Image leftEye = CreateEyeImage("LeftEye", bodyObj.transform, new Vector2(-0.18f * size, 0.08f * size), size * 0.14f);
            Image rightEye = CreateEyeImage("RightEye", bodyObj.transform, new Vector2(0.18f * size, 0.08f * size), size * 0.14f);

            var avatar = bodyObj.AddComponent<CreatureUiAvatar>();
            return new AvatarSlot
            {
                Root = bodyObj,
                Body = bodyImg,
                LeftEye = leftEye,
                RightEye = rightEye,
                Avatar = avatar,
            };
        }

        private static Image CreateEyeImage(string name, Transform parent, Vector2 position, float size)
        {
            var eyeObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            eyeObj.transform.SetParent(parent, false);
            SetRect(eyeObj.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), position, new Vector2(size, size));
            Image eye = eyeObj.GetComponent<Image>();
            eye.sprite = CreatureArtwork.PupilSprite;
            eye.preserveAspect = true;
            eye.raycastTarget = false;
            return eye;
        }

        private void BindCreatureAvatar(AvatarSlot slot, int playerSeat)
        {
            if (slot == null || slot.Root == null)
            {
                return;
            }

            CreatureDefinition creature = _lobby != null ? _lobby.GetPlayerCreature(playerSeat) : null;
            if (creature == null)
            {
                slot.Root.SetActive(false);
                return;
            }

            slot.Root.SetActive(true);
            slot.Body.color = creature.BodyColor;
            if (slot.LeftEye != null) slot.LeftEye.color = creature.PupilColor;
            if (slot.RightEye != null) slot.RightEye.color = creature.PupilColor;

            slot.Avatar.Initialize(slot.Body, new[] { slot.LeftEye, slot.RightEye }, Mathf.Max(0, playerSeat), creature.CreatureId, creature.BodyColor);
            slot.Avatar.ApplyProfile(creature.CreatureId, creature.BodyColor);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetRect(RectTransform rect, Vector2 pivotAndAnchors, Vector2 position, Vector2 size)
        {
            rect.pivot = pivotAndAnchors;
            rect.anchorMin = pivotAndAnchors;
            rect.anchorMax = pivotAndAnchors;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
