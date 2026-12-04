using System;
using UnityEngine;

namespace Ropoly.Presentation.Board
{
    public enum BoardCardTone
    {
        ThemeDefault = 0,
        WarmIvory = 1,
        CoolSnow = 2,
        MidnightDark = 3,
    }

    [Serializable]
    public struct BoardAppearanceSettings
    {
        public string PresetId;
        public BoardCardTone CardTone;
        public int CustomFeltIndex; // -1 = use preset felt
        public bool ShowWorldMap;
        public bool EnableBoardEffects;

        public static BoardAppearanceSettings Default => new()
        {
            PresetId = BoardVisualThemeCatalog.DefaultPresetId,
            CardTone = BoardCardTone.ThemeDefault,
            CustomFeltIndex = -1,
            ShowWorldMap = true,
            EnableBoardEffects = true,
        };
    }

    public sealed class BoardVisualPreset
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string Subtitle { get; }
        public Color TableBackground { get; }
        public Color BoardRimColor { get; }
        public Color InnerTrimColor { get; }
        public Color CenterFeltColor { get; }
        public Color DiceTrayRimColor { get; }
        public Color DiceTrayFeltColor { get; }
        public Color LogoColor { get; }
        public Color AccentRuleColor { get; }
        public Color TileColor { get; }
        public Color TileAlternateColor { get; }
        public Color NeutralBandColor { get; }
        public Color PrimaryTextColor { get; }
        public Color NeutralBandTextColor { get; }
        public bool IsDarkCards { get; }

