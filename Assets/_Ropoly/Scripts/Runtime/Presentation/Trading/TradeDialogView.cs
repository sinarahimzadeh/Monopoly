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
        private static readonly Color BackdropColor = new(0.024f, 0.075f, 0.122f, 0.90f);
        private static readonly Color PanelColor = RopolyUiTheme.PanelBackground;
        private static readonly Color CardColor = RopolyUiTheme.CardBackground;
        private static readonly Color CardSelectedColor = RopolyUiTheme.ActiveCardBackground;
        private static readonly Color PurpleColor = RopolyUiTheme.PrimaryActionColor;
        private static readonly Color MintColor = RopolyUiTheme.MintAccent;
        private static readonly Color CoralColor = RopolyUiTheme.DangerActionColor;
        private static readonly Color GreenColor = RopolyUiTheme.PositiveActionColor;

        private LocalMatchSession _session;
        private LocalLobbyController _lobby;
        private BoardPreviewController _boardPreview;
        private DiceController _diceController;
        private TMP_FontAsset _font;

        private GameObject _overlay;
        private GameObject _selectPartnerShell;
        private Transform _partnerListContainer;
        private GameObject _mainShell;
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
        private bool _suppressSliderCallback;
        private readonly HashSet<int> _offeredProperties = new();
        private readonly HashSet<int> _requestedProperties = new();

        // UI references - Proposal
        private TMP_Text _offeredHeaderText;
        private TMP_Text _requestedHeaderText;
        private TMP_Text _offeredBalanceText;
        private TMP_Text _requestedBalanceText;
        private AvatarSlot _proposerAvatar;
        private AvatarSlot _targetAvatar;
        private Slider _offeredCashSlider;
        private Slider _requestedCashSlider;
        private TMP_Text _offeredCashText;
        private TMP_Text _requestedCashText;
        private GameObject _offeredWaiverRow;
        private GameObject _requestedWaiverRow;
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

            RopolyUiTheme.ApplyButton(_hudTradeButton, RopolyUiTheme.SecondaryActionColor);
            _hudTradeButton.onClick.AddListener(OnHudTradeClicked);
            _hudTradeButton.gameObject.SetActive(true);
        }

        private void BuildModals()
        {
            _overlay = CreatePanel("TradeOverlay", transform, BackdropColor);
            Stretch(_overlay.GetComponent<RectTransform>());
            _overlay.transform.SetAsLastSibling();

            // Click outside closes modal
            GameObject backdropClick = CreatePanel("BackdropClickArea", _overlay.transform, Color.clear);
            Stretch(backdropClick.GetComponent<RectTransform>());
            Button backdropBtn = backdropClick.AddComponent<Button>();
            backdropBtn.targetGraphic = backdropClick.GetComponent<Image>();
            backdropBtn.transition = Selectable.Transition.None;
            backdropBtn.onClick.AddListener(CloseAllModals);

            BuildSelectPartnerShell(_overlay.transform);

            _mainShell = CreatePanel("TradeShell", _overlay.transform, RopolyUiTheme.PanelBackground);
            SetRect(_mainShell.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920f, 650f));
            RopolyUiTheme.ApplyPanel(_mainShell.GetComponent<Image>(), RopolyUiTheme.PanelBackground);

            BuildProposalPanel(_mainShell.transform);
            BuildIncomingPanel(_mainShell.transform);
            BuildWaitingPanel(_mainShell.transform);

            _overlay.SetActive(false);
        }

        private void BuildSelectPartnerShell(Transform parent)
        {
            _selectPartnerShell = CreatePanel("SelectPartnerShell", parent, RopolyUiTheme.PanelBackground);
            SetRect(_selectPartnerShell.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 470f));
            RopolyUiTheme.ApplyPanel(_selectPartnerShell.GetComponent<Image>(), RopolyUiTheme.PanelBackground, addShadow: true);

            CreateText("SelectTitle", _selectPartnerShell.transform, "TRADE WITH", 26f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(0f, 194f), new Vector2(440f, 36f), Color.white);
            CreateText("SelectSub", _selectPartnerShell.transform, "CHOOSE A PLAYER TO PROPOSE A DEAL", 12f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(0f, 166f), new Vector2(440f, 20f), MintColor);

            GameObject listObj = CreatePanel("PartnerList", _selectPartnerShell.transform, Color.clear);
            SetRect(listObj.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(464f, 292f));
            VerticalLayoutGroup vlg = listObj.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            _partnerListContainer = listObj.transform;

            Button cancelBtn = CreateButton("SelectCancelBtn", _selectPartnerShell.transform, "CANCEL",
                new Vector2(0f, -190f), new Vector2(180f, 42f), RopolyUiTheme.SecondaryActionColor, 14f, out _);
            cancelBtn.onClick.AddListener(CloseAllModals);

            _selectPartnerShell.SetActive(false);
        }

        private void BuildProposalPanel(Transform parent)
        {
            _proposalPanel = CreatePanel("ProposalPanel", parent, Color.clear);
            Stretch(_proposalPanel.GetComponent<RectTransform>());

            Button backButton = CreateButton("ChangePartnerButton", _proposalPanel.transform, "CHANGE PLAYER",
                new Vector2(-346f, 286f), new Vector2(168f, 36f), RopolyUiTheme.SecondaryActionColor, 12.5f, out _);
            backButton.onClick.AddListener(() => ShowSelectPartnerModal());

            CreateText("Title", _proposalPanel.transform, "PROPOSE A DEAL", 26f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(0f, 286f), new Vector2(440f, 38f), Color.white);

            Button closeButton = CreateButton("CloseButton", _proposalPanel.transform, "CANCEL",
                new Vector2(376f, 286f), new Vector2(108f, 36f), RopolyUiTheme.SecondaryActionColor, 13.5f, out _);
            closeButton.onClick.AddListener(CloseAllModals);

            // Two columns: Left = Me, Right = Partner
            BuildOfferColumn(_proposalPanel.transform, isOffered: true, xPos: -220f);
            BuildOfferColumn(_proposalPanel.transform, isOffered: false, xPos: 220f);

            // Bottom bar
            _validationText = CreateText("Validation", _proposalPanel.transform, "SELECT ITEMS OR MONEY TO TRADE", 13.5f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(0f, -244f), new Vector2(760f, 24f), MintColor);

            _proposeButton = CreateButton("ProposeButton", _proposalPanel.transform, "SEND OFFER",
                new Vector2(0f, -284f), new Vector2(246f, 44f), GreenColor, 16.5f, out _);
            _proposeButton.onClick.AddListener(SubmitProposal);
        }

        private void BuildOfferColumn(Transform parent, bool isOffered, float xPos)
        {
            string prefix = isOffered ? "Me" : "Partner";
            Color accentColor = isOffered ? MintColor : PurpleColor;

            GameObject col = CreatePanel($"{prefix}Col", parent, CardColor);
            SetRect(col.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                new Vector2(xPos, 10f), new Vector2(420f, 472f));

            AvatarSlot headerAvatar = CreateCreatureAvatar($"{prefix}Avatar", col.transform, new Vector2(-162f, 198f), 40f);
            TMP_Text headerTitle = CreateText($"{prefix}Title", col.transform, isOffered ? "ME" : "PARTNER", 17f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(26f, 206f), new Vector2(320f, 26f), Color.white);
            TMP_Text balanceText = CreateText($"{prefix}Balance", col.transform, "$0 CASH", 12f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(26f, 184f), new Vector2(320f, 18f), MintColor);

            // Money slider box
            GameObject sliderBox = CreatePanel($"{prefix}MoneyBox", col.transform, RopolyUiTheme.SubPanelBackground);
            SetRect(sliderBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 128f), new Vector2(390f, 68f));

            CreateText($"{prefix}CashLabel", sliderBox.transform, isOffered ? "MONEY YOU GIVE" : "MONEY YOU ASK", 11.5f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(-78f, 18f), new Vector2(204f, 20f), new Color(0.82f, 0.84f, 0.94f));

            TMP_Text cashText = CreateText($"{prefix}CashVal", sliderBox.transform, "$0", 17f, FontStyles.Bold,
                TextAlignmentOptions.Right, new Vector2(98f, 18f), new Vector2(160f, 24f), isOffered ? MintColor : Color.white);

            Slider cashSlider = CreateCashSlider($"{prefix}CashSlider", sliderBox.transform, new Vector2(0f, -14f), 362f, accentColor);
            cashSlider.onValueChanged.AddListener(val => OnCashSliderChanged(isOffered, Mathf.RoundToInt(val)));

            // Optional Detention Waiver row (auto-hidden when player has 0 waivers)
            GameObject waiverRow = CreatePanel($"{prefix}WaiverRow", col.transform, RopolyUiTheme.SubPanelBackground);
            SetRect(waiverRow.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 74f), new Vector2(390f, 30f));

            CreateText($"{prefix}WaiverLabel", waiverRow.transform, "DETENTION WAIVERS:", 11f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(-74f, 0f), new Vector2(210f, 22f), Color.white);
            TMP_Text waiverText = CreateText($"{prefix}WaiverVal", waiverRow.transform, "0", 13.5f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(98f, 0f), new Vector2(46f, 22f), MintColor);

            Button minusW = CreateButton($"{prefix}MinusW", waiverRow.transform, "-", new Vector2(56f, 0f), new Vector2(32f, 24f), PurpleColor, 14f, out _);
            Button plusW = CreateButton($"{prefix}PlusW", waiverRow.transform, "+", new Vector2(140f, 0f), new Vector2(32f, 24f), PurpleColor, 14f, out _);
            minusW.onClick.AddListener(() => AdjustWaivers(isOffered, -1));
            plusW.onClick.AddListener(() => AdjustWaivers(isOffered, 1));

            // Properties header + scrollable container directly below slider
            CreateText($"{prefix}PropLabel", col.transform, isOffered ? "YOUR PROPERTIES" : "THEIR PROPERTIES", 11.5f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(0f, 44f), new Vector2(388f, 18f), new Color(0.78f, 0.80f, 0.92f));

            GameObject scrollPanel = new GameObject($"{prefix}PropsScroll", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ScrollRect));
            scrollPanel.transform.SetParent(col.transform, false);
            SetRect(scrollPanel.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -92f), new Vector2(390f, 250f));
            RopolyUiTheme.ApplyCard(scrollPanel.GetComponent<Image>(), RopolyUiTheme.SubPanelBackground, addShadow: false);

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewport.transform.SetParent(scrollPanel.transform, false);
            RectTransform vpRect = viewport.GetComponent<RectTransform>();
            Stretch(vpRect);
            vpRect.offsetMin = new Vector2(8f, 8f);
            vpRect.offsetMax = new Vector2(-8f, -8f);
            viewport.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.004f);

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            RectTransform contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.sizeDelta = Vector2.zero;

            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.padding = new RectOffset(0, 0, 2, 2);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = content.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = scrollPanel.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.viewport = vpRect;
            scroll.content = contentRect;
            scroll.scrollSensitivity = 24f;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            if (isOffered)
            {
                _proposerAvatar = headerAvatar;
                _offeredHeaderText = headerTitle;
                _offeredBalanceText = balanceText;
                _offeredCashSlider = cashSlider;
                _offeredCashText = cashText;
                _offeredWaiverRow = waiverRow;
                _offeredWaiversText = waiverText;
                _offeredPropertiesContainer = content.transform;
            }
            else
            {
                _targetAvatar = headerAvatar;
                _requestedHeaderText = headerTitle;
                _requestedBalanceText = balanceText;
                _requestedCashSlider = cashSlider;
                _requestedCashText = cashText;
                _requestedWaiverRow = waiverRow;
                _requestedWaiversText = waiverText;
                _requestedPropertiesContainer = content.transform;
            }
        }

        private Slider CreateCashSlider(string name, Transform parent, Vector2 position, float width, Color fillColor)
        {
            GameObject sliderObj = new GameObject(name, typeof(RectTransform));
            sliderObj.transform.SetParent(parent, false);
            SetRect(sliderObj.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), position, new Vector2(width, 28f));

            // Track background
            GameObject bgObj = CreatePanel("Background", sliderObj.transform, new Color(0.06f, 0.04f, 0.14f, 1f));
            RectTransform bgRect = bgObj.GetComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0f, 0.5f);
            bgRect.anchorMax = new Vector2(1f, 0.5f);
            bgRect.offsetMin = new Vector2(12f, -4f);
            bgRect.offsetMax = new Vector2(-12f, 4f);
            Image bgImg = bgObj.GetComponent<Image>();
            bgImg.sprite = RopolyUiTheme.ButtonSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.raycastTarget = true;

            // Fill area
            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderObj.transform, false);
            RectTransform fillAreaRect = fillArea.GetComponent<RectTransform>();
            fillAreaRect.anchorMin = new Vector2(0f, 0.5f);
            fillAreaRect.anchorMax = new Vector2(1f, 0.5f);
            fillAreaRect.offsetMin = new Vector2(12f, -4f);
            fillAreaRect.offsetMax = new Vector2(-12f, 4f);

            GameObject fillObj = CreatePanel("Fill", fillArea.transform, fillColor);
            RectTransform fillRect = fillObj.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            Image fillImg = fillObj.GetComponent<Image>();
            fillImg.sprite = RopolyUiTheme.ButtonSprite;
            fillImg.type = Image.Type.Sliced;
            fillImg.raycastTarget = false;

            // Circular handle slide area
            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderObj.transform, false);
            RectTransform handleAreaRect = handleArea.GetComponent<RectTransform>();
            Stretch(handleAreaRect);
            handleAreaRect.offsetMin = new Vector2(12f, 0f);
            handleAreaRect.offsetMax = new Vector2(-12f, 0f);

            GameObject handleObj = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            handleObj.transform.SetParent(handleArea.transform, false);
            RectTransform handleRect = handleObj.GetComponent<RectTransform>();
            handleRect.sizeDelta = new Vector2(24f, 24f);
            Image handleImg = handleObj.GetComponent<Image>();
            handleImg.sprite = CreatureArtwork.GlintSprite;
            handleImg.preserveAspect = true;
            handleImg.color = Color.white;

            Slider slider = sliderObj.AddComponent<Slider>();
            slider.transition = Selectable.Transition.ColorTint;
            slider.targetGraphic = handleImg;
            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.direction = Slider.Direction.LeftToRight;
            slider.wholeNumbers = true;
            slider.minValue = 0f;
            slider.maxValue = 0f;
            return slider;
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

                _diceController.BoardPreview?.SetStatusText(
                    FormatTradeError(TradeOfferResult.TradeAlreadyActive));
                return;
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
                ShowProposalModal();
                return;
            }

            if (!HasAnyActiveOpponent())
            {
                _diceController.BoardPreview.SetStatusText(
                    GameDialogCatalog.Get(GameDialogKeys.TradeNoOpponents));
                return;
            }

            ShowSelectPartnerModal();
        }

        private bool HasAnyActiveOpponent()
        {
            for (int i = 0; i < _session.State.Players.Count; i++)
            {
                if (i != _proposerSeat && !_session.State.Players[i].IsEliminated)
                {
                    return true;
                }
            }

            return false;
        }

        private void ShowSelectPartnerModal()
        {
            _overlay.SetActive(true);
            _selectPartnerShell.SetActive(true);
            _mainShell.SetActive(false);
            RebuildPartnerCards();
        }

        private void ShowProposalModal()
        {
            _overlay.SetActive(true);
            _selectPartnerShell.SetActive(false);
            _mainShell.SetActive(true);
            _proposalPanel.SetActive(true);
            _incomingPanel.SetActive(false);
            _waitingPanel.SetActive(false);

            RefreshProposalUI();
        }

        private void ShowIncomingTrade(TradeOffer offer)
        {
            _overlay.SetActive(true);
            _selectPartnerShell.SetActive(false);
            _mainShell.SetActive(true);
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

        private void ShowWaitingModal(TradeOffer offer, bool isPendingConfirmation = false)
        {
            _overlay.SetActive(true);
            _selectPartnerShell.SetActive(false);
            _mainShell.SetActive(true);
            _proposalPanel.SetActive(false);
            _incomingPanel.SetActive(false);
            _waitingPanel.SetActive(true);

            string targetName = _session.State.Players[offer.TargetPlayerIndex].DisplayName;
            _waitingText.text = isPendingConfirmation
                ? $"Sending offer to {targetName}..."
                : $"Offer sent to {targetName}.\nWaiting for their response...";
            if (_cancelButton != null)
            {
                _cancelButton.interactable = !isPendingConfirmation;
            }
        }

        public void CloseAllModals()
        {
            if (_overlay != null)
            {
                _overlay.SetActive(false);
            }
        }

        private void RebuildPartnerCards()
        {
            for (int i = _partnerListContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(_partnerListContainer.GetChild(i).gameObject);
            }

            for (int i = 0; i < _session.State.Players.Count; i++)
            {
                if (i == _proposerSeat || _session.State.Players[i].IsEliminated)
                {
                    continue;
                }

                int seatIndex = i;
                PlayerState player = _session.State.Players[i];
                int propCount = _session.GetPropertiesOwnedBy(seatIndex).Count;
                string botTag = player.IsBot ? " (BOT)" : string.Empty;

                GameObject cardObj = CreatePanel($"PartnerCard_{seatIndex}", _partnerListContainer, CardColor);
                LayoutElement le = cardObj.AddComponent<LayoutElement>();
                le.preferredHeight = 78f;
                le.minHeight = 78f;

                Button btn = cardObj.AddComponent<Button>();
                btn.targetGraphic = cardObj.GetComponent<Image>();
                RopolyUiTheme.ApplyButton(btn, CardColor, usePill: false);

                AvatarSlot avatar = CreateCreatureAvatar($"PartnerAvatar_{seatIndex}", cardObj.transform, new Vector2(-180f, 0f), 46f);
                BindCreatureAvatar(avatar, seatIndex);

                CreateText("Name", cardObj.transform, $"{player.DisplayName.ToUpperInvariant()}{botTag}", 17f, FontStyles.Bold,
                    TextAlignmentOptions.Left, new Vector2(-20f, 12f), new Vector2(246f, 24f), Color.white);
                CreateText("Info", cardObj.transform,
                    $"${player.Cash:N0} CASH  •  {propCount} {(propCount == 1 ? "PROPERTY" : "PROPERTIES")}",
                    12f, FontStyles.Bold,
                    TextAlignmentOptions.Left, new Vector2(-20f, -13f), new Vector2(246f, 18f), RopolyUiTheme.MutedTextColor);

                CreateText("Arrow", cardObj.transform, "SELECT >", 12.5f, FontStyles.Bold,
                    TextAlignmentOptions.Right, new Vector2(166f, 0f), new Vector2(88f, 24f), MintColor);

                btn.onClick.AddListener(() =>
                {
                    _targetSeat = seatIndex;
                    _requestedCash = 0;
                    _requestedWaivers = 0;
                    _requestedProperties.Clear();
                    ShowProposalModal();
                });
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
                _offeredHeaderText.text = $"ME  •  {proposer.DisplayName.ToUpperInvariant()}";
            }
            if (_requestedHeaderText != null)
            {
                string botTag = target.IsBot ? " (BOT)" : string.Empty;
                _requestedHeaderText.text = $"{target.DisplayName.ToUpperInvariant()}{botTag}";
            }
            if (_offeredBalanceText != null)
            {
                _offeredBalanceText.text = $"${proposer.Cash:N0} AVAILABLE";
            }
            if (_requestedBalanceText != null)
            {
                _requestedBalanceText.text = $"${target.Cash:N0} AVAILABLE";
            }

            _offeredCash = Mathf.Clamp(_offeredCash, 0, proposer.Cash);
            _requestedCash = Mathf.Clamp(_requestedCash, 0, target.Cash);
            _offeredWaivers = Mathf.Clamp(_offeredWaivers, 0, proposer.HeldDetentionWaivers);
            _requestedWaivers = Mathf.Clamp(_requestedWaivers, 0, target.HeldDetentionWaivers);

            _suppressSliderCallback = true;
            if (_offeredCashSlider != null)
            {
                _offeredCashSlider.maxValue = Mathf.Max(0, proposer.Cash);
                _offeredCashSlider.value = _offeredCash;
                _offeredCashSlider.interactable = proposer.Cash > 0;
            }
            if (_requestedCashSlider != null)
            {
                _requestedCashSlider.maxValue = Mathf.Max(0, target.Cash);
                _requestedCashSlider.value = _requestedCash;
                _requestedCashSlider.interactable = target.Cash > 0;
            }
            _suppressSliderCallback = false;

            if (_offeredWaiverRow != null)
            {
                _offeredWaiverRow.SetActive(proposer.HeldDetentionWaivers > 0);
            }
            if (_requestedWaiverRow != null)
            {
                _requestedWaiverRow.SetActive(target.HeldDetentionWaivers > 0);
            }

            _offeredWaiversText.text = $"{_offeredWaivers}";
            _requestedWaiversText.text = $"{_requestedWaivers}";

            RebuildPropertyList(_offeredPropertiesContainer, _proposerSeat, _offeredProperties);
            RebuildPropertyList(_requestedPropertiesContainer, _targetSeat, _requestedProperties);

            UpdateCashAndValidationOnly();
        }

        private void UpdateCashAndValidationOnly()
        {
            if (_session == null || _proposerSeat < 0 || _targetSeat < 0)
            {
                return;
            }

            _offeredCashText.text = $"${_offeredCash:N0}";
            _requestedCashText.text = $"${_requestedCash:N0}";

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

            TradeOfferResult error = TradeOfferResult.TradeAlreadyActive;
            bool canPropose = (_session.ActiveTradeOffer == null ||
                               _session.ActiveTradeOffer.Status != TradeOfferStatus.Pending) &&
                              _session.CanProposeTrade(candidate, out error);

            _proposeButton.interactable = canPropose;
            _validationText.text = canPropose
                ? "VALID DEAL  •  READY TO SEND"
                : FormatTradeError(error);
            _validationText.color = canPropose ? MintColor : CoralColor;
        }

        private void OnCashSliderChanged(bool isOffered, int amount)
        {
            if (_suppressSliderCallback || _session == null)
            {
                return;
            }

            if (isOffered)
            {
                int max = _proposerSeat >= 0 && _proposerSeat < _session.State.Players.Count
                    ? _session.State.Players[_proposerSeat].Cash
                    : 0;
                _offeredCash = Mathf.Clamp(amount, 0, max);
            }
            else
            {
                int max = _targetSeat >= 0 && _targetSeat < _session.State.Players.Count
                    ? _session.State.Players[_targetSeat].Cash
                    : 0;
                _requestedCash = Mathf.Clamp(amount, 0, max);
            }

            UpdateCashAndValidationOnly();
        }

        private void RebuildPropertyList(Transform container, int playerIndex, HashSet<int> selectedSet)
        {
            for (int i = container.childCount - 1; i >= 0; i--)
            {
                Destroy(container.GetChild(i).gameObject);
            }

            IReadOnlyList<PropertyState> owned = _session.GetPropertiesOwnedBy(playerIndex);
            List<PropertyState> tradable = new List<PropertyState>();
            foreach (PropertyState prop in owned)
            {
                if (prop.UpgradeLevel > 0 ||
                    (!string.IsNullOrEmpty(prop.CountryId) && _session.HasUpgradesInCountrySet(prop.CountryId)))
                {
                    continue;
                }

                tradable.Add(prop);
            }

            tradable.Sort((a, b) => a.TileIndex.CompareTo(b.TileIndex));

            for (int i = 0; i < tradable.Count; i++)
            {
                PropertyState prop = tradable[i];
                int tileIndex = prop.TileIndex;
                bool isSelected = selectedSet.Contains(tileIndex);
                string tileName = _boardPreview != null
                    ? _boardPreview.GetTileShortDisplayName(tileIndex)
                    : prop.DisplayName;
                string labelText = prop.IsMortgaged
                    ? $"{tileName.ToUpperInvariant()} (MORTGAGED)"
                    : tileName.ToUpperInvariant();

                Color btnColor = isSelected ? CardSelectedColor : PanelColor;
                GameObject rowObj = CreatePanel($"Prop_{tileIndex}", container, btnColor);
                if (rowObj.transform is RectTransform rowRect)
                {
                    rowRect.sizeDelta = new Vector2(0f, 36f);
                }

                LayoutElement le = rowObj.AddComponent<LayoutElement>();
                le.preferredHeight = 36f;
                le.minHeight = 36f;

                Button btn = rowObj.AddComponent<Button>();
                btn.targetGraphic = rowObj.GetComponent<Image>();
                RopolyUiTheme.ApplyButton(btn, btnColor, usePill: false, addShadow: false);

                // Left country accent stripe
                Color accentColor = _boardPreview != null
                    ? _boardPreview.GetTileAccentColor(tileIndex)
                    : MintColor;
                GameObject stripe = CreatePanel("Stripe", rowObj.transform, accentColor);
                RectTransform stripeRect = stripe.GetComponent<RectTransform>();
                stripeRect.anchorMin = new Vector2(0f, 0.5f);
                stripeRect.anchorMax = new Vector2(0f, 0.5f);
                stripeRect.anchoredPosition = new Vector2(6f, 0f);
                stripeRect.sizeDelta = new Vector2(4f, 22f);
                stripe.GetComponent<Image>().raycastTarget = false;

                // Framed country flag / icon
                Sprite badgeSprite = _boardPreview != null ? _boardPreview.GetTileBadgeSprite(tileIndex) : null;
                float textLeftX = 16f;
                if (badgeSprite != null)
                {
                    GameObject badgeFrame = CreatePanel($"FlagFrame_{tileIndex}", rowObj.transform, new Color(0.05f, 0.03f, 0.10f, 0.92f));
                    RectTransform frameRect = badgeFrame.GetComponent<RectTransform>();
                    frameRect.anchorMin = new Vector2(0f, 0.5f);
                    frameRect.anchorMax = new Vector2(0f, 0.5f);
                    frameRect.anchoredPosition = new Vector2(28f, 0f);
                    frameRect.sizeDelta = new Vector2(28f, 18f);
                    badgeFrame.GetComponent<Image>().raycastTarget = false;

                    GameObject badgeObj = new GameObject($"Flag_{tileIndex}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    badgeObj.transform.SetParent(badgeFrame.transform, false);
                    RectTransform badgeRect = badgeObj.GetComponent<RectTransform>();
                    Stretch(badgeRect);
                    badgeRect.offsetMin = new Vector2(1.5f, 1.5f);
                    badgeRect.offsetMax = new Vector2(-1.5f, -1.5f);
                    Image badgeImg = badgeObj.GetComponent<Image>();
                    badgeImg.sprite = badgeSprite;
                    badgeImg.preserveAspect = true;
                    badgeImg.raycastTarget = false;
                    textLeftX = 50f;
                }

                GameObject nameObj = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI));
                nameObj.transform.SetParent(rowObj.transform, false);
                RectTransform nameRect = nameObj.GetComponent<RectTransform>();
                nameRect.anchorMin = new Vector2(0f, 0.5f);
                nameRect.anchorMax = new Vector2(1f, 0.5f);
                nameRect.offsetMin = new Vector2(textLeftX, -14f);
                nameRect.offsetMax = new Vector2(isSelected ? -86f : -12f, 14f);
                TextMeshProUGUI nameTmp = nameObj.GetComponent<TextMeshProUGUI>();
                if (_font != null) nameTmp.font = _font;
                nameTmp.text = labelText;
                nameTmp.fontSize = 12f;
                nameTmp.fontStyle = FontStyles.Bold;
                nameTmp.alignment = TextAlignmentOptions.MidlineLeft;
                nameTmp.color = isSelected ? MintColor : Color.white;
                nameTmp.textWrappingMode = TextWrappingModes.NoWrap;
                nameTmp.overflowMode = TextOverflowModes.Ellipsis;
                nameTmp.raycastTarget = false;

                if (isSelected)
                {
                    GameObject tagObj = new GameObject("SelectedTag", typeof(RectTransform), typeof(TextMeshProUGUI));
                    tagObj.transform.SetParent(rowObj.transform, false);
                    RectTransform tagRect = tagObj.GetComponent<RectTransform>();
                    tagRect.anchorMin = new Vector2(1f, 0.5f);
                    tagRect.anchorMax = new Vector2(1f, 0.5f);
                    tagRect.anchoredPosition = new Vector2(-46f, 0f);
                    tagRect.sizeDelta = new Vector2(76f, 22f);
                    TextMeshProUGUI tagTmp = tagObj.GetComponent<TextMeshProUGUI>();
                    if (_font != null) tagTmp.font = _font;
                    tagTmp.text = "SELECTED";
                    tagTmp.fontSize = 10f;
                    tagTmp.fontStyle = FontStyles.Bold;
                    tagTmp.alignment = TextAlignmentOptions.MidlineRight;
                    tagTmp.color = MintColor;
                    tagTmp.raycastTarget = false;
                }

                btn.onClick.AddListener(() =>
                {
                    if (selectedSet.Contains(tileIndex)) selectedSet.Remove(tileIndex);
                    else selectedSet.Add(tileIndex);
                    RefreshProposalUI();
                });
            }

            if (tradable.Count == 0)
            {
                GameObject emptyObj = new GameObject("NoProps", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
                emptyObj.transform.SetParent(container, false);
                LayoutElement emptyLe = emptyObj.GetComponent<LayoutElement>();
                emptyLe.preferredHeight = 96f;
                emptyLe.minHeight = 96f;
                TextMeshProUGUI emptyTmp = emptyObj.GetComponent<TextMeshProUGUI>();
                if (_font != null) emptyTmp.font = _font;
                emptyTmp.text = "NO TRADABLE PROPERTIES";
                emptyTmp.fontSize = 13f;
                emptyTmp.fontStyle = FontStyles.Bold;
                emptyTmp.alignment = TextAlignmentOptions.Center;
                emptyTmp.color = new Color(0.6f, 0.6f, 0.72f);
                emptyTmp.raycastTarget = false;
            }
        }

        private void AdjustWaivers(bool isOffered, int delta)
        {
            if (isOffered) _offeredWaivers = Mathf.Max(0, _offeredWaivers + delta);
            else _requestedWaivers = Mathf.Max(0, _requestedWaivers + delta);
            RefreshProposalUI();
        }

        private void SubmitProposal()
        {
            if (_session != null && _session.ActiveTradeOffer != null &&
                _session.ActiveTradeOffer.Status == TradeOfferStatus.Pending)
            {
                HandleProposalRejected(TradeOfferResult.TradeAlreadyActive);
                return;
            }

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

            ShowWaitingModal(offer, isPendingConfirmation: true);
            _onProposeAction?.Invoke(offer);
        }

        public void HandleProposalRejected(TradeOfferResult reason)
        {
            if (reason == TradeOfferResult.TradeAlreadyActive)
            {
                CloseAllModals();
                _diceController?.BoardPreview?.SetStatusText(FormatTradeError(reason));
                return;
            }

            if (_overlay != null && _overlay.activeSelf && _proposerSeat >= 0 && _targetSeat >= 0)
            {
                ShowProposalModal();
                if (_validationText != null)
                {
                    _validationText.text = FormatTradeError(reason);
                    _validationText.color = CoralColor;
                }
            }
            else
            {
                CloseAllModals();
                _diceController?.BoardPreview?.SetStatusText(FormatTradeError(reason));
            }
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
            else
            {
                CloseAllModals();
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
                    string name = _boardPreview != null ? _boardPreview.GetTileShortDisplayName(tile) : $"Property {tile}";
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
