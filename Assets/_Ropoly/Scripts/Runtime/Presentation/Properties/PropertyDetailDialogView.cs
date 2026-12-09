using System;
using System.Collections.Generic;
using Ropoly.Core.Board;
using Ropoly.Core.Match;
using Ropoly.Presentation.Board;
using Ropoly.Presentation.Dice;
using Ropoly.Presentation.Lobby;
using Ropoly.Presentation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ropoly.Presentation.Properties
{
    /// <summary>
    /// Classic Monopoly-style Title Deed inspector and management modal.
    /// Opened either from the My Properties drawer beneath the match HUD or by clicking a tile on the board.
    /// Shows purchase price, full rent tiers, 1-4 house / hotel construction costs, mortgage/unmortgage
    /// and bank sale values (respecting active ruleset settings), and allows the owner to build, sell,
    /// mortgage, or unmortgage on their turn across both local and online matches.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PropertyDetailDialogView : MonoBehaviour
    {
        private static readonly Color BackdropColor = new(0.032f, 0.018f, 0.075f, 0.86f);
        private static readonly Color ActiveTierBgColor = new(0.16f, 0.42f, 0.38f, 0.72f);
        private static readonly Color DefaultTierBgColor = new(0.11f, 0.075f, 0.21f, 0.88f);
        private static readonly Color AmberAccentColor = new(0.95f, 0.72f, 0.24f, 1f);
        private static readonly Color GoldAccentColor = new(1f, 0.84f, 0.30f, 1f);

        private LocalLobbyController _lobby;
        private DiceController _diceController;
        private BoardPreviewController _boardPreview;
        private TMP_FontAsset _font;

        private GameObject _overlay;
        private GameObject _shell;
        private Image _bannerImage;
        private Image _badgeImage;
        private TMP_Text _titleText;
        private TMP_Text _categoryText;
        private TMP_Text _ownerText;
        private Image _statusBadgeImage;
        private TMP_Text _statusBadgeText;

        private Transform _rentRowsContainer;
        private TMP_Text _economicsText;
        private TMP_Text _actionHintText;

        private Button _buildButton;
        private TMP_Text _buildButtonLabel;
        private Button _sellBuildingButton;
        private TMP_Text _sellBuildingButtonLabel;
        private Button _mortgageButton;
        private TMP_Text _mortgageButtonLabel;
        private Button _sellDeedButton;
        private TMP_Text _sellDeedButtonLabel;
        private Button _closeButton;

        private int _currentTileIndex = -1;

        public bool IsOpen => _overlay != null && _overlay.activeSelf;

        public static PropertyDetailDialogView Install(
            LocalLobbyController lobby,
            DiceController diceController,
            BoardPreviewController boardPreview)
        {
            if (lobby == null)
            {
                return null;
            }

            Canvas canvas = diceController != null && diceController.PrimaryButton != null
                ? diceController.PrimaryButton.GetComponentInParent<Canvas>()
                : UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                return null;
            }

            var dialogObj = new GameObject("PropertyDetailDialogView", typeof(RectTransform));
            dialogObj.transform.SetParent(canvas.transform, false);
            RectTransform rect = dialogObj.GetComponent<RectTransform>();
            Stretch(rect);

            PropertyDetailDialogView view = dialogObj.AddComponent<PropertyDetailDialogView>();
            view._lobby = lobby;
            view._diceController = diceController;
            view._boardPreview = boardPreview;
            view._font = ResolveFont(diceController);
            view.BuildUi();
            view.Hide();
            return view;
        }

        public void Open(int tileIndex)
        {
            LocalMatchSession session = _lobby != null ? _lobby.Session : null;
            if (session == null ||
                session.State.Phase == MatchPhase.Lobby ||
                !session.TryGetPropertyAt(tileIndex, out _))
            {
                return;
            }

            _currentTileIndex = tileIndex;
            transform.SetAsLastSibling();
            _overlay.SetActive(true);
            Refresh();
        }

        public void Hide()
        {
            _currentTileIndex = -1;
            if (_overlay != null)
            {
                _overlay.SetActive(false);
            }
        }

        public void Refresh()
        {
            if (!IsOpen || _currentTileIndex < 0)
            {
                return;
            }

            LocalMatchSession session = _lobby != null ? _lobby.Session : null;
            if (session == null ||
                session.State.Phase == MatchPhase.Lobby ||
                !session.TryGetPropertyAt(_currentTileIndex, out PropertyState prop))
            {
                Hide();
                return;
            }

            PopulateHeader(session, prop);
            PopulateRentSchedule(session, prop);
            PopulateEconomics(session, prop);
            PopulateActions(session, prop);
        }

        private static TMP_FontAsset ResolveFont(DiceController dice)
        {
            TMP_Text fontSource = dice != null && dice.PrimaryButton != null
                ? dice.PrimaryButton.GetComponentInChildren<TMP_Text>(true)
                : UnityEngine.Object.FindFirstObjectByType<TMP_Text>();
            return fontSource != null ? fontSource.font : null;
        }

        private void BuildUi()
        {
            _overlay = CreatePanel("PropertyDetailOverlay", transform, BackdropColor);
            Stretch(_overlay.GetComponent<RectTransform>());

            GameObject backdropClick = CreatePanel("BackdropClickArea", _overlay.transform, Color.clear);
            Stretch(backdropClick.GetComponent<RectTransform>());
            Button backdropBtn = backdropClick.AddComponent<Button>();
            backdropBtn.targetGraphic = backdropClick.GetComponent<Image>();
            backdropBtn.transition = Selectable.Transition.None;
            backdropBtn.onClick.AddListener(Hide);

            _shell = CreatePanel("PropertyDetailShell", _overlay.transform, RopolyUiTheme.PanelBackground);
            SetRect(_shell.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 670f));
            RopolyUiTheme.ApplyPanel(_shell.GetComponent<Image>(), RopolyUiTheme.PanelBackground, addShadow: true);

            // Colored Title Deed Header Banner
            GameObject banner = CreatePanel("Banner", _shell.transform, RopolyUiTheme.PrimaryActionColor);
            SetRect(banner.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(484f, 84f));
            _bannerImage = banner.GetComponent<Image>();
            RopolyUiTheme.ApplyCard(_bannerImage, RopolyUiTheme.PrimaryActionColor, addShadow: false);

            GameObject badgeFrame = CreatePanel("BadgeFrame", banner.transform, new Color(0.05f, 0.03f, 0.10f, 0.92f));
            SetRect(badgeFrame.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(46f, 0f), new Vector2(60f, 40f));
            badgeFrame.GetComponent<Image>().raycastTarget = false;

            GameObject badgeObj = new GameObject("FlagOrIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            badgeObj.transform.SetParent(badgeFrame.transform, false);
            RectTransform badgeRect = badgeObj.GetComponent<RectTransform>();
            badgeRect.anchorMin = Vector2.zero;
            badgeRect.anchorMax = Vector2.one;
            badgeRect.offsetMin = new Vector2(3f, 3f);
            badgeRect.offsetMax = new Vector2(-3f, -3f);
            _badgeImage = badgeObj.GetComponent<Image>();
            _badgeImage.preserveAspect = true;
            _badgeImage.raycastTarget = false;

            _categoryText = CreateText("CategoryLabel", banner.transform, "COUNTRY", 11f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(38f, 20f), new Vector2(376f, 18f), new Color(0.95f, 0.97f, 1f, 0.90f));
            _titleText = CreateText("TitleLabel", banner.transform, "PROPERTY", 22f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(38f, -6f), new Vector2(376f, 34f), Color.white);

            // Owner & status bar under banner
            GameObject ownerCard = CreatePanel("OwnerCard", _shell.transform, RopolyUiTheme.SubPanelBackground);
            SetRect(ownerCard.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(484f, 36f));
            RopolyUiTheme.ApplyCard(ownerCard.GetComponent<Image>(), RopolyUiTheme.SubPanelBackground, addShadow: false);

            _ownerText = CreateText("OwnerLabel", ownerCard.transform, "UNOWNED", 12.5f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(-62f, 0f), new Vector2(326f, 24f), Color.white);

            GameObject statusBadge = CreatePanel("StatusBadge", ownerCard.transform, RopolyUiTheme.PositiveActionColor);
            SetRect(statusBadge.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-68f, 0f), new Vector2(116f, 24f));
            _statusBadgeImage = statusBadge.GetComponent<Image>();
            RopolyUiTheme.ApplyCard(_statusBadgeImage, RopolyUiTheme.PositiveActionColor, addShadow: false);
            _statusBadgeText = CreateText("StatusLabel", statusBadge.transform, "FOR SALE", 10.5f, FontStyles.Bold,
                TextAlignmentOptions.Center, Vector2.zero, new Vector2(108f, 20f), Color.white);

            // Rent & Tiers Card
            GameObject rentPanel = CreatePanel("RentPanel", _shell.transform, RopolyUiTheme.SubPanelBackground);
            SetRect(rentPanel.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -264f), new Vector2(484f, 232f));
            RopolyUiTheme.ApplyCard(rentPanel.GetComponent<Image>(), RopolyUiTheme.SubPanelBackground, addShadow: false);
            _rentRowsContainer = rentPanel.transform;

            // Economics Card (Build / Refund / Mortgage / Sale info)
            GameObject econPanel = CreatePanel("EconomicsPanel", _shell.transform, RopolyUiTheme.CardBackground);
            SetRect(econPanel.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -432f), new Vector2(484f, 84f));
            RopolyUiTheme.ApplyCard(econPanel.GetComponent<Image>(), RopolyUiTheme.CardBackground, addShadow: false);

            _economicsText = CreateText("EconomicsText", econPanel.transform, string.Empty, 11.5f, FontStyles.Bold,
                TextAlignmentOptions.Left, Vector2.zero, new Vector2(456f, 70f), new Color(0.88f, 0.90f, 0.98f, 1f));
            _economicsText.textWrappingMode = TextWrappingModes.Normal;
            _economicsText.lineSpacing = 4f;

            // Hint line above action buttons
            _actionHintText = CreateText("ActionHint", _shell.transform, string.Empty, 11f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(0f, -490f), new Vector2(476f, 24f), RopolyUiTheme.MintAccent);

            // 2x2 Action buttons + Close
            _buildButton = CreateButton("BuildButton", _shell.transform, "BUILD HOUSE",
                new Vector2(-124f, -528f), new Vector2(234f, 38f), RopolyUiTheme.PositiveActionColor, 12f, out _buildButtonLabel);
            _buildButton.onClick.AddListener(HandleBuildClicked);

            _sellBuildingButton = CreateButton("SellBuildingButton", _shell.transform, "SELL HOUSE",
                new Vector2(124f, -528f), new Vector2(234f, 38f), RopolyUiTheme.SecondaryActionColor, 12f, out _sellBuildingButtonLabel);
            _sellBuildingButton.onClick.AddListener(HandleSellOrDowngradeClicked);

            _mortgageButton = CreateButton("MortgageButton", _shell.transform, "MORTGAGE",
                new Vector2(-124f, -574f), new Vector2(234f, 38f), AmberAccentColor, 12f, out _mortgageButtonLabel);
            _mortgageButton.onClick.AddListener(HandleMortgageToggleClicked);

            _sellDeedButton = CreateButton("SellDeedButton", _shell.transform, "SELL PROPERTY",
                new Vector2(124f, -574f), new Vector2(234f, 38f), RopolyUiTheme.DangerActionColor, 12f, out _sellDeedButtonLabel);
            _sellDeedButton.onClick.AddListener(HandleSellOrDowngradeClicked);

            _closeButton = CreateButton("CloseButton", _shell.transform, "CLOSE",
                new Vector2(0f, -626f), new Vector2(210f, 40f), RopolyUiTheme.SecondaryActionColor, 13f, out _);
            _closeButton.onClick.AddListener(Hide);
        }

        private void PopulateHeader(LocalMatchSession session, PropertyState prop)
        {
            string displayName = _boardPreview != null
                ? _boardPreview.GetTileDisplayName(prop.TileIndex)
                : prop.DisplayName;
            string category = _boardPreview != null
                ? _boardPreview.GetTileCategoryLabel(prop.TileIndex)
                : prop.Kind.ToString().ToUpperInvariant();
            Color accent = _boardPreview != null
                ? _boardPreview.GetTileAccentColor(prop.TileIndex)
                : RopolyUiTheme.PrimaryActionColor;
            Sprite badge = _boardPreview != null
                ? _boardPreview.GetTileBadgeSprite(prop.TileIndex)
                : null;

            // Keep header readable even on bright country colors
            Color headerBg = Color.Lerp(accent, new Color(0.08f, 0.06f, 0.16f, 1f), 0.30f);
            RopolyUiTheme.ApplyCard(_bannerImage, headerBg, addShadow: false);

            if (_badgeImage != null)
            {
                _badgeImage.sprite = badge;
                _badgeImage.enabled = badge != null;
            }

            _categoryText.text = category;
            _titleText.text = displayName.ToUpperInvariant();

            int localSeat = _diceController != null ? _diceController.GetCurrentLocalPlayerSeat() : -1;
            if (!prop.IsOwned)
            {
                _ownerText.text = "OWNER:  UNOWNED";
                _ownerText.color = Color.white;
                RopolyUiTheme.ApplyCard(_statusBadgeImage, RopolyUiTheme.PositiveActionColor, addShadow: false);
                _statusBadgeText.text = $"${prop.PurchasePrice:N0}";
            }
            else
            {
                PlayerState owner = session.State.Players[prop.OwnerPlayerIndex];
                string youTag = prop.OwnerPlayerIndex == localSeat ? " (YOU)" : (owner.IsBot ? " (BOT)" : string.Empty);
                _ownerText.text = $"OWNER:  {owner.DisplayName.ToUpperInvariant()}{youTag}";
                var creature = _lobby != null ? _lobby.GetPlayerCreature(prop.OwnerPlayerIndex) : null;
                _ownerText.color = creature != null
                    ? Color.Lerp(creature.BodyColor, Color.white, 0.45f)
                    : Color.white;

                if (prop.IsMortgaged)
                {
                    RopolyUiTheme.ApplyCard(_statusBadgeImage, RopolyUiTheme.DangerActionColor, addShadow: false);
                    _statusBadgeText.text = "MORTGAGED";
                }
                else if (prop.UpgradeLevel >= 5)
                {
                    RopolyUiTheme.ApplyCard(_statusBadgeImage, GoldAccentColor, addShadow: false);
                    _statusBadgeText.text = "HOTEL";
                }
                else if (prop.UpgradeLevel > 0)
                {
                    RopolyUiTheme.ApplyCard(_statusBadgeImage, RopolyUiTheme.PrimaryActionColor, addShadow: false);
                    _statusBadgeText.text = prop.UpgradeLevel == 1 ? "1 HOUSE" : $"{prop.UpgradeLevel} HOUSES";
                }
                else
                {
                    RopolyUiTheme.ApplyCard(_statusBadgeImage, RopolyUiTheme.SecondaryActionColor, addShadow: false);
                    _statusBadgeText.text = "OWNED";
                }
            }
        }

        private void PopulateRentSchedule(LocalMatchSession session, PropertyState prop)
        {
            for (int i = _rentRowsContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(_rentRowsContainer.GetChild(i).gameObject);
            }

            List<(string Left, string Right, bool Highlight)> rows = new();
            rows.Add(("PURCHASE PRICE", $"${prop.PurchasePrice:N0}", !prop.IsOwned));

            if (prop.Kind == BoardTileKind.City)
            {
                int baseRent = prop.RentValues.Count > 0 ? prop.RentValues[0] : 0;
                bool isFullSet = prop.IsOwned &&
                                 !prop.IsMortgaged &&
                                 !string.IsNullOrEmpty(prop.CountryId) &&
                                 session.IsCountrySetFullyOwned(prop.CountryId, prop.OwnerPlayerIndex) &&
                                 !session.HasMortgagedPropertyInCountrySet(prop.CountryId);

                rows.Add(("BASE RENT", $"${baseRent:N0}", prop.IsOwned && !prop.IsMortgaged && prop.UpgradeLevel == 0 && !isFullSet));
                rows.Add(($"FULL COUNTRY SET ({session.FullSetRentMultiplier}x)", $"${baseRent * session.FullSetRentMultiplier:N0}",
                    prop.IsOwned && !prop.IsMortgaged && prop.UpgradeLevel == 0 && isFullSet));

                for (int level = 1; level < prop.RentValues.Count; level++)
                {
                    string label = level >= 5 ? "RENT WITH HOTEL" : (level == 1 ? "RENT WITH 1 HOUSE" : $"RENT WITH {level} HOUSES");
                    string buildHint = prop.UpgradeCost > 0 ? $"  (BUILD +${prop.UpgradeCost * level:N0})" : string.Empty;
                    rows.Add(($"{label}{buildHint}", $"${prop.RentValues[level]:N0}",
                        prop.IsOwned && !prop.IsMortgaged && prop.UpgradeLevel == level));
                }
            }
            else if (prop.Kind == BoardTileKind.Airport)
            {
                int ownedAirports = prop.IsOwned ? CountOwnedOfKind(session, prop.OwnerPlayerIndex, BoardTileKind.Airport) : 0;
                for (int count = 1; count <= prop.RentValues.Count; count++)
                {
                    string label = count == 1 ? "1 AIRPORT OWNED" : $"{count} AIRPORTS OWNED";
                    rows.Add((label, $"${prop.RentValues[count - 1]:N0}",
                        prop.IsOwned && !prop.IsMortgaged && ownedAirports == count));
                }
            }
            else if (prop.Kind == BoardTileKind.Utility)
            {
                int ownedUtilities = prop.IsOwned ? CountOwnedOfKind(session, prop.OwnerPlayerIndex, BoardTileKind.Utility) : 0;
                for (int count = 1; count <= prop.RentValues.Count; count++)
                {
                    string label = count == 1 ? "1 UTILITY OWNED" : $"{count} UTILITIES OWNED";
                    rows.Add((label, $"{prop.RentValues[count - 1]}x DICE ROLL",
                        prop.IsOwned && !prop.IsMortgaged && ownedUtilities == count));
                }
            }

            float rowHeight = rows.Count > 6 ? 24f : 32f;
            float spacing = rows.Count > 6 ? 2f : 5f;
            float topY = 98f;

            for (int i = 0; i < rows.Count; i++)
            {
                (string left, string right, bool highlight) = rows[i];
                float y = topY - (i * (rowHeight + spacing));

                GameObject rowObj = CreatePanel($"RentRow_{i}", _rentRowsContainer,
                    highlight ? ActiveTierBgColor : DefaultTierBgColor);
                SetRect(rowObj.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, y), new Vector2(458f, rowHeight));
                Image bg = rowObj.GetComponent<Image>();
                bg.sprite = RopolyUiTheme.CardSprite;
                bg.type = Image.Type.Sliced;
                bg.raycastTarget = false;

                Color leftColor = highlight ? Color.white : new Color(0.84f, 0.86f, 0.96f, 1f);
                Color rightColor = highlight ? GoldAccentColor : RopolyUiTheme.MintAccent;

                CreateText("L", rowObj.transform, left, rows.Count > 6 ? 10.5f : 11.5f,
                    highlight ? FontStyles.Bold : FontStyles.Normal,
                    TextAlignmentOptions.Left, new Vector2(-64f, 0f), new Vector2(310f, rowHeight - 2f), leftColor);
                CreateText("R", rowObj.transform, right, rows.Count > 6 ? 11f : 12f,
                    FontStyles.Bold,
                    TextAlignmentOptions.Right, new Vector2(148f, 0f), new Vector2(138f, rowHeight - 2f), rightColor);
            }
        }

        private void PopulateEconomics(LocalMatchSession session, PropertyState prop)
        {
            string buildLine = prop.Kind == BoardTileKind.City && prop.UpgradeCost > 0
                ? $"BUILD: ${prop.UpgradeCost:N0}/HOUSE  (1H ${prop.UpgradeCost:N0} | 2H ${prop.UpgradeCost * 2:N0} | 3H ${prop.UpgradeCost * 3:N0} | HOTEL ${prop.UpgradeCost * 5:N0})  •  SELL BUILDING: +${prop.DowngradeRefund:N0}"
                : (prop.Kind == BoardTileKind.Airport
                    ? "AIRPORT RENT SCALES WITH TOTAL AIRPORTS OWNED"
                    : "UTILITY RENT MULTIPLIES BY CURRENT DICE TOTAL");

            string mortgageLine = session.MortgageEnabled
                ? $"MORTGAGE VALUE: +${prop.MortgageValue:N0}   •   UNMORTGAGE COST: -${prop.UnmortgageCost:N0}   •   SELL TO BANK: +${prop.MortgageValue:N0}"
                : $"MORTGAGE RULE: DISABLED IN SETTINGS   •   SELL TO BANK VALUE: +${prop.MortgageValue:N0}";

            _economicsText.text = $"{buildLine}\n{mortgageLine}";
        }

        private void PopulateActions(LocalMatchSession session, PropertyState prop)
        {
            int localSeat = _diceController != null ? _diceController.GetCurrentLocalPlayerSeat() : -1;
            bool isOwnedByLocal = prop.IsOwned && prop.OwnerPlayerIndex == localSeat;
            bool isLocalActiveTurn = session.State.Phase == MatchPhase.InProgress &&
                                     session.State.Turn != null &&
                                     session.State.Turn.CurrentPlayerIndex == localSeat &&
                                     session.State.Turn.Phase != TurnPhase.Moving &&
                                     !session.State.Players[localSeat].IsBot &&
                                     (_diceController == null || _diceController.CanLocalPlayerManageProperties());

            bool isCity = prop.Kind == BoardTileKind.City;

            // Build House / Hotel
            if (isCity)
            {
                _buildButton.gameObject.SetActive(true);
                string nextLevelLabel = prop.UpgradeLevel >= 4
                    ? $"BUILD HOTEL (${prop.UpgradeCost:N0})"
                    : $"BUILD HOUSE (${prop.UpgradeCost:N0})";
                _buildButtonLabel.text = nextLevelLabel;
                bool canBuild = isOwnedByLocal && isLocalActiveTurn && session.CanUpgradeProperty(prop.TileIndex, out PropertyUpgradeResult buildReason);
                SetActionButtonState(_buildButton, _buildButtonLabel, canBuild, RopolyUiTheme.PositiveActionColor);
            }
            else
            {
                _buildButton.gameObject.SetActive(false);
            }

            // Sell Building (Downgrade)
            if (isCity)
            {
                _sellBuildingButton.gameObject.SetActive(true);
                string sellBuildingLabel = prop.UpgradeLevel >= 5
                    ? $"SELL HOTEL (+${prop.DowngradeRefund:N0})"
                    : $"SELL HOUSE (+${prop.DowngradeRefund:N0})";
                _sellBuildingButtonLabel.text = sellBuildingLabel;
                bool canSellBuilding = isOwnedByLocal && isLocalActiveTurn && prop.UpgradeLevel > 0 &&
                                       session.CanDowngradeProperty(prop.TileIndex, out _);
                SetActionButtonState(_sellBuildingButton, _sellBuildingButtonLabel, canSellBuilding, RopolyUiTheme.SecondaryActionColor);
            }
            else
            {
                _sellBuildingButton.gameObject.SetActive(false);
            }

            // Mortgage / Unmortgage
            if (!session.MortgageEnabled)
            {
                _mortgageButtonLabel.text = "MORTGAGE DISABLED";
                SetActionButtonState(_mortgageButton, _mortgageButtonLabel, false, RopolyUiTheme.SecondaryActionColor);
            }
            else if (prop.IsMortgaged)
            {
                _mortgageButtonLabel.text = $"UNMORTGAGE (-${prop.UnmortgageCost:N0})";
                bool canRedeem = isOwnedByLocal && isLocalActiveTurn &&
                                 session.State.Players[localSeat].Cash >= prop.UnmortgageCost;
                SetActionButtonState(_mortgageButton, _mortgageButtonLabel, canRedeem, RopolyUiTheme.PositiveActionColor);
            }
            else
            {
                _mortgageButtonLabel.text = $"MORTGAGE (+${prop.MortgageValue:N0})";
                bool hasUpgradesInSet = isCity && !string.IsNullOrEmpty(prop.CountryId) &&
                                        session.HasUpgradesInCountrySet(prop.CountryId);
                bool canMortgage = isOwnedByLocal && isLocalActiveTurn && !hasUpgradesInSet && prop.MortgageValue > 0;
                SetActionButtonState(_mortgageButton, _mortgageButtonLabel, canMortgage, AmberAccentColor);
            }

            // Sell Property to Bank
            bool canSellDeed = isOwnedByLocal && isLocalActiveTurn && !prop.IsMortgaged &&
                               (!isCity || string.IsNullOrEmpty(prop.CountryId) || !session.HasUpgradesInCountrySet(prop.CountryId)) &&
                               prop.BankSaleValue > 0;
            _sellDeedButtonLabel.text = prop.IsMortgaged
                ? "UNMORTGAGE TO SELL"
                : $"SELL TO BANK (+${prop.MortgageValue:N0})";
            SetActionButtonState(_sellDeedButton, _sellDeedButtonLabel, canSellDeed, RopolyUiTheme.DangerActionColor);

            // Informative hint banner
            if (!prop.IsOwned)
            {
                _actionHintText.text = "UNOWNED PROPERTY  •  LAND HERE TO PURCHASE";
                _actionHintText.color = RopolyUiTheme.MintAccent;
            }
            else if (!isOwnedByLocal)
            {
                _actionHintText.text = $"OWNED BY {session.State.Players[prop.OwnerPlayerIndex].DisplayName.ToUpperInvariant()}";
                _actionHintText.color = RopolyUiTheme.MutedTextColor;
            }
            else if (!isLocalActiveTurn)
            {
                _actionHintText.text = "WAIT FOR YOUR TURN TO MANAGE THIS PROPERTY";
                _actionHintText.color = AmberAccentColor;
            }
            else if (!session.MortgageEnabled)
            {
                _actionHintText.text = "MORTGAGING IS DISABLED IN CURRENT MATCH SETTINGS";
                _actionHintText.color = RopolyUiTheme.MutedTextColor;
            }
            else if (isCity && !string.IsNullOrEmpty(prop.CountryId) && session.HasUpgradesInCountrySet(prop.CountryId))
            {
                _actionHintText.text = "SELL BUILDINGS IN THIS COUNTRY SET BEFORE MORTGAGING OR SELLING";
                _actionHintText.color = RopolyUiTheme.MintAccent;
            }
            else
            {
                _actionHintText.text = "SELECT AN ACTION BELOW TO MANAGE THIS PROPERTY";
                _actionHintText.color = RopolyUiTheme.MintAccent;
            }
        }

        private void HandleBuildClicked()
        {
            if (_diceController != null && _currentTileIndex >= 0)
            {
                _diceController.RequestBuildUpgrade(_currentTileIndex);
                Refresh();
            }
        }

        private void HandleSellOrDowngradeClicked()
        {
            if (_diceController == null || _currentTileIndex < 0)
            {
                return;
            }

            bool wasOwnedAndNoBuildings = _lobby?.Session != null &&
                _lobby.Session.TryGetPropertyAt(_currentTileIndex, out PropertyState prop) &&
                prop.UpgradeLevel == 0;

            _diceController.RequestSellOrDowngradeProperty(_currentTileIndex);

            if (wasOwnedAndNoBuildings &&
                _lobby?.Session != null &&
                _lobby.Session.TryGetPropertyAt(_currentTileIndex, out PropertyState after) &&
                !after.IsOwned)
            {
                Hide();
                return;
            }

            Refresh();
        }

        private void HandleMortgageToggleClicked()
        {
            if (_diceController == null || _lobby?.Session == null || _currentTileIndex < 0)
            {
                return;
            }

            if (!_lobby.Session.TryGetPropertyAt(_currentTileIndex, out PropertyState prop))
            {
                return;
            }

            if (prop.IsMortgaged)
            {
                _diceController.RequestUnmortgageProperty(_currentTileIndex);
            }
            else
            {
                _diceController.RequestMortgageProperty(_currentTileIndex);
            }

            Refresh();
        }

        private static int CountOwnedOfKind(LocalMatchSession session, int playerIndex, BoardTileKind kind)
        {
            int count = 0;
            IReadOnlyList<PropertyState> owned = session.GetPropertiesOwnedBy(playerIndex);
            for (int i = 0; i < owned.Count; i++)
            {
                if (owned[i].Kind == kind && !owned[i].IsMortgaged)
                {
                    count++;
                }
            }

            return Mathf.Max(1, count);
        }

        private static void SetActionButtonState(Button button, TMP_Text label, bool interactable, Color activeColor)
        {
            if (button == null)
            {
                return;
            }

            button.interactable = interactable;
            Color tint = interactable ? activeColor : RopolyUiTheme.SecondaryActionColor;
            RopolyUiTheme.ApplyButton(button, tint, usePill: true);
            if (label != null)
            {
                label.color = interactable ? Color.white : new Color(0.60f, 0.62f, 0.72f, 0.85f);
            }
        }

        private GameObject CreatePanel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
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
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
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
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            Button button = go.AddComponent<Button>();
            button.targetGraphic = img;
            labelComponent = CreateText("Label", go.transform, label, fontSize, FontStyles.Bold,
                TextAlignmentOptions.Center, Vector2.zero, size - new Vector2(10f, 4f), Color.white);
            RopolyUiTheme.ApplyButton(button, buttonColor, usePill: true);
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
