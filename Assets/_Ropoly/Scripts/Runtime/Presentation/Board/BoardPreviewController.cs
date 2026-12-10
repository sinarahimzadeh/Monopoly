using System.Collections.Generic;
using Ropoly.Core.Board;
using Ropoly.Infrastructure.Content.Board;
using Ropoly.Presentation.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Ropoly.Presentation.Board
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class BoardPreviewController : MonoBehaviour
    {
        [SerializeField]
        private BoardDefinition _boardDefinition;

        [SerializeField]
        private BoardPreviewTheme _theme;

        [Header("Player tokens")]
        [SerializeField]
        [Min(0f)]
        private float _tokenElevation = 0.36f;

        [SerializeField]
        [Range(0f, 0.6f)]
        private float _tokenSlotOffset = 0.34f;

        [Tooltip("Lateral offset step between overlapping slices on the same tile (meters).")]
        [SerializeField]
        [Range(0.05f, 0.40f)]
        private float _tokenSliceOffset = 0.18f;

        [Tooltip("Elevation step between overlapping slices so higher slices sit cleanly on top (meters).")]
        [SerializeField]
        [Range(0.02f, 0.20f)]
        private float _tokenSliceElevation = 0.08f;

        [Header("City Tiles Styling")]
        [Tooltip("Controls the opacity / transparency of the national flag texture over the dark tile base.")]
        [SerializeField]
        [FormerlySerializedAs("_italianFlagOpacity")]
        [Range(0.05f, 1f)]
        private float _cityFlagOpacity = 0.45f;

        [Tooltip("Controls the blur level of the national flag (0 = sharp fabric, 0.5 = soft blur, 1 = heavy blur).")]
        [SerializeField]
        [FormerlySerializedAs("_italianFlagBlur")]
        [Range(0f, 1f)]
        private float _cityFlagBlur = 0.65f;

        [Tooltip("Optional color tint applied to the flag texture.")]
        [SerializeField]
        [FormerlySerializedAs("_italianFlagTint")]
        private Color _cityFlagTint = Color.white;

        [Tooltip("Display the city price in the ownership band underneath the flag.")]
        [SerializeField]
        [FormerlySerializedAs("_italianShowPriceInBand")]
        private bool _cityShowPriceInBand = true;

        [Tooltip("Display the city price at the top of the flag face.")]
        [SerializeField]
        [FormerlySerializedAs("_italianShowPriceOnFlag")]
        private bool _cityShowPriceOnFlag = false;

        [Tooltip("Neutral background color of the ownership band when the city is unowned.")]
        [SerializeField]
        [FormerlySerializedAs("_italianBandNeutralColor")]
        private Color _cityBandNeutralColor = new Color(0.89f, 0.86f, 0.80f, 1f);

        [Tooltip("Text color of the price in the ownership band.")]
        [SerializeField]
        [FormerlySerializedAs("_italianBandTextColor")]
        private Color _cityBandTextColor = new Color(0.14f, 0.11f, 0.25f, 1f);

        [Header("House Dynamic Shake Physics")]
        [Tooltip("Whether houses physically react and shake when players move.")]
        [SerializeField]
        private bool _tileBounceEnabled = true;

        [Tooltip("Overall cushion intensity for smooth natural movement.")]
        [SerializeField]
        [Range(0.02f, 0.30f)]
        private float _tileShakeIntensity = 0.08f;

        [Tooltip("Natural oscillation speed (lower = smoother and softer, higher = snappier).")]
        [SerializeField]
        [Range(8f, 30f)]
        private float _tileShakeFrequency = 16f;

        [Tooltip("Decay speed of the cushion (higher settles faster).")]
        [SerializeField]
        [Range(4f, 15f)]
        private float _tileShakeDecay = 7.5f;

        [Tooltip("Vertical dip compression depth (meters).")]
        [SerializeField]
        [Range(0.01f, 0.15f)]
        private float _tileVerticalDip = 0.05f;

        [Header("Center Status & Round Report")]
        [SerializeField]
        private Color _statusTextColor = new Color(0.97f, 0.90f, 0.65f, 1f);

        [SerializeField]
        private Color _roundReportTextColor = new Color(0.78f, 0.84f, 0.95f, 0.97f);

        [Tooltip("Maximum match log entries kept (0 = unlimited match history).")]
        [SerializeField]
        [Min(0)]
        private int _maxRoundReportEntries = 0;

        [SerializeField]
        [Range(0.5f, 8f)]
        private float _creditScrollSpeed = 2.4f;

        public float CityFlagOpacity => _cityFlagOpacity;
        public float CityFlagBlur => _cityFlagBlur;
        public Color CityFlagTint => _cityFlagTint;
        public bool CityShowPriceInBand => _cityShowPriceInBand;
        public bool CityShowPriceOnFlag => _cityShowPriceOnFlag;
        public Color CityBandNeutralColor => _cityBandNeutralColor;
        public Color CityBandTextColor => _cityBandTextColor;
        public bool TileBounceEnabled => _tileBounceEnabled;
        public float TileShakeIntensity => _tileShakeIntensity;
        public float TileShakeFrequency => _tileShakeFrequency;
        public float TileShakeDecay => _tileShakeDecay;
        public float TileVerticalDip => _tileVerticalDip;
        public float TokenSlotOffset => _tokenSlotOffset;
        public float TokenSliceOffset => _tokenSliceOffset;
        public float TokenSliceElevation => _tokenSliceElevation;

        private readonly Dictionary<Color32, Material> _materials = new Dictionary<Color32, Material>();
        private readonly Dictionary<Color32, Material> _litMaterials = new Dictionary<Color32, Material>();
        private readonly Dictionary<Texture, Material> _texturedMaterials = new Dictionary<Texture, Material>();
        private readonly List<Material> _customFlagMaterials = new List<Material>();
        private readonly Dictionary<int, BoardPreviewTileView> _tileViews =
            new Dictionary<int, BoardPreviewTileView>();
        private readonly Dictionary<int, Color> _ownedTileColors = new Dictionary<int, Color>();
        private readonly HashSet<int> _mortgagedTiles = new HashSet<int>();
        private BoardAppearanceSettings _appearance = BoardAppearanceSettings.Default;
        private bool _appearanceLoaded;
        private RoundReportLog _roundReportLog;
        private Transform _generatedRoot;
        private TMP_FontAsset _font;
        private TMP_Text _statusText;
        private TMP_Text _statusShadowText;
        private Canvas _reportCanvas;
        private Image _reportBackdropImage;
        private ScrollRect _reportScrollRect;
        private RectTransform _reportViewportRect;
        private RectTransform _reportContentRect;
        private TextMeshProUGUI _roundReportText;
        private bool _creditScrollActive;
        private float _lastCreditScrollPos = 1f;

        public event System.Action<string> RoundReportUpdated;
        public event System.Action<int> TileClicked;
        public string CurrentRoundReportText => _roundReportLog != null ? _roundReportLog.FormatReport() : string.Empty;
        public BoardAppearanceSettings CurrentAppearance => EnsureAppearanceLoaded();

        public BoardDefinition BoardDefinition => _boardDefinition;
        public BoardPreviewTheme Theme => _theme;
        public int TileCount => _boardDefinition == null
            ? 0
            : _boardDefinition.CreateSnapshot().Tiles.Count;

        public void SetStatusText(string value)
        {
            string resolved = value ?? string.Empty;
            if (_statusText != null)
            {
                _statusText.text = resolved;
            }

            if (_statusShadowText != null)
            {
                _statusShadowText.text = resolved;
            }
        }

        public void AddRoundReport(string entry)
        {
            _roundReportLog ??= new RoundReportLog(_maxRoundReportEntries);
            if (_roundReportLog.AddEntry(entry))
            {
                string formatted = _roundReportLog.FormatReport();
                SetRoundReportText(formatted, scrollToLatest: true);
                RoundReportUpdated?.Invoke(formatted);
            }
        }

        public void ClearRoundReport()
        {
            _roundReportLog?.Clear();
            _creditScrollActive = false;
            _lastCreditScrollPos = 1f;
            SetRoundReportText(string.Empty, scrollToLatest: false);
            RoundReportUpdated?.Invoke(string.Empty);
        }

        private void SetRoundReportText(string value, bool scrollToLatest)
        {
            string resolved = value ?? string.Empty;
            if (_roundReportText != null)
            {
                _roundReportText.text = resolved;
            }

            if (_reportBackdropImage != null)
            {
                _reportBackdropImage.color = Color.clear;
            }

            if (_reportContentRect != null && _reportScrollRect != null &&
                (UnityEngine.Application.isPlaying || !string.IsNullOrEmpty(resolved)))
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(_reportContentRect);

                bool hasOverflow = _reportViewportRect != null &&
                                   _reportContentRect.rect.height > _reportViewportRect.rect.height + 1f;
                if (!hasOverflow || scrollToLatest)
                {
                    _creditScrollActive = false;
                    _reportScrollRect.verticalNormalizedPosition = 1f;
                    _lastCreditScrollPos = 1f;
                }
            }
        }

        public bool SetTileOwnerColor(int tileIndex, Color color)
        {
            if (!_tileViews.TryGetValue(tileIndex, out BoardPreviewTileView tile))
            {
                return false;
            }

            _ownedTileColors[tileIndex] = color;
            tile.SetOwnerMaterial(GetLitMaterial(color, 0.16f));
            if (_mortgagedTiles.Contains(tileIndex))
            {
                tile.SetMortgaged(true, GetMortgagedBandMaterial(color));
            }
            return true;
        }

        public bool SetTileMortgaged(int tileIndex, bool isMortgaged)
        {
            if (!_tileViews.TryGetValue(tileIndex, out BoardPreviewTileView tile))
            {
                return false;
            }

            if (isMortgaged)
            {
                _mortgagedTiles.Add(tileIndex);
            }
            else
            {
                _mortgagedTiles.Remove(tileIndex);
            }

            Color ownerColor = _ownedTileColors.TryGetValue(tileIndex, out Color savedColor)
                ? savedColor
                : Color.gray;
            tile.SetMortgaged(isMortgaged, GetMortgagedBandMaterial(ownerColor));
            return true;
        }

        private Material GetMortgagedBandMaterial(Color ownerColor)
        {
            Color dimmed = Color.Lerp(ownerColor, new Color(0.24f, 0.24f, 0.30f, 1f), 0.72f);
            return GetLitMaterial(dimmed, 0.05f);
        }

        public bool ClearTileOwner(int tileIndex)
        {
            if (!_tileViews.TryGetValue(tileIndex, out BoardPreviewTileView tile))
            {
                return false;
            }

            _ownedTileColors.Remove(tileIndex);
            _mortgagedTiles.Remove(tileIndex);
            tile.ClearOwner();
            return true;
        }

        public bool SetTileUpgradeLevel(int tileIndex, int level)
        {
            if (!_tileViews.TryGetValue(tileIndex, out BoardPreviewTileView tile))
            {
                return false;
            }

            int previous = tile.UpgradeLevel;
            tile.SetUpgradeLevel(level);
            if (level > previous && UnityEngine.Application.isPlaying)
            {
                string tag = level >= 5 ? "HOTEL!" : "+HOUSE";
                SpawnFloatingFeedback(tileIndex, tag, new Color(1f, 0.86f, 0.34f, 1f));
            }

            return true;
        }

        public bool BounceTile(int tileIndex, float strength = 1f)
        {
            if (!_tileBounceEnabled)
            {
                return false;
            }

            if (!_tileViews.TryGetValue(tileIndex, out BoardPreviewTileView tile) || tile == null)
            {
                return false;
            }

            tile.Bounce(strength);
            if (UnityEngine.Application.isPlaying && strength >= 1.15f && EnsureAppearanceLoaded().EnableBoardEffects)
            {
                GetTileLayout(tileIndex, out Vector3 center, out _, out _, out _);
                BoardLandingRing.Spawn(new Vector3(center.x, 0.36f, center.z), new Color(0.50f, 0.91f, 0.84f, 1f));
            }

            return true;
        }

        /// <summary>
        /// Spawns a rising world-space floating text popup above the given board tile.
        /// </summary>
        public void SpawnFloatingFeedback(int tileIndex, string text, Color color)
        {
            if (!UnityEngine.Application.isPlaying || _font == null || string.IsNullOrEmpty(text))
            {
                return;
            }

            if (!EnsureAppearanceLoaded().EnableBoardEffects)
            {
                return;
            }

            if (tileIndex < 0 || tileIndex >= TileCount)
            {
                return;
            }

            GetTileLayout(tileIndex, out Vector3 center, out _, out _, out _);
            BoardFloatingPopup.Spawn(new Vector3(center.x, 1.35f, center.z), text, color, _font);
        }

        private readonly int[] _playerTiles = new int[] { 0, 0, 0, 0 };

        public void SetPlayerTile(int playerIndex, int tileIndex)
        {
            if (playerIndex >= 0 && playerIndex < _playerTiles.Length)
            {
                _playerTiles[playerIndex] = tileIndex;
            }
        }

        public bool TryGetTokenCenterPosition(int tileIndex, out Vector3 position)
        {
            position = default;
            if (_boardDefinition == null ||
                tileIndex < 0 ||
                tileIndex >= TileCount)
            {
                return false;
            }

            GetTileLayout(tileIndex, out Vector3 center, out _, out _, out _);
            position = center + new Vector3(0f, _tokenElevation, 0f);
            return true;
        }

        public int GetPlayerStackRank(int tileIndex, int playerIndex)
        {
            List<int> playersOnTile = new List<int>(4);
            for (int p = 0; p < 4; p++)
            {
                if (_playerTiles[p] == tileIndex)
                {
                    playersOnTile.Add(p);
                }
            }

            if (!playersOnTile.Contains(playerIndex))
            {
                playersOnTile.Add(playerIndex);
            }
            playersOnTile.Sort();
            return playersOnTile.IndexOf(playerIndex);
        }

        public bool TryGetTokenPosition(int tileIndex, int playerIndex, out Vector3 position)
        {
            position = default;
            if (_boardDefinition == null ||
                tileIndex < 0 ||
                tileIndex >= TileCount ||
                playerIndex < 0 ||
                playerIndex >= 4)
            {
                return false;
            }

            GetTileLayout(tileIndex, out Vector3 center, out _, out _, out _);

            // Find all players currently sharing this tile
            List<int> playersOnTile = new List<int>(4);
            for (int p = 0; p < 4; p++)
            {
                if (_playerTiles[p] == tileIndex)
                {
                    playersOnTile.Add(p);
                }
            }

            if (!playersOnTile.Contains(playerIndex))
            {
                playersOnTile.Add(playerIndex);
            }
            playersOnTile.Sort();

            int count = playersOnTile.Count;
            int rank = playersOnTile.IndexOf(playerIndex);

            if (count <= 1)
            {
                // Single player on this house: placed directly in the CENTER!
                position = center + new Vector3(0f, _tokenElevation, 0f);
            }
            else
            {
                // Multiple players on this house: layered like overlapping slices!
                // Slices are fanned along the screen diagonal (X and Z) so all portraits remain visible,
                // and stepped in elevation (Y) so they stack neatly on top of each other.
                float step = rank - ((count - 1) * 0.5f);
                float offsetX = step * _tokenSliceOffset;
                float offsetZ = step * (_tokenSliceOffset * 0.85f);
                float offsetY = _tokenElevation + (rank * _tokenSliceElevation);

                position = center + new Vector3(offsetX, offsetY, offsetZ);
            }

            return true;
        }

        public string GetTileDisplayName(int tileIndex)
        {
            if (_boardDefinition == null)
            {
                return string.Empty;
            }

            BoardSnapshot board = _boardDefinition.CreateSnapshot();
            if (tileIndex < 0 || tileIndex >= board.Tiles.Count)
            {
                return string.Empty;
            }

            BoardTileSnapshot tile = board.Tiles[tileIndex];
            switch (tile.Kind)
            {
                case BoardTileKind.City:
                    foreach (CitySnapshot city in board.Cities)
                    {
                        if (city.CityId == tile.ContentId)
                        {
                            return city.DisplayName;
                        }
                    }

                    break;
                case BoardTileKind.Airport:
                    foreach (AirportSnapshot airport in board.Airports)
                    {
                        if (airport.AirportId == tile.ContentId)
                        {
                            return airport.DisplayName;
                        }
                    }

                    break;
                case BoardTileKind.Utility:
                    foreach (UtilitySnapshot utility in board.Utilities)
                    {
                        if (utility.UtilityId == tile.ContentId)
                        {
                            return utility.DisplayName;
                        }
                    }

                    break;
                default:
                    foreach (SpecialSpaceSnapshot special in board.SpecialSpaces)
                    {
                        if (special.SpaceId == tile.ContentId)
                        {
                            return special.DisplayName;
                        }
                    }

                    break;
            }

            return tile.ContentId;
        }

        /// <summary>
        /// Returns the concise single-line label shown on the board (e.g. "PARIS AIRPORT").
        /// </summary>
        public string GetTileShortDisplayName(int tileIndex)
        {
            string raw = GetTileDisplayName(tileIndex);
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }

            return FormatLabel(raw).Replace('\n', ' ');
        }

        /// <summary>
        /// Returns the country flag sprite for city tiles, or the board icon sprite for airports and utilities.
        /// </summary>
        public Sprite GetTileBadgeSprite(int tileIndex)
        {
            if (_boardDefinition == null ||
                _boardDefinition.Spaces == null ||
                tileIndex < 0 ||
                tileIndex >= _boardDefinition.Spaces.Count)
            {
                return null;
            }

            BoardTileDefinition tileDef = _boardDefinition.Spaces[tileIndex];
            if (tileDef == null)
            {
                return null;
            }

            if (tileDef is CityDefinition cityDef && _boardDefinition.Countries != null)
            {
                foreach (CountryDefinition country in _boardDefinition.Countries)
                {
                    if (country == null || country.Cities == null)
                    {
                        continue;
                    }

                    for (int i = 0; i < country.Cities.Count; i++)
                    {
                        if (country.Cities[i] == cityDef)
                        {
                            return country.Flag;
                        }
                    }
                }
            }

            return ResolveTileIcon(tileDef.Kind, tileDef.ContentId);
        }

        /// <summary>
        /// Returns a display category label (country name, Airport, Utility, or Special) for a board tile.
        /// </summary>
        public string GetTileCategoryLabel(int tileIndex)
        {
            if (!TryGetTileDefinition(tileIndex, out BoardTileDefinition tileDef, out CountryDefinition countryDef))
            {
                return string.Empty;
            }

            if (countryDef != null && !string.IsNullOrWhiteSpace(countryDef.DisplayName))
            {
                return countryDef.DisplayName.ToUpperInvariant();
            }

            return tileDef.Kind switch
            {
                BoardTileKind.Airport => "AIRPORT",
                BoardTileKind.Utility => "UTILITY",
                _ => "BOARD SPACE",
            };
        }

        /// <summary>
        /// Returns the theme accent color (country set color for cities, board accent for others).
        /// </summary>
        public Color GetTileAccentColor(int tileIndex)
        {
            if (TryGetTileDefinition(tileIndex, out BoardTileDefinition tileDef, out CountryDefinition countryDef) &&
                countryDef != null)
            {
                return countryDef.SetColor;
            }

            return tileDef != null && tileDef.Kind == BoardTileKind.Airport
                ? new Color(0.24f, 0.56f, 0.92f, 1f)
                : new Color(0.20f, 0.68f, 0.68f, 1f);
        }

        private bool TryGetTileDefinition(
            int tileIndex,
            out BoardTileDefinition tileDef,
            out CountryDefinition countryDef)
        {
            tileDef = null;
            countryDef = null;
            if (_boardDefinition == null ||
                _boardDefinition.Spaces == null ||
                tileIndex < 0 ||
                tileIndex >= _boardDefinition.Spaces.Count)
            {
                return false;
            }

            tileDef = _boardDefinition.Spaces[tileIndex];
            if (tileDef == null)
            {
                return false;
            }

            if (tileDef is CityDefinition cityDef && _boardDefinition.Countries != null)
            {
                foreach (CountryDefinition country in _boardDefinition.Countries)
                {
                    if (country == null || country.Cities == null)
                    {
                        continue;
                    }

                    for (int i = 0; i < country.Cities.Count; i++)
                    {
                        if (country.Cities[i] == cityDef)
                        {
                            countryDef = country;
                            return true;
                        }
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Applies a new visual theme/color configuration live, preserving all owned tiles,
        /// upgrade structures, and current center status text.
        /// </summary>
        public void ApplyAppearanceSettings(BoardAppearanceSettings settings, bool save = true)
        {
            _appearance = settings;
            _appearanceLoaded = true;
            if (save && UnityEngine.Application.isPlaying)
            {
                BoardVisualThemeCatalog.SaveToPlayerPrefs(settings);
            }

            Dictionary<int, Color> savedOwners = new Dictionary<int, Color>(_ownedTileColors);
            HashSet<int> savedMortgaged = new HashSet<int>(_mortgagedTiles);
            Dictionary<int, int> savedUpgrades = new Dictionary<int, int>();
            foreach (KeyValuePair<int, BoardPreviewTileView> kvp in _tileViews)
            {
                if (kvp.Value != null && kvp.Value.UpgradeLevel > 0)
                {
                    savedUpgrades[kvp.Key] = kvp.Value.UpgradeLevel;
                }
            }

            string savedStatus = _statusText != null ? _statusText.text : string.Empty;

            if (UnityEngine.Application.isPlaying)
            {
                ConfigureTabletopCamera();
            }

            RebuildPreview();

            foreach (KeyValuePair<int, Color> owner in savedOwners)
            {
                if (_tileViews.TryGetValue(owner.Key, out BoardPreviewTileView tile))
                {
                    _ownedTileColors[owner.Key] = owner.Value;
                    tile.SetOwnerMaterial(GetLitMaterial(owner.Value, 0.16f));
                    if (savedMortgaged.Contains(owner.Key))
                    {
                        _mortgagedTiles.Add(owner.Key);
                        tile.SetMortgaged(true, GetMortgagedBandMaterial(owner.Value));
                    }
                }
            }

            foreach (KeyValuePair<int, int> upgrade in savedUpgrades)
            {
                if (_tileViews.TryGetValue(upgrade.Key, out BoardPreviewTileView tile))
                {
                    tile.SetUpgradeLevel(upgrade.Value);
                }
            }

            if (!string.IsNullOrEmpty(savedStatus))
            {
                SetStatusText(savedStatus);
            }
        }

        private BoardAppearanceSettings EnsureAppearanceLoaded()
        {
            if (!_appearanceLoaded)
            {
                _appearance = UnityEngine.Application.isPlaying
                    ? BoardVisualThemeCatalog.LoadFromPlayerPrefs()
                    : BoardAppearanceSettings.Default;
                _appearanceLoaded = true;
            }

            return _appearance;
        }

        private void ResolveEffectivePalette(
            out Color tableBg,
            out Color boardRim,
            out Color innerTrim,
            out Color centerFelt,
            out Color diceTrayRim,
            out Color diceTrayFelt,
            out Color logoColor,
            out Color accentRuleColor,
            out Color tileColor,
            out Color tileAltColor,
            out Color neutralBandColor,
            out Color primaryInk,
            out Color neutralBandInk,
            out bool isDarkCards)
        {
            BoardAppearanceSettings appearance = EnsureAppearanceLoaded();
            BoardVisualPreset preset = BoardVisualThemeCatalog.GetPreset(appearance.PresetId);

            tableBg = preset.TableBackground;
            boardRim = preset.BoardRimColor;
            innerTrim = preset.InnerTrimColor;
            centerFelt = appearance.CustomFeltIndex >= 0 && appearance.CustomFeltIndex < BoardVisualThemeCatalog.FeltSwatches.Length
                ? BoardVisualThemeCatalog.FeltSwatches[appearance.CustomFeltIndex].Color
                : preset.CenterFeltColor;
            diceTrayRim = preset.DiceTrayRimColor;
            diceTrayFelt = preset.DiceTrayFeltColor;
            logoColor = preset.LogoColor;
            accentRuleColor = preset.AccentRuleColor;

            switch (appearance.CardTone)
            {
                case BoardCardTone.WarmIvory:
                    tileColor = new Color(0.961f, 0.941f, 0.898f, 1f);
                    tileAltColor = new Color(0.925f, 0.898f, 0.843f, 1f);
                    neutralBandColor = new Color(0.89f, 0.86f, 0.80f, 1f);
                    primaryInk = new Color(0.118f, 0.094f, 0.212f, 1f);
                    neutralBandInk = new Color(0.14f, 0.11f, 0.25f, 1f);
                    isDarkCards = false;
                    break;
                case BoardCardTone.CoolSnow:
                    tileColor = new Color(0.955f, 0.972f, 0.992f, 1f);
                    tileAltColor = new Color(0.905f, 0.935f, 0.972f, 1f);
                    neutralBandColor = new Color(0.82f, 0.87f, 0.94f, 1f);
                    primaryInk = new Color(0.09f, 0.14f, 0.24f, 1f);
                    neutralBandInk = new Color(0.10f, 0.16f, 0.28f, 1f);
                    isDarkCards = false;
                    break;
                case BoardCardTone.MidnightDark:
                    tileColor = new Color(0.155f, 0.125f, 0.265f, 1f);
                    tileAltColor = new Color(0.130f, 0.105f, 0.228f, 1f);
                    neutralBandColor = new Color(0.215f, 0.180f, 0.360f, 1f);
                    primaryInk = new Color(0.96f, 0.95f, 1f, 1f);
                    neutralBandInk = new Color(0.88f, 0.88f, 0.98f, 1f);
                    isDarkCards = true;
                    break;
                default:
                    tileColor = preset.TileColor;
                    tileAltColor = preset.TileAlternateColor;
                    neutralBandColor = preset.NeutralBandColor;
                    primaryInk = preset.PrimaryTextColor;
                    neutralBandInk = preset.NeutralBandTextColor;
                    isDarkCards = preset.IsDarkCards;
                    break;
            }
        }

        private void Awake()
        {
            if (UnityEngine.Application.isPlaying)
            {
                EnsureAppearanceLoaded();
                ConfigureTabletopCamera();
            }

            PurgeSceneGeneratedBoards();
            if (_generatedRoot == null)
            {
                RebuildPreview();
            }
        }

        private void ConfigureTabletopCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }

            ResolveEffectivePalette(
                out Color tableBg,
                out _, out _, out _, out _, out _, out _, out _, out _, out _, out _, out _, out _, out _);

            // Shift camera slightly left (x = 0.15) so the board sits centered between left drawers and right HUD.
            cam.transform.SetPositionAndRotation(
                new Vector3(0.15f, 41.40f, -17.00f),
                Quaternion.Euler(68f, 0f, 0f));
            cam.orthographic = false;
            cam.fieldOfView = 27f;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 120f;
            cam.backgroundColor = tableBg;
            if (UnityEngine.Application.isPlaying && cam.GetComponent<UnityEngine.EventSystems.PhysicsRaycaster>() == null)
            {
                cam.gameObject.AddComponent<UnityEngine.EventSystems.PhysicsRaycaster>();
            }
        }

        private void HandleTileClicked(int tileIndex)
        {
            TileClicked?.Invoke(tileIndex);
        }

        private void OnEnable()
        {
            PurgeSceneGeneratedBoards();
            RebuildPreview();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (!UnityEditor.EditorUtility.IsPersistent(this) &&
                !UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
            {
                UnityEditor.EditorApplication.delayCall += () =>
                {
                    if (this != null && !UnityEditor.EditorUtility.IsPersistent(this))
                    {
                        RebuildPreview();
                    }
                };
            }
        }
#endif

        private void Update()
        {
            if (!UnityEngine.Application.isPlaying || _reportScrollRect == null)
            {
                return;
            }

            if (_reportCanvas != null && _reportCanvas.worldCamera == null)
            {
                _reportCanvas.worldCamera = Camera.main;
            }

            Camera mainCam = Camera.main;
            if (mainCam != null && mainCam.GetComponent<UnityEngine.EventSystems.PhysicsRaycaster>() == null)
            {
                mainCam.gameObject.AddComponent<UnityEngine.EventSystems.PhysicsRaycaster>();
            }

            if (!_creditScrollActive)
            {
                return;
            }

            // Pause auto-scroll if the user dragged or wheeled upward to read earlier entries.
            float currentPos = _reportScrollRect.verticalNormalizedPosition;
            if (currentPos > _lastCreditScrollPos + 0.004f)
            {
                _creditScrollActive = false;
                return;
            }

            float nextPos = Mathf.MoveTowards(currentPos, 0f, Time.deltaTime * _creditScrollSpeed);
            _reportScrollRect.verticalNormalizedPosition = nextPos;
            _lastCreditScrollPos = nextPos;

            if (nextPos <= 0.001f)
            {
                _reportScrollRect.verticalNormalizedPosition = 0f;
                _lastCreditScrollPos = 0f;
                _creditScrollActive = false;
            }
        }

        private void OnDestroy()
        {
            DestroyGeneratedObjects();
        }

        [ContextMenu("Rebuild Board Preview")]
        public void RebuildPreview()
        {
            DestroyGeneratedObjects();
            if (_boardDefinition == null || _theme == null)
            {
                Debug.LogError("Board preview requires both a board definition and a theme.", this);
                return;
            }

            BoardValidationResult validation = _boardDefinition.Validate();
            if (!validation.IsValid)
            {
                Debug.LogError("Board preview cannot render an invalid board definition.", _boardDefinition);
                return;
            }

            _font = _theme.Font;
            if (_font == null)
            {
                Debug.LogError("Board preview theme requires a TextMesh Pro font asset.", _theme);
                return;
            }

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);
                if (child.name == "Generated Board Preview")
                {
                    if (UnityEngine.Application.isPlaying)
                    {
                        child.gameObject.SetActive(false);
                        child.SetParent(null, false);
                        Destroy(child.gameObject);
                    }
                    else
                    {
                        DestroyImmediate(child.gameObject);
                    }
                }
            }

            GameObject generatedRoot = new GameObject("Generated Board Preview");
            generatedRoot.transform.SetParent(transform, false);
#if UNITY_EDITOR
            generatedRoot.hideFlags = HideFlags.DontSave;
#endif
            _generatedRoot = generatedRoot.transform;

            BoardSnapshot board = _boardDefinition.CreateSnapshot();
            CreateBoardSurface();
            CreateTiles(board);
            CreateCenterBranding();
        }

#if UNITY_EDITOR
        [ContextMenu("Test Shake Tile 01")]
        public void TestShakeFirstTile()
        {
            BounceTile(1, 1.6f);
        }

        [ContextMenu("Test Shake All Tiles Wave")]
        public void TestShakeWave()
        {
            for (int i = 0; i < TileCount; i++)
            {
                BounceTile(i, 1.2f);
            }
        }
#endif

        [ContextMenu("Show Demo Structures")]
        public void PopulateDemoStructures()
        {
            Color green = new Color(0.20f, 0.85f, 0.40f);  // Pip
            Color blue = new Color(0.20f, 0.60f, 1.00f);   // Bubu
            Color yellow = new Color(1.00f, 0.85f, 0.20f); // Sunny
            Color pink = new Color(1.00f, 0.45f, 0.65f);   // Peach
            Color purple = new Color(0.70f, 0.35f, 0.95f); // Mochi

            // Tile 1: Delhi (Base Ownership Metallic Flagpole & Waving Pennant)
            SetTileOwnerColor(1, green);
            SetTileUpgradeLevel(1, 0);

            // Tile 9: Rio de Janeiro (1 3D House + Waving Flag)
            SetTileOwnerColor(9, green);
            SetTileUpgradeLevel(9, 1);

            // Tile 27: Paris (2 3D Houses + Waving Flag)
            SetTileOwnerColor(27, blue);
            SetTileUpgradeLevel(27, 2);

            // Tile 23: Rome (3 3D Houses + Waving Flag)
            SetTileOwnerColor(23, yellow);
            SetTileUpgradeLevel(23, 3);

            // Tile 24: Milan (the new ownership band sample)
            SetTileOwnerColor(24, green);
            SetTileUpgradeLevel(24, 0);

            // Tile 34: London (4 3D Houses + Waving Flag)
            SetTileOwnerColor(34, pink);
            SetTileUpgradeLevel(34, 4);

            // Tile 39: New York (Grand Luxury Hotel Landmark + Rooftop Flag)
            SetTileOwnerColor(39, purple);
            SetTileUpgradeLevel(39, 5);

            // Tile 14: Heathrow Airport (Owner Flag claim)
            SetTileOwnerColor(14, blue);
        }

        [ContextMenu("Clear Demo Structures")]
        public void ClearDemoStructures()
        {
            for (int i = 0; i < TileCount; i++)
            {
                ClearTileOwner(i);
                SetTileUpgradeLevel(i, 0);
            }
        }

        private void CreateBoardSurface()
        {
            float boardSize = _theme.BoardSize;
            ResolveEffectivePalette(
                out Color tableBg,
                out Color boardRim,
                out Color innerTrim,
                out Color centerFelt,
                out _,
                out _,
                out _, out _, out _, out _, out _, out _, out _, out _);

            // Tabletop surface under the entire board so the board never floats in a raw void
            CreateCube(
                "Tabletop Surface",
                new Vector3(0f, -0.26f, 0f),
                new Vector3(54f, 0.08f, 54f),
                tableBg,
                includeCollider: false,
                _generatedRoot,
                lit: true,
                smoothness: 0.06f);

            // Soft ambient drop shadow cast by the board slab onto the table
            CreateTransparentTexturedQuad(
                "Board Shadow",
                new Vector3(0.25f, -0.19f, -0.35f),
                new Vector2(boardSize + 2.4f, boardSize + 2.4f),
                Quaternion.Euler(90f, 0f, 0f),
                ProceduralBoardVisuals.BoardShadowTexture,
                Color.white,
                _generatedRoot);

            // Chunky rounded outer board frame
            CreateRoundedCube(
                "Board Base",
                new Vector3(0f, 0.01f, 0f),
                boardSize + 0.76f,
                0.26f,
                boardSize + 0.76f,
                0.56f,
                0.055f,
                boardRim,
                includeCollider: false,
                _generatedRoot,
                lit: true,
                smoothness: 0.22f);

            // Subtle inner trim framing the 40 perimeter tiles
            CreateRoundedCube(
                "Board Inner Trim",
                new Vector3(0f, 0.142f, 0f),
                boardSize + 0.14f,
                0.04f,
                boardSize + 0.14f,
                0.42f,
                0.015f,
                innerTrim,
                includeCollider: false,
                _generatedRoot,
                lit: true,
                smoothness: 0.28f);

            float centerSize = boardSize - (_theme.CornerSize * 2f) - 0.18f;
            CreateRoundedCube(
                "Center Field",
                new Vector3(0f, 0.135f, 0f),
                centerSize,
                0.14f,
                centerSize,
                0.32f,
                0.02f,
                centerFelt,
                includeCollider: false,
                _generatedRoot,
                lit: true,
                smoothness: 0.08f);

            if (EnsureAppearanceLoaded().ShowWorldMap)
            {
                // Printed world map + flight paths watermark on the center felt
                CreateTransparentTexturedQuad(
                    "World Map Watermark",
                    new Vector3(0f, 0.208f, 0f),
                    new Vector2(centerSize - 0.5f, centerSize - 0.5f),
                    Quaternion.Euler(90f, 0f, 0f),
                    ProceduralBoardVisuals.WorldMapTexture,
                    Color.white,
                    _generatedRoot);
            }
        }

        private void CreateTiles(BoardSnapshot board)
        {
            Dictionary<string, CitySnapshot> cities = IndexCities(board);
            Dictionary<string, AirportSnapshot> airports = IndexAirports(board);
            Dictionary<string, UtilitySnapshot> utilities = IndexUtilities(board);
            Dictionary<string, SpecialSpaceSnapshot> specialSpaces = IndexSpecialSpaces(board);
            Dictionary<string, Color> countryColors = IndexCountryColors(board);
            Dictionary<string, CityDefinition> cityDefinitions = IndexCityDefinitions(_boardDefinition);
            Dictionary<string, CountryDefinition> countryDefinitions = IndexCountryDefinitions(_boardDefinition);

            foreach (BoardTileSnapshot tile in board.Tiles)
            {
                CityDefinition cityDef = null;
                CountryDefinition countryDef = null;
                bool isCity = tile.Kind == BoardTileKind.City;
                if (isCity)
                {
                    cityDefinitions.TryGetValue(tile.ContentId, out cityDef);
                    countryDefinitions.TryGetValue(tile.ContentId, out countryDef);
                }

                GetTileLayout(tile.Index, out Vector3 center, out Vector2 size, out Vector3 inward, out Vector3 textUp);
                textUp = Vector3.forward;

                ResolveTilePresentation(
                    tile,
                    cities,
                    airports,
                    utilities,
                    specialSpaces,
                    countryColors,
                    out string label,
                    out string detail,
                    out Color accentColor);

                Color tileColor = ResolveTileCardSurfaceColor(tile.Index, tile.Kind, tile.ContentId);
                bool isCorner = tile.Index == 0 || tile.Index == 10 || tile.Index == 20 || tile.Index == 30;
                float tileWidth = Mathf.Max(0.1f, size.x - _theme.TileGap);
                float tileLength = Mathf.Max(0.1f, size.y - _theme.TileGap);

                GameObject tileGroup = new GameObject($"Tile {tile.Index:00} - {tile.ContentId}");
                tileGroup.transform.SetParent(_generatedRoot, false);
                GameObject tileObject = CreateRoundedCube(
                    "Surface",
                    new Vector3(center.x, 0.24f, center.z),
                    tileWidth,
                    _theme.TileDepth,
                    tileLength,
                    isCorner ? 0.22f : 0.13f,
                    0.028f,
                    tileColor,
                    includeCollider: true,
                    tileGroup.transform,
                    lit: true,
                    smoothness: 0.14f);

                GameObject ownerMarker = null;
                PropertyStructureView structureView = null;
                TMP_Text upgradeText = null;

                if (isCity)
                {
                    structureView = CreateStructureLot(tile.Index, center, size, inward, tileGroup.transform);
                }

                BoardPreviewTileView tileView = tileObject.AddComponent<BoardPreviewTileView>();
                tileView.Initialize(
                    tile.Index,
                    tile.Kind,
                    tile.ContentId,
                    ownerMarker,
                    ownerMarker != null ? ownerMarker.GetComponent<MeshRenderer>() : null,
                    upgradeText,
                    structureView,
                    tileGroup.transform,
                    inward);
                tileView.ConfigureBounce(_tileShakeIntensity, _tileShakeFrequency, _tileShakeDecay, _tileVerticalDip);
                tileView.Clicked += HandleTileClicked;
                _tileViews.Add(tile.Index, tileView);

                CreatePropertyTileVisuals(
                    tile.Index,
                    tile.Kind,
                    tile.ContentId,
                    label,
                    detail,
                    accentColor,
                    center,
                    size,
                    inward,
                    cityDef,
                    countryDef,
                    tileView,
                    tileGroup.transform);
            }
        }

        private Color ResolveTileCardSurfaceColor(int tileIndex, BoardTileKind kind, string contentId)
        {
            ResolveEffectivePalette(
                out _, out _, out _, out _, out _, out _, out _, out _,
                out Color tileCol, out Color tileAltCol, out _, out _, out _, out bool isDark);

            if (isDark)
            {
                if (kind == BoardTileKind.City)
                {
                    return tileIndex % 2 == 0 ? tileCol : tileAltCol;
                }

                if (kind == BoardTileKind.Airport)
                {
                    return new Color(0.13f, 0.18f, 0.34f, 1f);
                }

                if (kind == BoardTileKind.Utility)
                {
                    return contentId.Contains("water")
                        ? new Color(0.10f, 0.22f, 0.28f, 1f)
                        : new Color(0.24f, 0.20f, 0.14f, 1f);
                }

                return contentId switch
                {
                    "space-start" => new Color(0.10f, 0.24f, 0.20f, 1f),
                    "space-vacation" => new Color(0.12f, 0.20f, 0.34f, 1f),
                    "space-detention" => new Color(0.15f, 0.14f, 0.25f, 1f),
                    "space-go-to-detention" => new Color(0.28f, 0.11f, 0.18f, 1f),
                    "space-world-event" => new Color(0.18f, 0.12f, 0.32f, 1f),
                    _ when contentId.Contains("opportunity") => new Color(0.26f, 0.20f, 0.13f, 1f),
                    _ => new Color(0.27f, 0.12f, 0.18f, 1f),
                };
            }

            if (kind == BoardTileKind.City)
            {
                return tileIndex % 2 == 0 ? tileCol : tileAltCol;
            }

            if (kind == BoardTileKind.Airport)
            {
                return new Color(0.89f, 0.93f, 0.99f, 1f);
            }

            if (kind == BoardTileKind.Utility)
            {
                return contentId.Contains("water")
                    ? new Color(0.87f, 0.96f, 0.96f, 1f)
                    : new Color(0.99f, 0.96f, 0.87f, 1f);
            }

            return contentId switch
            {
                "space-start" => new Color(0.86f, 0.96f, 0.90f, 1f),
                "space-vacation" => new Color(0.88f, 0.94f, 0.99f, 1f),
                "space-detention" => new Color(0.90f, 0.91f, 0.96f, 1f),
                "space-go-to-detention" => new Color(0.98f, 0.88f, 0.90f, 1f),
                "space-world-event" => new Color(0.91f, 0.88f, 0.98f, 1f),
                _ when contentId.Contains("opportunity") => new Color(0.99f, 0.95f, 0.86f, 1f),
                _ => new Color(0.98f, 0.90f, 0.90f, 1f),
            };
        }

        private void CreatePropertyTileVisuals(
            int tileIndex,
            BoardTileKind kind,
            string contentId,
            string label,
            string priceText,
            Color accentColor,
            Vector3 center,
            Vector2 tileSize,
            Vector3 inward,
            CityDefinition cityDef,
            CountryDefinition countryDef,
            BoardPreviewTileView tileView,
            Transform parent)
        {
            // Clean Toybox Tabletop Card Architecture:
            // Unowned / non-ownable tiles keep neutral cream bands (ZERO confusing stripes).
            // Only tiles purchased by a player highlight their stripe in the owner's exact color.
            bool isCorner = tileIndex == 0 || tileIndex == 10 || tileIndex == 20 || tileIndex == 30;
            bool isCity = kind == BoardTileKind.City;

            float faceWidth;
            float faceLength;
            float bandDepth;
            Vector3 bandPosition;
            Vector3 faceCenter;
            Quaternion rotation;
            bool isHorizontalAxis = tileIndex <= 10 || (tileIndex >= 20 && tileIndex <= 30);

            if (isCorner)
            {
                float cornerDim = _theme.CornerSize;
                float cardLength = cornerDim - _theme.TileGap;
                bandDepth = 0.44f;
                faceWidth = cardLength - 0.14f;
                faceLength = cardLength - bandDepth - 0.14f;

                rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                bandPosition = center + new Vector3(0f, 0.345f, -(cardLength * 0.5f) + (bandDepth * 0.5f) + 0.04f);
                faceCenter = center + new Vector3(0f, 0.345f, (bandDepth * 0.5f) - 0.02f);
            }
            else
            {
                float edgeLength = (_theme.BoardSize - (_theme.CornerSize * 2f)) / 9f;
                float cardWidth = edgeLength - _theme.TileGap;
                float cardLength = _theme.CornerSize - _theme.TileGap;

                bandDepth = 0.40f;
                faceWidth = cardWidth - 0.10f;
                faceLength = cardLength - bandDepth - 0.12f;

                bool isTopEdge = tileIndex > 20 && tileIndex < 30;
                rotation = isTopEdge
                    ? Quaternion.LookRotation(Vector3.down, Vector3.forward)
                    : Quaternion.LookRotation(Vector3.down, inward);

                // Outer edge: price / ownership collar stripe (neutral until owned by a player)
                float bandOffset = (cardLength * 0.5f) - (bandDepth * 0.5f) - 0.04f;
                bandPosition = center - (inward * bandOffset);
                bandPosition.y = 0.345f;

                faceCenter = center + (inward * (bandDepth * 0.42f));
                faceCenter.y = 0.345f;
            }

            // Ownership / Price rounded collar stripe (starts neutral; turns owner color only when purchased)
            ResolveEffectivePalette(
                out _, out _, out _, out _, out _, out _, out _, out _,
                out _, out _, out Color neutralBandColor, out Color primaryInk, out Color neutralBandInk, out bool isDarkCards);

            Material neutralBandMaterial = GetLitMaterial(neutralBandColor, 0.18f);

            float bandW = isHorizontalAxis ? faceWidth : bandDepth;
            float bandD = isHorizontalAxis ? bandDepth : faceWidth;
            GameObject band = CreateRoundedCube(
                $"{label} Owner Band",
                bandPosition,
                bandW,
                0.045f,
                bandD,
                0.08f,
                0.015f,
                neutralBandColor,
                includeCollider: false,
                parent,
                lit: true,
                smoothness: 0.18f);
            MeshRenderer bandRenderer = band.GetComponent<MeshRenderer>();
            bandRenderer.sharedMaterial = neutralBandMaterial;

            if (isCity)
            {
                // Crisp small rounded Country Flag decal placed cleanly above city name
                Texture flagTexture = GetCountryFlagTexture(
                    countryDef != null ? countryDef.CountryId : string.Empty,
                    blurLevel: 0f,
                    countryDef,
                    isWide: false);
                if (flagTexture != null)
                {
                    Vector3 flagPos = center + (inward * 0.52f) + new Vector3(0f, 0.353f, 0f);
                    Vector2 flagSize = new Vector2(0.56f, 0.35f);

                    if (countryDef != null && countryDef.CountryId == "country-japan")
                    {
                        CreateTransparentTexturedQuad(
                            $"{label} Flag White Base",
                            flagPos - new Vector3(0f, 0.002f, 0f),
                            flagSize,
                            rotation,
                            ProceduralBoardVisuals.PillBackdropTexture,
                            Color.white,
                            parent,
                            worldSpaceRotation: true);
                    }

                    CreateTransparentTexturedQuad(
                        $"{label} Country Flag",
                        flagPos + new Vector3(0f, 0.001f, 0f),
                        flagSize,
                        rotation,
                        flagTexture,
                        Color.white,
                        parent,
                        worldSpaceRotation: true);

                    CreateTransparentTexturedQuad(
                        $"{label} Flag Border",
                        flagPos + new Vector3(0f, 0.003f, 0f),
                        flagSize + new Vector2(0.04f, 0.04f),
                        rotation,
                        ProceduralBoardVisuals.FlagBadgeBorderTexture,
                        new Color(0.14f, 0.12f, 0.24f, 0.85f),
                        parent,
                        worldSpaceRotation: true);
                }

                // Bold, high-contrast City Name centered clearly below flag
                Vector3 namePos = center - (inward * 0.14f) + new Vector3(0f, 0.360f, 0f);
                Vector2 nameBounds = new Vector2(faceWidth - 0.02f, 0.78f);
                float nameFontSize = label.Contains("\n") ? 0.36f : 0.42f;

                TextMeshPro nameText = CreateWorldText(
                    $"{label} Name",
                    label.ToUpperInvariant(),
                    namePos,
                    rotation,
                    nameFontSize,
                    FontStyles.Bold,
                    primaryInk,
                    nameBounds,
                    parent);
                nameText.lineSpacing = -8f;
                nameText.textWrappingMode = TextWrappingModes.NoWrap;
                nameText.overflowMode = TextOverflowModes.Truncate;
                nameText.enableAutoSizing = true;
                nameText.fontSizeMin = 0.20f;
                nameText.fontSizeMax = nameFontSize;
            }
            else if (contentId == "space-world-event")
            {
                Vector3 markPos = faceCenter + new Vector3(0f, 0.015f, 0f);
                TextMeshPro markText = CreateWorldText(
                    $"{label} Question Mark",
                    "?",
                    markPos,
                    rotation,
                    1.15f,
                    FontStyles.Bold,
                    isDarkCards ? new Color(0.76f, 0.58f, 1f, 1f) : _theme.EventColor,
                    new Vector2(faceWidth - 0.08f, faceLength - 0.08f),
                    parent);
                markText.alignment = TextAlignmentOptions.Center;
            }
            else if (isCorner)
            {
                Vector3 titlePos = faceCenter + new Vector3(0f, 0.015f, (faceLength * 0.35f));
                float titleFontSize = label.Length > 9 ? 0.38f : 0.44f;
                TextMeshPro titleText = CreateWorldText(
                    $"{label} Name",
                    label.ToUpperInvariant(),
                    titlePos,
                    rotation,
                    titleFontSize,
                    FontStyles.Bold,
                    primaryInk,
                    new Vector2(faceWidth - 0.06f, 0.56f),
                    parent);
                titleText.textWrappingMode = TextWrappingModes.NoWrap;
                titleText.enableAutoSizing = true;
                titleText.fontSizeMin = 0.20f;
                titleText.fontSizeMax = titleFontSize;

                Texture iconTexture = ResolvePropertyIconTexture(kind, contentId);
                if (iconTexture != null)
                {
                    Color iconTint = ResolveIconTintColor(kind, contentId, isDarkCards);
                    CreateTransparentTexturedQuad(
                        $"{label} Icon",
                        faceCenter + new Vector3(0f, 0.010f, -0.10f),
                        new Vector2(0.84f, 0.84f),
                        rotation,
                        iconTexture,
                        iconTint,
                        parent,
                        worldSpaceRotation: true);
                }
            }
            else
            {
                bool isTopEdge = tileIndex > 20 && tileIndex < 30;
                Vector3 iconDir = isTopEdge ? Vector3.forward : inward;

                Texture iconTexture = ResolvePropertyIconTexture(kind, contentId);
                if (iconTexture != null)
                {
                    Color iconTint = ResolveIconTintColor(kind, contentId, isDarkCards);
                    CreateTransparentTexturedQuad(
                        $"{label} Icon",
                        faceCenter + (iconDir * (faceLength * 0.22f)) + new Vector3(0f, 0.010f, 0f),
                        new Vector2(0.60f, 0.60f),
                        rotation,
                        iconTexture,
                        iconTint,
                        parent,
                        worldSpaceRotation: true);
                }

                Vector3 propNamePos = faceCenter - (iconDir * (faceLength * 0.22f)) + new Vector3(0f, 0.015f, 0f);
                TextMeshPro propNameText = CreateWorldText(
                    $"{label} Name",
                    label.ToUpperInvariant(),
                    propNamePos,
                    rotation,
                    0.35f,
                    FontStyles.Bold,
                    primaryInk,
                    new Vector2(faceWidth - 0.02f, 0.68f),
                    parent);
                propNameText.lineSpacing = -8f;
                propNameText.textWrappingMode = TextWrappingModes.NoWrap;
                propNameText.overflowMode = TextOverflowModes.Truncate;
                propNameText.enableAutoSizing = true;
                propNameText.fontSizeMin = 0.18f;
                propNameText.fontSizeMax = 0.35f;
            }

            // Price / Action lettering on the outer rounded band (crisp dark/light ink until owned)
            string bandDisplayText = !isCity ? priceText : (_cityShowPriceInBand ? priceText : string.Empty);
            Vector2 bandTextBounds = new Vector2(faceWidth - 0.04f, bandDepth - 0.04f);
            float bandFontSize = isCorner ? 0.29f : 0.27f;

            bool isLeftEdge = tileIndex > 10 && tileIndex < 20;
            Quaternion bandRotation = isLeftEdge ? (rotation * Quaternion.Euler(0f, 0f, 180f)) : rotation;

            TMP_Text bandLabel = CreateWorldText(
                $"{label} Band Price",
                bandDisplayText,
                bandPosition + new Vector3(0f, 0.032f, 0f),
                bandRotation,
                bandFontSize,
                FontStyles.Bold,
                neutralBandInk,
                bandTextBounds,
                parent);
            bandLabel.textWrappingMode = TextWrappingModes.NoWrap;
            bandLabel.enableAutoSizing = true;
            bandLabel.fontSizeMin = 0.16f;
            bandLabel.fontSizeMax = bandFontSize;

            tileView.SetOwnerBand(
                bandRenderer,
                neutralBandMaterial,
                bandLabel,
                isCorner ? priceText : (_cityShowPriceInBand ? priceText : null),
                unownedTextColor: neutralBandInk,
                ownedTextColor: Color.white);
        }

        private static Color ResolveIconTintColor(BoardTileKind kind, string contentId, bool isDarkCards)
        {
            if (isDarkCards)
            {
                if (kind == BoardTileKind.Airport)
                {
                    return new Color(0.45f, 0.72f, 1f, 1f);
                }

                if (kind == BoardTileKind.Utility)
                {
                    return contentId.Contains("water")
                        ? new Color(0.32f, 0.90f, 0.88f, 1f)
                        : new Color(0.98f, 0.78f, 0.32f, 1f);
                }

                return contentId switch
                {
                    "space-start" => new Color(0.34f, 0.92f, 0.64f, 1f),
                    "space-vacation" => new Color(0.42f, 0.78f, 1f, 1f),
                    "space-detention" => new Color(0.76f, 0.78f, 0.92f, 1f),
                    "space-go-to-detention" => new Color(0.98f, 0.42f, 0.52f, 1f),
                    _ when contentId.Contains("opportunity") => new Color(0.98f, 0.78f, 0.30f, 1f),
                    _ => new Color(0.98f, 0.42f, 0.52f, 1f),
                };
            }

            if (kind == BoardTileKind.Airport)
            {
                return new Color(0.14f, 0.34f, 0.72f, 1f);
            }

            if (kind == BoardTileKind.Utility)
            {
                return contentId.Contains("water")
                    ? new Color(0.06f, 0.52f, 0.56f, 1f)
                    : new Color(0.82f, 0.50f, 0.08f, 1f);
            }

            return contentId switch
            {
                "space-start" => new Color(0.08f, 0.58f, 0.40f, 1f),
                "space-vacation" => new Color(0.12f, 0.48f, 0.82f, 1f),
                "space-detention" => new Color(0.22f, 0.21f, 0.36f, 1f),
                "space-go-to-detention" => new Color(0.78f, 0.16f, 0.30f, 1f),
                _ when contentId.Contains("opportunity") => new Color(0.82f, 0.52f, 0.10f, 1f),
                _ => new Color(0.80f, 0.18f, 0.30f, 1f),
            };
        }

        private static string GetCountryFilePrefix(string countryId)
        {
            return countryId switch
            {
                "country-india" => "India",
                "country-brazil" => "Brazil",
                "country-china" => "China",
                "country-japan" => "Japan",
                "country-russia" => "Japan",
                "country-italy" => "Italy",
                "country-france" => "France",
                "country-united-kingdom" => "UnitedKingdom",
                "country-united-states" => "UnitedStates",
                _ => null,
            };
        }

        private Texture2D _proceduralFlag;

        private Texture GetCountryFlagTexture(string countryId, float blurLevel, CountryDefinition countryDef, bool isWide = false)
        {
            string prefix = GetCountryFilePrefix(countryId);
            if (string.IsNullOrEmpty(prefix) && countryDef != null)
            {
                prefix = countryDef.DisplayName.Replace(" ", "");
            }

            if (string.IsNullOrEmpty(prefix))
            {
                prefix = "Italy";
            }

            string wideSuffix = isWide ? "_Wide" : string.Empty;
            string blurSuffix = blurLevel > 0.55f ? "_Blur" : blurLevel > 0.20f ? "_Soft" : string.Empty;
            string textureName = $"CityTiles/{prefix}FlagPanel{wideSuffix}{blurSuffix}";

            Texture texture = null;

#if UNITY_EDITOR
            texture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                $"Assets/_Ropoly/Resources/{textureName}.png");
            if (texture == null && isWide)
            {
                texture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                    $"Assets/_Ropoly/Resources/CityTiles/{prefix}FlagPanel{blurSuffix}.png");
            }
            if (texture == null && prefix == "Italy")
            {
                texture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                    $"Assets/_Ropoly/Resources/CityTiles/MilanFlagPanel{blurSuffix}.png");
            }
