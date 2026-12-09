using System;
using System.Collections.Generic;
using Ropoly.Core.Rules;
using Ropoly.Presentation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ropoly.Presentation.Settings
{
    public enum SettingsDialogMode
    {
        ModalApply = 0,
        MidGameReadOnly = 1,
        OwnerPreGame = 2,
        WaitingPreGame = 3
    }

    [DisallowMultipleComponent]
    public sealed class GameSettingsDialogView : MonoBehaviour
    {
        private static readonly Color PanelColor = new(0.075f, 0.048f, 0.155f, 0.97f);
        private static readonly Color HeaderPlateColor = new(0.105f, 0.068f, 0.215f, 0.98f);
        private static readonly Color CardColor = new(0.138f, 0.098f, 0.268f, 0.96f);
        private static readonly Color CardDimColor = new(0.112f, 0.078f, 0.218f, 0.92f);
        private static readonly Color PillActiveColor = new(0.455f, 0.255f, 0.925f, 1f);
        private static readonly Color PillActiveLockedColor = new(0.365f, 0.215f, 0.760f, 1f);
        private static readonly Color PillInactiveColor = new(0.188f, 0.142f, 0.340f, 1f);
        private static readonly Color PillInactiveLockedColor = new(0.145f, 0.108f, 0.268f, 0.92f);
        private static readonly Color MintColor = new(0.360f, 0.895f, 0.835f, 1f);
        private static readonly Color EmeraldColor = new(0.068f, 0.605f, 0.565f, 1f);
        private static readonly Color GoldAccentColor = new(0.980f, 0.765f, 0.275f, 1f);
        private static readonly Color CoralTextColor = new(1f, 0.62f, 0.70f, 1f);
        private static readonly Color TextLightColor = new(0.94f, 0.95f, 1f, 1f);
        private static readonly Color TextMutedColor = new(0.76f, 0.73f, 0.90f, 1f);
        private static readonly Color TextLockedMutedColor = new(0.62f, 0.59f, 0.78f, 1f);
        private static readonly Color CoralColor = new(0.784f, 0.137f, 0.282f, 1f);
        private static readonly Color BadgeOwnerBgColor = new(0.075f, 0.285f, 0.305f, 0.98f);
        private static readonly Color BadgeWaitBgColor = new(0.245f, 0.125f, 0.215f, 0.98f);
        private static readonly Color HairlineColor = new(0.360f, 0.895f, 0.835f, 0.34f);
        private static readonly Color ScrollTrackColor = new(0.11f, 0.08f, 0.22f, 0.8f);
        private static readonly Color ScrollHandleColor = new(0.42f, 0.31f, 0.78f, 0.95f);

        private static readonly int[] PlayerCountValues = { 2, 3, 4 };
        private static readonly string[] PlayerCountLabels = { "2", "3", "4" };

        private static readonly int[] StartingCashValues = { 1000, 1500, 2000, 2500 };
        private static readonly string[] StartingCashLabels = { "$1,000", "$1,500", "$2,000", "$2,500" };

        private static readonly int[] TurnTimerValues = { 30, 60, 90, 0 };
        private static readonly string[] TurnTimerLabels = { "30s", "60s", "90s", "NO LIMIT" };

        private static readonly int[] PassStartValues = { 100, 200, 300, 400 };
        private static readonly string[] PassStartLabels = { "$100", "$200", "$300", "$400" };

        private static readonly int[] MultiplierValues = { 2, 3 };
        private static readonly string[] MultiplierLabels = { "2x", "3x" };

        private static readonly int[] AuctionTimeoutValues = { 10, 15, 25, 40 };
        private static readonly string[] AuctionTimeoutLabels = { "10s", "15s", "25s", "40s" };

        private static readonly int[] BailFeeValues = { 50, 100, 200 };
        private static readonly string[] BailFeeLabels = { "$50", "$100", "$200" };

        private static readonly int[] VacationPotValues = { 0, 250, 500, 1000 };
        private static readonly string[] VacationPotLabels = { "$0", "$250", "$500", "$1,000" };

        private static readonly string[] OffOnLabels = { "OFF", "ON" };
        private static readonly string[] OnOffLabels = { "ON", "OFF" };

        private sealed class OptionRowBinding
        {
            public Image CardImage;
            public TMP_Text ValueBadge;
            public readonly List<Button> Buttons = new();
            public readonly List<TMP_Text> Labels = new();
            public string[] OptionLabels;
            public Func<int> GetSelectedIndex;
            public Func<bool> IsRowEditable;
        }

        private readonly List<OptionRowBinding> _rows = new();

        private TMP_FontAsset _font;
        private GameObject _overlay;
        private GameObject _backdropClickArea;
        private GameObject _shell;
        private ScrollRect _scrollRect;
        private RectTransform _contentRect;
        private TMP_Text _statusBadgeText;
        private Image _statusBadgeImage;
        private GameObject _closeXObj;

        private Button _resetButton;
        private Button _cancelButton;
        private Button _applyButton;
        private Button _startingGameButton;
        private Button _closeReadOnlyButton;
        private GameObject _waitingBannerObj;
        private TMP_Text _waitingBannerText;

        private SettingsDialogMode _mode = SettingsDialogMode.ModalApply;
        private bool _allowPlayerCountEdit = true;
        private string _ownerName = "PLAYER 1";
        private string _customNotice;
        private GameRulesetSnapshot _baseSnapshot;
        private Action<GameRulesetSnapshot> _onSaveCallback;
        private Action<GameRulesetSnapshot> _onRuleChangedCallback;

        // Draft values
        private int _playerCount;
        private int _startingCash;
        private int _turnDurationSeconds;
        private bool _doublesRollAgain;
        private bool _threeDoublesToPrison;
        private int _passStartCash;
        private bool _doubleStartLandingCash;
        private int _fullSetRentMultiplier;
        private bool _evenBuildRule;
        private bool _mortgageEnabled;
        private bool _auctionsEnabled;
        private int _auctionBidTimeoutSeconds;
        private bool _rentWhileInPrison;
        private int _detentionBailAmount;
        private bool _vacationRewardEnabled;
        private int _vacationReward;

        public bool IsOpen => _overlay != null && _overlay.activeSelf;
        public SettingsDialogMode Mode => _mode;

        private bool IsEditableMode =>
            _mode == SettingsDialogMode.ModalApply ||
            _mode == SettingsDialogMode.OwnerPreGame;

        private bool IsMandatoryPreGame =>
            _mode == SettingsDialogMode.OwnerPreGame ||
            _mode == SettingsDialogMode.WaitingPreGame;

        public static GameSettingsDialogView Install(Transform parentCanvasTransform)
        {
            if (parentCanvasTransform == null)
            {
                Canvas canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
                if (canvas != null)
                {
                    parentCanvasTransform = canvas.transform;
                }
            }

            if (parentCanvasTransform == null)
            {
                return null;
            }

            var dialogObj = new GameObject("GameSettingsDialogView", typeof(RectTransform));
            dialogObj.transform.SetParent(parentCanvasTransform, false);
            var rect = dialogObj.GetComponent<RectTransform>();
            if (rect != null)
            {
                Stretch(rect);
                rect.offsetMax = new Vector2(0f, -84f);
            }

            var view = dialogObj.AddComponent<GameSettingsDialogView>();
            view.ResolveFont();
            view.BuildUi();
            view.Hide();
            return view;
        }

        public void Open(
            GameRulesetSnapshot rules,
            bool isReadOnly,
            Action<GameRulesetSnapshot> onSave,
            string readOnlyNotice = null,
            bool allowPlayerCountEdit = true)
        {
            EnsureBuilt();
            _baseSnapshot = rules;
            _mode = isReadOnly ? SettingsDialogMode.MidGameReadOnly : SettingsDialogMode.ModalApply;
            _onSaveCallback = onSave;
            _onRuleChangedCallback = null;
            _customNotice = readOnlyNotice;
            _allowPlayerCountEdit = allowPlayerCountEdit;

            ShowWithSnapshot(rules, resetScroll: true);
        }

        public void OpenPreGameSetup(
            GameRulesetSnapshot rules,
            bool isOwner,
            string ownerName,
            bool allowPlayerCountEdit,
            Action<GameRulesetSnapshot> onRuleChanged,
            Action<GameRulesetSnapshot> onStartGame)
        {
            EnsureBuilt();
            _baseSnapshot = rules;
            _mode = isOwner ? SettingsDialogMode.OwnerPreGame : SettingsDialogMode.WaitingPreGame;
            _ownerName = string.IsNullOrWhiteSpace(ownerName) ? "PLAYER 1" : ownerName.ToUpperInvariant();
            _allowPlayerCountEdit = allowPlayerCountEdit;
            _onRuleChangedCallback = onRuleChanged;
            _onSaveCallback = onStartGame;
            _customNotice = null;

            ShowWithSnapshot(rules, resetScroll: true);
        }

        public void UpdateLiveSnapshot(GameRulesetSnapshot rules)
        {
            if (rules == null)
            {
                return;
            }

            _baseSnapshot = rules;
            LoadDraftFromSnapshot(rules);
            if (_overlay != null && _overlay.activeSelf)
            {
                RefreshVisualState();
            }
        }

        public void Hide()
        {
            if (_overlay != null)
            {
                _overlay.SetActive(false);
            }
        }

        private void EnsureBuilt()
        {
            if (_overlay == null)
            {
                ResolveFont();
                BuildUi();
            }
        }

        private void ShowWithSnapshot(GameRulesetSnapshot rules, bool resetScroll)
        {
            LoadDraftFromSnapshot(rules);
            transform.SetAsLastSibling();
            _overlay.SetActive(true);
            RefreshVisualState();

            if (_contentRect != null)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRect);
            }

            if (resetScroll && _scrollRect != null)
            {
                _scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void LoadDraftFromSnapshot(GameRulesetSnapshot rules)
        {
            _playerCount = Mathf.Clamp(rules?.PlayerCount ?? 4, GameRulesetLimits.MinimumPlayers, GameRulesetLimits.MaximumPlayers);
            _startingCash = SnapToNearest(rules?.StartingCash ?? 1500, StartingCashValues);
            _turnDurationSeconds = SnapTurnTimer(rules?.TurnDurationSeconds ?? 60);
            _doublesRollAgain = rules == null || rules.DoublesRollAgain;
            _threeDoublesToPrison = rules == null || rules.ThreeDoublesToPrison;
            _passStartCash = SnapToNearest(rules?.PassStartCash ?? 200, PassStartValues);
            _doubleStartLandingCash = rules != null && rules.DoubleStartLandingCash;
            _fullSetRentMultiplier = (rules?.FullSetRentMultiplier ?? 2) >= 3 ? 3 : 2;
            _evenBuildRule = rules == null || rules.EvenBuildRule;
            _mortgageEnabled = rules == null || rules.MortgageEnabled;
            _auctionsEnabled = rules != null && rules.AuctionsEnabled;
            _auctionBidTimeoutSeconds = SnapToNearest(rules?.AuctionBidTimeoutSeconds ?? 15, AuctionTimeoutValues);
            _rentWhileInPrison = rules == null || rules.RentWhileInPrison;
            _detentionBailAmount = SnapToNearest(rules?.DetentionBailAmount ?? 50, BailFeeValues);
            _vacationRewardEnabled = rules != null && rules.VacationRewardEnabled;
            _vacationReward = SnapToNearest(rules?.VacationReward ?? 0, VacationPotValues);
        }

        private GameRulesetSnapshot BuildDraftSnapshot()
        {
            string rulesetId = _baseSnapshot != null && !string.IsNullOrEmpty(_baseSnapshot.RulesetId)
                ? _baseSnapshot.RulesetId
                : "custom-ropoly";
            string displayName = _baseSnapshot != null && !string.IsNullOrEmpty(_baseSnapshot.DisplayName)
                ? _baseSnapshot.DisplayName
                : "Custom Rules";
            int graceSeconds = _baseSnapshot?.DisconnectGraceSeconds ?? 120;

            return new GameRulesetSnapshot(
                GameRulesetLimits.CurrentSchemaVersion,
                rulesetId,
                displayName,
                _playerCount,
                _startingCash,
                _passStartCash,
                _turnDurationSeconds,
                graceSeconds,
                _mortgageEnabled,
                _auctionsEnabled,
                _fullSetRentMultiplier,
                _vacationRewardEnabled,
                _vacationReward,
                _auctionBidTimeoutSeconds,
                _doublesRollAgain,
                _threeDoublesToPrison,
                _doubleStartLandingCash,
                _evenBuildRule,
                _rentWhileInPrison,
                _detentionBailAmount);
        }

        private void ResetToDefaults()
        {
            if (!IsEditableMode)
            {
                return;
            }

            if (_allowPlayerCountEdit)
            {
                _playerCount = 4;
            }

            _startingCash = 1500;
            _turnDurationSeconds = 60;
            _doublesRollAgain = true;
            _threeDoublesToPrison = true;
            _passStartCash = 200;
            _doubleStartLandingCash = false;
            _fullSetRentMultiplier = 2;
            _evenBuildRule = true;
            _mortgageEnabled = true;
            _auctionsEnabled = false;
            _auctionBidTimeoutSeconds = 15;
            _rentWhileInPrison = true;
            _detentionBailAmount = 50;
            _vacationRewardEnabled = false;
            _vacationReward = 0;

            RefreshVisualState();
            _onRuleChangedCallback?.Invoke(BuildDraftSnapshot());
        }

        private static int SnapToNearest(int value, int[] allowed)
        {
            int best = allowed[0];
            int bestDiff = Mathf.Abs(value - best);
            for (int i = 1; i < allowed.Length; i++)
            {
                int diff = Mathf.Abs(value - allowed[i]);
                if (diff < bestDiff)
                {
                    best = allowed[i];
                    bestDiff = diff;
                }
            }

            return best;
        }

        private static int SnapTurnTimer(int value)
        {
            return value <= 0 ? 0 : SnapToNearest(value, new[] { 30, 60, 90 });
        }

        private static int FindIndex(int value, int[] array)
        {
            for (int i = 0; i < array.Length; i++)
            {
                if (array[i] == value)
                {
                    return i;
                }
            }

            return 0;
        }

        private void ResolveFont()
        {
            if (_font != null)
            {
                return;
            }

            TMP_Text existing = UnityEngine.Object.FindFirstObjectByType<TMP_Text>(FindObjectsInactive.Include);
            if (existing != null)
            {
                _font = existing.font;
            }
        }

        private void BuildUi()
        {
            if (_overlay != null)
            {
                Destroy(_overlay);
            }

            _rows.Clear();

            // Clear non-blocking overlay below header so the live board and top buttons stay razor sharp.
            _overlay = CreatePanel("SettingsOverlay", transform, Color.clear);
            Stretch(_overlay.GetComponent<RectTransform>());
            _overlay.GetComponent<Image>().raycastTarget = false;

            _backdropClickArea = CreatePanel("BackdropClickArea", _overlay.transform, Color.clear);
            Stretch(_backdropClickArea.GetComponent<RectTransform>());
            Button backdropButton = _backdropClickArea.AddComponent<Button>();
            backdropButton.targetGraphic = _backdropClickArea.GetComponent<Image>();
            backdropButton.transition = Selectable.Transition.None;
            backdropButton.onClick.AddListener(() =>
            {
                if (!IsMandatoryPreGame)
                {
                    Hide();
                }
            });

            _shell = CreatePanel("SettingsShell", _overlay.transform, PanelColor);
            SetRect(
                _shell.GetComponent<RectTransform>(),
                new Vector2(0f, 0.5f),
                new Vector2(254f, 10f),
                new Vector2(476f, 764f));
            RopolyUiTheme.ApplyPanel(_shell.GetComponent<Image>(), PanelColor, addShadow: true);

            BuildHeader();
            BuildScrollableContent();
            BuildFooter();
        }

        private void BuildHeader()
        {
            // Top accent header plate
            GameObject headerPlate = CreatePanel("HeaderPlate", _shell.transform, HeaderPlateColor);
            RectTransform hpRect = headerPlate.GetComponent<RectTransform>();
            hpRect.anchorMin = new Vector2(0f, 1f);
            hpRect.anchorMax = new Vector2(1f, 1f);
            hpRect.pivot = new Vector2(0.5f, 1f);
            hpRect.anchoredPosition = new Vector2(0f, -6f);
            hpRect.sizeDelta = new Vector2(-12f, 92f);
            RopolyUiTheme.ApplyCard(headerPlate.GetComponent<Image>(), HeaderPlateColor);
            headerPlate.GetComponent<Image>().raycastTarget = false;

            // Crisp mint top stripe accent
            GameObject accentStrip = CreatePanel("MintAccentBar", headerPlate.transform, MintColor);
            RectTransform stripRect = accentStrip.GetComponent<RectTransform>();
            stripRect.anchorMin = new Vector2(0.5f, 1f);
            stripRect.anchorMax = new Vector2(0.5f, 1f);
            stripRect.pivot = new Vector2(0.5f, 1f);
            stripRect.anchoredPosition = new Vector2(0f, -1f);
            stripRect.sizeDelta = new Vector2(120f, 3f);
            accentStrip.GetComponent<Image>().raycastTarget = false;

            CreateText(
                "Title",
                headerPlate.transform,
                "GAME SETTINGS",
                21f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                new Vector2(0f, 17f),
                new Vector2(360f, 30f),
                Color.white);

            // Status pill badge
            GameObject badgeObj = CreatePanel("StatusBadge", headerPlate.transform, BadgeOwnerBgColor);
            SetRect(badgeObj.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -18f), new Vector2(416f, 26f));
            _statusBadgeImage = badgeObj.GetComponent<Image>();
            RopolyUiTheme.ApplyCard(_statusBadgeImage, BadgeOwnerBgColor);
            _statusBadgeImage.pixelsPerUnitMultiplier = 3f;
            _statusBadgeImage.raycastTarget = false;

            _statusBadgeText = CreateText(
                "BadgeText",
                badgeObj.transform,
                "OWNER SETUP  •  LIVE SYNC",
                10.5f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                Vector2.zero,
                new Vector2(400f, 22f),
                MintColor);

            _closeXObj = CreatePanel("CloseXButton", headerPlate.transform, PillInactiveColor);
            SetRect(_closeXObj.GetComponent<RectTransform>(), new Vector2(1f, 1f),
                new Vector2(-24f, -24f), new Vector2(28f, 28f));
            Button closeBtn = _closeXObj.AddComponent<Button>();
            closeBtn.targetGraphic = _closeXObj.GetComponent<Image>();
            RopolyUiTheme.ApplyButton(closeBtn, PillInactiveColor, usePill: true);
            closeBtn.onClick.AddListener(Hide);
            CreateText("X", _closeXObj.transform, "X", 12f, FontStyles.Bold,
                TextAlignmentOptions.Center, Vector2.zero, new Vector2(26f, 26f), Color.white);
        }

        private void BuildScrollableContent()
        {
            GameObject viewportObj = CreatePanel("ScrollViewport", _shell.transform, new Color(0f, 0f, 0f, 0.004f));
            RectTransform viewportRect = viewportObj.GetComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = new Vector2(16f, 84f);
            viewportRect.offsetMax = new Vector2(-24f, -104f);
            viewportObj.AddComponent<RectMask2D>();

            GameObject contentObj = new GameObject("ScrollContent", typeof(RectTransform));
            contentObj.transform.SetParent(viewportObj.transform, false);
            _contentRect = contentObj.GetComponent<RectTransform>();
            _contentRect.anchorMin = new Vector2(0f, 1f);
            _contentRect.anchorMax = new Vector2(1f, 1f);
            _contentRect.pivot = new Vector2(0.5f, 1f);
            _contentRect.anchoredPosition = Vector2.zero;
            _contentRect.sizeDelta = Vector2.zero;

            VerticalLayoutGroup layout = contentObj.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(2, 4, 4, 12);
            layout.spacing = 9f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = contentObj.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Slim right-edge vertical scrollbar
            GameObject scrollbarObj = CreatePanel("Scrollbar", _shell.transform, ScrollTrackColor);
            RectTransform sbRect = scrollbarObj.GetComponent<RectTransform>();
            sbRect.anchorMin = new Vector2(1f, 0f);
            sbRect.anchorMax = new Vector2(1f, 1f);
            sbRect.pivot = new Vector2(1f, 0.5f);
            sbRect.offsetMin = new Vector2(-18f, 88f);
            sbRect.offsetMax = new Vector2(-12f, -108f);
            scrollbarObj.GetComponent<Image>().raycastTarget = true;

            GameObject slidingArea = new GameObject("SlidingArea", typeof(RectTransform));
            slidingArea.transform.SetParent(scrollbarObj.transform, false);
            Stretch(slidingArea.GetComponent<RectTransform>());

            GameObject handleObj = CreatePanel("Handle", slidingArea.transform, ScrollHandleColor);
            Stretch(handleObj.GetComponent<RectTransform>());

            Scrollbar scrollbar = scrollbarObj.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.targetGraphic = handleObj.GetComponent<Image>();
            scrollbar.handleRect = handleObj.GetComponent<RectTransform>();

            _scrollRect = viewportObj.AddComponent<ScrollRect>();
            _scrollRect.viewport = viewportRect;
            _scrollRect.content = _contentRect;
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.verticalScrollbar = scrollbar;
            _scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;
            _scrollRect.scrollSensitivity = 36f;

            // 1. Players & Match
            AddSectionHeader("PLAYERS & MATCH");
            AddOptionRow(
                "PLAYERS COUNT",
                PlayerCountLabels,
                () => FindIndex(_playerCount, PlayerCountValues),
                idx => _playerCount = PlayerCountValues[idx],
                isEditableOverride: () => IsEditableMode && _allowPlayerCountEdit);
            AddOptionRow(
                "STARTING CASH",
                StartingCashLabels,
                () => FindIndex(_startingCash, StartingCashValues),
                idx => _startingCash = StartingCashValues[idx]);
            AddOptionRow(
                "TURN TIMER",
                TurnTimerLabels,
                () => FindIndex(_turnDurationSeconds, TurnTimerValues),
                idx => _turnDurationSeconds = TurnTimerValues[idx]);

            // 2. Dice & Start
            AddSectionHeader("DICE & START");
            AddOptionRow(
                "DOUBLES ROLL AGAIN",
                OnOffLabels,
                () => _doublesRollAgain ? 0 : 1,
                idx => _doublesRollAgain = idx == 0);
            AddOptionRow(
                "3 DOUBLES TO PRISON",
                OnOffLabels,
                () => _threeDoublesToPrison ? 0 : 1,
                idx => _threeDoublesToPrison = idx == 0);
            AddOptionRow(
                "PASS START SALARY",
                PassStartLabels,
                () => FindIndex(_passStartCash, PassStartValues),
                idx => _passStartCash = PassStartValues[idx]);
            AddOptionRow(
                "LAND ON START 2x",
                OffOnLabels,
                () => _doubleStartLandingCash ? 1 : 0,
                idx => _doubleStartLandingCash = idx == 1);

            // 3. Properties & Auctions
            AddSectionHeader("PROPERTIES & AUCTIONS");
            AddOptionRow(
                "FULL COLOR SET RENT",
                MultiplierLabels,
                () => FindIndex(_fullSetRentMultiplier, MultiplierValues),
                idx => _fullSetRentMultiplier = MultiplierValues[idx]);
            AddOptionRow(
                "EVEN-BUILD RULE",
                OnOffLabels,
                () => _evenBuildRule ? 0 : 1,
                idx => _evenBuildRule = idx == 0);
            AddOptionRow(
                "MORTGAGING ALLOWED",
                OnOffLabels,
                () => _mortgageEnabled ? 0 : 1,
                idx => _mortgageEnabled = idx == 0);
            AddOptionRow(
                "AUCTIONS ON REJECT",
                OffOnLabels,
                () => _auctionsEnabled ? 1 : 0,
                idx => _auctionsEnabled = idx == 1);
            AddOptionRow(
                "AUCTION BID TIMER",
                AuctionTimeoutLabels,
                () => FindIndex(_auctionBidTimeoutSeconds, AuctionTimeoutValues),
                idx => _auctionBidTimeoutSeconds = AuctionTimeoutValues[idx],
                isEditableOverride: () => IsEditableMode && _auctionsEnabled);

            // 4. Prison & Vacation
            AddSectionHeader("PRISON & VACATION");
            AddOptionRow(
                "RENT WHILE IN PRISON",
                OnOffLabels,
                () => _rentWhileInPrison ? 0 : 1,
                idx => _rentWhileInPrison = idx == 0);
            AddOptionRow(
                "PRISON BAIL FEE",
                BailFeeLabels,
                () => FindIndex(_detentionBailAmount, BailFeeValues),
                idx => _detentionBailAmount = BailFeeValues[idx]);
            AddOptionRow(
                "VACATION JACKPOT",
                OffOnLabels,
                () => _vacationRewardEnabled ? 1 : 0,
                idx => _vacationRewardEnabled = idx == 1);
            AddOptionRow(
                "VACATION BASE POT",
                VacationPotLabels,
                () => FindIndex(_vacationReward, VacationPotValues),
                idx => _vacationReward = VacationPotValues[idx],
                isEditableOverride: () => IsEditableMode && _vacationRewardEnabled);
        }

        private void AddSectionHeader(string title)
        {
            GameObject headerObj = new GameObject($"Section_{title}", typeof(RectTransform));
            headerObj.transform.SetParent(_contentRect, false);
            LayoutElement layoutElement = headerObj.AddComponent<LayoutElement>();
            layoutElement.preferredHeight = 26f;
            layoutElement.minHeight = 26f;

            CreateText(
                "SectionTitle",
                headerObj.transform,
                title,
                10.5f,
                FontStyles.Bold,
                TextAlignmentOptions.Left,
                new Vector2(2f, 3f),
                new Vector2(416f, 18f),
                MintColor);

            GameObject lineObj = CreatePanel("Hairline", headerObj.transform, HairlineColor);
            RectTransform lineRect = lineObj.GetComponent<RectTransform>();
            lineRect.anchorMin = new Vector2(0f, 0f);
            lineRect.anchorMax = new Vector2(1f, 0f);
            lineRect.pivot = new Vector2(0.5f, 0f);
            lineRect.offsetMin = new Vector2(2f, 1f);
            lineRect.offsetMax = new Vector2(-2f, 2.5f);
            lineObj.GetComponent<Image>().raycastTarget = false;
        }

        private void AddOptionRow(
            string label,
            string[] optionLabels,
            Func<int> getSelectedIndex,
            Action<int> onSelectIndex,
            Func<bool> isEditableOverride = null)
        {
            GameObject cardObj = CreatePanel($"Row_{label}", _contentRect, CardColor);
            LayoutElement cardLayout = cardObj.AddComponent<LayoutElement>();
            cardLayout.preferredHeight = 76f;
            cardLayout.minHeight = 76f;
            Image cardImage = cardObj.GetComponent<Image>();
            RopolyUiTheme.ApplyCard(cardImage, CardColor);
            cardImage.pixelsPerUnitMultiplier = 2.4f;

            CreateText(
                "Label",
                cardObj.transform,
                label,
                11.5f,
                FontStyles.Bold,
                TextAlignmentOptions.Left,
                new Vector2(-50f, 17f),
                new Vector2(292f, 20f),
                TextLightColor);

            TMP_Text valueBadge = CreateText(
                "ActiveValue",
                cardObj.transform,
                string.Empty,
                11f,
                FontStyles.Bold,
                TextAlignmentOptions.Right,
                new Vector2(142f, 17f),
                new Vector2(110f, 20f),
                MintColor);

            GameObject pillRow = new GameObject("Pills", typeof(RectTransform));
            pillRow.transform.SetParent(cardObj.transform, false);
            RectTransform pillRowRect = pillRow.GetComponent<RectTransform>();
            pillRowRect.anchorMin = new Vector2(0.5f, 0.5f);
            pillRowRect.anchorMax = new Vector2(0.5f, 0.5f);
            pillRowRect.anchoredPosition = new Vector2(0f, -13f);
            pillRowRect.sizeDelta = new Vector2(396f, 32f);

            HorizontalLayoutGroup hLayout = pillRow.AddComponent<HorizontalLayoutGroup>();
            hLayout.spacing = 8f;
            hLayout.childAlignment = TextAnchor.MiddleCenter;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = true;
            hLayout.childForceExpandHeight = true;

            var binding = new OptionRowBinding
            {
                CardImage = cardImage,
                ValueBadge = valueBadge,
                OptionLabels = optionLabels,
                GetSelectedIndex = getSelectedIndex,
                IsRowEditable = isEditableOverride
            };

            for (int i = 0; i < optionLabels.Length; i++)
            {
                int capturedIndex = i;
                GameObject pillObj = CreatePanel($"Opt_{i}", pillRow.transform, PillInactiveColor);
                Button btn = pillObj.AddComponent<Button>();
                btn.targetGraphic = pillObj.GetComponent<Image>();
                RopolyUiTheme.ApplyButton(btn, PillInactiveColor, usePill: true);
                ConfigurePillColorBlock(btn);

                btn.onClick.AddListener(() =>
                {
                    if (!IsEditableMode)
                    {
                        return;
                    }

                    if (binding.IsRowEditable != null && !binding.IsRowEditable())
                    {
                        return;
                    }

                    onSelectIndex(capturedIndex);
                    RefreshVisualState();
                    _onRuleChangedCallback?.Invoke(BuildDraftSnapshot());
                });

                TMP_Text btnText = CreateText(
                    "Text",
                    pillObj.transform,
                    optionLabels[i],
                    11.5f,
                    FontStyles.Bold,
                    TextAlignmentOptions.Center,
                    Vector2.zero,
                    new Vector2(120f, 30f),
                    TextMutedColor);
                btnText.raycastTarget = false;

                binding.Buttons.Add(btn);
                binding.Labels.Add(btnText);
            }

            _rows.Add(binding);
        }

        private static void ConfigurePillColorBlock(Button btn)
        {
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.06f, 1.06f, 1.08f, 1f);
            cb.pressedColor = new Color(0.86f, 0.87f, 0.92f, 1f);
            cb.selectedColor = Color.white;
            // Keep locked pills vivid rather than blacked out by default disabled tint.
            cb.disabledColor = Color.white;
            btn.colors = cb;
        }

        private void BuildFooter()
        {
            // Subtle separator above footer
            GameObject footerSep = CreatePanel("FooterLine", _shell.transform, new Color(1f, 1f, 1f, 0.10f));
            RectTransform sepRect = footerSep.GetComponent<RectTransform>();
            sepRect.anchorMin = new Vector2(0f, 0f);
            sepRect.anchorMax = new Vector2(1f, 0f);
            sepRect.pivot = new Vector2(0.5f, 0f);
            sepRect.offsetMin = new Vector2(18f, 76f);
            sepRect.offsetMax = new Vector2(-18f, 77.5f);
            footerSep.GetComponent<Image>().raycastTarget = false;

            const float footerY = -342f;

            _resetButton = CreateFooterButton(
                "ResetButton",
                "RESET",
                new Vector2(-148f, footerY),
                new Vector2(124f, 44f),
                PillInactiveColor,
                Color.white,
                ResetToDefaults);

            _cancelButton = CreateFooterButton(
                "CancelButton",
                "CANCEL",
                new Vector2(-16f, footerY),
                new Vector2(118f, 44f),
                CoralColor,
                Color.white,
                Hide);

            _applyButton = CreateFooterButton(
                "ApplyButton",
                "APPLY RULES",
                new Vector2(130f, footerY),
                new Vector2(158f, 44f),
                EmeraldColor,
                Color.white,
                SaveModalRules);

            _startingGameButton = CreateFooterButton(
                "StartingGameButton",
                "STARTING THE GAME",
                new Vector2(68f, footerY),
                new Vector2(284f, 46f),
                EmeraldColor,
                Color.white,
                StartFromOwnerPreGame);

            _closeReadOnlyButton = CreateFooterButton(
                "CloseButton",
                "CLOSE",
                new Vector2(0f, footerY),
                new Vector2(190f, 44f),
                PillActiveColor,
                Color.white,
                Hide);

            _waitingBannerObj = CreatePanel("WaitingOwnerBanner", _shell.transform, BadgeWaitBgColor);
            SetRect(_waitingBannerObj.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                new Vector2(0f, footerY), new Vector2(436f, 46f));
            RopolyUiTheme.ApplyButton(_waitingBannerObj.AddComponent<Button>(), BadgeWaitBgColor, usePill: true);
            Button bannerBtn = _waitingBannerObj.GetComponent<Button>();
            bannerBtn.interactable = false;
            ConfigurePillColorBlock(bannerBtn);

            _waitingBannerText = CreateText(
                "WaitingText",
                _waitingBannerObj.transform,
                "WAITING FOR THE OWNER (PLAYER 1) TO START THE GAME",
                10.5f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                Vector2.zero,
                new Vector2(416f, 38f),
                GoldAccentColor);
        }

        private Button CreateFooterButton(
            string objName,
            string caption,
            Vector2 pos,
            Vector2 size,
            Color bgColor,
            Color textColor,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnObj = CreatePanel(objName, _shell.transform, bgColor);
            SetRect(btnObj.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), pos, size);
            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = btnObj.GetComponent<Image>();
            RopolyUiTheme.ApplyButton(btn, bgColor, usePill: true);
            btn.onClick.AddListener(onClick);

            TMP_Text lbl = CreateText(
                "Label",
                btnObj.transform,
                caption,
                13f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                Vector2.zero,
                size,
                textColor);
            lbl.raycastTarget = false;
            return btn;
        }

        private void SaveModalRules()
        {
            if (_mode != SettingsDialogMode.ModalApply)
            {
                Hide();
                return;
            }

            GameRulesetSnapshot snapshot = BuildDraftSnapshot();
            Hide();
            _onSaveCallback?.Invoke(snapshot);
        }

        private void StartFromOwnerPreGame()
        {
            if (_mode != SettingsDialogMode.OwnerPreGame)
            {
                return;
            }

            GameRulesetSnapshot snapshot = BuildDraftSnapshot();
            _onSaveCallback?.Invoke(snapshot);
        }

        private void RefreshVisualState()
        {
            bool editable = IsEditableMode;
            foreach (OptionRowBinding row in _rows)
            {
                int activeIndex = row.GetSelectedIndex != null ? row.GetSelectedIndex() : 0;
                bool rowEditable = row.IsRowEditable != null ? row.IsRowEditable() : editable;
                if (row.CardImage != null)
                {
                    row.CardImage.color = rowEditable ? CardColor : CardDimColor;
                }

                if (row.ValueBadge != null && row.OptionLabels != null &&
                    activeIndex >= 0 && activeIndex < row.OptionLabels.Length)
                {
                    row.ValueBadge.text = row.OptionLabels[activeIndex];
                    row.ValueBadge.color = rowEditable ? MintColor : new Color(0.58f, 0.78f, 0.86f, 0.9f);
                }

                StylePillGroup(row.Buttons, row.Labels, activeIndex, rowEditable);
            }

            if (_backdropClickArea != null)
            {
                _backdropClickArea.GetComponent<Image>().raycastTarget = !IsMandatoryPreGame;
            }

            if (_closeXObj != null)
            {
                _closeXObj.SetActive(!IsMandatoryPreGame);
            }

            UpdateHeaderAndFooterMode();
        }

        private void UpdateHeaderAndFooterMode()
        {
            if (_statusBadgeText != null && _statusBadgeImage != null)
            {
                switch (_mode)
                {
                    case SettingsDialogMode.OwnerPreGame:
                        _statusBadgeText.text = $"OWNER ({_ownerName})  •  EDIT RULES & PRESS STARTING THE GAME";
                        _statusBadgeText.color = MintColor;
                        _statusBadgeImage.color = BadgeOwnerBgColor;
                        break;
                    case SettingsDialogMode.WaitingPreGame:
                        _statusBadgeText.text = $"LIVE VIEW ONLY  •  WAITING FOR OWNER ({_ownerName})";
                        _statusBadgeText.color = GoldAccentColor;
                        _statusBadgeImage.color = BadgeWaitBgColor;
                        break;
                    case SettingsDialogMode.MidGameReadOnly:
                        _statusBadgeText.text = string.IsNullOrEmpty(_customNotice)
                            ? "VIEW ONLY  •  MATCH IN PROGRESS"
                            : _customNotice;
                        _statusBadgeText.color = CoralTextColor;
                        _statusBadgeImage.color = BadgeWaitBgColor;
                        break;
                    default:
                        _statusBadgeText.text = "HOST SETTINGS  •  CUSTOMIZE MATCH RULES";
                        _statusBadgeText.color = MintColor;
                        _statusBadgeImage.color = BadgeOwnerBgColor;
                        break;
                }
            }

            if (_waitingBannerText != null)
            {
                _waitingBannerText.text = $"WAITING FOR THE OWNER ({_ownerName}) TO START THE GAME";
            }

            bool isModal = _mode == SettingsDialogMode.ModalApply;
            bool isOwnerPre = _mode == SettingsDialogMode.OwnerPreGame;
            bool isWaitPre = _mode == SettingsDialogMode.WaitingPreGame;
            bool isMidRead = _mode == SettingsDialogMode.MidGameReadOnly;

            if (_resetButton != null)
            {
                _resetButton.gameObject.SetActive(isModal || isOwnerPre);
                RectTransform resetRect = _resetButton.GetComponent<RectTransform>();
                resetRect.anchoredPosition = isOwnerPre ? new Vector2(-150f, -342f) : new Vector2(-148f, -342f);
            }

            _cancelButton?.gameObject.SetActive(isModal);
            _applyButton?.gameObject.SetActive(isModal);
            _startingGameButton?.gameObject.SetActive(isOwnerPre);
            _waitingBannerObj?.SetActive(isWaitPre);
            _closeReadOnlyButton?.gameObject.SetActive(isMidRead);
        }

        private static void StylePillGroup(
            List<Button> buttons,
            List<TMP_Text> labels,
            int activeIndex,
            bool interactable)
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                bool active = i == activeIndex;
                buttons[i].interactable = interactable;

                Color pillColor = interactable
                    ? (active ? PillActiveColor : PillInactiveColor)
                    : (active ? PillActiveLockedColor : PillInactiveLockedColor);
                RopolyUiTheme.ApplyButton(buttons[i], pillColor, usePill: true);
                ConfigurePillColorBlock(buttons[i]);

                labels[i].color = active
                    ? Color.white
                    : (interactable ? TextMutedColor : TextLockedMutedColor);
            }
        }

        private GameObject CreatePanel(string objName, Transform parent, Color bgColor)
        {
            var go = new GameObject(objName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.color = bgColor;
            return go;
        }

        private TMP_Text CreateText(
            string objName,
            Transform parent,
            string content,
            float size,
            FontStyles style,
            TextAlignmentOptions align,
            Vector2 pos,
            Vector2 dims,
            Color color)
        {
            var go = new GameObject(objName, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = dims;

            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (_font != null)
            {
                tmp.font = _font;
            }

            tmp.text = content;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetRect(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }
    }
}
