using System;
using System.Collections.Generic;
using Ropoly.Presentation.Board;
using Ropoly.Presentation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ropoly.Presentation.Settings
{
    [DisallowMultipleComponent]
    public sealed class BoardThemeDialogView : MonoBehaviour
    {
        private static readonly Color BackdropColor = new(0.032f, 0.018f, 0.075f, 0.28f);

        private TMP_FontAsset _font;
        private BoardPreviewController _boardPreview;
        private GameObject _overlay;
        private GameObject _shell;

        private BoardAppearanceSettings _settings;

        private readonly List<(string PresetId, Button Button, Image Background, TMP_Text NameLabel)> _presetCards = new();
        private readonly List<(BoardCardTone Tone, Button Button, Image Background, TMP_Text Label)> _cardToneButtons = new();
        private readonly List<(int FeltIndex, Button Button, Image SwatchImage, TMP_Text Label)> _feltButtons = new();

        private Button _worldMapButton;
        private Image _worldMapButtonImage;
        private TMP_Text _worldMapStateLabel;

        private Button _effectsButton;
        private Image _effectsButtonImage;
        private TMP_Text _effectsStateLabel;

        public bool IsOpen => _overlay != null && _overlay.activeSelf;

        public static BoardThemeDialogView Install(
            Transform parentCanvasTransform,
            BoardPreviewController boardPreview,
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

            var dialogObj = new GameObject("BoardThemeDialogView", typeof(RectTransform));
            dialogObj.transform.SetParent(parentCanvasTransform, false);
            var rect = dialogObj.GetComponent<RectTransform>();
            if (rect != null)
            {
                Stretch(rect);
            }

            var view = dialogObj.AddComponent<BoardThemeDialogView>();
            view._boardPreview = boardPreview != null
                ? boardPreview
                : UnityEngine.Object.FindFirstObjectByType<BoardPreviewController>();
            view._font = ResolveFont(font);
            view.BuildUi();
            view.Hide();
            return view;
        }

        public void SetBoardPreview(BoardPreviewController boardPreview)
        {
            if (boardPreview != null)
            {
                _boardPreview = boardPreview;
            }
        }

        public void Open()
        {
            if (_overlay == null)
            {
                BuildUi();
            }

            if (_boardPreview == null)
            {
                _boardPreview = UnityEngine.Object.FindFirstObjectByType<BoardPreviewController>();
            }

            _settings = _boardPreview != null
                ? _boardPreview.CurrentAppearance
                : BoardVisualThemeCatalog.LoadFromPlayerPrefs();

            transform.SetAsLastSibling();
            _overlay.SetActive(true);
            RefreshVisualState();
        }

        public void Hide()
        {
            if (_overlay != null)
            {
                _overlay.SetActive(false);
            }
        }

        private static TMP_FontAsset ResolveFont(TMP_FontAsset preferred)
        {
            if (preferred != null)
            {
                return preferred;
            }

            TMP_Text existingText = UnityEngine.Object.FindFirstObjectByType<TMP_Text>();
            return existingText != null ? existingText.font : null;
        }

        private void BuildUi()
        {
            if (_overlay != null)
            {
                Destroy(_overlay);
            }

            _presetCards.Clear();
            _cardToneButtons.Clear();
            _feltButtons.Clear();

            _overlay = CreatePanel("BoardThemeOverlay", transform, BackdropColor);
            Stretch(_overlay.GetComponent<RectTransform>());
            _overlay.GetComponent<Image>().raycastTarget = false;

            GameObject backdropClickArea = CreatePanel("BackdropClickArea", _overlay.transform, Color.clear);
            Stretch(backdropClickArea.GetComponent<RectTransform>());
            Button backdropButton = backdropClickArea.AddComponent<Button>();
            backdropButton.targetGraphic = backdropClickArea.GetComponent<Image>();
            backdropButton.transition = Selectable.Transition.None;
            backdropButton.onClick.AddListener(Hide);

            _shell = CreatePanel("BoardThemeShell", _overlay.transform, RopolyUiTheme.PanelBackground);
            // Anchor to the left edge so both the live board and right-side Players panel remain unobstructed.
            SetRect(_shell.GetComponent<RectTransform>(), new Vector2(0f, 0.5f),
                new Vector2(242f, -12f), new Vector2(448f, 590f));
            RopolyUiTheme.ApplyPanel(_shell.GetComponent<Image>(), RopolyUiTheme.PanelBackground, addShadow: true);

            // Header
            CreateText("Title", _shell.transform, "BOARD THEME & STYLE", 19f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(0f, 254f), new Vector2(416f, 32f), Color.white);
            CreateText("Subtitle", _shell.transform, "CHANGES APPLY LIVE TO THE BOARD", 11f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(0f, 228f), new Vector2(416f, 22f), RopolyUiTheme.MintAccent);

            BuildPresetsSection();
            BuildCardToneSection();
            BuildFeltSection();
            BuildTogglesSection();
            BuildFooterButtons();
        }

        private void BuildPresetsSection()
        {
            CreateText("PresetsHeader", _shell.transform, "PRESET THEMES", 12f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(-106f, 192f), new Vector2(200f, 22f), Color.white);

            BoardVisualPreset[] presets = BoardVisualThemeCatalog.Presets;
            const float cardWidth = 132f;
            const float cardHeight = 66f;
            const float horizontalSpacing = 140f;

            for (int i = 0; i < presets.Length; i++)
            {
                BoardVisualPreset preset = presets[i];
                int row = i / 3;
                int col = i % 3;
                int colsInRow = row == 0 ? Math.Min(3, presets.Length) : presets.Length - 3;
                float rowCenterOffset = (colsInRow - 1) * 0.5f;
                float posX = (col - rowCenterOffset) * horizontalSpacing;
                float posY = row == 0 ? 142f : 64f;

                GameObject cardObj = CreatePanel($"Preset_{preset.Id}", _shell.transform, RopolyUiTheme.CardBackground);
                SetRect(cardObj.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                    new Vector2(posX, posY), new Vector2(cardWidth, cardHeight));

                Image bgImage = cardObj.GetComponent<Image>();
                Button btn = cardObj.AddComponent<Button>();
                btn.targetGraphic = bgImage;
                RopolyUiTheme.ApplyButton(btn, RopolyUiTheme.CardBackground, usePill: false);

                // 3-color palette swatch strip on the left
                CreateSwatchChip($"RimSwatch_{preset.Id}", cardObj.transform, preset.BoardRimColor,
                    new Vector2(-46f, 12f), new Vector2(13f, 13f));
                CreateSwatchChip($"FeltSwatch_{preset.Id}", cardObj.transform, preset.CenterFeltColor,
                    new Vector2(-30f, 12f), new Vector2(13f, 13f));
                CreateSwatchChip($"TileSwatch_{preset.Id}", cardObj.transform, preset.TileColor,
                    new Vector2(-38f, -10f), new Vector2(29f, 12f));

                TMP_Text nameLabel = CreateText($"Name_{preset.Id}", cardObj.transform, preset.DisplayName,
                    10.5f, FontStyles.Bold, TextAlignmentOptions.Left,
                    new Vector2(21f, 12f), new Vector2(82f, 22f), Color.white);

                CreateText($"Sub_{preset.Id}", cardObj.transform, preset.Subtitle,
                    8.5f, FontStyles.Normal, TextAlignmentOptions.Left,
                    new Vector2(21f, -10f), new Vector2(82f, 24f), RopolyUiTheme.MutedTextColor);

                string capturedId = preset.Id;
                btn.onClick.AddListener(() => SelectPreset(capturedId));

                _presetCards.Add((capturedId, btn, bgImage, nameLabel));
            }
        }

        private void BuildCardToneSection()
        {
            CreateText("ToneHeader", _shell.transform, "TILE CARD SURFACE", 12f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(-106f, 2f), new Vector2(200f, 22f), Color.white);

            (BoardCardTone Tone, string Label)[] options =
            {
                (BoardCardTone.ThemeDefault, "THEME"),
                (BoardCardTone.WarmIvory, "WARM IVORY"),
                (BoardCardTone.CoolSnow, "COOL SNOW"),
                (BoardCardTone.MidnightDark, "DARK"),
            };

            const float pillWidth = 98f;
            const float spacing = 104f;
            float centerOffset = (options.Length - 1) * 0.5f;

            for (int i = 0; i < options.Length; i++)
            {
                (BoardCardTone tone, string label) = options[i];
                float posX = (i - centerOffset) * spacing;

                Button btn = CreateButton($"Tone_{tone}", _shell.transform, label,
                    new Vector2(posX, -32f), new Vector2(pillWidth, 34f),
                    RopolyUiTheme.SecondaryActionColor, 10.5f, out TMP_Text lbl);

                BoardCardTone capturedTone = tone;
                btn.onClick.AddListener(() => SelectCardTone(capturedTone));

                _cardToneButtons.Add((capturedTone, btn, btn.GetComponent<Image>(), lbl));
            }
        }

        private void BuildFeltSection()
        {
            CreateText("FeltHeader", _shell.transform, "CENTER FELT COLOR", 12f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(-106f, -74f), new Vector2(200f, 22f), Color.white);

            (string Name, Color Color)[] swatches = BoardVisualThemeCatalog.FeltSwatches;
            const float startX = -170f;
            const float stepX = 68f;
            const float posY = -108f;

            Button autoBtn = CreateButton("Felt_Auto", _shell.transform, "AUTO",
                new Vector2(startX, posY), new Vector2(62f, 34f),
                RopolyUiTheme.SecondaryActionColor, 10.5f, out TMP_Text autoLbl);
            autoBtn.onClick.AddListener(() => SelectFeltIndex(-1));
            _feltButtons.Add((-1, autoBtn, autoBtn.GetComponent<Image>(), autoLbl));

            for (int i = 0; i < swatches.Length; i++)
            {
                (string name, Color color) = swatches[i];
                float posX = startX + ((i + 1) * stepX);

                Button swatchBtn = CreateButton($"Felt_{name}", _shell.transform, name.ToUpperInvariant(),
                    new Vector2(posX, posY), new Vector2(62f, 34f),
                    color, 9f, out TMP_Text swatchLbl);

                int capturedIdx = i;
                swatchBtn.onClick.AddListener(() => SelectFeltIndex(capturedIdx));
                _feltButtons.Add((capturedIdx, swatchBtn, swatchBtn.GetComponent<Image>(), swatchLbl));
            }
        }

        private void BuildTogglesSection()
        {
            CreateToggleCard(
                "WorldMapToggle",
                new Vector2(-104f, -172f),
                "WORLD MAP",
                "CENTER WATERMARK",
                ToggleWorldMap,
                out _worldMapButton,
                out _worldMapButtonImage,
                out _worldMapStateLabel);

            CreateToggleCard(
                "EffectsToggle",
                new Vector2(104f, -172f),
                "BOARD EFFECTS",
                "POPUPS & BOUNCE",
                ToggleBoardEffects,
                out _effectsButton,
                out _effectsButtonImage,
                out _effectsStateLabel);
        }

        private void CreateToggleCard(
            string name,
            Vector2 position,
            string title,
            string subtitle,
            UnityEngine.Events.UnityAction onClick,
            out Button toggleButton,
            out Image buttonImage,
            out TMP_Text stateLabel)
        {
            GameObject card = CreatePanel(name, _shell.transform, RopolyUiTheme.CardBackground);
            SetRect(card.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), position, new Vector2(200f, 56f));
            RopolyUiTheme.ApplyCard(card.GetComponent<Image>(), RopolyUiTheme.CardBackground);

            CreateText("Label", card.transform, title, 10.5f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(-28f, 10f), new Vector2(126f, 22f), Color.white);
            CreateText("Sub", card.transform, subtitle, 8.5f, FontStyles.Normal,
                TextAlignmentOptions.Left, new Vector2(-28f, -11f), new Vector2(126f, 18f), RopolyUiTheme.MutedTextColor);

            toggleButton = CreateButton("ToggleBtn", card.transform, "ON",
                new Vector2(64f, 0f), new Vector2(56f, 32f),
                RopolyUiTheme.PositiveActionColor, 11f, out stateLabel);
            buttonImage = toggleButton.GetComponent<Image>();
            toggleButton.onClick.AddListener(onClick);
        }

        private void BuildFooterButtons()
        {
            Button resetBtn = CreateButton("ResetDefaultsButton", _shell.transform, "RESET DEFAULTS",
                new Vector2(-98f, -244f), new Vector2(178f, 42f),
                RopolyUiTheme.SecondaryActionColor, 12f, out _);
            resetBtn.onClick.AddListener(ResetToDefaults);

            Button doneBtn = CreateButton("DoneButton", _shell.transform, "DONE",
                new Vector2(98f, -244f), new Vector2(178f, 42f),
                RopolyUiTheme.PositiveActionColor, 13f, out _);
            doneBtn.onClick.AddListener(Hide);
        }

        private void SelectPreset(string presetId)
        {
            _settings.PresetId = presetId;
            _settings.CustomFeltIndex = -1;
            ApplyAndRefresh();
        }

        private void SelectCardTone(BoardCardTone tone)
        {
            _settings.CardTone = tone;
            ApplyAndRefresh();
        }

        private void SelectFeltIndex(int feltIndex)
        {
            _settings.CustomFeltIndex = feltIndex;
            ApplyAndRefresh();
        }

        private void ToggleWorldMap()
        {
            _settings.ShowWorldMap = !_settings.ShowWorldMap;
            ApplyAndRefresh();
        }

        private void ToggleBoardEffects()
        {
            _settings.EnableBoardEffects = !_settings.EnableBoardEffects;
            ApplyAndRefresh();
        }

        private void ResetToDefaults()
        {
            _settings = BoardAppearanceSettings.Default;
            ApplyAndRefresh();
        }

        private void ApplyAndRefresh()
        {
            if (_boardPreview == null)
            {
                _boardPreview = UnityEngine.Object.FindFirstObjectByType<BoardPreviewController>();
            }

            if (_boardPreview != null)
            {
                _boardPreview.ApplyAppearanceSettings(_settings, save: true);
            }
            else
            {
                BoardVisualThemeCatalog.SaveToPlayerPrefs(_settings);
            }

            RefreshVisualState();
        }

        private void RefreshVisualState()
        {
            for (int i = 0; i < _presetCards.Count; i++)
            {
                var card = _presetCards[i];
                bool selected = string.Equals(card.PresetId, _settings.PresetId, StringComparison.OrdinalIgnoreCase);
                Color bg = selected ? RopolyUiTheme.ActiveCardBackground : RopolyUiTheme.CardBackground;
                card.Background.color = bg;
                RopolyUiTheme.ApplyButton(card.Button, bg, usePill: false);
                card.NameLabel.color = selected ? RopolyUiTheme.MintAccent : Color.white;
            }

            for (int i = 0; i < _cardToneButtons.Count; i++)
            {
                var item = _cardToneButtons[i];
                bool selected = item.Tone == _settings.CardTone;
                Color bg = selected ? RopolyUiTheme.PrimaryActionColor : RopolyUiTheme.SecondaryActionColor;
                item.Background.color = bg;
                RopolyUiTheme.ApplyButton(item.Button, bg, usePill: true);
                item.Label.color = Color.white;
            }

            for (int i = 0; i < _feltButtons.Count; i++)
            {
                var item = _feltButtons[i];
                bool selected = item.FeltIndex == _settings.CustomFeltIndex;
                if (item.FeltIndex < 0)
                {
                    Color bg = selected ? RopolyUiTheme.PrimaryActionColor : RopolyUiTheme.SecondaryActionColor;
                    item.SwatchImage.color = bg;
                    RopolyUiTheme.ApplyButton(item.Button, bg, usePill: true);
                    item.Label.color = Color.white;
                }
                else
                {
                    Color swatchColor = BoardVisualThemeCatalog.FeltSwatches[item.FeltIndex].Color;
                    Color displayColor = selected ? Color.Lerp(swatchColor, Color.white, 0.22f) : swatchColor;
                    item.SwatchImage.color = displayColor;
                    RopolyUiTheme.ApplyButton(item.Button, displayColor, usePill: true);
                    item.Label.color = selected ? RopolyUiTheme.MintAccent : new Color(0.92f, 0.94f, 0.98f, 0.95f);
                }
            }

            if (_worldMapButton != null)
            {
                Color bg = _settings.ShowWorldMap ? RopolyUiTheme.PositiveActionColor : RopolyUiTheme.SecondaryActionColor;
                _worldMapButtonImage.color = bg;
                RopolyUiTheme.ApplyButton(_worldMapButton, bg, usePill: true);
                _worldMapStateLabel.text = _settings.ShowWorldMap ? "ON" : "OFF";
            }

            if (_effectsButton != null)
            {
                Color bg = _settings.EnableBoardEffects ? RopolyUiTheme.PositiveActionColor : RopolyUiTheme.SecondaryActionColor;
                _effectsButtonImage.color = bg;
                RopolyUiTheme.ApplyButton(_effectsButton, bg, usePill: true);
                _effectsStateLabel.text = _settings.EnableBoardEffects ? "ON" : "OFF";
            }
        }

        private void CreateSwatchChip(string name, Transform parent, Color color, Vector2 position, Vector2 size)
        {
            GameObject chip = CreatePanel(name, parent, color);
            SetRect(chip.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), position, size);
            Image img = chip.GetComponent<Image>();
            img.sprite = RopolyUiTheme.ButtonSprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
        }

        private GameObject CreatePanel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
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
            if (_font != null)
            {
                text.font = _font;
            }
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

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetRect(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
