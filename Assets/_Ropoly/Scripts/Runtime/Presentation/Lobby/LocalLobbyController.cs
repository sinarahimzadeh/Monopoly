using System;
using System.Collections.Generic;
using Ropoly.Core.Match;
using Ropoly.Core.Rules;
using Ropoly.Infrastructure.Content;
using Ropoly.Infrastructure.Content.Players;
using Ropoly.Presentation.Board;
using Ropoly.Presentation.Chat;
using Ropoly.Presentation.Localization;
using Ropoly.Presentation.Players;
using Ropoly.Presentation.Settings;
using Ropoly.Presentation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ropoly.Presentation.Lobby
{
    [DisallowMultipleComponent]
    public sealed class LocalLobbyController : MonoBehaviour
    {
        [Header("Content")]
        [SerializeField]
        private GameRulesetDefinition _ruleset;

        [SerializeField]
        private CreatureRosterDefinition _creatureRoster;

        [Header("World")]
        [SerializeField]
        private BoardPreviewController _boardPreview;

        [SerializeField]
        private Transform _spawnedTokenRoot;

        [Header("Lobby interface")]
        [SerializeField]
        private GameObject _lobbyOverlay;

        [SerializeField]
        private TMP_Text _selectionPrompt;

        [SerializeField]
        private TMP_Text _readyStatus;

        [SerializeField]
        private Button _startButton;

        [SerializeField]
        private TMP_Text _startButtonLabel;

        [SerializeField]
        private LocalPlayerSlotView[] _playerSlots;

        [SerializeField]
        private CreatureChoiceView[] _creatureChoices;

        [SerializeField]
        private PlayerCountOptionView[] _playerCountOptions;

        [Header("In-match interface")]
        [SerializeField]
        private GameObject _matchHudPanel;

        [SerializeField]
        private PlayerHudRowView[] _hudRows;

        private LocalMatchSession _session;
        private int _activePlayerIndex;
        private readonly CreatureTokenView[] _spawnedTokens =
            new CreatureTokenView[LocalMatchSession.MaximumPlayers];

        private GameRulesetSnapshot _activeRules;
        private bool _isPreGameSetup;
        private bool _isPreGameOwner = true;
        private string _preGameOwnerName = "PLAYER 1";
        private Button _rulesButton;
        private Button _addBotButton;
        private Button _removeBotButton;
        private GameSettingsDialogView _settingsDialog;
        private Button _settingsHeaderButton;
        private Button _boardThemeButton;
        private BoardThemeDialogView _boardThemeDialog;
        private GroupChatView _groupChat;
        private Button _chatHeaderButton;
        private TMP_Text _chatHeaderLabel;
        private Action<string> _externalChatSender;
        private Action _reopenOnlinePreGameSettings;
        private int _onlineLocalSeat = -1;
        private int _localChatSenderSeat;

        private Button _playersTabButton;
        private Button _logTabButton;
        private TMP_Text _logTabLabel;
        private GameObject _hudLogPanel;
        private ScrollRect _hudLogScrollRect;
        private RectTransform _hudLogContentRect;
        private TMP_Text _hudLogText;
        private TMP_Text _hudStatusText;
        private bool _showingLogTab;

        private GameObject _myPropertiesPanel;
        private TMP_Text _myPropertiesTitleText;
        private TMP_Text _myPropertiesCountText;
        private Transform _myPropertiesContent;
        private TMP_Text _myPropertiesEmptyText;
        private Dice.DiceController _cachedDiceController;

        public bool IsPreGameSetup => _isPreGameSetup;

        public bool IsAnySettingsModalOpen =>
            (_boardThemeDialog != null && _boardThemeDialog.IsOpen) ||
            (_settingsDialog != null && _settingsDialog.IsOpen);

        public GameRulesetSnapshot ActiveRules
        {
            get
            {
                if (_activeRules == null)
                {
                    _activeRules = GameRulesetData.LoadFromPlayerPrefs(
                        _ruleset != null ? _ruleset.CreateSnapshot() : null);
                }
                return _activeRules;
            }
            set
            {
                _activeRules = value;
                if (_activeRules != null)
                {
                    GameRulesetData.SaveToPlayerPrefs(_activeRules);
                }
            }
        }

        public LocalMatchSession Session => _session;
        public int ActivePlayerIndex => _activePlayerIndex;
        public GameObject LobbyOverlay => _lobbyOverlay;
        public GameObject MatchHudPanel => _matchHudPanel;
        public IReadOnlyList<CreatureChoiceView> CreatureChoices => _creatureChoices;

        public event Action<LocalMatchSession> MatchStarted;

        private void Awake()
        {
            if (!ValidateConfiguration())
            {
                enabled = false;
                return;
            }

            List<string> creatureIds = BuildRosterCreatureIds();
            _session = CreateLocalSession(ActiveRules.PlayerCount, ActiveRules, creatureIds);
            BindInterface();
            EnsureRulesButton();
            StyleGameInterface();
            EnsureHudLogDrawer();
            EnsureMyPropertiesPanel();
            EnsureGroupChat();
            if (_boardPreview != null)
            {
                _boardPreview.RoundReportUpdated -= HandleRoundReportUpdated;
                _boardPreview.RoundReportUpdated += HandleRoundReportUpdated;
            }
            _lobbyOverlay.SetActive(true);
            _matchHudPanel.SetActive(false);
            if (_myPropertiesPanel != null)
            {
                _myPropertiesPanel.SetActive(false);
            }
            ClearSpawnedTokens();
            RefreshInterface();
        }

        public void SelectPlayer(int playerIndex)
        {
            if (_session == null ||
                _session.State.Phase != MatchPhase.Lobby ||
                playerIndex < 0 ||
                playerIndex >= _session.State.Players.Count)
            {
                return;
            }

            _activePlayerIndex = playerIndex;
            RefreshInterface();
        }

        public void SelectCreature(CreatureDefinition creature)
        {
            if (_session == null || creature == null)
            {
                return;
            }

            CreatureSelectionResult result = _session.TrySelectCreature(
                _activePlayerIndex,
                creature.CreatureId);
            if (result != CreatureSelectionResult.Success)
            {
                RefreshInterface();
                return;
            }

            int nextUnready = FindNextUnreadyPlayer(_activePlayerIndex);
            if (nextUnready >= 0)
            {
                _activePlayerIndex = nextUnready;
            }

            RefreshInterface();
        }

        public void SetPlayerCount(int playerCount)
        {
            if (_session == null || !_session.TrySetPlayerCount(playerCount))
            {
                return;
            }

            _activePlayerIndex = Mathf.Clamp(
                _activePlayerIndex,
                0,
                _session.State.Players.Count - 1);
            if (_activeRules != null && _activeRules.PlayerCount != _session.State.Players.Count)
            {
                GameRulesetData updated = GameRulesetData.FromSnapshot(_activeRules);
                updated.playerCount = _session.State.Players.Count;
                ActiveRules = updated.ToSnapshot();
            }

            RefreshInterface();
        }

        public void TogglePlayerBot(int playerIndex)
        {
            if (_session == null ||
                _session.State.Phase != MatchPhase.Lobby ||
                playerIndex < 0 ||
                playerIndex >= _session.State.Players.Count)
            {
                return;
            }

            bool nextIsBot = !_session.State.Players[playerIndex].IsBot;
            if (!_session.TrySetPlayerBot(playerIndex, nextIsBot))
            {
                return;
            }

            if (nextIsBot && string.IsNullOrWhiteSpace(_session.State.Players[playerIndex].CreatureId))
            {
                string firstFreeCreature = FindFirstAvailableCreatureId(playerIndex);
                if (!string.IsNullOrEmpty(firstFreeCreature))
                {
                    _session.TrySelectCreature(playerIndex, firstFreeCreature);
                }

                if (_activePlayerIndex == playerIndex)
                {
                    int nextUnready = FindNextUnreadyPlayer(_activePlayerIndex);
                    if (nextUnready >= 0)
                    {
                        _activePlayerIndex = nextUnready;
                    }
                }
            }

            RefreshInterface();
        }

        private string FindFirstAvailableCreatureId(int excludePlayerIndex)
        {
            if (_creatureRoster == null)
            {
                return string.Empty;
            }

            foreach (CreatureDefinition creature in _creatureRoster.Creatures)
            {
                if (!IsCreatureSelectedByAnotherPlayer(creature.CreatureId, excludePlayerIndex))
                {
                    return creature.CreatureId;
                }
            }

            return string.Empty;
        }

        public void EnterPreGameSetup()
        {
            if (_session == null || !_session.CanStart)
            {
                RefreshInterface();
                return;
            }

            _isPreGameSetup = true;
            _isPreGameOwner = true;
            _preGameOwnerName = _session.State.Players.Count > 0
                ? _session.State.Players[0].DisplayName
                : "PLAYER 1";

            EnterPreGameBoardScreen();
            OpenPreGameSettingsForLocalOwner();
        }

        public void StartMatch()
        {
            if (_session == null || !_session.TryStartMatch())
            {
                RefreshInterface();
                return;
            }

            _isPreGameSetup = false;
            ClearSpawnedTokens();
            SpawnSelectedCreatures();
            if (_settingsDialog != null && _settingsDialog.IsOpen)
            {
                _settingsDialog.Hide();
            }

            if (_boardThemeDialog != null && _boardThemeDialog.IsOpen)
            {
                _boardThemeDialog.Hide();
            }

            _lobbyOverlay.SetActive(false);
            _matchHudPanel.SetActive(true);
            if (_myPropertiesPanel != null)
            {
                _myPropertiesPanel.SetActive(true);
            }
            RefreshMatchHud();
            _boardPreview.ClearRoundReport();
            _boardPreview.SetStatusText(GameDialogCatalog.Get(GameDialogKeys.MatchReady));
            OpenGroupChatForMatch();
            MatchStarted?.Invoke(_session);
        }

        /// <summary>
        /// Builds the same match used by local play from an authoritative online lobby snapshot.
        /// When startImmediately is false, enters Pre-Game Board Setup with the Settings drawer open.
        /// </summary>
        public bool StartOnlineMatch(
            IReadOnlyList<string> creatureIds,
            GameRulesetSnapshot authoritativeRules = null,
            IReadOnlyList<bool> botFlags = null,
            bool startImmediately = true,
            bool isOnlineHost = true,
            string ownerName = null)
        {
            if (creatureIds == null ||
                creatureIds.Count < LocalMatchSession.MinimumPlayers ||
                creatureIds.Count > LocalMatchSession.MaximumPlayers)
            {
                return false;
            }

            if (authoritativeRules != null)
            {
                _activeRules = authoritativeRules;
            }

            _session = CreateLocalSession(creatureIds.Count, ActiveRules);
            BindInterface();

            for (int index = 0; index < creatureIds.Count; index++)
            {
                if (botFlags != null && index < botFlags.Count && botFlags[index])
                {
                    _session.TrySetPlayerBot(index, true);
                }

                if (_session.TrySelectCreature(index, creatureIds[index]) !=
                    CreatureSelectionResult.Success)
                {
                    Debug.LogError($"Could not apply online creature selection for player {index + 1}.", this);
                    return false;
                }
            }

            _activePlayerIndex = 0;
            SetMatchHudTitle("ONLINE MATCH");
            if (startImmediately)
            {
                StartMatch();
                return _session.State.Phase == MatchPhase.InProgress;
            }

            _isPreGameSetup = true;
            _isPreGameOwner = isOnlineHost;
            _preGameOwnerName = !string.IsNullOrWhiteSpace(ownerName)
                ? ownerName
                : (_session.State.Players.Count > 0 ? _session.State.Players[0].DisplayName : "PLAYER 1");
            EnterPreGameBoardScreen();
            return true;
        }

        private void EnterPreGameBoardScreen()
        {
            if (_boardThemeDialog != null && _boardThemeDialog.IsOpen)
            {
                _boardThemeDialog.Hide();
            }

            ClearSpawnedTokens();
            SpawnSelectedCreatures();
            _lobbyOverlay.SetActive(false);
            _matchHudPanel.SetActive(true);
            if (_myPropertiesPanel != null)
            {
                _myPropertiesPanel.SetActive(true);
            }

            _boardPreview.ClearRoundReport();
            RefreshMatchHud();
            ShowPreGameWaitingStatus();
            OpenGroupChatForPreGame();
        }

        public void ShowPreGameWaitingStatus()
        {
            string owner = string.IsNullOrWhiteSpace(_preGameOwnerName)
                ? "PLAYER 1"
                : _preGameOwnerName.ToUpperInvariant();
            _boardPreview?.SetStatusText($"WAITING FOR THE OWNER ({owner}) TO START THE GAME");
            GetDiceController()?.ShowPreGameWaiting(owner, _isPreGameOwner);
        }

        public void ApplyPreGameRulesSnapshot(
            GameRulesetSnapshot rules,
            bool saveToPrefs = true,
            bool respawnTokens = false)
        {
            if (rules == null || _session == null || _session.State.Phase != MatchPhase.Lobby)
            {
                return;
            }

            if (saveToPrefs)
            {
                ActiveRules = rules;
            }
            else
            {
                _activeRules = rules;
            }

            RebuildLobbySession(rules, respawnTokens);
            _settingsDialog?.UpdateLiveSnapshot(rules);
            ShowPreGameWaitingStatus();
        }

        public void ConfirmOwnerStartGame(GameRulesetSnapshot finalRules, bool saveToPrefs = true)
        {
            if (_session == null)
            {
                return;
            }

            if (finalRules != null)
            {
                if (saveToPrefs)
                {
                    ActiveRules = finalRules;
                }
                else
                {
                    _activeRules = finalRules;
                }

                if (_session.State.Phase == MatchPhase.Lobby)
                {
                    RebuildLobbySession(finalRules, respawnTokens: false);
                }
            }

            StartMatch();
        }

        public GameSettingsDialogView EnsureSettingsDialog()
        {
            if (_settingsDialog == null)
            {
                Transform canvasTransform = _matchHudPanel != null
                    ? _matchHudPanel.transform.parent
                    : (_lobbyOverlay != null ? _lobbyOverlay.transform.parent : null);
                _settingsDialog = GameSettingsDialogView.Install(canvasTransform);
            }

            return _settingsDialog;
        }

        private void OpenPreGameSettingsForLocalOwner()
        {
            EnsureSettingsDialog()?.OpenPreGameSetup(
                ActiveRules,
                isOwner: true,
                ownerName: _preGameOwnerName,
                allowPlayerCountEdit: true,
                onRuleChanged: updatedRules => ApplyPreGameRulesSnapshot(updatedRules, saveToPrefs: true, respawnTokens: true),
                onStartGame: finalRules => ConfirmOwnerStartGame(finalRules, saveToPrefs: true));
        }

        private void SetMatchHudTitle(string titleText)
        {
            if (_matchHudPanel == null)
            {
                return;
            }

            Transform title = _matchHudPanel.transform.Find("Title");
            TMP_Text tmp = title != null ? title.GetComponent<TMP_Text>() : null;
            if (tmp != null)
            {
                tmp.text = titleText;
            }
        }

        private void EnsureRulesButton()
        {
            if (_rulesButton != null || _startButton == null)
            {
                return;
            }

            GameObject rulesObj = Instantiate(_startButton.gameObject, _startButton.transform.parent);
            rulesObj.name = "RulesSettingsButton";
            _rulesButton = rulesObj.GetComponent<Button>();
            _rulesButton.onClick.RemoveAllListeners();
            _rulesButton.onClick.AddListener(OpenSettingsDialog);

            TMP_Text label = rulesObj.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = "RULES";
                label.fontSize = 16f;
            }

            RectTransform startRect = _startButton.transform as RectTransform;
            RectTransform rulesRect = rulesObj.transform as RectTransform;
            if (startRect != null && rulesRect != null)
            {
                startRect.sizeDelta = new Vector2(startRect.sizeDelta.x, 54f);
                rulesRect.sizeDelta = new Vector2(164f, 54f);
                rulesRect.anchoredPosition = new Vector2(
                    74f,
                    startRect.anchoredPosition.y);
            }

            RopolyUiTheme.ApplyButton(_rulesButton, RopolyUiTheme.SecondaryActionColor);
            EnsureLobbyBotButtons();
        }

        private void EnsureLobbyBotButtons()
        {
            if (_lobbyOverlay == null || _addBotButton != null)
            {
                return;
            }

            Transform lobbyPanel = _lobbyOverlay.transform.Find("LobbyPanel");
            if (lobbyPanel == null)
            {
                return;
            }

            TMP_FontAsset font = _selectionPrompt != null ? _selectionPrompt.font : null;
            _addBotButton = CreateLobbyBotPill(
                lobbyPanel,
                "AddBotButton",
                "+ ADD BOT",
                new Vector2(224f, 298f),
                new Vector2(134f, 40f),
                RopolyUiTheme.PositiveActionColor,
                font,
                AddNextBotPlayer);

            _removeBotButton = CreateLobbyBotPill(
                lobbyPanel,
                "RemoveBotButton",
                "- BOT",
                new Vector2(362f, 298f),
                new Vector2(114f, 40f),
                RopolyUiTheme.SecondaryActionColor,
                font,
                RemoveLastBotPlayer);
        }

        private static Button CreateLobbyBotPill(
            Transform parent,
            string name,
            string text,
            Vector2 anchoredPosition,
            Vector2 size,
            Color tint,
            TMP_FontAsset font,
            UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;

            Image img = go.GetComponent<Image>();
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            RopolyUiTheme.ApplyButton(btn, tint, usePill: true);

            var lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblObj.transform.SetParent(go.transform, false);
            RectTransform lblRect = lblObj.GetComponent<RectTransform>();
            lblRect.anchorMin = Vector2.zero;
            lblRect.anchorMax = Vector2.one;
            lblRect.offsetMin = Vector2.zero;
            lblRect.offsetMax = Vector2.zero;

            TextMeshProUGUI label = lblObj.GetComponent<TextMeshProUGUI>();
            if (font != null)
            {
                label.font = font;
            }

            label.text = text;
            label.fontSize = 13f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.raycastTarget = false;
            return btn;
        }

        private void AddNextBotPlayer()
        {
            if (_session == null || _session.State.Phase != MatchPhase.Lobby)
            {
                return;
            }

            IReadOnlyList<PlayerState> players = _session.State.Players;
            for (int i = 1; i < players.Count; i++)
            {
                if (!players[i].IsBot)
                {
                    TogglePlayerBot(i);
                    return;
                }
            }

            if (players.Count > 0 && !players[0].IsBot)
            {
                TogglePlayerBot(0);
            }
        }

        private void RemoveLastBotPlayer()
        {
            if (_session == null || _session.State.Phase != MatchPhase.Lobby)
            {
                return;
            }

            IReadOnlyList<PlayerState> players = _session.State.Players;
            for (int i = players.Count - 1; i >= 0; i--)
            {
                if (players[i].IsBot)
                {
                    TogglePlayerBot(i);
                    return;
                }
            }
        }

        private void StyleGameInterface()
        {
            Transform canvasTransform = _matchHudPanel != null ? _matchHudPanel.transform.parent : null;
            if (canvasTransform != null)
            {
                // Fit the two side rails and all game dialogs inside the shorter screen dimension.
                CanvasScaler scaler = canvasTransform.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                }

                HidePrototypeObject(canvasTransform, "BoardContentPanel");
                HidePrototypeObject(canvasTransform, "ValueOrderPanel");
                HidePrototypeObject(canvasTransform, "Footer");

                Transform header = canvasTransform.Find("Header");
                if (header != null)
                {
                    Image headerImage = header.GetComponent<Image>();
                    if (headerImage != null)
                    {
                        headerImage.color = Color.clear;
                        headerImage.raycastTarget = false;
                    }

                    HidePrototypeObject(header, "PreviewBadge");
                    TMP_Text wordmark = header.Find("Logo")?.GetComponent<TMP_Text>();
                    if (wordmark != null)
                    {
                        wordmark.color = RopolyUiTheme.Paper;
                        wordmark.fontSize = 27f;
                        wordmark.characterSpacing = 7f;
                        wordmark.rectTransform.anchoredPosition = new Vector2(114f, 0f);
                    }

                    Transform backButtonTransform = header.Find("BackToMenuButton");
                    if (backButtonTransform != null && backButtonTransform is RectTransform backRect)
                    {
                        backRect.sizeDelta = new Vector2(172f, 40f);
                        Button backButton = backButtonTransform.GetComponent<Button>();
                        if (backButton != null)
                        {
                            RopolyUiTheme.ApplyButton(backButton, RopolyUiTheme.SecondaryActionColor, usePill: true);
                        }

                        TMP_Text backLabel = backButtonTransform.GetComponentInChildren<TMP_Text>(true);
                        if (backLabel != null)
                        {
                            backLabel.enableAutoSizing = false;
                            backLabel.fontSize = 13f;
                        }

                        EnsureHeaderButtons(header, backButtonTransform.gameObject, backRect);
                        PlaceHeaderAction(backRect, 0, 0);
                        PlaceHeaderAction(_boardThemeButton.transform as RectTransform, 1, 0);
                        PlaceHeaderAction(_settingsHeaderButton.transform as RectTransform, 0, 1);
                        PlaceHeaderAction(_chatHeaderButton.transform as RectTransform, 1, 1);
                    }
                }
            }

            if (_lobbyOverlay != null)
            {
                RopolyUiTheme.StyleHierarchy(_lobbyOverlay.transform);

                Transform lobbyPanel = _lobbyOverlay.transform.Find("LobbyPanel");
                if (lobbyPanel != null)
                {
                    Image panelBg = lobbyPanel.GetComponent<Image>();
                    if (panelBg != null)
                    {
                        RopolyUiTheme.ApplyPanel(panelBg, RopolyUiTheme.PanelBackground);
                    }

                    Outline oldOutline = lobbyPanel.GetComponent<Outline>();
                    if (oldOutline != null)
                    {
                        Destroy(oldOutline);
                    }

                    HidePrototypeObject(lobbyPanel, "Footnote");
                    StyleSelectionPanel(lobbyPanel);
                }
            }

            if (_startButton != null)
            {
                RopolyUiTheme.ApplyButton(_startButton, RopolyUiTheme.PositiveActionColor);
            }

            if (_rulesButton != null)
            {
                RopolyUiTheme.ApplyButton(_rulesButton, RopolyUiTheme.SecondaryActionColor);
            }

            if (_matchHudPanel != null)
            {
                Image hudBg = _matchHudPanel.GetComponent<Image>();
                if (hudBg != null)
                {
                    RopolyUiTheme.ApplyPanel(hudBg, RopolyUiTheme.PanelBackground);
                }

                RectTransform hudRect = _matchHudPanel.transform as RectTransform;
                if (hudRect != null)
                {
                    hudRect.sizeDelta = new Vector2(338f, 590f);
                    hudRect.anchoredPosition = new Vector2(-190f, 120f);
                }

                Transform title = _matchHudPanel.transform.Find("Title");
                if (title != null && title.transform is RectTransform titleRect)
                {
                    titleRect.anchorMin = new Vector2(0.5f, 1f);
                    titleRect.anchorMax = new Vector2(0.5f, 1f);
                    titleRect.pivot = new Vector2(0.5f, 0.5f);
                    titleRect.anchoredPosition = new Vector2(0f, -24f);
                    titleRect.sizeDelta = new Vector2(298f, 32f);
                    TMP_Text heading = title.GetComponent<TMP_Text>();
                    heading.color = RopolyUiTheme.Paper;
                    heading.fontSize = 19f;
                    heading.characterSpacing = 4f;
                }

                Transform status = _matchHudPanel.transform.Find("Status");
                if (status != null)
                {
                    if (status.transform is RectTransform statusRect)
                    {
                        statusRect.anchorMin = new Vector2(0.5f, 1f);
                        statusRect.anchorMax = new Vector2(0.5f, 1f);
                        statusRect.pivot = new Vector2(0.5f, 0.5f);
                        statusRect.anchoredPosition = new Vector2(0f, -82f);
                        statusRect.sizeDelta = new Vector2(298f, 18f);
                    }

                    TMP_Text statusText = status.GetComponent<TMP_Text>();
                    if (statusText != null)
                    {
                        statusText.text = "Select a player to trade";
                        statusText.fontSize = 14f;
                        statusText.color = RopolyUiTheme.MutedTextColor;
                        _hudStatusText = statusText;
                    }
                }
            }

            for (int index = 0; index < _hudRows.Length; index++)
            {
                if (_hudRows[index] == null)
                {
                    continue;
                }

                RectTransform rowRect = _hudRows[index].transform as RectTransform;
                if (rowRect != null)
                {
                    rowRect.anchorMin = new Vector2(0.5f, 1f);
                    rowRect.anchorMax = new Vector2(0.5f, 1f);
                    rowRect.pivot = new Vector2(0.5f, 0.5f);
                    rowRect.sizeDelta = new Vector2(298f, 64f);
                    rowRect.anchoredPosition = new Vector2(0f, -133f - (index * 71f));
                }

                _hudRows[index].SetTurnActive(false);
            }
        }

        private static void PlaceHeaderAction(RectTransform rect, int column, int row)
        {
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(-105f - 172f * column, -38f - row * 46f);
            rect.sizeDelta = new Vector2(164f, 38f);
        }

        private void StyleSelectionPanel(Transform panel)
        {
            Image scrim = _lobbyOverlay.GetComponent<Image>();
            if (scrim != null)
            {
                scrim.sprite = null;
                scrim.color = RopolyUiTheme.Backdrop;
                scrim.rectTransform.offsetMax = Vector2.zero;
                scrim.transform.parent.Find("Header")?.SetAsLastSibling();

                Texture2D panorama = Resources.Load<Texture2D>("WorldTourPanorama");
                if (panorama != null && scrim.transform.Find("Panorama") == null)
                {
                    var background = new GameObject("Panorama", typeof(RectTransform), typeof(RawImage));
                    background.transform.SetParent(scrim.transform, false);
                    background.transform.SetAsFirstSibling();
                    var image = background.GetComponent<RawImage>();
                    image.texture = panorama;
                    image.color = new Color32(108, 132, 150, 255);
                    image.raycastTarget = false;
                    var fitter = background.AddComponent<AspectRatioFitter>();
                    fitter.aspectRatio = (float)panorama.width / panorama.height;
                    fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                }
            }

            TMP_Text title = panel.Find("Title").GetComponent<TMP_Text>();
            title.text = "Choose your crew";
            title.color = RopolyUiTheme.Paper;
            title.fontSize = 41f;
            title.alignment = TextAlignmentOptions.Left;
            title.rectTransform.anchoredPosition = new Vector2(-180f, 358f);
            HidePrototypeObject(panel, "Subtitle");

            TMP_Text count = panel.Find("PlayerCountLabel").GetComponent<TMP_Text>();
            count.rectTransform.anchoredPosition = new Vector2(-465f, 292f);
            count.alignment = TextAlignmentOptions.Left;
            count.fontSize = 16f;
            count.color = RopolyUiTheme.MutedTextColor;
            foreach (PlayerCountOptionView option in _playerCountOptions)
            {
                ((RectTransform)option.transform).anchoredPosition =
                    new Vector2(-395f + 70f * (option.PlayerCount - 2), 292f);
            }
            ((RectTransform)_addBotButton.transform).anchoredPosition = new Vector2(335f, 292f);
            ((RectTransform)_removeBotButton.transform).anchoredPosition = new Vector2(473f, 292f);

            _selectionPrompt.color = RopolyUiTheme.Brass;
            _selectionPrompt.fontSize = 18f;
            _readyStatus.color = RopolyUiTheme.MintAccent;
            _readyStatus.alignment = TextAlignmentOptions.Left;
            _readyStatus.rectTransform.anchoredPosition = new Vector2(-350f, -310f);
            _readyStatus.rectTransform.sizeDelta = new Vector2(360f, 50f);
        }

        private void EnsureHudLogDrawer()
        {
            if (_matchHudPanel == null || _hudLogPanel != null)
            {
                return;
            }

            TMP_FontAsset font = _selectionPrompt != null ? _selectionPrompt.font : null;

            // Segmented switcher row ("PLAYERS" | "MATCH LOG") directly under the HUD title
            GameObject switcher = new GameObject("HudTabSwitcher", typeof(RectTransform));
            switcher.transform.SetParent(_matchHudPanel.transform, false);
            RectTransform swRect = switcher.GetComponent<RectTransform>();
            swRect.anchorMin = new Vector2(0.5f, 1f);
            swRect.anchorMax = new Vector2(0.5f, 1f);
            swRect.pivot = new Vector2(0.5f, 0.5f);
            swRect.anchoredPosition = new Vector2(0f, -56f);
            swRect.sizeDelta = new Vector2(298f, 28f);

            _playersTabButton = CreateHudTabButton(switcher.transform, "PlayersTabButton", "PLAYERS", -76f, font, out _);
            _playersTabButton.onClick.AddListener(() => SetHudTab(showLog: false));

            _logTabButton = CreateHudTabButton(switcher.transform, "LogTabButton", "MATCH LOG", 76f, font, out _logTabLabel);
            _logTabButton.onClick.AddListener(() => SetHudTab(showLog: true));

            // Scrollable Match Log panel occupying the player list slot area when active
            GameObject logPanel = new GameObject("HudMatchLogPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ScrollRect));
            logPanel.transform.SetParent(_matchHudPanel.transform, false);
            RectTransform logRect = logPanel.GetComponent<RectTransform>();
            logRect.anchorMin = new Vector2(0.5f, 1f);
            logRect.anchorMax = new Vector2(0.5f, 1f);
            logRect.pivot = new Vector2(0.5f, 1f);
            logRect.anchoredPosition = new Vector2(0f, -96f);
            logRect.sizeDelta = new Vector2(298f, 282f);
            RopolyUiTheme.ApplyCard(logPanel.GetComponent<Image>(), RopolyUiTheme.SubPanelBackground);

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewport.transform.SetParent(logPanel.transform, false);
            RectTransform vpRect = viewport.GetComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = new Vector2(10f, 10f);
            vpRect.offsetMax = new Vector2(-10f, -10f);
            Image vpImg = viewport.GetComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.004f);

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            RectTransform contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.sizeDelta = Vector2.zero;

            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = content.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject textObj = new GameObject("LogText", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObj.transform.SetParent(content.transform, false);
            TextMeshProUGUI logText = textObj.GetComponent<TextMeshProUGUI>();
            if (font != null)
            {
                logText.font = font;
            }
            logText.fontSize = 13f;
            logText.color = new Color(0.84f, 0.87f, 0.96f, 1f);
            logText.alignment = TextAlignmentOptions.TopLeft;
            logText.textWrappingMode = TextWrappingModes.Normal;
            logText.overflowMode = TextOverflowModes.Overflow;
            logText.lineSpacing = 6f;
            logText.raycastTarget = false;
            logText.text = "No match actions recorded yet.";

            ScrollRect scroll = logPanel.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.viewport = vpRect;
            scroll.content = contentRect;
            scroll.scrollSensitivity = 24f;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            _hudLogPanel = logPanel;
            _hudLogScrollRect = scroll;
            _hudLogContentRect = contentRect;
            _hudLogText = logText;

            SetHudTab(showLog: false);
        }

        private static Button CreateHudTabButton(
            Transform parent,
            string name,
            string labelText,
            float xPos,
            TMP_FontAsset font,
            out TMP_Text label)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(xPos, 0f);
            rect.sizeDelta = new Vector2(144f, 28f);

            GameObject txtObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(go.transform, false);
            RectTransform txtRect = txtObj.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = Vector2.zero;
            txtRect.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = txtObj.GetComponent<TextMeshProUGUI>();
            if (font != null)
            {
                tmp.font = font;
            }
            tmp.text = labelText;
            tmp.fontSize = 12f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            label = tmp;

            Button btn = go.GetComponent<Button>();
            RopolyUiTheme.ApplyButton(btn, RopolyUiTheme.SecondaryActionColor, usePill: true);
            return btn;
        }

        private void SetHudTab(bool showLog)
        {
            _showingLogTab = showLog;
            if (_hudLogPanel != null)
            {
                _hudLogPanel.SetActive(showLog);
            }

            if (_hudStatusText != null)
            {
                _hudStatusText.gameObject.SetActive(!showLog);
            }

            RopolyUiTheme.ApplyButton(
                _playersTabButton,
                showLog ? RopolyUiTheme.SecondaryActionColor : RopolyUiTheme.PrimaryActionColor,
                usePill: true);
            RopolyUiTheme.ApplyButton(
                _logTabButton,
                showLog ? RopolyUiTheme.PrimaryActionColor : RopolyUiTheme.SecondaryActionColor,
                usePill: true);

            if (_session != null && _session.State.Phase != MatchPhase.Lobby)
            {
                RefreshMatchHud();
            }

            if (showLog)
            {
                ScrollHudLogToTop();
            }
        }

        private void HandleRoundReportUpdated(string reportText)
        {
            if (_hudLogText == null)
            {
                return;
            }

            bool empty = string.IsNullOrWhiteSpace(reportText);
            _hudLogText.text = empty ? "No match actions recorded yet." : reportText;

            if (_logTabLabel != null)
            {
                int lines = empty ? 0 : reportText.Split('\n').Length;
                _logTabLabel.text = lines > 0 ? $"LOG ({lines})" : "MATCH LOG";
            }

            if (_showingLogTab)
            {
                ScrollHudLogToTop();
            }
        }

        private void ScrollHudLogToTop()
        {
            if (_hudLogContentRect == null || _hudLogScrollRect == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_hudLogContentRect);
            _hudLogScrollRect.verticalNormalizedPosition = 1f;
        }

        private static void HidePrototypeObject(Transform parent, string childName)
        {
            Transform child = parent.Find(childName);
            if (child != null)
            {
                child.gameObject.SetActive(false);
            }
        }

        public void OpenSettingsDialog()
        {
            if (_boardThemeDialog != null && _boardThemeDialog.IsOpen)
            {
                _boardThemeDialog.Hide();
            }

            if (_groupChat != null && _groupChat.IsExpanded)
            {
                _groupChat.SetExpanded(false);
            }

            EnsureSettingsDialog();
            if (_isPreGameSetup)
            {
                if (_lobbyOverlay != null && !_lobbyOverlay.activeSelf &&
                    _session != null && _session.State.Phase == MatchPhase.Lobby &&
                    (_settingsDialog == null || !_settingsDialog.IsOpen))
                {
                    if (_reopenOnlinePreGameSettings != null)
                    {
                        _reopenOnlinePreGameSettings.Invoke();
                    }
                    else if (_isPreGameOwner)
                    {
                        OpenPreGameSettingsForLocalOwner();
                    }
                }

                _settingsDialog?.transform.SetAsLastSibling();
                return;
            }

            bool isEditable = _session != null && _session.State.Phase == MatchPhase.Lobby;
            string lockNotice = isEditable
                ? null
                : "MATCH IN PROGRESS  •  ONLY OWNER CAN EDIT BEFORE START";
            _settingsDialog?.Open(
                ActiveRules,
                isReadOnly: !isEditable,
                onSave: updatedRules =>
                {
                    if (_session == null || _session.State.Phase != MatchPhase.Lobby)
                    {
                        return;
                    }

                    ActiveRules = updatedRules;
                    RebuildLobbySession(updatedRules);
                },
                readOnlyNotice: lockNotice,
                allowPlayerCountEdit: true);
        }

        public void OpenBoardThemeDialog()
        {
            if (_settingsDialog != null && _settingsDialog.IsOpen)
            {
                _settingsDialog.Hide();
            }

            if (_groupChat != null && _groupChat.IsExpanded)
            {
                _groupChat.SetExpanded(false);
            }

            if (_boardPreview == null)
            {
                _boardPreview = UnityEngine.Object.FindFirstObjectByType<BoardPreviewController>();
            }

            if (_boardThemeDialog == null)
            {
                Transform canvasTransform = _matchHudPanel != null
                    ? _matchHudPanel.transform.parent
                    : (_lobbyOverlay != null ? _lobbyOverlay.transform.parent : null);
                TMP_FontAsset font = _selectionPrompt != null
                    ? _selectionPrompt.font
                    : (_hudStatusText != null ? _hudStatusText.font : null);
                _boardThemeDialog = BoardThemeDialogView.Install(canvasTransform, _boardPreview, font);
            }
            else
            {
                _boardThemeDialog.SetBoardPreview(_boardPreview);
            }

            _boardThemeDialog?.Open();
        }

        private void EnsureHeaderButtons(Transform header, GameObject templateButton, RectTransform backRect)
        {
            if (header == null || backRect == null)
            {
                return;
            }

            if (_boardThemeButton == null)
            {
                _boardThemeButton = CreateHeaderPillButton(
                    header,
                    "BoardThemeButton",
                    "BOARD THEME",
                    templateButton,
                    backRect,
                    156f,
                    OpenBoardThemeDialog);
            }

            if (_settingsHeaderButton == null && _boardThemeButton != null)
            {
                RectTransform themeRect = _boardThemeButton.GetComponent<RectTransform>();
                _settingsHeaderButton = CreateHeaderPillButton(
                    header,
                    "SettingsHeaderButton",
                    "SETTINGS",
                    templateButton,
                    themeRect,
                    132f,
                    OpenSettingsDialog);
            }

            if (_chatHeaderButton == null && _settingsHeaderButton != null)
            {
                RectTransform settingsRect = _settingsHeaderButton.GetComponent<RectTransform>();
                _chatHeaderButton = CreateHeaderPillButton(
                    header,
                    "ChatHeaderButton",
                    "CHAT",
                    templateButton,
                    settingsRect,
                    108f,
                    ToggleGroupChat);
                _chatHeaderLabel = _chatHeaderButton != null
                    ? _chatHeaderButton.GetComponentInChildren<TMP_Text>(true)
                    : null;
            }
        }

        private Button CreateHeaderPillButton(
            Transform header,
            string objectName,
            string buttonText,
            GameObject templateButton,
            RectTransform rightNeighborRect,
            float buttonWidth,
            UnityEngine.Events.UnityAction onClick)
        {
            // Build from scratch instead of cloning BackToMenuButton, which carries
            // SceneNavigationButton and a serialized persistent MainMenu click listener.
            GameObject buttonObj = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button));
            buttonObj.transform.SetParent(header, false);

            const float gap = 12f;
            RectTransform buttonRect = buttonObj.GetComponent<RectTransform>();
            buttonRect.anchorMin = rightNeighborRect.anchorMin;
            buttonRect.anchorMax = rightNeighborRect.anchorMax;
            buttonRect.pivot = rightNeighborRect.pivot;
            buttonRect.sizeDelta = new Vector2(buttonWidth, rightNeighborRect.sizeDelta.y);
            float leftEdgeOfNeighbor =
                rightNeighborRect.anchoredPosition.x - (rightNeighborRect.pivot.x * rightNeighborRect.sizeDelta.x);
            float posX = leftEdgeOfNeighbor - gap - ((1f - buttonRect.pivot.x) * buttonWidth);
            buttonRect.anchoredPosition = new Vector2(posX, rightNeighborRect.anchoredPosition.y);

            Button button = buttonObj.GetComponent<Button>();
            button.onClick.AddListener(onClick);
            RopolyUiTheme.ApplyButton(button, RopolyUiTheme.SecondaryActionColor, usePill: true);

            GameObject labelObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObj.transform.SetParent(buttonObj.transform, false);
            RectTransform labelRect = labelObj.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            TMP_Text templateLabel = templateButton != null ? templateButton.GetComponentInChildren<TMP_Text>(true) : null;
            TextMeshProUGUI label = labelObj.GetComponent<TextMeshProUGUI>();
            if (templateLabel != null && templateLabel.font != null)
            {
                label.font = templateLabel.font;
            }
            else if (_selectionPrompt != null && _selectionPrompt.font != null)
            {
                label.font = _selectionPrompt.font;
            }

            label.text = buttonText;
            label.enableAutoSizing = false;
            label.fontSize = 13f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.raycastTarget = false;
            return button;
        }

        private List<string> BuildRosterCreatureIds()
        {
            List<string> rosterIds = new List<string>(_creatureRoster.Creatures.Count);
            foreach (CreatureDefinition creature in _creatureRoster.Creatures)
            {
                rosterIds.Add(creature.CreatureId);
            }

            return rosterIds;
        }

        private LocalMatchSession CreateLocalSession(
            int playerCount,
            GameRulesetSnapshot rules,
            IReadOnlyList<string> rosterIds = null)
        {
            var board = _boardPreview.BoardDefinition.CreateSnapshot();
            IReadOnlyList<string> creatures = rosterIds ?? BuildRosterCreatureIds();
            return new LocalMatchSession(
                playerCount,
                rules.StartingCash,
                creatures,
                board,
                rules.PassStartCash,
                rules.MortgageEnabled,
                rules.TurnDurationSeconds,
                rules.DisconnectGraceSeconds,
                clock: null,
                rules.FullSetRentMultiplier,
                rules.VacationRewardEnabled,
                rules.VacationReward,
                cardDecks: null,
                rules.AuctionsEnabled,
                rules.AuctionBidTimeoutSeconds,
                rules.DoublesRollAgain,
                rules.ThreeDoublesToPrison,
                rules.DoubleStartLandingCash,
                rules.EvenBuildRule,
                rules.RentWhileInPrison,
                rules.DetentionBailAmount);
        }

        private void RebuildLobbySession(GameRulesetSnapshot rules, bool respawnTokens = false)
        {
            if (_session == null)
            {
                return;
            }

            int previousCount = _session.State.Players.Count;
            string[] currentCreatures = new string[previousCount];
            bool[] currentBots = new bool[previousCount];
            for (int i = 0; i < previousCount; i++)
            {
                currentCreatures[i] = _session.State.Players[i].CreatureId;
                currentBots[i] = _session.State.Players[i].IsBot;
            }

            int targetCount = Math.Clamp(
                rules.PlayerCount,
                LocalMatchSession.MinimumPlayers,
                LocalMatchSession.MaximumPlayers);
            _session = CreateLocalSession(targetCount, rules);
            BindInterface();

            int copyCount = Math.Min(previousCount, targetCount);
            for (int i = 0; i < copyCount; i++)
            {
                if (currentBots[i])
                {
                    _session.TrySetPlayerBot(i, true);
                }

                if (!string.IsNullOrEmpty(currentCreatures[i]))
                {
                    _session.TrySelectCreature(i, currentCreatures[i]);
                }
            }

            // Fill newly added seats when raising player count during board setup.
            for (int i = copyCount; i < targetCount; i++)
            {
                string freeCreature = FindFirstAvailableCreatureId(i);
                if (!string.IsNullOrEmpty(freeCreature))
                {
                    _session.TrySelectCreature(i, freeCreature);
                }
            }

            _activePlayerIndex = Mathf.Clamp(_activePlayerIndex, 0, targetCount - 1);
            RefreshInterface();
            RefreshMatchHud();

            if (respawnTokens && targetCount != previousCount)
            {
                ClearSpawnedTokens();
                SpawnSelectedCreatures();
            }
        }

        private bool ValidateConfiguration()
        {
            bool valid =
                _ruleset != null &&
                _ruleset.Validate().IsValid &&
                _creatureRoster != null &&
                _creatureRoster.IsValid &&
                _boardPreview != null &&
                _spawnedTokenRoot != null &&
                _lobbyOverlay != null &&
                _selectionPrompt != null &&
                _readyStatus != null &&
                _startButton != null &&
                _startButtonLabel != null &&
                _matchHudPanel != null &&
                _playerSlots != null &&
                _playerSlots.Length == LocalMatchSession.MaximumPlayers &&
                _creatureChoices != null &&
                _creatureChoices.Length == _creatureRoster.Creatures.Count &&
                _playerCountOptions != null &&
                _playerCountOptions.Length == 3 &&
                _hudRows != null &&
                _hudRows.Length == LocalMatchSession.MaximumPlayers;

            if (!valid)
            {
                Debug.LogError("Local lobby configuration is incomplete or invalid.", this);
            }

            return valid;
        }

        private void BindInterface()
        {
            for (int index = 0; index < _playerSlots.Length; index++)
            {
                _playerSlots[index].Bind(index, SelectPlayer, TogglePlayerBot);
            }

            for (int index = 0; index < _creatureChoices.Length; index++)
            {
                _creatureChoices[index].Bind(_creatureRoster.Creatures[index], SelectCreature);
            }

            foreach (PlayerCountOptionView option in _playerCountOptions)
            {
                option.Bind(SetPlayerCount);
            }

            _startButton.onClick.RemoveAllListeners();
            _startButton.onClick.AddListener(EnterPreGameSetup);
        }

        private void RefreshInterface()
        {
            if (_session == null)
            {
                return;
            }

            IReadOnlyList<PlayerState> players = _session.State.Players;
            for (int index = 0; index < _playerSlots.Length; index++)
            {
                bool included = index < players.Count;
                PlayerState player = included ? players[index] : null;
                CreatureDefinition creature = included ? FindCreature(player.CreatureId) : null;
                _playerSlots[index].Refresh(included, index == _activePlayerIndex, player, creature);
            }

            string activeCreatureId = players[_activePlayerIndex].CreatureId;
            foreach (CreatureChoiceView choice in _creatureChoices)
            {
                string creatureId = choice.Definition.CreatureId;
                bool selectedByActive = string.Equals(
                    activeCreatureId,
                    creatureId,
                    StringComparison.Ordinal);
                bool selectedByAnother = IsCreatureSelectedByAnotherPlayer(
                    creatureId,
                    _activePlayerIndex);
                choice.Refresh(selectedByActive, selectedByAnother);
            }

            foreach (PlayerCountOptionView option in _playerCountOptions)
            {
                option.Refresh(option.PlayerCount == players.Count);
            }

            int botCount = 0;
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].IsBot)
                {
                    botCount++;
                }
            }

            if (_addBotButton != null)
            {
                _addBotButton.interactable = botCount < players.Count;
            }

            if (_removeBotButton != null)
            {
                _removeBotButton.interactable = botCount > 0;
            }

            int readyCount = CountReadyPlayers();
            string slotRole = players[_activePlayerIndex].IsBot ? " (BOT)" : string.Empty;
            _selectionPrompt.text = $"{players[_activePlayerIndex].DisplayName}{slotRole}  •  CHOOSE YOUR CREATURE";
            _readyStatus.text = botCount > 0
                ? $"{readyCount} / {players.Count} READY ({botCount} BOT)"
                : $"{readyCount} / {players.Count} PLAYERS READY";
            _startButton.interactable = _session.CanStart;
            _startButtonLabel.text = _session.CanStart
                ? "START MATCH"
                : $"SELECT {players.Count - readyCount} MORE";
        }

        public void RefreshMatchHud()
        {
            IReadOnlyList<PlayerState> players = _session.State.Players;
            int activePlayerIndex = _session.State.Phase == MatchPhase.InProgress && _session.State.Turn != null
                ? _session.State.Turn.CurrentPlayerIndex
                : -1;

            for (int index = 0; index < _hudRows.Length; index++)
            {
                bool included = index < players.Count;
                _hudRows[index].gameObject.SetActive(included && !_showingLogTab);
                if (!included)
                {
                    continue;
                }

                CreatureDefinition creature = FindCreature(players[index].CreatureId);
                _hudRows[index].Refresh(players[index], creature);
                _hudRows[index].SetTurnActive(index == activePlayerIndex);
                _hudRows[index].BindClick(index, HandlePlayerRowClicked);

                if (_spawnedTokens[index] != null)
                {
                    _spawnedTokens[index].SetTurnActive(index == activePlayerIndex);
                    _spawnedTokens[index].SetEliminated(players[index].IsEliminated);
                }
            }

            RefreshMyPropertiesPanel();
            _groupChat?.RefreshSenderChip();
            Dice.DiceController dice = GetDiceController();
            dice?.PropertyDetailDialogView?.Refresh();
        }

        private void EnsureGroupChat()
        {
            if (_groupChat != null)
            {
                return;
            }

            Transform canvasTransform = _matchHudPanel != null
                ? _matchHudPanel.transform.parent
                : (_lobbyOverlay != null ? _lobbyOverlay.transform.parent : null);
            TMP_FontAsset font = _selectionPrompt != null
                ? _selectionPrompt.font
                : (_hudStatusText != null ? _hudStatusText.font : null);

            _groupChat = GroupChatView.Install(
                canvasTransform,
                ResolveChatSenderStyle,
                ResolveLocalChatSenderSeat,
                HandleChatSubmitted,
                CycleLocalChatSender,
                font);

            if (_groupChat != null)
            {
                _groupChat.UnreadCountChanged += HandleGroupChatUnreadChanged;
                _groupChat.SetVisible(false, expanded: true);
            }
        }

        public void ConfigureOnlineChat(
            int localSeatIndex,
            Action<string> sendAction,
            Action reopenPreGameSettings = null)
        {
            _onlineLocalSeat = localSeatIndex;
            _externalChatSender = sendAction;
            _reopenOnlinePreGameSettings = reopenPreGameSettings;
            EnsureGroupChat();
            UpdateGroupChatHeaderContext();
        }

        public void ClearOnlineChat()
        {
            _onlineLocalSeat = -1;
            _externalChatSender = null;
            _reopenOnlinePreGameSettings = null;
            UpdateGroupChatHeaderContext();
        }

        public void ReceiveGroupChatMessage(int senderPlayerIndex, string text)
        {
            EnsureGroupChat();
            if (_groupChat == null || string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            string senderName = _session != null &&
                                senderPlayerIndex >= 0 &&
                                senderPlayerIndex < _session.State.Players.Count
                ? _session.State.Players[senderPlayerIndex].DisplayName
                : $"PLAYER {Math.Max(1, senderPlayerIndex + 1)}";

            _groupChat.AppendPlayerMessage(senderPlayerIndex, senderName, text);
        }

        public void ToggleGroupChat()
        {
            if (_session == null || (_lobbyOverlay != null && _lobbyOverlay.activeSelf))
            {
                return;
            }

            EnsureGroupChat();
            if (_groupChat == null)
            {
                return;
            }

            if (_groupChat.IsExpanded)
            {
                _groupChat.SetExpanded(false);
                return;
            }

            if (_boardThemeDialog != null && _boardThemeDialog.IsOpen)
            {
                _boardThemeDialog.Hide();
            }

            if (_settingsDialog != null && _settingsDialog.IsOpen)
            {
                _settingsDialog.Hide();
            }

            _groupChat.SetVisible(true, expanded: true);
            _groupChat.transform.SetAsLastSibling();
        }

        private void OpenGroupChatForPreGame()
        {
            EnsureGroupChat();
            if (_groupChat == null)
            {
                return;
            }

            _groupChat.ClearMessages();
            UpdateGroupChatHeaderContext();
            _groupChat.AppendSystemMessage("PRE-GAME GROUP CHAT READY  •  SAY HELLO!");
            _groupChat.SetVisible(true, expanded: false);
        }

        private void OpenGroupChatForMatch()
        {
            EnsureGroupChat();
            if (_groupChat == null)
            {
                return;
            }

            UpdateGroupChatHeaderContext();
            _groupChat.AppendSystemMessage("Match started. Good luck, everyone!");
            _groupChat.SetVisible(true, expanded: true);
        }

        private void UpdateGroupChatHeaderContext()
        {
            if (_groupChat == null || _session == null)
            {
                return;
            }

            int playerCount = _session.State.Players.Count;
            bool isOnline = _externalChatSender != null;
            int humanCount = 0;
            for (int i = 0; i < playerCount; i++)
            {
                if (!_session.State.Players[i].IsBot)
                {
                    humanCount++;
                }
            }

            string subtitle = isOnline
                ? $"{playerCount} PLAYERS  •  LIVE ROOM CHAT"
                : $"{playerCount} PLAYERS  •  LOCAL GROUP CHAT";
            _groupChat.SetHeaderContext(subtitle, canCycleLocalSender: !isOnline && humanCount > 1);
        }

        private void HandleChatSubmitted(int senderIndex, string cleanText)
        {
            if (_externalChatSender != null)
            {
                _externalChatSender.Invoke(cleanText);
                return;
            }

            ReceiveGroupChatMessage(senderIndex, cleanText);
        }

        private int ResolveLocalChatSenderSeat()
        {
            if (_externalChatSender != null && _onlineLocalSeat >= 0)
            {
                return _onlineLocalSeat;
            }

            if (_session == null || _session.State.Players.Count == 0)
            {
                return 0;
            }

            IReadOnlyList<PlayerState> players = _session.State.Players;
            if (_localChatSenderSeat >= 0 &&
                _localChatSenderSeat < players.Count &&
                !players[_localChatSenderSeat].IsBot)
            {
                return _localChatSenderSeat;
            }

            if (_session.State.Turn != null)
            {
                int turnSeat = _session.State.Turn.CurrentPlayerIndex;
                if (turnSeat >= 0 && turnSeat < players.Count && !players[turnSeat].IsBot)
                {
                    return turnSeat;
                }
            }

            for (int i = 0; i < players.Count; i++)
            {
                if (!players[i].IsBot)
                {
                    return i;
                }
            }

            return 0;
        }

        private void CycleLocalChatSender()
        {
            if (_session == null || _session.State.Players.Count == 0)
            {
                return;
            }

            IReadOnlyList<PlayerState> players = _session.State.Players;
            int start = ResolveLocalChatSenderSeat();
            for (int offset = 1; offset <= players.Count; offset++)
            {
                int candidate = (start + offset) % players.Count;
                if (!players[candidate].IsBot)
                {
                    _localChatSenderSeat = candidate;
                    return;
                }
            }
        }

        private ChatSenderStyle ResolveChatSenderStyle(int playerIndex)
        {
            if (_session == null || playerIndex < 0 || playerIndex >= _session.State.Players.Count)
            {
                return new ChatSenderStyle(
                    $"PLAYER {Math.Max(1, playerIndex + 1)}",
                    RopolyUiTheme.MintAccent,
                    isLocalPlayer: false,
                    isBot: false);
            }

            PlayerState player = _session.State.Players[playerIndex];
            CreatureDefinition creature = FindCreature(player.CreatureId);
            Color accent = creature != null ? creature.BodyColor : RopolyUiTheme.MintAccent;
            bool isSelf = _externalChatSender != null
                ? playerIndex == _onlineLocalSeat
                : playerIndex == ResolveLocalChatSenderSeat();
            return new ChatSenderStyle(player.DisplayName, accent, isSelf, player.IsBot);
        }

        private void HandleGroupChatUnreadChanged(int unreadCount)
        {
            if (_chatHeaderLabel != null)
            {
                _chatHeaderLabel.text = unreadCount > 0 ? $"CHAT ({unreadCount})" : "CHAT";
            }
        }

        private Dice.DiceController GetDiceController()
        {
            if (_cachedDiceController == null)
            {
                _cachedDiceController = FindFirstObjectByType<Dice.DiceController>();
            }

            return _cachedDiceController;
        }

        private void EnsureMyPropertiesPanel()
        {
            if (_matchHudPanel == null || _myPropertiesPanel != null || _matchHudPanel.transform.parent == null)
            {
                return;
            }

            TMP_FontAsset font = _selectionPrompt != null ? _selectionPrompt.font : null;

            GameObject panel = new GameObject("MyPropertiesHudPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panel.transform.SetParent(_matchHudPanel.transform.parent, false);
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(1f, 0.5f);
            panelRect.anchorMax = new Vector2(1f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = new Vector2(-190f, -326f);
            panelRect.sizeDelta = new Vector2(338f, 268f);
            RopolyUiTheme.ApplyPanel(panel.GetComponent<Image>(), RopolyUiTheme.PanelBackground);

            _myPropertiesTitleText = CreatePanelLabel(panel.transform, "Title", "MY PROPERTIES", 14.5f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(-28f, 111f), new Vector2(238f, 22f), Color.white, font);
            _myPropertiesCountText = CreatePanelLabel(panel.transform, "Count", "0", 14f, FontStyles.Bold,
                TextAlignmentOptions.Right, new Vector2(124f, 111f), new Vector2(54f, 22f), RopolyUiTheme.MintAccent, font);
            CreatePanelLabel(panel.transform, "Hint", "Select a property or board tile", 13f, FontStyles.Normal,
                TextAlignmentOptions.Left, new Vector2(0f, 92f), new Vector2(298f, 15f), RopolyUiTheme.MutedTextColor, font);

            GameObject listPanel = new GameObject("PropertiesScroll", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ScrollRect));
            listPanel.transform.SetParent(panel.transform, false);
            RectTransform listRect = listPanel.GetComponent<RectTransform>();
            listRect.anchorMin = new Vector2(0.5f, 0f);
            listRect.anchorMax = new Vector2(0.5f, 0f);
            listRect.pivot = new Vector2(0.5f, 0f);
            listRect.anchoredPosition = new Vector2(0f, 14f);
            listRect.sizeDelta = new Vector2(298f, 200f);
            RopolyUiTheme.ApplyCard(listPanel.GetComponent<Image>(), RopolyUiTheme.SubPanelBackground, addShadow: false);

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewport.transform.SetParent(listPanel.transform, false);
            RectTransform vpRect = viewport.GetComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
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

            ScrollRect scroll = listPanel.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.viewport = vpRect;
            scroll.content = contentRect;
            scroll.scrollSensitivity = 24f;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            _myPropertiesEmptyText = CreatePanelLabel(listPanel.transform, "EmptyLabel",
                "No properties yet", 16f, FontStyles.Normal,
                TextAlignmentOptions.Center, Vector2.zero, new Vector2(260f, 36f), RopolyUiTheme.MutedTextColor, font);

            _myPropertiesPanel = panel;
            _myPropertiesContent = content.transform;
            _myPropertiesPanel.SetActive(_matchHudPanel.activeSelf);
        }

        private void RefreshMyPropertiesPanel()
        {
            if (_myPropertiesPanel == null || _myPropertiesContent == null || _session == null)
            {
                return;
            }

            if (_session.State.Phase != MatchPhase.InProgress || _session.State.Turn == null)
            {
                return;
            }

            for (int i = _myPropertiesContent.childCount - 1; i >= 0; i--)
            {
                Destroy(_myPropertiesContent.GetChild(i).gameObject);
            }

            Dice.DiceController dice = GetDiceController();
            int seatIndex = dice != null ? dice.GetCurrentLocalPlayerSeat() : _session.State.Turn.CurrentPlayerIndex;
            if (seatIndex < 0 || seatIndex >= _session.State.Players.Count)
            {
                seatIndex = _session.State.Turn.CurrentPlayerIndex;
            }

            PlayerState owner = _session.State.Players[seatIndex];
            IReadOnlyList<PropertyState> owned = _session.GetPropertiesOwnedBy(seatIndex);
            List<PropertyState> sorted = new List<PropertyState>(owned);
            sorted.Sort((a, b) => a.TileIndex.CompareTo(b.TileIndex));

            if (_myPropertiesTitleText != null)
            {
                bool isFixedOnlineSeat = dice != null && dice.GetCurrentLocalPlayerSeat() != _session.State.Turn.CurrentPlayerIndex;
                _myPropertiesTitleText.text = isFixedOnlineSeat
                    ? "MY PROPERTIES"
                    : $"{owner.DisplayName.ToUpperInvariant()} PROPERTIES";
            }

            if (_myPropertiesCountText != null)
            {
                _myPropertiesCountText.text = $"{sorted.Count}";
            }

            if (_myPropertiesEmptyText != null)
            {
                _myPropertiesEmptyText.gameObject.SetActive(sorted.Count == 0);
            }

            TMP_FontAsset font = _selectionPrompt != null ? _selectionPrompt.font : null;
            for (int i = 0; i < sorted.Count; i++)
            {
                PropertyState prop = sorted[i];
                CreateOwnedPropertyRow(prop, font, dice);
            }
        }

        private void CreateOwnedPropertyRow(PropertyState prop, TMP_FontAsset font, Dice.DiceController dice)
        {
            GameObject rowObj = new GameObject($"MyProp_{prop.TileIndex}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            rowObj.transform.SetParent(_myPropertiesContent, false);
            if (rowObj.transform is RectTransform rowRect)
            {
                rowRect.sizeDelta = new Vector2(0f, 36f);
            }

            LayoutElement layout = rowObj.GetComponent<LayoutElement>();
            layout.preferredHeight = 36f;
            layout.minHeight = 36f;

            Button btn = rowObj.GetComponent<Button>();
            btn.targetGraphic = rowObj.GetComponent<Image>();
            Color rowTint = prop.IsMortgaged ? new Color(0.24f, 0.13f, 0.22f, 0.96f) : RopolyUiTheme.CardBackground;
            RopolyUiTheme.ApplyButton(btn, rowTint, usePill: false, addShadow: false);

            // Country accent stripe on left edge
            Color accentColor = _boardPreview != null ? _boardPreview.GetTileAccentColor(prop.TileIndex) : RopolyUiTheme.MintAccent;
            GameObject stripe = new GameObject("Stripe", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            stripe.transform.SetParent(rowObj.transform, false);
            RectTransform stripeRect = stripe.GetComponent<RectTransform>();
            stripeRect.anchorMin = new Vector2(0f, 0.5f);
            stripeRect.anchorMax = new Vector2(0f, 0.5f);
            stripeRect.anchoredPosition = new Vector2(6f, 0f);
            stripeRect.sizeDelta = new Vector2(4f, 22f);
            Image stripeImg = stripe.GetComponent<Image>();
            stripeImg.color = prop.IsMortgaged ? new Color(0.45f, 0.45f, 0.52f, 1f) : accentColor;
            stripeImg.raycastTarget = false;

            // Framed flag / icon badge
            Sprite badgeSprite = _boardPreview != null ? _boardPreview.GetTileBadgeSprite(prop.TileIndex) : null;
            float textLeftX = 16f;
            if (badgeSprite != null)
            {
                GameObject frame = new GameObject("FlagFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                frame.transform.SetParent(rowObj.transform, false);
                RectTransform frameRect = frame.GetComponent<RectTransform>();
                frameRect.anchorMin = new Vector2(0f, 0.5f);
                frameRect.anchorMax = new Vector2(0f, 0.5f);
                frameRect.anchoredPosition = new Vector2(27f, 0f);
                frameRect.sizeDelta = new Vector2(28f, 18f);
                Image frameImg = frame.GetComponent<Image>();
                frameImg.color = new Color(0.05f, 0.03f, 0.10f, 0.92f);
                frameImg.raycastTarget = false;

                GameObject icon = new GameObject("Flag", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                icon.transform.SetParent(frame.transform, false);
                RectTransform iconRect = icon.GetComponent<RectTransform>();
                iconRect.anchorMin = Vector2.zero;
                iconRect.anchorMax = Vector2.one;
                iconRect.offsetMin = new Vector2(1.5f, 1.5f);
                iconRect.offsetMax = new Vector2(-1.5f, -1.5f);
                Image iconImg = icon.GetComponent<Image>();
                iconImg.sprite = badgeSprite;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                textLeftX = 48f;
            }

            string tileName = _boardPreview != null
                ? _boardPreview.GetTileShortDisplayName(prop.TileIndex)
                : prop.DisplayName;

            string statusTag = null;
            Color statusColor = Color.white;
            if (prop.IsMortgaged)
            {
                statusTag = "MORTGAGED";
                statusColor = new Color(1f, 0.48f, 0.44f, 1f);
            }
            else if (prop.UpgradeLevel >= 5)
            {
                statusTag = "HOTEL";
                statusColor = new Color(1f, 0.84f, 0.30f, 1f);
            }
            else if (prop.UpgradeLevel > 0)
            {
                statusTag = prop.UpgradeLevel == 1 ? "1 HOUSE" : $"{prop.UpgradeLevel} HOUSES";
                statusColor = RopolyUiTheme.MintAccent;
            }

            bool hasStatus = !string.IsNullOrEmpty(statusTag);

            GameObject nameObj = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI));
            nameObj.transform.SetParent(rowObj.transform, false);
            RectTransform nameRect = nameObj.GetComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0f, 0.5f);
            nameRect.anchorMax = new Vector2(1f, 0.5f);
            nameRect.offsetMin = new Vector2(textLeftX, -14f);
            nameRect.offsetMax = new Vector2(hasStatus ? -82f : -12f, 14f);
            TextMeshProUGUI nameTmp = nameObj.GetComponent<TextMeshProUGUI>();
            if (font != null) nameTmp.font = font;
            nameTmp.text = tileName.ToUpperInvariant();
            nameTmp.fontSize = 12f;
            nameTmp.fontStyle = FontStyles.Bold;
            nameTmp.alignment = TextAlignmentOptions.MidlineLeft;
            nameTmp.color = prop.IsMortgaged ? RopolyUiTheme.MutedTextColor : Color.white;
            nameTmp.textWrappingMode = TextWrappingModes.NoWrap;
            nameTmp.overflowMode = TextOverflowModes.Ellipsis;
            nameTmp.raycastTarget = false;

            if (hasStatus)
            {
                GameObject badgeObj = new GameObject("Badge", typeof(RectTransform), typeof(TextMeshProUGUI));
                badgeObj.transform.SetParent(rowObj.transform, false);
                RectTransform badgeRect = badgeObj.GetComponent<RectTransform>();
                badgeRect.anchorMin = new Vector2(1f, 0.5f);
                badgeRect.anchorMax = new Vector2(1f, 0.5f);
                badgeRect.anchoredPosition = new Vector2(-43f, 0f);
                badgeRect.sizeDelta = new Vector2(74f, 22f);
                TextMeshProUGUI badgeTmp = badgeObj.GetComponent<TextMeshProUGUI>();
                if (font != null) badgeTmp.font = font;
                badgeTmp.text = statusTag;
                badgeTmp.fontSize = 10f;
                badgeTmp.fontStyle = FontStyles.Bold;
                badgeTmp.alignment = TextAlignmentOptions.MidlineRight;
                badgeTmp.color = statusColor;
                badgeTmp.raycastTarget = false;
            }

            int capturedTile = prop.TileIndex;
            btn.onClick.AddListener(() => dice?.PropertyDetailDialogView?.Open(capturedTile));
        }

        private static TMP_Text CreatePanelLabel(
            Transform parent,
            string name,
            string text,
            float fontSize,
            FontStyles style,
            TextAlignmentOptions alignment,
            Vector2 anchoredPosition,
            Vector2 size,
            Color color,
            TMP_FontAsset font)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private void HandlePlayerRowClicked(int targetPlayerIndex)
        {
            if (_session == null || _session.State.Phase != MatchPhase.InProgress)
            {
                return;
            }

            var dice = FindFirstObjectByType<Dice.DiceController>();
            if (dice != null && dice.TradeDialogView != null)
            {
                int localSeat = dice.GetCurrentLocalPlayerSeat();
                if (targetPlayerIndex != localSeat)
                {
                    dice.TradeDialogView.OpenTradeDialog(localSeat, targetPlayerIndex);
                }
            }
        }

        private void SpawnSelectedCreatures()
        {
            ClearSpawnedTokens();
            if (!_boardPreview.TryGetTokenPosition(0, 0, out _))
            {
                Debug.LogError("The board has no generated start tile for player spawning.", this);
                return;
            }

            IReadOnlyList<PlayerState> players = _session.State.Players;
            for (int index = 0; index < players.Count; index++)
            {
                _boardPreview.SetPlayerTile(index, 0);
            }

            for (int index = 0; index < players.Count; index++)
            {
                CreatureDefinition creature = FindCreature(players[index].CreatureId);
                _boardPreview.TryGetTokenPosition(0, index, out Vector3 spawnPosition);
                GameObject tokenObject = Instantiate(
                    creature.TokenPrefab,
                    spawnPosition,
                    Quaternion.identity,
                    _spawnedTokenRoot);
                tokenObject.layer = 2; // Ignore Raycast so board tile clicks pass cleanly beneath tokens
                CreatureTokenView token = tokenObject.GetComponent<CreatureTokenView>();
                if (token == null)
                {
                    Debug.LogError($"Creature prefab '{creature.TokenPrefab.name}' has no token view.", creature);
                    Destroy(tokenObject);
                    continue;
                }

                token.Configure(creature, index);
                token.SetStackOrder(index);
                _spawnedTokens[index] = token;
            }
        }

        public void RefreshRestingTokenPositions(int excludePlayerIndex = -1)
        {
            if (_session == null || _boardPreview == null)
            {
                return;
            }

            IReadOnlyList<PlayerState> players = _session.State.Players;
            for (int i = 0; i < players.Count; i++)
            {
                if (i == excludePlayerIndex)
                {
                    continue;
                }

                CreatureTokenView token = _spawnedTokens[i];
                if (token != null && _boardPreview.TryGetTokenPosition(players[i].BoardPosition, i, out Vector3 targetPos))
                {
                    token.transform.position = targetPos;
                    int stackOrder = _boardPreview.GetPlayerStackRank(players[i].BoardPosition, i);
                    token.SetStackOrder(stackOrder);
                }
            }
        }

        public CreatureTokenView GetToken(int playerIndex)
        {
            if (playerIndex < 0 || playerIndex >= _spawnedTokens.Length)
            {
                return null;
            }

            return _spawnedTokens[playerIndex];
        }

        public void HidePlayerToken(int playerIndex)
        {
            CreatureTokenView token = GetToken(playerIndex);
            if (token != null)
            {
                token.gameObject.SetActive(false);
            }
        }

        public CreatureDefinition GetPlayerCreature(int playerIndex)
        {
            if (_session == null ||
                playerIndex < 0 ||
                playerIndex >= _session.State.Players.Count)
            {
                return null;
            }

            return FindCreature(_session.State.Players[playerIndex].CreatureId);
        }

        private CreatureDefinition FindCreature(string creatureId)
        {
            if (string.IsNullOrWhiteSpace(creatureId))
            {
                return null;
            }

            _creatureRoster.TryGetCreature(creatureId, out CreatureDefinition creature);
            return creature;
        }

        private bool IsCreatureSelectedByAnotherPlayer(string creatureId, int activePlayerIndex)
        {
            for (int index = 0; index < _session.State.Players.Count; index++)
            {
                if (index != activePlayerIndex &&
                    string.Equals(
                        _session.State.Players[index].CreatureId,
                        creatureId,
                        StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private int FindNextUnreadyPlayer(int currentIndex)
        {
            int count = _session.State.Players.Count;
            for (int offset = 1; offset <= count; offset++)
            {
                int candidate = (currentIndex + offset) % count;
                if (!_session.State.Players[candidate].IsReady)
                {
                    return candidate;
                }
            }

            return -1;
        }

        private int CountReadyPlayers()
        {
            int ready = 0;
            foreach (PlayerState player in _session.State.Players)
            {
                if (player.IsReady)
                {
                    ready++;
                }
            }

            return ready;
        }

        private void ClearSpawnedTokens()
        {
            Array.Clear(_spawnedTokens, 0, _spawnedTokens.Length);
            for (int index = _spawnedTokenRoot.childCount - 1; index >= 0; index--)
            {
                GameObject token = _spawnedTokenRoot.GetChild(index).gameObject;
                if (UnityEngine.Application.isPlaying)
                {
                    Destroy(token);
                }
                else
                {
                    DestroyImmediate(token);
                }
            }
        }

        public void Rematch()
        {
            if (_session == null)
            {
                return;
            }

            string[] chosenCreatures = new string[_session.State.Players.Count];
            bool[] chosenBots = new bool[_session.State.Players.Count];
            for (int i = 0; i < _session.State.Players.Count; i++)
            {
                chosenCreatures[i] = _session.State.Players[i].CreatureId;
                chosenBots[i] = _session.State.Players[i].IsBot;
            }

            for (int i = 0; i < _boardPreview.TileCount; i++)
            {
                _boardPreview.ClearTileOwner(i);
                _boardPreview.SetTileUpgradeLevel(i, 0);
            }

            ClearSpawnedTokens();

            _session = CreateLocalSession(chosenCreatures.Length, ActiveRules);

            for (int i = 0; i < chosenCreatures.Length; i++)
            {
                if (chosenBots[i])
                {
                    _session.TrySetPlayerBot(i, true);
                }

                if (!string.IsNullOrEmpty(chosenCreatures[i]))
                {
                    _session.TrySelectCreature(i, chosenCreatures[i]);
                }
            }

            _session.TryStartMatch();
            _isPreGameSetup = false;

            SpawnSelectedCreatures();
            if (_settingsDialog != null && _settingsDialog.IsOpen)
            {
                _settingsDialog.Hide();
            }

            if (_boardThemeDialog != null && _boardThemeDialog.IsOpen)
            {
                _boardThemeDialog.Hide();
            }

            _lobbyOverlay.SetActive(false);
            _matchHudPanel.SetActive(true);
            if (_myPropertiesPanel != null)
            {
                _myPropertiesPanel.SetActive(true);
            }
            RefreshMatchHud();
            _boardPreview.ClearRoundReport();
            _boardPreview.SetStatusText(GameDialogCatalog.Get(GameDialogKeys.MatchReady));
            OpenGroupChatForMatch();
            MatchStarted?.Invoke(_session);
        }

        public void ReturnToLobby()
        {
            if (_session == null)
            {
                return;
            }

            for (int i = 0; i < _boardPreview.TileCount; i++)
            {
                _boardPreview.ClearTileOwner(i);
                _boardPreview.SetTileUpgradeLevel(i, 0);
            }

            ClearSpawnedTokens();
            _isPreGameSetup = false;
            if (_settingsDialog != null && _settingsDialog.IsOpen)
            {
                _settingsDialog.Hide();
            }

            var rules = ActiveRules;
            _session = CreateLocalSession(rules.PlayerCount, rules);

            _lobbyOverlay.SetActive(true);
            _matchHudPanel.SetActive(false);
            if (_myPropertiesPanel != null)
            {
                _myPropertiesPanel.SetActive(false);
            }
            SetMatchHudTitle("LOCAL MATCH");
            _boardPreview.ClearRoundReport();
            _boardPreview.SetStatusText(GameDialogCatalog.Get(GameDialogKeys.LobbyChooseCreature));
            _groupChat?.SetVisible(false, expanded: true);
            _activePlayerIndex = 0;
            RefreshInterface();
        }
    }
}