#endif

            if (texture == null)
            {
                texture = Resources.Load<Texture2D>(textureName);
                if (texture == null && isWide)
                {
                    texture = Resources.Load<Texture2D>($"CityTiles/{prefix}FlagPanel{blurSuffix}");
                }
                if (texture == null && prefix == "Italy")
                {
                    texture = Resources.Load<Texture2D>($"CityTiles/MilanFlagPanel{blurSuffix}");
                }
            }

            if (texture == null)
            {
                Sprite sprite = Resources.Load<Sprite>(textureName)
                             ?? (isWide ? Resources.Load<Sprite>($"CityTiles/{prefix}FlagPanel{blurSuffix}") : null);
                if (sprite == null && prefix == "Italy")
                {
                    sprite = Resources.Load<Sprite>($"CityTiles/MilanFlagPanel{blurSuffix}");
                }

                if (sprite != null)
                {
                    texture = sprite.texture;
                }
            }

            if (texture == null && prefix == "Italy")
            {
                texture = Resources.Load<Texture2D>("CityTiles/MilanFlagPanel");
            }

            if (texture == null && countryDef != null && countryDef.Flag != null)
            {
                texture = countryDef.Flag.texture;
            }

            if (texture == null)
            {
                if (_proceduralFlag == null)
                {
                    _proceduralFlag = new Texture2D(3, 1, TextureFormat.RGB24, false);
                    _proceduralFlag.name = "Procedural_Fallback_Flag";
                    _proceduralFlag.SetPixel(0, 0, new Color(0.15f, 0.15f, 0.25f));
                    _proceduralFlag.SetPixel(1, 0, new Color(0.85f, 0.85f, 0.90f));
                    _proceduralFlag.SetPixel(2, 0, new Color(0.25f, 0.15f, 0.35f));
                    _proceduralFlag.Apply();
                }

                texture = _proceduralFlag;
            }

            return texture;
        }

        public Texture GetItalianFlagTexture(float blurLevel)
        {
            return GetCountryFlagTexture("country-italy", blurLevel, null);
        }

        private Texture GetUtilityPanelTexture(string utilityPrefix, float blurLevel, bool isWide = false)
        {
            string wideSuffix = isWide ? "_Wide" : string.Empty;
            string blurSuffix = blurLevel > 0.55f ? "_Blur" : blurLevel > 0.20f ? "_Soft" : string.Empty;
            string textureName = $"CityTiles/{utilityPrefix}Panel{wideSuffix}{blurSuffix}";

            Texture texture = null;

#if UNITY_EDITOR
            texture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                $"Assets/_Ropoly/Resources/{textureName}.png");
            if (texture == null && isWide)
            {
                texture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                    $"Assets/_Ropoly/Resources/CityTiles/{utilityPrefix}Panel{blurSuffix}.png");
            }
