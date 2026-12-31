using System;
using System.Collections.Generic;
using Ropoly.Core.Match;
using Ropoly.Presentation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ropoly.Presentation.Chat
{
    public readonly struct ChatSenderStyle
    {
        public ChatSenderStyle(string displayName, Color accentColor, bool isLocalPlayer, bool isBot)
        {
            DisplayName = displayName;
            AccentColor = accentColor;
            IsLocalPlayer = isLocalPlayer;
            IsBot = isBot;
        }

        public string DisplayName { get; }
        public Color AccentColor { get; }
        public bool IsLocalPlayer { get; }
        public bool IsBot { get; }
    }

    /// <summary>
    /// Match chat panel supporting live player messaging, quick reactions,
    /// unread tracking, and minimize/expand state for both local and online matches.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GroupChatView : MonoBehaviour
    {
        private static readonly Color PanelColor = RopolyUiTheme.PanelBackground;
        private static readonly Color HeaderPlateColor = RopolyUiTheme.CardBackground;
        private static readonly Color FeedBgColor = RopolyUiTheme.SubPanelBackground;
        private static readonly Color BubbleColor = RopolyUiTheme.CardBackground;
        private static readonly Color SelfBubbleColor = RopolyUiTheme.ActiveCardBackground;
        private static readonly Color PillInactiveColor = RopolyUiTheme.SecondaryActionColor;
        private static readonly Color InputBgColor = RopolyUiTheme.CardBackground;
        private static readonly Color MintColor = RopolyUiTheme.MintAccent;
        private static readonly Color EmeraldColor = RopolyUiTheme.PositiveActionColor;
        private static readonly Color TextLightColor = new(0.94f, 0.95f, 1f, 1f);
        private static readonly Color TextMutedColor = RopolyUiTheme.MutedTextColor;
        private static readonly Color ScrollTrackColor = RopolyUiTheme.SubPanelBackground;
        private static readonly Color ScrollHandleColor = RopolyUiTheme.ActiveCardBackground;

        private static readonly string[] QuickReactions = { "GG!", "NICE!", "DEAL?", "OOF!" };

        private readonly GroupChatHistory _history = new();
        private readonly List<GameObject> _messageItems = new();

        private TMP_FontAsset _font;
        private GameObject _root;
        private GameObject _expandedShell;
        private GameObject _minimizedBar;
        private TMP_Text _subtitleText;
        private TMP_Text _senderChipText;
        private GameObject _senderChipObj;
        private TMP_Text _minimizedLabelText;
        private TMP_Text _minimizedBadgeText;
        private GameObject _minimizedBadgeObj;
        private TMP_Text _emptyHintText;
        private ScrollRect _scrollRect;
        private RectTransform _contentRect;
        private TMP_InputField _inputField;

        private Func<int, ChatSenderStyle> _resolveSenderStyle;
        private Func<int> _resolveLocalSenderIndex;
        private Action<int, string> _onSendMessage;
        private Action _onCycleLocalSender;

        private bool _isVisible;
        private bool _isExpanded = true;
        private int _unreadCount;
        private bool _canCycleSender;

        public event Action<int> UnreadCountChanged;

        public bool IsPanelVisible => _isVisible;
        public bool IsExpanded => _isVisible && _isExpanded;
        public int UnreadCount => _unreadCount;
        public bool IsTypingFocused => _inputField != null && _inputField.isFocused;

        public static GroupChatView Install(
            Transform parentCanvasTransform,
            Func<int, ChatSenderStyle> resolveSenderStyle,
            Func<int> resolveLocalSenderIndex,
            Action<int, string> onSendMessage,
            Action onCycleLocalSender = null,
            TMP_FontAsset font = null)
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

            var rootObj = new GameObject("GroupChatView", typeof(RectTransform));
            rootObj.transform.SetParent(parentCanvasTransform, false);
            RectTransform rect = rootObj.GetComponent<RectTransform>();
            Stretch(rect);
            rect.offsetMax = new Vector2(0f, -84f);

            var view = rootObj.AddComponent<GroupChatView>();
            view._font = ResolveFont(font);
            view._resolveSenderStyle = resolveSenderStyle;
            view._resolveLocalSenderIndex = resolveLocalSenderIndex;
            view._onSendMessage = onSendMessage;
            view._onCycleLocalSender = onCycleLocalSender;
            view.BuildUi();
            view.SetVisible(false, expanded: true);
            return view;
        }

        public void SetHeaderContext(string subtitle, bool canCycleLocalSender)
        {
            _canCycleSender = canCycleLocalSender;
            if (_subtitleText != null)
            {
                _subtitleText.text = string.IsNullOrWhiteSpace(subtitle) ? "All players" : subtitle;
            }

            if (_senderChipObj != null)
            {
                _senderChipObj.SetActive(canCycleLocalSender);
            }

            RefreshSenderChip();
        }

        public void SetVisible(bool visible, bool expanded = true)
        {
            _isVisible = visible;
            if (visible)
            {
                _isExpanded = expanded;
            }

            if (_root == null)
            {
                return;
            }

            _root.SetActive(visible);
            if (!visible)
            {
                return;
            }

            ApplyExpandedState();
            RefreshSenderChip();
        }

        public void SetExpanded(bool expanded)
        {
            _isExpanded = expanded;
            if (!_isVisible)
            {
                _isVisible = true;
                _root?.SetActive(true);
            }

            ApplyExpandedState();
            RefreshSenderChip();
        }

        public void ToggleExpanded()
        {
            if (!_isVisible)
            {
                SetVisible(true, expanded: true);
                return;
            }

            SetExpanded(!_isExpanded);
        }

        public void AppendPlayerMessage(int senderPlayerIndex, string senderDisplayName, string messageText)
        {
            if (!_history.TryAddPlayerMessage(senderPlayerIndex, senderDisplayName, messageText, null, out ChatMessageEntry entry))
            {
                return;
            }

            CreateMessageBubble(entry);
            TrackUnreadIfHidden(entry.SenderPlayerIndex);
        }

        public void AppendSystemMessage(string messageText)
        {
            if (!_history.TryAddSystemMessage(messageText, null, out ChatMessageEntry entry))
            {
                return;
            }

            CreateMessageBubble(entry);
        }

        public void ClearMessages()
        {
            _history.Clear();
            for (int i = 0; i < _messageItems.Count; i++)
            {
                if (_messageItems[i] != null)
                {
                    Destroy(_messageItems[i]);
                }
            }

            _messageItems.Clear();
            if (_emptyHintText != null)
            {
                _emptyHintText.gameObject.SetActive(true);
            }

            SetUnreadCount(0);
        }

        public void RefreshSenderChip()
        {
            if (_senderChipText == null || !_canCycleSender)
            {
                return;
            }

            int idx = _resolveLocalSenderIndex != null ? _resolveLocalSenderIndex() : 0;
            ChatSenderStyle style = GetSenderStyle(idx, null);
            _senderChipText.text = $"As {style.DisplayName}";
            _senderChipText.color = Color.Lerp(style.AccentColor, Color.white, 0.35f);
        }

        private void ApplyExpandedState()
        {
            if (_expandedShell != null)
            {
                _expandedShell.SetActive(_isExpanded);
            }

            if (_minimizedBar != null)
            {
                _minimizedBar.SetActive(!_isExpanded);
            }

            if (_isExpanded)
            {
                SetUnreadCount(0);
                ScrollToBottom();
            }

            UpdateMinimizedBarLabels();
        }

        private void TrackUnreadIfHidden(int senderPlayerIndex)
        {
            int localSeat = _resolveLocalSenderIndex != null ? _resolveLocalSenderIndex() : -1;
            bool isOpenAndExpanded = _isVisible && _isExpanded;
            if (!isOpenAndExpanded && senderPlayerIndex != localSeat)
            {
                SetUnreadCount(_unreadCount + 1);
            }
        }

        private void SetUnreadCount(int count)
        {
            int next = Math.Max(0, count);
            if (_unreadCount == next)
            {
                UpdateMinimizedBarLabels();
                return;
            }

            _unreadCount = next;
            UpdateMinimizedBarLabels();
            UnreadCountChanged?.Invoke(_unreadCount);
        }

        private void UpdateMinimizedBarLabels()
        {
            if (_minimizedLabelText != null)
            {
                _minimizedLabelText.text = "Group chat";
            }

            if (_minimizedBadgeObj != null)
            {
                _minimizedBadgeObj.SetActive(_unreadCount > 0);
            }

            if (_minimizedBadgeText != null)
            {
                _minimizedBadgeText.text = $"{_unreadCount} new";
            }
        }

        private void BuildUi()
        {
            _root = gameObject;

            BuildExpandedPanel();
            BuildMinimizedBar();
        }

        private void BuildExpandedPanel()
        {
            _expandedShell = CreatePanel("GroupChatShell", transform, PanelColor);
            SetRect(
                _expandedShell.GetComponent<RectTransform>(),
                new Vector2(1f, 0f),
                new Vector2(-190f, 202f),
                new Vector2(364f, 372f));
            RopolyUiTheme.ApplyPanel(_expandedShell.GetComponent<Image>(), PanelColor);

            // Header plate
            GameObject headerPlate = CreatePanel("HeaderPlate", _expandedShell.transform, HeaderPlateColor);
            RectTransform hpRect = headerPlate.GetComponent<RectTransform>();
            hpRect.anchorMin = new Vector2(0f, 1f);
            hpRect.anchorMax = new Vector2(1f, 1f);
            hpRect.pivot = new Vector2(0.5f, 1f);
            hpRect.anchoredPosition = new Vector2(0f, -6f);
            hpRect.sizeDelta = new Vector2(-12f, 56f);
            RopolyUiTheme.ApplyCard(headerPlate.GetComponent<Image>(), HeaderPlateColor);
            headerPlate.GetComponent<Image>().raycastTarget = false;

            // A speech bubble marks the chat even when the feed is empty.
            GameObject icon = CreatePanel("ChatIcon", headerPlate.transform, MintColor);
            SetRect(icon.GetComponent<RectTransform>(), new Vector2(0f, 0.5f),
                new Vector2(27f, 2f), new Vector2(29f, 20f));
            RopolyUiTheme.ApplyCard(icon.GetComponent<Image>(), MintColor);
            icon.GetComponent<Image>().raycastTarget = false;
            GameObject tail = CreatePanel("Tail", icon.transform, MintColor);
            SetRect(tail.GetComponent<RectTransform>(), new Vector2(0.3f, 0f), Vector2.zero, new Vector2(7f, 7f));
            tail.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            tail.GetComponent<Image>().raycastTarget = false;
            for (int i = -1; i <= 1; i++)
            {
                GameObject dot = CreatePanel("Dot", icon.transform, PanelColor);
                SetRect(dot.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                    new Vector2(i * 6f, 0f), new Vector2(3f, 3f));
                dot.GetComponent<Image>().raycastTarget = false;
            }

            CreateText("Title", headerPlate.transform, "Group chat", 20f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(-60f, 9f), new Vector2(132f, 28f), Color.white);
            _subtitleText = CreateText("Subtitle", headerPlate.transform, "All players", 12f, FontStyles.Normal,
                TextAlignmentOptions.Left, new Vector2(-52f, -12f), new Vector2(148f, 18f), TextMutedColor);

            BuildSenderButton(headerPlate.transform);
            GameObject minObj = CreatePanel("MinimizeButton", headerPlate.transform, PillInactiveColor);
            SetRect(minObj.GetComponent<RectTransform>(), new Vector2(1f, 0.5f),
                new Vector2(-24f, 0f), new Vector2(30f, 28f));
            Button minBtn = minObj.AddComponent<Button>();
            minBtn.targetGraphic = minObj.GetComponent<Image>();
            RopolyUiTheme.ApplyButton(minBtn, PillInactiveColor, usePill: true);
            minBtn.onClick.AddListener(() => SetExpanded(false));
            CreateText("Dash", minObj.transform, "-", 16f, FontStyles.Bold,
                TextAlignmentOptions.Center, Vector2.zero, new Vector2(28f, 26f), Color.white);

            // Feed container
            GameObject feedBg = CreatePanel("FeedBackground", _expandedShell.transform, FeedBgColor);
            RectTransform feedBgRect = feedBg.GetComponent<RectTransform>();
            feedBgRect.anchorMin = Vector2.zero;
            feedBgRect.anchorMax = Vector2.one;
            feedBgRect.offsetMin = new Vector2(8f, 99f);
            feedBgRect.offsetMax = new Vector2(-8f, -66f);
            RopolyUiTheme.ApplyCard(feedBg.GetComponent<Image>(), FeedBgColor);

            GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewportObj.transform.SetParent(feedBg.transform, false);
            RectTransform vpRect = viewportObj.GetComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = new Vector2(8f, 8f);
            vpRect.offsetMax = new Vector2(-12f, -6f);
            viewportObj.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.004f);

            GameObject contentObj = new GameObject("Content", typeof(RectTransform));
            contentObj.transform.SetParent(viewportObj.transform, false);
            _contentRect = contentObj.GetComponent<RectTransform>();
            _contentRect.anchorMin = new Vector2(0f, 1f);
            _contentRect.anchorMax = new Vector2(1f, 1f);
            _contentRect.pivot = new Vector2(0.5f, 1f);
            _contentRect.anchoredPosition = Vector2.zero;
            _contentRect.sizeDelta = Vector2.zero;

            VerticalLayoutGroup vlg = contentObj.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(2, 2, 2, 4);
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter fitter = contentObj.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Slim Scrollbar
            GameObject sbObj = CreatePanel("Scrollbar", feedBg.transform, ScrollTrackColor);
            RectTransform sbRect = sbObj.GetComponent<RectTransform>();
            sbRect.anchorMin = new Vector2(1f, 0f);
            sbRect.anchorMax = new Vector2(1f, 1f);
            sbRect.pivot = new Vector2(1f, 0.5f);
            sbRect.offsetMin = new Vector2(-11f, 8f);
            sbRect.offsetMax = new Vector2(-5f, -8f);

            GameObject slideArea = new GameObject("SlidingArea", typeof(RectTransform));
            slideArea.transform.SetParent(sbObj.transform, false);
            Stretch(slideArea.GetComponent<RectTransform>());

            GameObject handleObj = CreatePanel("Handle", slideArea.transform, ScrollHandleColor);
            Stretch(handleObj.GetComponent<RectTransform>());

            Scrollbar scrollbar = sbObj.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.targetGraphic = handleObj.GetComponent<Image>();
            scrollbar.handleRect = handleObj.GetComponent<RectTransform>();

            _scrollRect = feedBg.AddComponent<ScrollRect>();
            _scrollRect.viewport = vpRect;
            _scrollRect.content = _contentRect;
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.verticalScrollbar = scrollbar;
            _scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;
            _scrollRect.scrollSensitivity = 28f;

            _emptyHintText = CreateText(
                "EmptyHint",
                feedBg.transform,
                "Start the conversation",
                14f,
                FontStyles.Normal,
                TextAlignmentOptions.Center,
                Vector2.zero,
                new Vector2(280f, 44f),
                TextMutedColor);

            BuildQuickReactionsRow();
            BuildComposeBar();
        }

        private void BuildSenderButton(Transform header)
        {
            _senderChipObj = CreatePanel("SenderCycleChip", header, PillInactiveColor);
            SetRect(_senderChipObj.GetComponent<RectTransform>(), new Vector2(1f, 0.5f),
                new Vector2(-102f, 0f), new Vector2(104f, 32f));
            Button senderBtn = _senderChipObj.AddComponent<Button>();
            senderBtn.targetGraphic = _senderChipObj.GetComponent<Image>();
            RopolyUiTheme.ApplyButton(senderBtn, PillInactiveColor, usePill: true);
            senderBtn.onClick.AddListener(() =>
            {
                _onCycleLocalSender?.Invoke();
                RefreshSenderChip();
            });
            _senderChipText = CreateText(
                "ChipText",
                _senderChipObj.transform,
                "As Player 1",
                12f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                Vector2.zero,
                new Vector2(94f, 26f),
                MintColor);
            _senderChipText.textWrappingMode = TextWrappingModes.NoWrap;
            _senderChipText.overflowMode = TextOverflowModes.Truncate;
            _senderChipObj.SetActive(false);
        }

        private void BuildQuickReactionsRow()
        {
            GameObject rowObj = new GameObject("QuickReactions", typeof(RectTransform));
            rowObj.transform.SetParent(_expandedShell.transform, false);
            RectTransform rowRect = rowObj.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0.5f, 0f);
            rowRect.anchorMax = new Vector2(0.5f, 0f);
            rowRect.pivot = new Vector2(0.5f, 0f);
            rowRect.anchoredPosition = new Vector2(0f, 59f);
            rowRect.sizeDelta = new Vector2(336f, 30f);

            HorizontalLayoutGroup hLayout = rowObj.AddComponent<HorizontalLayoutGroup>();
            hLayout.spacing = 6f;
            hLayout.childAlignment = TextAnchor.MiddleLeft;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = true;
            hLayout.childForceExpandHeight = true;

            for (int i = 0; i < QuickReactions.Length; i++)
            {
                string reaction = QuickReactions[i];
                GameObject pill = CreatePanel($"React_{i}", rowObj.transform, PillInactiveColor);
                Button btn = pill.AddComponent<Button>();
                btn.targetGraphic = pill.GetComponent<Image>();
                RopolyUiTheme.ApplyButton(btn, PillInactiveColor, usePill: true);
                btn.onClick.AddListener(() => SubmitText(reaction, refocusInput: false));

                TMP_Text lbl = CreateText(
                    "Label",
                    pill.transform,
                    reaction,
                    12f,
                    FontStyles.Bold,
                    TextAlignmentOptions.Center,
                    Vector2.zero,
                    new Vector2(72f, 26f),
                    TextLightColor);
                lbl.raycastTarget = false;
            }
        }

        private void BuildComposeBar()
        {
            GameObject composeObj = new GameObject("ComposeBar", typeof(RectTransform));
            composeObj.transform.SetParent(_expandedShell.transform, false);
            RectTransform cRect = composeObj.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0.5f, 0f);
            cRect.anchorMax = new Vector2(0.5f, 0f);
            cRect.pivot = new Vector2(0.5f, 0f);
            cRect.anchoredPosition = new Vector2(0f, 10f);
            cRect.sizeDelta = new Vector2(336f, 42f);

            // Input Field
            GameObject inputObj = CreatePanel("MessageInput", composeObj.transform, InputBgColor);
            RectTransform inRect = inputObj.GetComponent<RectTransform>();
            inRect.anchorMin = new Vector2(0f, 0f);
            inRect.anchorMax = new Vector2(0f, 1f);
            inRect.pivot = new Vector2(0f, 0.5f);
            inRect.anchoredPosition = Vector2.zero;
            inRect.sizeDelta = new Vector2(252f, 0f);
            RopolyUiTheme.ApplyCard(inputObj.GetComponent<Image>(), InputBgColor);
            inputObj.GetComponent<Image>().pixelsPerUnitMultiplier = 2.6f;

            GameObject textArea = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
            textArea.transform.SetParent(inputObj.transform, false);
            RectTransform taRect = textArea.GetComponent<RectTransform>();
            Stretch(taRect);
            taRect.offsetMin = new Vector2(12f, 4f);
            taRect.offsetMax = new Vector2(-10f, -4f);

            TMP_Text placeholder = CreateText(
                "Placeholder",
                textArea.transform,
                "Message the group...",
                14f,
                FontStyles.Normal,
                TextAlignmentOptions.MidlineLeft,
                Vector2.zero,
                Vector2.zero,
                TextMutedColor);
            Stretch(placeholder.rectTransform);

            TMP_Text text = CreateText(
                "Text",
                textArea.transform,
                string.Empty,
                14f,
                FontStyles.Normal,
                TextAlignmentOptions.MidlineLeft,
                Vector2.zero,
                Vector2.zero,
                TextLightColor);
            Stretch(text.rectTransform);
            text.textWrappingMode = TextWrappingModes.NoWrap;

            _inputField = inputObj.AddComponent<TMP_InputField>();
            _inputField.textViewport = taRect;
            _inputField.textComponent = text;
            _inputField.placeholder = placeholder;
            if (_font != null)
            {
                _inputField.fontAsset = _font;
            }

            _inputField.pointSize = 14f;
            _inputField.characterLimit = GroupChatHistory.MaxMessageLength;
            _inputField.lineType = TMP_InputField.LineType.SingleLine;
            _inputField.caretColor = MintColor;
            _inputField.selectionColor = new Color(MintColor.r, MintColor.g, MintColor.b, 0.32f);
            _inputField.onSubmit.AddListener(_ => SubmitCurrentInput());

            // Send Button
            GameObject sendObj = CreatePanel("SendButton", composeObj.transform, EmeraldColor);
            RectTransform sendRect = sendObj.GetComponent<RectTransform>();
            sendRect.anchorMin = new Vector2(1f, 0f);
            sendRect.anchorMax = new Vector2(1f, 1f);
            sendRect.pivot = new Vector2(1f, 0.5f);
            sendRect.anchoredPosition = Vector2.zero;
            sendRect.sizeDelta = new Vector2(76f, 0f);
            Button sendBtn = sendObj.AddComponent<Button>();
            sendBtn.targetGraphic = sendObj.GetComponent<Image>();
            RopolyUiTheme.ApplyButton(sendBtn, EmeraldColor, usePill: true);
            sendBtn.interactable = false;
            _inputField.onValueChanged.AddListener(value => sendBtn.interactable = !string.IsNullOrWhiteSpace(value));
            sendBtn.onClick.AddListener(SubmitCurrentInput);

            TMP_Text sendLabel = CreateText(
                "Label",
                sendObj.transform,
                "Send",
                15f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                Vector2.zero,
                new Vector2(72f, 36f),
                Color.white);
            sendLabel.raycastTarget = false;
        }

        private void BuildMinimizedBar()
        {
            _minimizedBar = CreatePanel("GroupChatMinimizedBar", transform, PanelColor);
            SetRect(
                _minimizedBar.GetComponent<RectTransform>(),
                new Vector2(1f, 0f),
                new Vector2(-190f, 38f),
                new Vector2(360f, 46f));
            Button expandBtn = _minimizedBar.AddComponent<Button>();
            expandBtn.targetGraphic = _minimizedBar.GetComponent<Image>();
            RopolyUiTheme.ApplyButton(expandBtn, PanelColor, usePill: true);
            expandBtn.onClick.AddListener(() => SetExpanded(true));

            _minimizedLabelText = CreateText(
                "Label",
                _minimizedBar.transform,
                "Group chat",
                13f,
                FontStyles.Bold,
                TextAlignmentOptions.Left,
                new Vector2(-58f, 0f),
                new Vector2(204f, 30f),
                Color.white);

            _minimizedBadgeObj = CreatePanel("UnreadBadge", _minimizedBar.transform, EmeraldColor);
            SetRect(_minimizedBadgeObj.GetComponent<RectTransform>(), new Vector2(1f, 0.5f),
                new Vector2(-60f, 0f), new Vector2(74f, 24f));
            RopolyUiTheme.ApplyCard(_minimizedBadgeObj.GetComponent<Image>(), EmeraldColor);
            _minimizedBadgeObj.GetComponent<Image>().raycastTarget = false;

            _minimizedBadgeText = CreateText(
                "BadgeText",
                _minimizedBadgeObj.transform,
                "0 NEW",
                10f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                Vector2.zero,
                new Vector2(70f, 20f),
                Color.white);
            _minimizedBadgeObj.SetActive(false);

            CreateText(
                "OpenHint",
                _minimizedBar.transform,
                "+",
                18f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                new Vector2(158f, 0f),
                new Vector2(28f, 28f),
                MintColor);
        }

        private void SubmitCurrentInput()
        {
            if (_inputField == null)
            {
                return;
            }

            string raw = _inputField.text;
            _inputField.text = string.Empty;
            SubmitText(raw, refocusInput: true);
        }

        private void SubmitText(string rawText, bool refocusInput)
        {
            string clean = GroupChatHistory.SanitizeMessage(rawText);
            if (!string.IsNullOrEmpty(clean))
            {
                int senderIndex = _resolveLocalSenderIndex != null ? _resolveLocalSenderIndex() : 0;
                _onSendMessage?.Invoke(senderIndex, clean);
            }

            if (refocusInput && _inputField != null && _expandedShell != null && _expandedShell.activeInHierarchy)
            {
                _inputField.ActivateInputField();
            }
        }

        private void CreateMessageBubble(ChatMessageEntry entry)
        {
            if (_contentRect == null)
            {
                return;
            }

            if (_emptyHintText != null)
            {
                _emptyHintText.gameObject.SetActive(false);
            }

            // Keep visual list bounded to match GroupChatHistory rolling window.
            while (_messageItems.Count >= GroupChatHistory.DefaultMaxEntries)
            {
                GameObject oldest = _messageItems[0];
                _messageItems.RemoveAt(0);
                if (oldest != null)
                {
                    Destroy(oldest);
                }
            }

            if (entry.IsSystem)
            {
                CreateSystemBubble(entry);
            }
            else
            {
                CreatePlayerBubble(entry);
            }

            ScrollToBottom();
        }

        private void CreateSystemBubble(ChatMessageEntry entry)
        {
            TMP_Text notice = CreateText("SystemNotice", _contentRect, entry.Text, 13f, FontStyles.Normal,
                TextAlignmentOptions.Center, Vector2.zero, Vector2.zero, TextMutedColor);
            notice.margin = new Vector4(5f, 4f, 5f, 4f);
            notice.textWrappingMode = TextWrappingModes.Normal;
            _messageItems.Add(notice.gameObject);
        }

        private void CreatePlayerBubble(ChatMessageEntry entry)
        {
            ChatSenderStyle style = GetSenderStyle(entry.SenderPlayerIndex, entry.SenderDisplayName);
            Color bg = style.IsLocalPlayer ? SelfBubbleColor : BubbleColor;

            GameObject row = new GameObject("MessageRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(_contentRect, false);
            var alignment = row.GetComponent<HorizontalLayoutGroup>();
            alignment.childAlignment = style.IsLocalPlayer ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            alignment.childControlWidth = alignment.childControlHeight = true;
            alignment.childForceExpandWidth = alignment.childForceExpandHeight = false;

            GameObject bubble = new GameObject("Message", typeof(RectTransform));
            bubble.transform.SetParent(row.transform, false);
            GameObject background = CreatePanel("Background", bubble.transform, bg);
            Image image = background.GetComponent<Image>();
            RopolyUiTheme.ApplyCard(image, bg);
            image.pixelsPerUnitMultiplier = 2.6f;
            image.raycastTarget = false;
            Stretch(image.rectTransform);
            background.AddComponent<LayoutElement>().ignoreLayout = true;

            VerticalLayoutGroup layout = bubble.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(11, 11, 6, 7);
            layout.spacing = 3f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            GameObject topRow = new GameObject("Header", typeof(RectTransform));
            topRow.transform.SetParent(bubble.transform, false);
            HorizontalLayoutGroup topLayout = topRow.AddComponent<HorizontalLayoutGroup>();
            topLayout.spacing = 6f;
            topLayout.childAlignment = TextAnchor.MiddleLeft;
            topLayout.childControlWidth = true;
            topLayout.childControlHeight = true;
            topLayout.childForceExpandWidth = false;
            topLayout.childForceExpandHeight = false;
            LayoutElement topLe = topRow.AddComponent<LayoutElement>();
            topLe.preferredHeight = 18f;
            topLe.minHeight = 18f;

            GameObject dotObj = CreatePanel("Dot", topRow.transform, style.AccentColor);
            dotObj.GetComponent<RectTransform>().sizeDelta = new Vector2(10f, 10f);
            dotObj.GetComponent<Image>().sprite = RopolyUiTheme.PillSprite;
            dotObj.GetComponent<Image>().type = Image.Type.Sliced;
            dotObj.GetComponent<Image>().raycastTarget = false;
            LayoutElement dotLe = dotObj.AddComponent<LayoutElement>();
            dotLe.preferredWidth = 10f;
            dotLe.preferredHeight = 10f;
            dotLe.minWidth = 10f;
            dotLe.minHeight = 10f;

            TMP_Text nameLbl = CreateText(
                "Sender",
                topRow.transform,
                style.DisplayName,
                12f,
                FontStyles.Bold,
                TextAlignmentOptions.Left,
                Vector2.zero,
                Vector2.zero,
                Color.Lerp(style.AccentColor, Color.white, 0.35f));
            LayoutElement nameLe = nameLbl.gameObject.AddComponent<LayoutElement>();
            nameLe.flexibleWidth = 1f;
            nameLbl.textWrappingMode = TextWrappingModes.NoWrap;
            nameLbl.overflowMode = TextOverflowModes.Truncate;

            float roleWidth = 0f;
            if (style.IsBot || style.IsLocalPlayer)
            {
                string role = style.IsBot ? "BOT" : "YOU";
                Color ink = style.IsBot ? RopolyUiTheme.Brass : MintColor;
                GameObject badge = CreatePanel("Role", topRow.transform, PanelColor);
                RopolyUiTheme.ApplyCard(badge.GetComponent<Image>(), PanelColor);
                badge.GetComponent<Image>().raycastTarget = false;
                var size = badge.AddComponent<LayoutElement>();
                size.minWidth = size.preferredWidth = 32f;
                size.minHeight = size.preferredHeight = 16f;
                CreateText("Label", badge.transform, role, 10f, FontStyles.Bold,
                    TextAlignmentOptions.Center, Vector2.zero, new Vector2(32f, 16f), ink);
                roleWidth = 38f;
            }

            string localTime = entry.TimestampUtc.ToLocalTime().ToString("HH:mm");
            TMP_Text timeLbl = CreateText(
                "Time",
                topRow.transform,
                localTime,
                11f,
                FontStyles.Normal,
                TextAlignmentOptions.Right,
                Vector2.zero,
                Vector2.zero,
                TextMutedColor);
            LayoutElement timeLe = timeLbl.gameObject.AddComponent<LayoutElement>();
            timeLe.minWidth = timeLe.preferredWidth = 36f;

            // Wrapped message body
            TMP_Text bodyLbl = CreateText(
                "Body",
                bubble.transform,
                entry.Text,
                15f,
                FontStyles.Normal,
                TextAlignmentOptions.TopLeft,
                Vector2.zero,
                Vector2.zero,
                TextLightColor);
            bodyLbl.textWrappingMode = TextWrappingModes.Normal;

            float headerWidth = nameLbl.preferredWidth + roleWidth + 58f;
            float bodyWidth = bodyLbl.GetPreferredValues(entry.Text, float.PositiveInfinity, float.PositiveInfinity).x;
            var bubbleSize = bubble.AddComponent<LayoutElement>();
            bubbleSize.flexibleWidth = 0f;
            bubbleSize.minWidth = 0f;
            bubbleSize.preferredWidth = Mathf.Clamp(Mathf.Max(headerWidth, bodyWidth) + 22f, 146f, 281f);
            _messageItems.Add(row);
        }

        private ChatSenderStyle GetSenderStyle(int playerIndex, string fallbackName)
        {
            if (_resolveSenderStyle != null)
            {
                return _resolveSenderStyle(playerIndex);
            }

            string name = string.IsNullOrWhiteSpace(fallbackName)
                ? $"PLAYER {Math.Max(1, playerIndex + 1)}"
                : fallbackName;
            return new ChatSenderStyle(name, MintColor, false, false);
        }

        private void ScrollToBottom()
        {
            if (_contentRect == null || _scrollRect == null || !gameObject.activeInHierarchy)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRect);
            _scrollRect.verticalNormalizedPosition = 0f;
        }

        private static TMP_FontAsset ResolveFont(TMP_FontAsset preferred)
        {
            if (preferred != null)
            {
                return preferred;
            }

            TMP_Text existing = UnityEngine.Object.FindFirstObjectByType<TMP_Text>(FindObjectsInactive.Include);
            return existing != null ? existing.font : null;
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

            tmp.richText = false;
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
