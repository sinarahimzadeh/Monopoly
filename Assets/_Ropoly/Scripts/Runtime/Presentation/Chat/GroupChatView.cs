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
    /// Left-docked group chat drawer supporting live player messaging, quick reactions,
    /// unread tracking, and minimize/expand state for both local and online matches.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GroupChatView : MonoBehaviour
    {
        private static readonly Color PanelColor = new(0.075f, 0.048f, 0.155f, 0.96f);
        private static readonly Color HeaderPlateColor = new(0.105f, 0.068f, 0.215f, 0.98f);
        private static readonly Color FeedBgColor = new(0.055f, 0.036f, 0.115f, 0.90f);
        private static readonly Color BubbleColor = new(0.138f, 0.098f, 0.268f, 0.96f);
        private static readonly Color SelfBubbleColor = new(0.175f, 0.125f, 0.345f, 0.98f);
        private static readonly Color SystemBubbleColor = new(0.105f, 0.080f, 0.205f, 0.85f);
        private static readonly Color PillInactiveColor = new(0.188f, 0.142f, 0.340f, 1f);
        private static readonly Color InputBgColor = new(0.118f, 0.084f, 0.232f, 1f);
        private static readonly Color MintColor = new(0.360f, 0.895f, 0.835f, 1f);
        private static readonly Color EmeraldColor = new(0.068f, 0.605f, 0.565f, 1f);
        private static readonly Color TextLightColor = new(0.94f, 0.95f, 1f, 1f);
        private static readonly Color TextMutedColor = new(0.70f, 0.67f, 0.85f, 1f);
        private static readonly Color ScrollTrackColor = new(0.11f, 0.08f, 0.22f, 0.78f);
        private static readonly Color ScrollHandleColor = new(0.42f, 0.31f, 0.78f, 0.95f);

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
                _subtitleText.text = string.IsNullOrWhiteSpace(subtitle) ? "ALL PLAYERS" : subtitle.ToUpperInvariant();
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
            _senderChipText.text = $"AS: {style.DisplayName}";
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
                _minimizedLabelText.text = "GROUP CHAT";
            }

            if (_minimizedBadgeObj != null)
            {
                _minimizedBadgeObj.SetActive(_unreadCount > 0);
            }

            if (_minimizedBadgeText != null)
            {
                _minimizedBadgeText.text = $"{_unreadCount} NEW";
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
                new Vector2(0f, 0.5f),
                new Vector2(198f, 0f),
                new Vector2(364f, 540f));
            RopolyUiTheme.ApplyPanel(_expandedShell.GetComponent<Image>(), PanelColor);

            // Header plate
            GameObject headerPlate = CreatePanel("HeaderPlate", _expandedShell.transform, HeaderPlateColor);
            RectTransform hpRect = headerPlate.GetComponent<RectTransform>();
            hpRect.anchorMin = new Vector2(0f, 1f);
            hpRect.anchorMax = new Vector2(1f, 1f);
            hpRect.pivot = new Vector2(0.5f, 1f);
            hpRect.anchoredPosition = new Vector2(0f, -6f);
            hpRect.sizeDelta = new Vector2(-12f, 64f);
            RopolyUiTheme.ApplyCard(headerPlate.GetComponent<Image>(), HeaderPlateColor);
            headerPlate.GetComponent<Image>().raycastTarget = false;

            GameObject accentStrip = CreatePanel("MintAccent", headerPlate.transform, MintColor);
            RectTransform stripRect = accentStrip.GetComponent<RectTransform>();
            stripRect.anchorMin = new Vector2(0.5f, 1f);
            stripRect.anchorMax = new Vector2(0.5f, 1f);
            stripRect.pivot = new Vector2(0.5f, 1f);
            stripRect.anchoredPosition = new Vector2(0f, -1f);
            stripRect.sizeDelta = new Vector2(96f, 2.5f);
            accentStrip.GetComponent<Image>().raycastTarget = false;

            CreateText(
                "Title",
                headerPlate.transform,
                "GROUP CHAT",
                17f,
                FontStyles.Bold,
                TextAlignmentOptions.Left,
                new Vector2(-46f, 10f),
                new Vector2(228f, 24f),
                Color.white);

            _subtitleText = CreateText(
                "Subtitle",
                headerPlate.transform,
                "ALL PLAYERS",
                10f,
                FontStyles.Bold,
                TextAlignmentOptions.Left,
                new Vector2(-46f, -12f),
                new Vector2(228f, 16f),
                MintColor);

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
            feedBgRect.offsetMin = new Vector2(14f, 108f);
            feedBgRect.offsetMax = new Vector2(-14f, -76f);
            RopolyUiTheme.ApplyCard(feedBg.GetComponent<Image>(), FeedBgColor);

            GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewportObj.transform.SetParent(feedBg.transform, false);
            RectTransform vpRect = viewportObj.GetComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = new Vector2(8f, 8f);
            vpRect.offsetMax = new Vector2(-16f, -8f);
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
            vlg.spacing = 7f;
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
                "GROUP CHAT READY\nSAY HELLO OR TAP A QUICK REACTION",
                11.5f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                Vector2.zero,
                new Vector2(280f, 44f),
                TextMutedColor);

            BuildQuickReactionsRow();
            BuildComposeBar();
        }

        private void BuildQuickReactionsRow()
        {
            GameObject rowObj = new GameObject("QuickReactions", typeof(RectTransform));
            rowObj.transform.SetParent(_expandedShell.transform, false);
            RectTransform rowRect = rowObj.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0.5f, 0f);
            rowRect.anchorMax = new Vector2(0.5f, 0f);
            rowRect.pivot = new Vector2(0.5f, 0f);
            rowRect.anchoredPosition = new Vector2(0f, 64f);
            rowRect.sizeDelta = new Vector2(336f, 30f);

            HorizontalLayoutGroup hLayout = rowObj.AddComponent<HorizontalLayoutGroup>();
            hLayout.spacing = 6f;
            hLayout.childAlignment = TextAnchor.MiddleLeft;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = true;
            hLayout.childForceExpandHeight = true;

            _senderChipObj = CreatePanel("SenderCycleChip", rowObj.transform, PillInactiveColor);
            Button senderBtn = _senderChipObj.AddComponent<Button>();
            senderBtn.targetGraphic = _senderChipObj.GetComponent<Image>();
            RopolyUiTheme.ApplyButton(senderBtn, PillInactiveColor, usePill: true);
            senderBtn.onClick.AddListener(() =>
            {
                _onCycleLocalSender?.Invoke();
                RefreshSenderChip();
            });
            LayoutElement chipLayout = _senderChipObj.AddComponent<LayoutElement>();
            chipLayout.preferredWidth = 110f;
            chipLayout.minWidth = 96f;
            _senderChipText = CreateText(
                "ChipText",
                _senderChipObj.transform,
                "AS: PLAYER 1",
                9.5f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                Vector2.zero,
                new Vector2(104f, 26f),
                MintColor);
            _senderChipObj.SetActive(false);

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
                    10.5f,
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
            cRect.anchoredPosition = new Vector2(0f, 14f);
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
                "Message everyone...",
                12f,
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
                12f,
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

            _inputField.pointSize = 12f;
            _inputField.characterLimit = GroupChatHistory.MaxMessageLength;
            _inputField.lineType = TMP_InputField.LineType.SingleLine;
            _inputField.caretColor = MintColor;
            _inputField.selectionColor = new Color(0.455f, 0.255f, 0.925f, 0.45f);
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
            sendBtn.onClick.AddListener(SubmitCurrentInput);

            TMP_Text sendLabel = CreateText(
                "Label",
                sendObj.transform,
                "SEND",
                12f,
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
                new Vector2(0f, 0f),
                new Vector2(196f, 38f),
                new Vector2(360f, 46f));
            Button expandBtn = _minimizedBar.AddComponent<Button>();
            expandBtn.targetGraphic = _minimizedBar.GetComponent<Image>();
            RopolyUiTheme.ApplyButton(expandBtn, PanelColor, usePill: true);
            expandBtn.onClick.AddListener(() => SetExpanded(true));

            _minimizedLabelText = CreateText(
                "Label",
                _minimizedBar.transform,
                "GROUP CHAT",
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
            GameObject bubble = CreatePanel("SysBubble", _contentRect, SystemBubbleColor);
            RopolyUiTheme.ApplyCard(bubble.GetComponent<Image>(), SystemBubbleColor);
            bubble.GetComponent<Image>().raycastTarget = false;

            VerticalLayoutGroup layout = bubble.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 6, 6);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            TMP_Text txt = CreateText(
                "SystemText",
                bubble.transform,
                entry.Text,
                10.5f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.zero,
                MintColor);
            txt.textWrappingMode = TextWrappingModes.Normal;

            _messageItems.Add(bubble);
        }

        private void CreatePlayerBubble(ChatMessageEntry entry)
        {
            ChatSenderStyle style = GetSenderStyle(entry.SenderPlayerIndex, entry.SenderDisplayName);
            Color bg = style.IsLocalPlayer ? SelfBubbleColor : BubbleColor;

            GameObject bubble = CreatePanel($"Msg_{_messageItems.Count}", _contentRect, bg);
            RopolyUiTheme.ApplyCard(bubble.GetComponent<Image>(), bg);
            bubble.GetComponent<Image>().pixelsPerUnitMultiplier = 2.6f;
            bubble.GetComponent<Image>().raycastTarget = false;

            VerticalLayoutGroup layout = bubble.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(14, 10, 7, 8);
            layout.spacing = 3f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            // Colored left stripe matching sender's creature color
            GameObject stripe = CreatePanel("AccentStripe", bubble.transform, style.AccentColor);
            RectTransform sRect = stripe.GetComponent<RectTransform>();
            sRect.anchorMin = new Vector2(0f, 0f);
            sRect.anchorMax = new Vector2(0f, 1f);
            sRect.pivot = new Vector2(0f, 0.5f);
            sRect.offsetMin = new Vector2(3f, 6f);
            sRect.offsetMax = new Vector2(6f, -6f);
            stripe.GetComponent<Image>().raycastTarget = false;
            LayoutElement stripeIgnore = stripe.AddComponent<LayoutElement>();
            stripeIgnore.ignoreLayout = true;

            // Top header line: avatar dot + sender name + timestamp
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
            topLe.preferredHeight = 16f;
            topLe.minHeight = 16f;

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

            string tag = style.IsBot ? " (BOT)" : (style.IsLocalPlayer ? " (YOU)" : string.Empty);
            TMP_Text nameLbl = CreateText(
                "Sender",
                topRow.transform,
                $"{style.DisplayName}{tag}",
                11f,
                FontStyles.Bold,
                TextAlignmentOptions.Left,
                Vector2.zero,
                Vector2.zero,
                Color.Lerp(style.AccentColor, Color.white, 0.35f));
            LayoutElement nameLe = nameLbl.gameObject.AddComponent<LayoutElement>();
            nameLe.flexibleWidth = 1f;

            string localTime = entry.TimestampUtc.ToLocalTime().ToString("HH:mm");
            TMP_Text timeLbl = CreateText(
                "Time",
                topRow.transform,
                localTime,
                9.5f,
                FontStyles.Normal,
                TextAlignmentOptions.Right,
                Vector2.zero,
                Vector2.zero,
                TextMutedColor);
            LayoutElement timeLe = timeLbl.gameObject.AddComponent<LayoutElement>();
            timeLe.preferredWidth = 36f;

            // Wrapped message body
            TMP_Text bodyLbl = CreateText(
                "Body",
                bubble.transform,
                entry.Text,
                12.5f,
                FontStyles.Normal,
                TextAlignmentOptions.TopLeft,
                Vector2.zero,
                Vector2.zero,
                TextLightColor);
            bodyLbl.textWrappingMode = TextWrappingModes.Normal;

            _messageItems.Add(bubble);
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