#endif

            if (texture == null)
            {
                texture = Resources.Load<Texture2D>(textureName);
                if (texture == null && isWide)
                {
                    texture = Resources.Load<Texture2D>($"CityTiles/{utilityPrefix}Panel{blurSuffix}");
                }
            }

            return texture;
        }

        private static Texture LoadTileIconTexture(string iconName)
        {
            Texture texture = null;

#if UNITY_EDITOR
            texture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/_Ropoly/Resources/Icons/{iconName}.png");
            if (texture == null)
            {
                texture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/_Ropoly/Art/Icons/{iconName}.png");
            }
#endif

            if (texture == null)
            {
                texture = Resources.Load<Texture2D>($"Icons/{iconName}");
            }

            return texture;
        }

        private static Texture ResolvePropertyIconTexture(BoardTileKind kind, string contentId)
        {
            if (kind == BoardTileKind.Airport)
            {
                return LoadTileIconTexture("Airport_White") ?? LoadTileIconTexture("Airport");
            }

            if (kind == BoardTileKind.Utility)
            {
                string iconName = contentId.Contains("water") ? "Water" : "Electric";
                return LoadTileIconTexture($"{iconName}_White") ?? LoadTileIconTexture(iconName);
            }

            if (contentId == "space-world-event")
            {
                return LoadTileIconTexture("WorldEvent_White") ?? LoadTileIconTexture("WorldEvent");
            }

            if (contentId.Contains("opportunity"))
            {
                return LoadTileIconTexture("Opportunity_White") ?? LoadTileIconTexture("Opportunity");
            }

            if (contentId.Contains("fee") || contentId.Contains("tax"))
            {
                return LoadTileIconTexture("Tax_White") ?? LoadTileIconTexture("Tax");
            }

            if (contentId == "space-start")
            {
                return LoadTileIconTexture("Start_White") ?? LoadTileIconTexture("Start");
            }

            if (contentId == "space-detention")
            {
                return LoadTileIconTexture("Detention_White") ?? LoadTileIconTexture("Detention");
            }

            if (contentId == "space-vacation")
            {
                return LoadTileIconTexture("Vacation_White") ?? LoadTileIconTexture("Vacation");
            }

            if (contentId == "space-go-to-detention")
            {
                return LoadTileIconTexture("GoToDetention_White") ?? LoadTileIconTexture("GoToDetention");
            }

            return null;
        }

        private Material GetFlagMaterial(Texture texture, float opacity, Color tint)
        {
            if (texture == null)
            {
                return GetMaterial(new Color(tint.r, tint.g, tint.b, opacity));
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Transparent");
            }
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Texture");
            }

            Material material = new Material(shader)
            {
                name = $"Mat_Flag_{texture.name}_{opacity:F2}",
                enableInstancing = true
            };

            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", texture);
            }
            else if (material.HasProperty("_MainTex"))
            {
                material.SetTexture("_MainTex", texture);
            }

            Color finalColor = new Color(tint.r, tint.g, tint.b, opacity);

            if (material.HasProperty("_Surface"))
            {
                material.SetFloat("_Surface", 1f); // Transparent
            }
            if (material.HasProperty("_Blend"))
            {
                material.SetFloat("_Blend", 0f); // Alpha
            }
            if (material.HasProperty("_SrcBlend"))
            {
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            }
            if (material.HasProperty("_DstBlend"))
            {
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            }
            if (material.HasProperty("_ZWrite"))
            {
                material.SetInt("_ZWrite", 0);
            }
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.SetOverrideTag("RenderType", "Transparent");

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", finalColor);
            }
            else if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", finalColor);
            }

            return material;
        }

        private GameObject CreateOwnerMarker(
            int tileIndex,
            Vector3 center,
            Vector2 tileSize,
            Vector3 inward,
            Transform parent)
        {
            bool horizontalTile = tileIndex <= 10 || (tileIndex >= 20 && tileIndex <= 30);
            float inwardDimension = horizontalTile ? tileSize.y : tileSize.x;
            Vector3 position = center - (inward * ((inwardDimension * 0.5f) - 0.18f));
            position.y = 0.39f;
            return CreateCube(
                "Owner Marker",
                position,
                new Vector3(0.23f, 0.08f, 0.23f),
                Color.white,
                includeCollider: false,
                parent);
        }

        private void CreateCenterBranding()
        {
            ResolveEffectivePalette(
                out _, out _, out _, out _, out _, out _,
                out Color logoColor, out Color accentRuleColor,
                out _, out _, out _, out _, out _, out _);

            Quaternion rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            CreateWorldText(
                "Ropoly Logo",
                "ROPOLY",
                new Vector3(0f, 0.23f, 3.20f),
                rotation,
                2.0f,
                FontStyles.Bold,
                logoColor,
                new Vector2(8f, 2.0f),
                _generatedRoot);

            // Accent bar beneath the centerpiece logo
            CreateRoundedCube(
                "Logo Accent Rule",
                new Vector3(0f, 0.215f, 2.38f),
                3.6f,
                0.02f,
                0.06f,
                0.025f,
                0.005f,
                accentRuleColor,
                includeCollider: false,
                _generatedRoot,
                lit: true,
                smoothness: 0.3f);

            string initialStatus = GameDialogCatalog.Get(GameDialogKeys.LobbyChooseCreature);
            Vector3 statusPos = new Vector3(0f, 0.235f, -2.15f);
            Vector2 statusBounds = new Vector2(10.6f, 0.72f);

            TextMeshPro statusText = CreateWorldText(
                "Preview Status",
                initialStatus,
                statusPos,
                rotation,
                0.44f,
                FontStyles.Bold,
                _statusTextColor,
                statusBounds,
                _generatedRoot);
            ConfigureCenterStatusText(statusText);
            _statusText = statusText;

            _roundReportLog ??= new RoundReportLog(_maxRoundReportEntries);
            CreateRoundReportScrollPanel(rotation, _roundReportLog.FormatReport());
        }

        private void CreateRoundReportScrollPanel(Quaternion rotation, string initialContent)
        {
            const float PanelWidthPx = 1100f;
            const float PanelHeightPx = 335f;
            const float WorldScale = 0.01f;

            GameObject canvasObject = new GameObject(
                "Round Report Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(_generatedRoot, false);
            canvasObject.transform.SetPositionAndRotation(new Vector3(0f, 0.24f, -4.38f), rotation);
            canvasObject.transform.localScale = Vector3.one * WorldScale;

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 5;
            if (UnityEngine.Application.isPlaying)
            {
                canvas.worldCamera = Camera.main;
            }
            _reportCanvas = canvas;

            RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(PanelWidthPx, PanelHeightPx);

            GraphicRaycaster raycaster = canvasObject.GetComponent<GraphicRaycaster>();
            raycaster.blockingObjects = GraphicRaycaster.BlockingObjects.None;

            Image backdrop = canvasObject.AddComponent<Image>();
            backdrop.color = Color.clear;
            backdrop.raycastTarget = true;
            _reportBackdropImage = backdrop;

            ScrollRect scrollRect = canvasObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 36f;
            scrollRect.inertia = true;
            scrollRect.decelerationRate = 0.135f;
            _reportScrollRect = scrollRect;

            // Viewport with RectMask2D so overflow scrolls cleanly like movie credits
            GameObject viewportObject = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewportObject.transform.SetParent(canvasObject.transform, false);
            RectTransform viewportRect = viewportObject.GetComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = new Vector2(4f, 6f);
            viewportRect.offsetMax = new Vector2(-24f, -6f);
            Image viewportImage = viewportObject.GetComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0.004f);
            viewportImage.raycastTarget = true;
            _reportViewportRect = viewportRect;
            scrollRect.viewport = viewportRect;

            // Content container auto-sizing vertically with new entries
            GameObject contentObject = new GameObject(
                "Content",
                typeof(RectTransform),
                typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter));
            contentObject.transform.SetParent(viewportObject.transform, false);
            RectTransform contentRect = contentObject.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = Vector2.zero;

            VerticalLayoutGroup layoutGroup = contentObject.GetComponent<VerticalLayoutGroup>();
            layoutGroup.padding = new RectOffset(14, 14, 10, 10);
            layoutGroup.childControlWidth = true;
            layoutGroup.childControlHeight = true;
            layoutGroup.childForceExpandWidth = true;
            layoutGroup.childForceExpandHeight = false;

            ContentSizeFitter sizeFitter = contentObject.GetComponent<ContentSizeFitter>();
            sizeFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            sizeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _reportContentRect = contentRect;
            scrollRect.content = contentRect;

            // Log TextMeshProUGUI using Ropoly UI SDF
            GameObject textObject = new GameObject("Round Report Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(contentObject.transform, false);
            TextMeshProUGUI reportText = textObject.GetComponent<TextMeshProUGUI>();
            reportText.font = _font;
            reportText.fontSize = 30f;
            reportText.fontStyle = FontStyles.Normal;
            reportText.color = _roundReportTextColor;
            reportText.alignment = TextAlignmentOptions.Top;
            reportText.textWrappingMode = TextWrappingModes.Normal;
            reportText.overflowMode = TextOverflowModes.Overflow;
            reportText.characterSpacing = 2.0f;
            reportText.lineSpacing = 10f;
            reportText.richText = false;
            reportText.raycastTarget = false;
            reportText.text = initialContent ?? string.Empty;
            _roundReportText = reportText;

            // Vertical Scrollbar on the right edge (auto-shows once entries overflow)
            GameObject scrollbarObject = new GameObject("Scrollbar Vertical", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            scrollbarObject.transform.SetParent(canvasObject.transform, false);
            RectTransform scrollbarRect = scrollbarObject.GetComponent<RectTransform>();
            scrollbarRect.anchorMin = new Vector2(1f, 0f);
            scrollbarRect.anchorMax = new Vector2(1f, 1f);
            scrollbarRect.pivot = new Vector2(1f, 0.5f);
            scrollbarRect.anchoredPosition = new Vector2(-4f, 0f);
            scrollbarRect.sizeDelta = new Vector2(14f, -12f);
            Image trackImage = scrollbarObject.GetComponent<Image>();
            trackImage.color = new Color(0.18f, 0.15f, 0.30f, 0.65f);

            GameObject slidingArea = new GameObject("Sliding Area", typeof(RectTransform));
            slidingArea.transform.SetParent(scrollbarObject.transform, false);
            RectTransform slidingRect = slidingArea.GetComponent<RectTransform>();
            slidingRect.anchorMin = Vector2.zero;
            slidingRect.anchorMax = Vector2.one;
            slidingRect.offsetMin = new Vector2(2f, 2f);
            slidingRect.offsetMax = new Vector2(-2f, -2f);

            GameObject handleObject = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleObject.transform.SetParent(slidingArea.transform, false);
            RectTransform handleRect = handleObject.GetComponent<RectTransform>();
            handleRect.anchorMin = Vector2.zero;
            handleRect.anchorMax = Vector2.one;
            handleRect.offsetMin = Vector2.zero;
            handleRect.offsetMax = Vector2.zero;
            Image handleImage = handleObject.GetComponent<Image>();
            handleImage.color = new Color(0.78f, 0.82f, 0.94f, 0.80f);

            Scrollbar scrollbar = scrollbarObject.GetComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handleRect;
            scrollbar.targetGraphic = handleImage;

            scrollRect.verticalScrollbar = scrollbar;
            scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            SetRoundReportText(initialContent, scrollToLatest: !string.IsNullOrEmpty(initialContent));
        }

        private static void ConfigureCenterStatusText(TextMeshPro text)
        {
            text.characterSpacing = 3.5f;
            text.fontSizeMin = 0.28f;
            text.fontSizeMax = 0.46f;
            text.rectTransform.localScale = Vector3.one;
        }

        private void ResolveTilePresentation(
            BoardTileSnapshot tile,
            IReadOnlyDictionary<string, CitySnapshot> cities,
            IReadOnlyDictionary<string, AirportSnapshot> airports,
            IReadOnlyDictionary<string, UtilitySnapshot> utilities,
            IReadOnlyDictionary<string, SpecialSpaceSnapshot> specialSpaces,
            IReadOnlyDictionary<string, Color> countryColors,
            out string label,
            out string detail,
            out Color accentColor)
        {
            switch (tile.Kind)
            {
                case BoardTileKind.City:
                    CitySnapshot city = cities[tile.ContentId];
                    label = FormatLabel(city.DisplayName);
                    detail = $"${city.PurchasePrice}";
                    accentColor = countryColors[tile.ContentId];
                    return;
                case BoardTileKind.Airport:
                    AirportSnapshot airport = airports[tile.ContentId];
                    label = FormatLabel(airport.DisplayName.Replace(" International", string.Empty));
                    detail = $"${airport.PurchasePrice}";
                    accentColor = _theme.AirportColor;
                    return;
                case BoardTileKind.Utility:
                    UtilitySnapshot utility = utilities[tile.ContentId];
                    label = FormatLabel(utility.DisplayName);
                    detail = $"${utility.PurchasePrice}";
                    accentColor = _theme.UtilityColor;
                    return;
                default:
                    SpecialSpaceSnapshot special = specialSpaces[tile.ContentId];
                    label = FormatLabel(special.DisplayName);
                    detail = GetSpecialDetail(special);
                    accentColor = GetSpecialColor(special.SpecialKind);
                    return;
            }
        }

        private void CreateAccent(
            int tileIndex,
            Vector3 center,
            Vector2 tileSize,
            Vector3 inward,
            Color color,
            Transform parent)
        {
            // Corners do not have country accent color stripes
            if (tileIndex == 0 || tileIndex == 10 || tileIndex == 20 || tileIndex == 30)
            {
                return;
            }

            bool horizontalTile = tileIndex < 10 || (tileIndex > 20 && tileIndex < 30);
            float inwardDimension = horizontalTile ? tileSize.y : tileSize.x;
            Vector3 position = center + (inward * ((inwardDimension * 0.5f) - (_theme.AccentDepth * 0.5f)));
            position.y = 0.36f;
            Vector3 scale = horizontalTile
                ? new Vector3(tileSize.x - _theme.TileGap, 0.06f, _theme.AccentDepth)
                : new Vector3(_theme.AccentDepth, 0.06f, tileSize.y - _theme.TileGap);
            CreateCube(
                "Accent",
                position,
                scale,
                color,
                includeCollider: false,
                parent);
        }

        private PropertyStructureView CreateStructureLot(
            int tileIndex,
            Vector3 center,
            Vector2 tileSize,
            Vector3 inward,
            Transform parent)
        {
            if (tileIndex == 0 || tileIndex == 10 || tileIndex == 20 || tileIndex == 30)
            {
                return null;
            }

            bool horizontalTile = tileIndex < 10 || (tileIndex > 20 && tileIndex < 30);
            float cardLength = _theme.CornerSize - _theme.TileGap;
            // Place structures cleanly along the inner strip of the tile (between the country flag and inner rim),
            // sitting flush on top of the tile surface (y = 0.24 + TileDepth * 0.5 = 0.33).
            float innerStripOffset = (cardLength * 0.5f) - 0.19f;
            float surfaceTopY = 0.24f + (_theme.TileDepth * 0.5f) + 0.002f;
            Vector3 lotOffset = (inward * innerStripOffset) + new Vector3(0f, surfaceTopY, 0f);

            GameObject lotObject = new GameObject("PropertyStructures");
            PropertyStructureView structureView = lotObject.AddComponent<PropertyStructureView>();
            structureView.Initialize(horizontalTile, parent, center + lotOffset);
            return structureView;
        }

        private void CreateTileVisuals(
            int tileIndex,
            BoardTileKind kind,
            string contentId,
            string label,
            string detail,
            Vector3 center,
            Vector2 tileSize,
            Vector3 textUp,
            CityDefinition cityDef,
            CountryDefinition countryDef,
            Transform parent)
        {
            Quaternion rotation = Quaternion.LookRotation(Vector3.down, textUp);
            bool isCorner = tileSize.x > 2.0f && tileSize.y > 2.0f;
            bool horizontalTile = tileSize.y > tileSize.x;

            if (kind == BoardTileKind.City && cityDef != null)
            {
                // City Tile with Landmark Photo and Country Flag
                Vector3 photoPos;
                Vector2 photoSize;
                Vector3 flagPos;
                Vector2 flagSize;
                Vector3 namePos;
                Vector2 nameBounds;
                Vector3 detailPos;
                Vector2 detailBounds;

                if (horizontalTile)
                {
                    bool isBottom = center.z < 0;
                    photoSize = new Vector2(1.26f, 1.04f);
                    flagSize = new Vector2(0.48f, 0.30f);

                    if (isBottom)
                    {
                        // Bottom edge: inward is +Z
                        flagPos = center + new Vector3(0f, 0.40f, 1.03f);
                        photoPos = center + new Vector3(0f, 0.34f, 0.22f);
                        namePos = center + new Vector3(0f, 0.39f, -0.50f);
                        detailPos = center + new Vector3(0f, 0.39f, -0.88f);
                    }
                    else
                    {
                        // Top edge: inward is -Z
                        flagPos = center + new Vector3(0f, 0.40f, -1.03f);
                        photoPos = center + new Vector3(0f, 0.34f, -0.22f);
                        namePos = center + new Vector3(0f, 0.39f, 0.50f);
                        detailPos = center + new Vector3(0f, 0.39f, 0.88f);
                    }

                    nameBounds = new Vector2(1.30f, 0.44f);
                    detailBounds = new Vector2(1.30f, 0.28f);
                }
                else
                {
                    // Vertical tiles (Left / Right edge)
                    bool isLeft = center.x < 0;
                    photoSize = new Vector2(1.16f, 1.16f);
                    flagSize = new Vector2(0.48f, 0.30f);

                    if (isLeft)
                    {
                        photoPos = center + new Vector3(-0.52f, 0.34f, 0f);
                        flagPos = center + new Vector3(0.36f, 0.40f, 0.40f);
                        namePos = center + new Vector3(0.36f, 0.39f, 0.02f);
                        detailPos = center + new Vector3(0.36f, 0.39f, -0.40f);
                    }
                    else
                    {
                        photoPos = center + new Vector3(0.52f, 0.34f, 0f);
                        flagPos = center + new Vector3(-0.36f, 0.40f, 0.40f);
                        namePos = center + new Vector3(-0.36f, 0.39f, 0.02f);
                        detailPos = center + new Vector3(-0.36f, 0.39f, -0.40f);
                    }

                    nameBounds = new Vector2(1.15f, label.Contains("\n") ? 0.52f : 0.28f);
                    detailBounds = new Vector2(1.15f, 0.28f);
                }

                // Render Landmark Photo
                if (cityDef.Artwork != null && cityDef.Artwork.texture != null)
                {
                    CreateCube(
                        "Photo Frame",
                        photoPos - new Vector3(0f, 0.02f, 0f),
                        new Vector3(photoSize.x + 0.04f, 0.02f, photoSize.y + 0.04f),
                        new Color(0.06f, 0.04f, 0.10f),
                        includeCollider: false,
                        parent);

                    CreateCardQuad(
                        "Landmark Photo",
                        photoPos,
                        photoSize,
                        cityDef.Artwork.texture,
                        Color.white,
                        parent);
                }

                // Render Country Flag
                if (countryDef != null && countryDef.Flag != null && countryDef.Flag.texture != null)
                {
                    CreateCube(
                        "Flag Frame",
                        flagPos - new Vector3(0f, 0.02f, 0f),
                        new Vector3(flagSize.x + 0.04f, 0.02f, flagSize.y + 0.04f),
                        new Color(0.06f, 0.04f, 0.10f),
                        includeCollider: false,
                        parent);

                    CreateCardQuad(
                        "Country Flag",
                        flagPos,
                        flagSize,
                        countryDef.Flag.texture,
                        Color.white,
                        parent);
                }

                // Typography
                TextMeshPro nameText = CreateWorldText(
                    "Name",
                    label,
                    namePos,
                    rotation,
                    0.32f,
                    FontStyles.Bold,
                    _theme.PrimaryTextColor,
                    nameBounds,
                    parent);
                nameText.lineSpacing = -12f;
                nameText.textWrappingMode = label.Contains("\n") ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
                nameText.overflowMode = TextOverflowModes.Truncate;
                nameText.enableAutoSizing = true;
                nameText.fontSizeMin = 0.16f;
                nameText.fontSizeMax = 0.32f;

                TextMeshPro detailText = CreateWorldText(
                    "Detail",
                    detail,
                    detailPos,
                    rotation,
                    0.28f,
                    FontStyles.Bold,
                    _theme.PriceTextColor,
                    detailBounds,
                    parent);
                detailText.textWrappingMode = TextWrappingModes.NoWrap;
                detailText.enableAutoSizing = true;
                detailText.fontSizeMin = 0.16f;
                detailText.fontSizeMax = 0.28f;
                return;
            }

            // Non-City Tiles (Airports, Utilities, Special Spaces, Corners)
            Sprite tileIcon = ResolveTileIcon(kind, contentId);

            Vector3 standardNamePos;
            Vector3 standardDetailPos;
            Vector2 standardNameBounds;
            Vector2 standardDetailBounds;

            if (isCorner)
            {
                if (tileIcon != null && tileIcon.texture != null)
                {
                    Vector3 iconPos = center + new Vector3(0f, 0.35f, 0f);
                    Vector2 iconSize = new Vector2(1.05f, 1.05f);

                    CreateCube(
                        "Icon Frame",
                        iconPos - new Vector3(0f, 0.02f, 0f),
                        new Vector3(iconSize.x + 0.04f, 0.02f, iconSize.y + 0.04f),
                        new Color(0.06f, 0.04f, 0.10f),
                        includeCollider: false,
                        parent);

                    CreateCardQuad(
                        "Space Icon",
                        iconPos,
                        iconSize,
                        tileIcon.texture,
                        Color.white,
                        parent);
                }

                standardNamePos = center + new Vector3(0f, 0.39f, 0.74f);
                standardDetailPos = center + new Vector3(0f, 0.39f, -0.74f);
                standardNameBounds = new Vector2(tileSize.x - 0.20f, 0.48f);
                standardDetailBounds = new Vector2(tileSize.x - 0.20f, 0.36f);
            }
            else if (horizontalTile)
            {
                bool isBottom = center.z < 0;

                if (tileIcon != null && tileIcon.texture != null)
                {
                    Vector3 iconPos = isBottom
                        ? center + new Vector3(0f, 0.35f, 0.18f)
                        : center + new Vector3(0f, 0.35f, -0.18f);
                    Vector2 iconSize = new Vector2(0.82f, 0.82f);

                    CreateCube(
                        "Icon Frame",
                        iconPos - new Vector3(0f, 0.02f, 0f),
                        new Vector3(iconSize.x + 0.04f, 0.02f, iconSize.y + 0.04f),
                        new Color(0.06f, 0.04f, 0.10f),
                        includeCollider: false,
                        parent);

                    CreateCardQuad(
                        "Space Icon",
                        iconPos,
                        iconSize,
                        tileIcon.texture,
                        Color.white,
                        parent);
                }

                standardNamePos = isBottom
                    ? center + new Vector3(0f, 0.39f, -0.48f)
                    : center + new Vector3(0f, 0.39f, 0.48f);

                standardDetailPos = isBottom
                    ? center + new Vector3(0f, 0.39f, -0.86f)
                    : center + new Vector3(0f, 0.39f, 0.86f);

                standardNameBounds = new Vector2(Mathf.Max(0.9f, tileSize.x - 0.10f), 0.50f);
                standardDetailBounds = new Vector2(Mathf.Max(0.9f, tileSize.x - 0.10f), 0.30f);
            }
            else
            {
                bool isLeft = center.x < 0;

                if (tileIcon != null && tileIcon.texture != null)
                {
                    Vector3 iconPos = isLeft
                        ? center + new Vector3(-0.52f, 0.35f, 0f)
                        : center + new Vector3(0.52f, 0.35f, 0f);
                    Vector2 iconSize = new Vector2(1.02f, 1.02f);

                    CreateCube(
                        "Icon Frame",
                        iconPos - new Vector3(0f, 0.02f, 0f),
                        new Vector3(iconSize.x + 0.04f, 0.02f, iconSize.y + 0.04f),
                        new Color(0.06f, 0.04f, 0.10f),
                        includeCollider: false,
                        parent);

                    CreateCardQuad(
                        "Space Icon",
                        iconPos,
                        iconSize,
                        tileIcon.texture,
                        Color.white,
                        parent);
                }

                standardNamePos = isLeft
                    ? new Vector3(center.x + 0.36f, 0.39f, center.z + 0.20f)
                    : new Vector3(center.x - 0.36f, 0.39f, center.z + 0.20f);

                standardDetailPos = isLeft
                    ? new Vector3(center.x + 0.36f, 0.39f, center.z - 0.28f)
                    : new Vector3(center.x - 0.36f, 0.39f, center.z - 0.28f);

                standardNameBounds = new Vector2(1.15f, label.Contains("\n") ? 0.50f : 0.28f);
                standardDetailBounds = new Vector2(1.15f, 0.30f);
            }

            TextMeshPro stdNameText = CreateWorldText(
                "Name",
                label,
                standardNamePos,
                rotation,
                0.32f,
                FontStyles.Bold,
                _theme.PrimaryTextColor,
                standardNameBounds,
                parent);
            stdNameText.lineSpacing = -12f;
            stdNameText.textWrappingMode = label.Contains("\n") ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            stdNameText.overflowMode = TextOverflowModes.Truncate;
            stdNameText.enableAutoSizing = true;
            stdNameText.fontSizeMin = 0.16f;
            stdNameText.fontSizeMax = 0.32f;

            TextMeshPro stdDetailText = CreateWorldText(
                "Detail",
                detail,
                standardDetailPos,
                rotation,
                0.28f,
                FontStyles.Bold,
                _theme.PriceTextColor,
                standardDetailBounds,
                parent);
            stdDetailText.textWrappingMode = TextWrappingModes.NoWrap;
            stdDetailText.enableAutoSizing = true;
            stdDetailText.fontSizeMin = 0.16f;
            stdDetailText.fontSizeMax = 0.28f;
        }

        private static Sprite LoadTileIcon(string iconName)
        {
            Sprite sprite = Resources.Load<Sprite>($"Icons/{iconName}");
            if (sprite != null)
            {
                return sprite;
            }

#if UNITY_EDITOR
            sprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/_Ropoly/Art/Icons/{iconName}.png");
#endif
            return sprite;
        }

        private static Sprite ResolveTileIcon(BoardTileKind kind, string contentId)
        {
            if (kind == BoardTileKind.Airport)
            {
                return LoadTileIcon("Airport");
            }

            if (kind == BoardTileKind.Utility)
            {
                return contentId.Contains("water") ? LoadTileIcon("Water") : LoadTileIcon("Electric");
            }

            if (kind == BoardTileKind.Special)
            {
                switch (contentId)
                {
                    case "space-start":
                        return LoadTileIcon("Start");
                    case "space-detention":
                        return LoadTileIcon("Detention");
                    case "space-vacation":
                        return LoadTileIcon("Vacation");
                    case "space-go-to-detention":
                        return LoadTileIcon("GoToDetention");
                    case "space-world-event":
                        return LoadTileIcon("WorldEvent");
                    case "space-local-opportunity":
                        return LoadTileIcon("Opportunity");
                    case "space-income-tax":
                    case "space-income-fee":
                    case "space-premium-fee":
                        return LoadTileIcon("Tax");
                }
            }

            return null;
        }

        private GameObject CreateCardQuad(
            string name,
            Vector3 position,
            Vector2 size,
            Texture texture,
            Color tint,
            Transform parent)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.SetParent(parent, false);
            quad.transform.position = position;
            quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);

            MeshCollider collider = quad.GetComponent<MeshCollider>();
            if (collider != null)
            {
                if (UnityEngine.Application.isPlaying)
                {
                    Destroy(collider);
                }
                else
                {
                    DestroyImmediate(collider);
                }
            }

            quad.GetComponent<MeshRenderer>().sharedMaterial = GetTexturedMaterial(texture, tint);
            return quad;
        }

        private Material GetTexturedMaterial(Texture texture, Color tint)
        {
            if (texture == null)
            {
                return GetMaterial(tint);
            }

            if (_texturedMaterials.TryGetValue(texture, out Material existing) && existing != null)
            {
                return existing;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Texture");
            }

            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            Material material = new Material(shader)
            {
                name = $"Mat_{texture.name}",
                enableInstancing = true
            };

            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", texture);
            }
            else if (material.HasProperty("_MainTex"))
            {
                material.SetTexture("_MainTex", texture);
            }

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", tint);
            }
            else if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", tint);
            }

            _texturedMaterials[texture] = material;
            return material;
        }

        private TextMeshPro CreateWorldText(
            string name,
            string value,
            Vector3 position,
            Quaternion rotation,
            float fontSize,
            FontStyles style,
            Color color,
            Vector2 bounds,
            Transform parent)
        {
            GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshPro));
            textObject.transform.SetParent(parent, false);
            textObject.transform.SetPositionAndRotation(position, rotation);
            TextMeshPro text = textObject.GetComponent<TextMeshPro>();
            text.text = value;
            text.font = _font;
            text.fontSize = fontSize;
            text.enableAutoSizing = true;
            text.fontSizeMin = Mathf.Max(0.18f, fontSize * 0.70f);
            text.fontSizeMax = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Truncate;
            text.isOrthographic = true;
            text.richText = false;
            text.rectTransform.sizeDelta = bounds;
            return text;
        }

        private static int GetLongestLineLength(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return 0;
            }

            int longest = 0;
            int current = 0;
            foreach (char character in value)
            {
                if (character == '\n')
                {
                    longest = Mathf.Max(longest, current);
                    current = 0;
                    continue;
                }

                current++;
            }

            return Mathf.Max(longest, current);
        }

        private GameObject CreateCube(
            string name,
            Vector3 position,
            Vector3 scale,
            Color color,
            bool includeCollider,
            Transform parent,
            bool lit = false,
            float smoothness = 0.14f)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.position = position;
            cube.transform.localScale = scale;
            cube.GetComponent<MeshRenderer>().sharedMaterial = lit
                ? GetLitMaterial(color, smoothness)
                : GetMaterial(color);
            if (!includeCollider)
            {
                BoxCollider collider = cube.GetComponent<BoxCollider>();
                if (UnityEngine.Application.isPlaying)
                {
                    Destroy(collider);
                }
                else
                {
                    DestroyImmediate(collider);
                }
            }

            return cube;
        }

        private GameObject CreateRoundedCube(
            string name,
            Vector3 position,
            float width,
            float height,
            float depth,
            float cornerRadius,
            float bevelSize,
            Color color,
            bool includeCollider,
            Transform parent,
            bool lit = true,
            float smoothness = 0.16f)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = Vector3.one;
            go.GetComponent<MeshFilter>().sharedMesh =
                ProceduralBoardVisuals.GetRoundedBoxMesh(width, height, depth, cornerRadius, bevelSize);
            go.GetComponent<MeshRenderer>().sharedMaterial = lit
                ? GetLitMaterial(color, smoothness)
                : GetMaterial(color);

            BoxCollider collider = go.GetComponent<BoxCollider>();
            if (includeCollider)
            {
                collider.center = Vector3.zero;
                collider.size = new Vector3(width, height, depth);
            }
            else if (collider != null)
            {
                if (UnityEngine.Application.isPlaying)
                {
                    Destroy(collider);
                }
                else
                {
                    DestroyImmediate(collider);
                }
            }

            return go;
        }

        private void CreateTransparentTexturedQuad(
            string name,
            Vector3 position,
            Vector2 size,
            Quaternion rotation,
            Texture texture,
            Color tint,
            Transform parent,
            bool worldSpaceRotation = false)
        {
            if (texture == null)
            {
                return;
            }

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.SetParent(parent, false);
            if (worldSpaceRotation)
            {
                quad.transform.position = position;
                quad.transform.rotation = rotation;
            }
            else
            {
                quad.transform.localPosition = position;
                quad.transform.localRotation = rotation;
            }

            quad.transform.localScale = new Vector3(size.x, size.y, 1f);

            MeshCollider col = quad.GetComponent<MeshCollider>();
            if (col != null)
            {
                if (UnityEngine.Application.isPlaying)
                {
                    Destroy(col);
                }
                else
                {
                    DestroyImmediate(col);
                }
            }

            Material mat = GetFlagMaterial(texture, tint.a, new Color(tint.r, tint.g, tint.b, 1f));
            _customFlagMaterials.Add(mat);
            quad.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private Material GetLitMaterial(Color color, float smoothness)
        {
            Color32 key = new Color(color.r, color.g, color.b, Mathf.Clamp01(smoothness));
            if (_litMaterials.TryGetValue(key, out Material existing) && existing != null)
            {
                return existing;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Universal Render Pipeline/Unlit");

            Material material = new Material(shader)
            {
                name = $"Board Lit {ColorUtility.ToHtmlStringRGBA(color)}",
                enableInstancing = true,
            };
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", smoothness);
            }
            if (material.HasProperty("_SpecularHighlights"))
            {
                material.SetFloat("_SpecularHighlights", 0f);
            }
            if (material.HasProperty("_EnvironmentReflections"))
            {
                material.SetFloat("_EnvironmentReflections", 0f);
            }

            _litMaterials[key] = material;
            return material;
        }

        private Material GetMaterial(Color color)
        {
            Color32 key = color;
            if (_materials.TryGetValue(key, out Material existing))
            {
                return existing;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            Material material = new Material(shader)
            {
                name = $"Board Preview {ColorUtility.ToHtmlStringRGBA(color)}",
                enableInstancing = true,
            };
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }

            _materials.Add(key, material);
            return material;
        }

        private void GetTileLayout(
            int index,
            out Vector3 center,
            out Vector2 size,
            out Vector3 inward,
            out Vector3 textUp)
        {
            float half = _theme.BoardSize * 0.5f;
            float corner = _theme.CornerSize;
            float sideCenter = half - (corner * 0.5f);
            float edgeLength = (_theme.BoardSize - (corner * 2f)) / 9f;

            if (index == 0)
            {
                center = new Vector3(sideCenter, 0f, -sideCenter);
                size = new Vector2(corner, corner);
                inward = new Vector3(-1f, 0f, 1f).normalized;
                textUp = Vector3.forward;
                return;
            }

            if (index < 10)
            {
                center = new Vector3(
                    half - corner - ((index - 0.5f) * edgeLength),
                    0f,
                    -sideCenter);
                size = new Vector2(edgeLength, corner);
                inward = Vector3.forward;
                textUp = Vector3.forward;
                return;
            }

            if (index == 10)
            {
                center = new Vector3(-sideCenter, 0f, -sideCenter);
                size = new Vector2(corner, corner);
                inward = new Vector3(1f, 0f, 1f).normalized;
                textUp = Vector3.right;
                return;
            }

            if (index < 20)
            {
                center = new Vector3(
                    -sideCenter,
                    0f,
                    -half + corner + ((index - 10.5f) * edgeLength));
                size = new Vector2(corner, edgeLength);
                inward = Vector3.right;
                textUp = Vector3.right;
                return;
            }

            if (index == 20)
            {
                center = new Vector3(-sideCenter, 0f, sideCenter);
                size = new Vector2(corner, corner);
                inward = new Vector3(1f, 0f, -1f).normalized;
                textUp = Vector3.back;
                return;
            }

            if (index < 30)
            {
                center = new Vector3(
                    -half + corner + ((index - 20.5f) * edgeLength),
                    0f,
                    sideCenter);
                size = new Vector2(edgeLength, corner);
                inward = Vector3.back;
                textUp = Vector3.back;
                return;
            }

            if (index == 30)
            {
                center = new Vector3(sideCenter, 0f, sideCenter);
                size = new Vector2(corner, corner);
                inward = new Vector3(-1f, 0f, -1f).normalized;
                textUp = Vector3.left;
                return;
            }

            center = new Vector3(
                sideCenter,
                0f,
                half - corner - ((index - 30.5f) * edgeLength));
            size = new Vector2(corner, edgeLength);
            inward = Vector3.left;
            textUp = Vector3.left;
        }

        private static Dictionary<string, CityDefinition> IndexCityDefinitions(BoardDefinition boardDefinition)
        {
            Dictionary<string, CityDefinition> values = new Dictionary<string, CityDefinition>();
            if (boardDefinition == null || boardDefinition.Countries == null)
            {
                return values;
            }

            foreach (CountryDefinition country in boardDefinition.Countries)
            {
                if (country == null || country.Cities == null)
                {
                    continue;
                }

                foreach (CityDefinition city in country.Cities)
                {
                    if (city != null && !string.IsNullOrEmpty(city.ContentId))
                    {
                        values[city.ContentId] = city;
                    }
                }
            }

            return values;
        }

        private static Dictionary<string, CountryDefinition> IndexCountryDefinitions(BoardDefinition boardDefinition)
        {
            Dictionary<string, CountryDefinition> values = new Dictionary<string, CountryDefinition>();
            if (boardDefinition == null || boardDefinition.Countries == null)
            {
                return values;
            }

            foreach (CountryDefinition country in boardDefinition.Countries)
            {
                if (country == null || country.Cities == null)
                {
                    continue;
                }

                foreach (CityDefinition city in country.Cities)
                {
                    if (city != null && !string.IsNullOrEmpty(city.ContentId))
                    {
                        values[city.ContentId] = country;
                    }
                }
            }

            return values;
        }

        private static Dictionary<string, CitySnapshot> IndexCities(BoardSnapshot board)
        {
            Dictionary<string, CitySnapshot> values = new Dictionary<string, CitySnapshot>();
            foreach (CitySnapshot value in board.Cities)
            {
                values.Add(value.CityId, value);
            }

            return values;
        }

        private static Dictionary<string, AirportSnapshot> IndexAirports(BoardSnapshot board)
        {
            Dictionary<string, AirportSnapshot> values = new Dictionary<string, AirportSnapshot>();
            foreach (AirportSnapshot value in board.Airports)
            {
                values.Add(value.AirportId, value);
            }

            return values;
        }

        private static Dictionary<string, UtilitySnapshot> IndexUtilities(BoardSnapshot board)
        {
            Dictionary<string, UtilitySnapshot> values = new Dictionary<string, UtilitySnapshot>();
            foreach (UtilitySnapshot value in board.Utilities)
            {
                values.Add(value.UtilityId, value);
            }

            return values;
        }

        private static Dictionary<string, SpecialSpaceSnapshot> IndexSpecialSpaces(BoardSnapshot board)
        {
            Dictionary<string, SpecialSpaceSnapshot> values = new Dictionary<string, SpecialSpaceSnapshot>();
            foreach (SpecialSpaceSnapshot value in board.SpecialSpaces)
            {
                values.Add(value.SpaceId, value);
            }

            return values;
        }

        private static Dictionary<string, Color> IndexCountryColors(BoardSnapshot board)
        {
            Dictionary<string, Color> values = new Dictionary<string, Color>();
            foreach (CountrySnapshot country in board.Countries)
            {
                Color color = ParseColor(country.SetColorHex, Color.white);
                foreach (string cityId in country.CityIds)
                {
                    values.Add(cityId, color);
                }
            }

            return values;
        }

        private Color GetSpecialColor(SpecialSpaceKind kind)
        {
            return kind switch
            {
                SpecialSpaceKind.Event => _theme.EventColor,
                SpecialSpaceKind.Fee => _theme.FeeColor,
                _ => _theme.CornerColor,
            };
        }

        private static string GetSpecialDetail(SpecialSpaceSnapshot special)
        {
            return special.SpecialKind switch
            {
                SpecialSpaceKind.Start => "COLLECT $200",
                SpecialSpaceKind.Event => "DRAW CARD",
                SpecialSpaceKind.Fee => $"PAY ${special.FeeAmount}",
                SpecialSpaceKind.Detention => "JUST VISITING",
                SpecialSpaceKind.Vacation => "FREE REST",
                SpecialSpaceKind.GoToDetention => "LOCK UP",
                _ => string.Empty,
            };
        }

        private static string FormatLabel(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            string upper = value.ToUpperInvariant();

            // Handcrafted multi-line wraps for common board spaces to prevent ugly truncation
            switch (upper)
            {
                case "SAINT PETERSBURG":
                    return "SAINT\nPETERSBURG";
                case "SAN FRANCISCO":
                    return "SAN\nFRANCISCO";
                case "LOS ANGELES":
                    return "LOS\nANGELES";
                case "RIO DE JANEIRO":
                    return "RIO DE\nJANEIRO";
                case "ELECTRIC COMPANY":
                    return "ELECTRIC\nCOMPANY";
                case "ELECTRIC NETWORK":
                    return "ELECTRIC\nNETWORK";
                case "WATER SERVICE":
                    return "WATER\nSERVICE";
                case "CHANCE":
                case "LOCAL OPPORTUNITY":
                    return "CHANCE";
                case "WORLD EVENT":
                    return "WORLD\nEVENT";
                case "INCOME TAX":
                    return "INCOME\nTAX";
                case "PREMIUM FEE":
                    return "PREMIUM\nFEE";
                case "DETENTION / VISITING":
                    return "PRISON";
                case "GO TO DETENTION":
                    return "GO TO PRISON";
                case "BEIJING CAPITAL AIRPORT":
                    return "BEIJING\nAIRPORT";
                case "CHARLES DE GAULLE AIRPORT":
                    return "PARIS\nAIRPORT";
                case "HEATHROW AIRPORT":
                    return "LONDON\nAIRPORT";
                case "MUMBAI AIRPORT":
                case "JFK INTERNATIONAL AIRPORT":
                case "JFK AIRPORT":
                    return "MUMBAI\nAIRPORT";
            }

            if (upper.Length <= 11)
            {
                return upper;
            }

            int midpoint = upper.Length / 2;
            int split = upper.LastIndexOf(' ', midpoint);
            if (split <= 0)
            {
                split = upper.IndexOf(' ', midpoint);
            }

            return split <= 0
                ? upper
                : upper.Substring(0, split) + "\n" + upper.Substring(split + 1);
        }

        private static Color ParseColor(string html, Color fallback)
        {
            return ColorUtility.TryParseHtmlString(html, out Color color) ? color : fallback;
        }

        public static void PurgeSceneGeneratedBoards()
        {
            List<GameObject> toPurge = new List<GameObject>();

            for (int s = 0; s < UnityEngine.SceneManagement.SceneManager.sceneCount; s++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(s);
                if (scene.isLoaded)
                {
                    var roots = scene.GetRootGameObjects();
                    foreach (var root in roots)
                    {
                        if (root != null && root.name == "Generated Board Preview")
                        {
                            toPurge.Add(root);
                        }
                    }
                }
            }

#if UNITY_EDITOR
            var allObjects = Resources.FindObjectsOfTypeAll<GameObject>();
            foreach (var go in allObjects)
            {
                if (go != null && go.name == "Generated Board Preview" && !UnityEditor.EditorUtility.IsPersistent(go))
                {
                    if (!toPurge.Contains(go))
                    {
                        toPurge.Add(go);
                    }
                }
            }
#else
            var allObjects = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var go in allObjects)
            {
                if (go != null && go.name == "Generated Board Preview")
                {
                    if (!toPurge.Contains(go))
                    {
                        toPurge.Add(go);
                    }
                }
            }
#endif
            for (int i = 0; i < toPurge.Count; i++)
            {
                var go = toPurge[i];
                if (go != null)
                {
                    if (UnityEngine.Application.isPlaying)
                    {
                        go.SetActive(false);
                        go.transform.SetParent(null, false);
                        Destroy(go);
                    }
                    else
                    {
                        DestroyImmediate(go);
                    }
                }
            }
        }

        private void DestroyGeneratedObjects()
        {
            PurgeSceneGeneratedBoards();
            _generatedRoot = null;
            _statusText = null;
            _statusShadowText = null;
            _reportCanvas = null;
            _reportBackdropImage = null;
            _reportScrollRect = null;
            _reportViewportRect = null;
            _reportContentRect = null;
            _roundReportText = null;
            _creditScrollActive = false;
            _lastCreditScrollPos = 1f;

            _tileViews.Clear();

            foreach (Material material in _materials.Values)
            {
                if (material == null) continue;
                if (UnityEngine.Application.isPlaying)
                {
                    Destroy(material);
                }
                else
                {
                    DestroyImmediate(material);
                }
            }

            foreach (Material material in _litMaterials.Values)
            {
                if (material == null) continue;
                if (UnityEngine.Application.isPlaying)
                {
                    Destroy(material);
                }
                else
                {
                    DestroyImmediate(material);
                }
            }

            _litMaterials.Clear();

            foreach (Material material in _texturedMaterials.Values)
            {
                if (material != null)
                {
                    if (UnityEngine.Application.isPlaying)
                    {
                        Destroy(material);
                    }
                    else
                    {
                        DestroyImmediate(material);
                    }
                }
            }

            foreach (Material material in _customFlagMaterials)
            {
                if (material != null)
                {
                    if (UnityEngine.Application.isPlaying)
                    {
                        Destroy(material);
                    }
                    else
                    {
                        DestroyImmediate(material);
                    }
                }
            }

            _materials.Clear();
            _texturedMaterials.Clear();
            _customFlagMaterials.Clear();
            _tileViews.Clear();
        }
    }
}
