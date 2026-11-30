using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ropoly.Presentation.UI
{
    /// <summary>
    /// Shared modern midnight-glass UI palette, crisp SDF squircle/pill 9-slice sprites,
    /// and consistent styling helpers across menus, HUD, and modals.
    /// </summary>
    public static class RopolyUiTheme
    {
        public static readonly Color PanelBackground = new Color(0.082f, 0.052f, 0.165f, 0.92f);
        public static readonly Color SubPanelBackground = new Color(0.056f, 0.036f, 0.118f, 0.86f);
        public static readonly Color CardBackground = new Color(0.128f, 0.088f, 0.248f, 0.94f);
        public static readonly Color ActiveCardBackground = new Color(0.218f, 0.152f, 0.405f, 1f);
        public static readonly Color DisabledCardBackground = new Color(0.072f, 0.050f, 0.145f, 0.82f);

        public static readonly Color PrimaryActionColor = new Color(0.427f, 0.231f, 0.878f, 1f);
        public static readonly Color PositiveActionColor = new Color(0.071f, 0.561f, 0.580f, 1f);
        public static readonly Color SecondaryActionColor = new Color(0.149f, 0.106f, 0.278f, 0.96f);
        public static readonly Color TradeActionColor = new Color(0.784f, 0.478f, 0.098f, 1f);
        public static readonly Color DangerActionColor = new Color(0.784f, 0.137f, 0.282f, 1f);
        public static readonly Color MintAccent = new Color(0.360f, 0.895f, 0.835f, 1f);
        public static readonly Color MutedTextColor = new Color(0.68f, 0.64f, 0.82f, 1f);

        private static Sprite _panelSprite;
        private static Sprite _cardSprite;
        private static Sprite _buttonSprite;
        private static Sprite _pillSprite;

        public static Sprite PanelSprite =>
            _panelSprite ??= CreateCrispRoundedSprite(
                size: 256,
                cornerRadius: 40f,
                sliceBorder: 46,
                topBrightness: 1.0f,
                bottomBrightness: 0.97f,
                rimBoost: 1.40f,
                rimStrength: 0.20f,
                borderWidth: 2.2f);

        public static Sprite CardSprite =>
            _cardSprite ??= CreateCrispRoundedSprite(
                size: 192,
                cornerRadius: 28f,
                sliceBorder: 34,
                topBrightness: 1.0f,
                bottomBrightness: 0.975f,
                rimBoost: 1.42f,
                rimStrength: 0.22f,
                borderWidth: 2.0f);

        public static Sprite ButtonSprite =>
            _buttonSprite ??= CreateCrispRoundedSprite(
                size: 192,
                cornerRadius: 24f,
                sliceBorder: 30,
                topBrightness: 1.01f,
                bottomBrightness: 0.955f,
                rimBoost: 1.28f,
                rimStrength: 0.22f,
                borderWidth: 2.0f);

        public static Sprite PillSprite =>
            _pillSprite ??= CreateCrispRoundedSprite(
                size: 192,
                cornerRadius: 32f,
                sliceBorder: 38,
                topBrightness: 1.01f,
                bottomBrightness: 0.955f,
                rimBoost: 1.28f,
                rimStrength: 0.22f,
                borderWidth: 2.0f);

        public static void ApplyPanel(Image image, Color? tint = null, bool addShadow = false)
        {
            if (image == null)
            {
                return;
            }

            image.sprite = PanelSprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2.0f;
            if (tint.HasValue)
            {
                image.color = tint.Value;
            }

            RemoveLegacyShadow(image.gameObject);
        }

        public static void ApplyCard(Image image, Color? tint = null, bool addShadow = false)
        {
            if (image == null)
            {
                return;
            }

            image.sprite = CardSprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2.0f;
            if (tint.HasValue)
            {
                image.color = tint.Value;
            }

            RemoveLegacyShadow(image.gameObject);
        }

        public static void ApplyButton(
            Button button,
            Color? tint = null,
            bool usePill = false,
            bool addShadow = false)
        {
            if (button == null)
            {
                return;
            }

            Image image = button.targetGraphic as Image ?? button.GetComponent<Image>();
            if (image != null)
            {
                image.sprite = usePill ? PillSprite : ButtonSprite;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 2.0f;
                if (tint.HasValue)
                {
                    image.color = tint.Value;
                }

                RemoveLegacyShadow(image.gameObject);
            }

            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.84f, 0.85f, 0.90f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.56f, 0.65f, 0.65f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            if (button.GetComponent<RopolyButtonAnimator>() == null)
            {
                button.gameObject.AddComponent<RopolyButtonAnimator>();
            }
        }

        public static void StyleHierarchy(Transform root, bool includePanels = true)
        {
            if (root == null)
            {
                return;
            }

            Button[] buttons = root.GetComponentsInChildren<Button>(true);
            HashSet<Image> styledImages = new HashSet<Image>();
            for (int i = 0; i < buttons.Length; i++)
            {
                Button btn = buttons[i];
                if (btn == null)
                {
                    continue;
                }

                Image btnImage = btn.targetGraphic as Image ?? btn.GetComponent<Image>();
                if (btnImage != null)
                {
                    styledImages.Add(btnImage);
                }

                bool compact = btn.transform is RectTransform btnRect && btnRect.rect.height <= 46f;
                ApplyButton(btn, usePill: compact);
            }

            if (!includePanels)
            {
                return;
            }

            Image[] images = root.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                Image img = images[i];
                if (img == null || styledImages.Contains(img) || img.sprite != null)
                {
                    continue;
                }

                RectTransform rect = img.rectTransform;
                if (img.color.a <= 0.02f)
                {
                    continue;
                }

                if (rect.anchorMin == Vector2.zero && rect.anchorMax == Vector2.one &&
                    rect.sizeDelta.sqrMagnitude < 4f)
                {
                    continue;
                }

                if (rect.rect.width < 12f || rect.rect.height < 12f)
                {
                    continue;
                }

                bool isLargeShell = rect.rect.width >= 420f || rect.rect.height >= 420f;
                if (isLargeShell)
                {
                    ApplyPanel(img);
                }
                else
                {
                    ApplyCard(img);
                }
            }
        }

        private static void RemoveLegacyShadow(GameObject target)
        {
            Shadow shadow = target.GetComponent<Shadow>();
            if (shadow != null && shadow.GetType() == typeof(Shadow))
            {
                Object.Destroy(shadow);
            }
        }

        private static Sprite CreateCrispRoundedSprite(
            int size,
            float cornerRadius,
            int sliceBorder,
            float topBrightness,
            float bottomBrightness,
            float rimBoost,
            float rimStrength,
            float borderWidth)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = $"RopolyModernUi_{size}_{cornerRadius:F0}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };

            Color[] pixels = new Color[size * size];
            float half = size * 0.5f;
            float extent = half - 1.5f;

            for (int y = 0; y < size; y++)
            {
                float py = y + 0.5f - half;
                float verticalT = Mathf.Clamp01(y / (float)(size - 1));
                float bodyShade = Mathf.Lerp(bottomBrightness, topBrightness, verticalT);

                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - half;
                    float dx = Mathf.Max(Mathf.Abs(px) - (extent - cornerRadius), 0f);
                    float dy = Mathf.Max(Mathf.Abs(py) - (extent - cornerRadius), 0f);
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy)) - cornerRadius;

                    float alpha = Mathf.Clamp01(0.75f - dist);
                    if (alpha <= 0.001f)
                    {
                        pixels[(y * size) + x] = Color.clear;
                        continue;
                    }

                    // Hairline inner perimeter rim with subtle top-highlight weighting (clean modern glass stroke)
                    float rimCenter = -borderWidth * 0.65f;
                    float rimMask = Mathf.Clamp01(1f - (Mathf.Abs(dist - rimCenter) / (borderWidth * 0.65f)));
                    float topRimBias = Mathf.Lerp(0.55f, 1.15f, verticalT);
                    float rimMix = rimMask * rimStrength * topRimBias;

                    float lum = Mathf.Clamp01(Mathf.Lerp(bodyShade, Mathf.Min(1.0f, bodyShade * rimBoost), rimMix));
                    pixels[(y * size) + x] = new Color(lum, lum, lum, alpha);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);

            return Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit: 100f,
                extrude: 0,
                meshType: SpriteMeshType.FullRect,
                border: new Vector4(sliceBorder, sliceBorder, sliceBorder, sliceBorder));
        }
    }
}