        public BoardVisualPreset(
            string id,
            string displayName,
            string subtitle,
            Color tableBackground,
            Color boardRimColor,
            Color innerTrimColor,
            Color centerFeltColor,
            Color diceTrayRimColor,
            Color diceTrayFeltColor,
            Color logoColor,
            Color accentRuleColor,
            Color tileColor,
            Color tileAlternateColor,
            Color neutralBandColor,
            Color primaryTextColor,
            Color neutralBandTextColor,
            bool isDarkCards)
        {
            Id = id;
            DisplayName = displayName;
            Subtitle = subtitle;
            TableBackground = tableBackground;
            BoardRimColor = boardRimColor;
            InnerTrimColor = innerTrimColor;
            CenterFeltColor = centerFeltColor;
            DiceTrayRimColor = diceTrayRimColor;
            DiceTrayFeltColor = diceTrayFeltColor;
            LogoColor = logoColor;
            AccentRuleColor = accentRuleColor;
            TileColor = tileColor;
            TileAlternateColor = tileAlternateColor;
            NeutralBandColor = neutralBandColor;
            PrimaryTextColor = primaryTextColor;
            NeutralBandTextColor = neutralBandTextColor;
            IsDarkCards = isDarkCards;
        }
    }

    /// <summary>
    /// Built-in color themes, felt swatches, and PlayerPrefs persistence for live board styling.
    /// </summary>
    public static class BoardVisualThemeCatalog
    {
        public const string DefaultPresetId = "ivory-plum";

        private const string PrefPresetId = "ropoly.board.theme_id";
        private const string PrefCardTone = "ropoly.board.card_tone";
        private const string PrefCustomFelt = "ropoly.board.felt_index";
        private const string PrefShowMap = "ropoly.board.show_map";
        private const string PrefEffects = "ropoly.board.effects";

        public static readonly BoardVisualPreset[] Presets =
        {
            new BoardVisualPreset(
                id: "ivory-plum",
                displayName: "CLASSIC IVORY",
                subtitle: "Warm cream cards on twilight plum",
                tableBackground: new Color(0.050f, 0.036f, 0.105f, 1f),
                boardRimColor: new Color(0.135f, 0.095f, 0.245f, 1f),
                innerTrimColor: new Color(0.42f, 0.34f, 0.64f, 1f),
                centerFeltColor: new Color(0.105f, 0.075f, 0.215f, 1f),
                diceTrayRimColor: new Color(0.58f, 0.46f, 0.24f, 1f),
                diceTrayFeltColor: new Color(0.068f, 0.048f, 0.145f, 1f),
                logoColor: new Color(0.97f, 0.94f, 1f, 1f),
                accentRuleColor: new Color(0.92f, 0.72f, 0.30f, 1f),
                tileColor: new Color(0.961f, 0.941f, 0.898f, 1f),
                tileAlternateColor: new Color(0.925f, 0.898f, 0.843f, 1f),
                neutralBandColor: new Color(0.89f, 0.86f, 0.80f, 1f),
                primaryTextColor: new Color(0.118f, 0.094f, 0.212f, 1f),
                neutralBandTextColor: new Color(0.14f, 0.11f, 0.25f, 1f),
                isDarkCards: false),

            new BoardVisualPreset(
                id: "dark-neon",
                displayName: "MIDNIGHT NEON",
                subtitle: "Sleek dark slate & violet glow",
                tableBackground: new Color(0.032f, 0.024f, 0.075f, 1f),
                boardRimColor: new Color(0.11f, 0.08f, 0.24f, 1f),
                innerTrimColor: new Color(0.48f, 0.30f, 0.92f, 1f),
                centerFeltColor: new Color(0.072f, 0.052f, 0.155f, 1f),
                diceTrayRimColor: new Color(0.46f, 0.30f, 0.88f, 1f),
                diceTrayFeltColor: new Color(0.045f, 0.032f, 0.105f, 1f),
                logoColor: new Color(0.95f, 0.93f, 1f, 1f),
                accentRuleColor: new Color(0.36f, 0.90f, 0.84f, 1f),
                tileColor: new Color(0.155f, 0.125f, 0.265f, 1f),
                tileAlternateColor: new Color(0.130f, 0.105f, 0.228f, 1f),
                neutralBandColor: new Color(0.215f, 0.180f, 0.360f, 1f),
                primaryTextColor: new Color(0.96f, 0.95f, 1f, 1f),
                neutralBandTextColor: new Color(0.88f, 0.88f, 0.98f, 1f),
                isDarkCards: true),

            new BoardVisualPreset(
                id: "casino-emerald",
                displayName: "EMERALD CASINO",
                subtitle: "Mahogany rim & velvet green felt",
                tableBackground: new Color(0.075f, 0.042f, 0.032f, 1f),
                boardRimColor: new Color(0.24f, 0.12f, 0.08f, 1f),
                innerTrimColor: new Color(0.76f, 0.58f, 0.24f, 1f),
                centerFeltColor: new Color(0.065f, 0.265f, 0.205f, 1f),
                diceTrayRimColor: new Color(0.76f, 0.58f, 0.22f, 1f),
                diceTrayFeltColor: new Color(0.042f, 0.185f, 0.142f, 1f),
                logoColor: new Color(0.98f, 0.94f, 0.82f, 1f),
                accentRuleColor: new Color(0.92f, 0.74f, 0.30f, 1f),
                tileColor: new Color(0.968f, 0.945f, 0.892f, 1f),
                tileAlternateColor: new Color(0.932f, 0.902f, 0.838f, 1f),
                neutralBandColor: new Color(0.88f, 0.84f, 0.76f, 1f),
                primaryTextColor: new Color(0.095f, 0.165f, 0.135f, 1f),
                neutralBandTextColor: new Color(0.11f, 0.18f, 0.15f, 1f),
                isDarkCards: false),

            new BoardVisualPreset(
                id: "nordic-sky",
                displayName: "NORDIC SLATE",
                subtitle: "Crisp snow tiles & steel navy",
                tableBackground: new Color(0.075f, 0.105f, 0.155f, 1f),
                boardRimColor: new Color(0.13f, 0.18f, 0.27f, 1f),
                innerTrimColor: new Color(0.42f, 0.64f, 0.86f, 1f),
                centerFeltColor: new Color(0.145f, 0.215f, 0.325f, 1f),
                diceTrayRimColor: new Color(0.54f, 0.68f, 0.84f, 1f),
                diceTrayFeltColor: new Color(0.095f, 0.145f, 0.225f, 1f),
                logoColor: new Color(0.94f, 0.97f, 1f, 1f),
                accentRuleColor: new Color(0.45f, 0.82f, 0.94f, 1f),
                tileColor: new Color(0.955f, 0.972f, 0.992f, 1f),
                tileAlternateColor: new Color(0.905f, 0.935f, 0.972f, 1f),
                neutralBandColor: new Color(0.82f, 0.87f, 0.94f, 1f),
                primaryTextColor: new Color(0.09f, 0.14f, 0.24f, 1f),
                neutralBandTextColor: new Color(0.10f, 0.16f, 0.28f, 1f),
                isDarkCards: false),

            new BoardVisualPreset(
                id: "sunset-warm",
                displayName: "SUNSET SAND",
                subtitle: "Warm terracotta & champagne",
                tableBackground: new Color(0.115f, 0.058f, 0.088f, 1f),
                boardRimColor: new Color(0.28f, 0.13f, 0.17f, 1f),
                innerTrimColor: new Color(0.84f, 0.56f, 0.32f, 1f),
                centerFeltColor: new Color(0.195f, 0.095f, 0.155f, 1f),
                diceTrayRimColor: new Color(0.82f, 0.52f, 0.26f, 1f),
                diceTrayFeltColor: new Color(0.135f, 0.062f, 0.105f, 1f),
                logoColor: new Color(1f, 0.93f, 0.86f, 1f),
                accentRuleColor: new Color(0.98f, 0.68f, 0.36f, 1f),
                tileColor: new Color(0.980f, 0.942f, 0.892f, 1f),
                tileAlternateColor: new Color(0.945f, 0.895f, 0.832f, 1f),
                neutralBandColor: new Color(0.90f, 0.83f, 0.76f, 1f),
                primaryTextColor: new Color(0.18f, 0.09f, 0.13f, 1f),
                neutralBandTextColor: new Color(0.20f, 0.10f, 0.14f, 1f),
                isDarkCards: false),
        };

        public static readonly (string Name, Color Color)[] FeltSwatches =
        {
            ("Twilight", new Color(0.105f, 0.075f, 0.215f, 1f)),
            ("Emerald", new Color(0.065f, 0.265f, 0.205f, 1f)),
            ("Obsidian", new Color(0.065f, 0.055f, 0.125f, 1f)),
            ("Navy", new Color(0.125f, 0.200f, 0.320f, 1f)),
            ("Burgundy", new Color(0.220f, 0.095f, 0.155f, 1f)),
            ("Deep Teal", new Color(0.075f, 0.215f, 0.265f, 1f)),
        };

        public static BoardVisualPreset GetPreset(string presetId)
        {
            for (int i = 0; i < Presets.Length; i++)
            {
                if (string.Equals(Presets[i].Id, presetId, StringComparison.OrdinalIgnoreCase))
                {
                    return Presets[i];
                }
            }

            return Presets[0];
        }

        public static BoardAppearanceSettings LoadFromPlayerPrefs()
        {
            return new BoardAppearanceSettings
            {
                PresetId = PlayerPrefs.GetString(PrefPresetId, DefaultPresetId),
                CardTone = (BoardCardTone)Mathf.Clamp(PlayerPrefs.GetInt(PrefCardTone, 0), 0, 3),
                CustomFeltIndex = PlayerPrefs.GetInt(PrefCustomFelt, -1),
                ShowWorldMap = PlayerPrefs.GetInt(PrefShowMap, 1) == 1,
                EnableBoardEffects = PlayerPrefs.GetInt(PrefEffects, 1) == 1,
            };
        }

        public static void SaveToPlayerPrefs(BoardAppearanceSettings settings)
        {
            PlayerPrefs.SetString(PrefPresetId, settings.PresetId ?? DefaultPresetId);
            PlayerPrefs.SetInt(PrefCardTone, (int)settings.CardTone);
            PlayerPrefs.SetInt(PrefCustomFelt, settings.CustomFeltIndex);
            PlayerPrefs.SetInt(PrefShowMap, settings.ShowWorldMap ? 1 : 0);
            PlayerPrefs.SetInt(PrefEffects, settings.EnableBoardEffects ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
