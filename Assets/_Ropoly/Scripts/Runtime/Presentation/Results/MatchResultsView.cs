using System;
using System.Collections.Generic;
using Ropoly.Core.Match;
using Ropoly.Presentation.Board;
using Ropoly.Presentation.Dice;
using Ropoly.Presentation.Lobby;
using Ropoly.Presentation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ropoly.Presentation.Results
{
    [DisallowMultipleComponent]
    public sealed class MatchResultsView : MonoBehaviour
    {
        private static readonly Color BackdropColor = new(0.024f, 0.075f, 0.122f, 0.90f);
        private static readonly Color PanelColor = RopolyUiTheme.PanelBackground;
        private static readonly Color CardColor = RopolyUiTheme.CardBackground;
        private static readonly Color GoldColor = RopolyUiTheme.Brass;
        private static readonly Color SilverColor = new(0.78f, 0.82f, 0.9f, 1f);
        private static readonly Color BronzeColor = new(0.85f, 0.55f, 0.35f, 1f);
        private static readonly Color MintColor = RopolyUiTheme.MintAccent;
        private static readonly Color CoralColor = RopolyUiTheme.DangerActionColor;
        private static readonly Color PurpleColor = RopolyUiTheme.PrimaryActionColor;
        private static readonly Color GreenColor = RopolyUiTheme.PositiveActionColor;

        private LocalLobbyController _lobby;
        private DiceController _diceController;
        private BoardPreviewController _boardPreview;
        private Action _onRematch;
        private Action _onReturnToLobby;
        private Action _onReturnToMainMenu;
        private TMP_FontAsset _font;

        private GameObject _overlay;
        private TMP_Text _winnerText;
        private TMP_Text _matchSubText;
        private Transform _standingsContainer;
        private Button _rematchButton;
        private Button _lobbyButton;
        private Button _menuButton;
        private TMP_Text _hostNoticeText;
        private bool _canManageMatchEnd = true;

        public static MatchResultsView Install(
            LocalLobbyController lobby,
            DiceController diceController,
            BoardPreviewController boardPreview,
            Action onRematch,
            Action onReturnToLobby,
            Action onReturnToMainMenu)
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

            var dialogObj = new GameObject("MatchResultsView", typeof(RectTransform));
            dialogObj.transform.SetParent(canvas.transform, false);
            var rect = dialogObj.GetComponent<RectTransform>();
            if (rect != null)
            {
                Stretch(rect);
            }

            var view = dialogObj.AddComponent<MatchResultsView>();
            view.Initialize(lobby, diceController, boardPreview, onRematch, onReturnToLobby, onReturnToMainMenu);
            return view;
        }

        private void Initialize(
            LocalLobbyController lobby,
            DiceController diceController,
            BoardPreviewController boardPreview,
            Action onRematch,
            Action onReturnToLobby,
            Action onReturnToMainMenu)
        {
            _lobby = lobby;
            _diceController = diceController;
            _boardPreview = boardPreview;
            _onRematch = onRematch;
            _onReturnToLobby = onReturnToLobby;
            _onReturnToMainMenu = onReturnToMainMenu;
            _font = diceController.PrimaryButton.GetComponentInChildren<TMP_Text>(true)?.font;

            BuildModal();
            _overlay.SetActive(false);
        }

        private void BuildModal()
        {
            _overlay = CreatePanel("ResultsOverlay", transform, BackdropColor);
            Stretch(_overlay.GetComponent<RectTransform>());
            _overlay.transform.SetAsLastSibling();

            GameObject shell = CreatePanel("ResultsShell", _overlay.transform, PanelColor);
            SetRect(shell.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920f, 640f));

            // Header Banner
            CreateText("Title", shell.transform, "MATCH COMPLETED", 32f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(0f, 275f), new Vector2(800f, 44f), GoldColor);

            // Winner Showcase Banner
            GameObject winnerBox = CreatePanel("WinnerBox", shell.transform, CardColor);
            SetRect(winnerBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 195f), new Vector2(860f, 85f));

            _winnerText = CreateText("WinnerText", winnerBox.transform, "WINNER: PLAYER 1", 26f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(0f, 14f), new Vector2(840f, 36f), MintColor);

            _matchSubText = CreateText("SubText", winnerBox.transform, "Champion of the Board", 16f, FontStyles.Normal,
                TextAlignmentOptions.Center, new Vector2(0f, -18f), new Vector2(840f, 26f), new Color(0.8f, 0.8f, 0.9f));

            // Standings Column Headers
            GameObject headerRow = CreatePanel("HeaderRow", shell.transform, new Color(0.16f, 0.11f, 0.28f, 1f));
            SetRect(headerRow.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, 115f), new Vector2(860f, 32f));

            CreateText("H_Rank", headerRow.transform, "RANK", 13f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(-380f, 0f), new Vector2(70f, 24f), MintColor);
            CreateText("H_Player", headerRow.transform, "PLAYER", 13f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(-220f, 0f), new Vector2(180f, 24f), MintColor);
            CreateText("H_Props", headerRow.transform, "PROPERTIES", 13f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(-40f, 0f), new Vector2(120f, 24f), MintColor);
            CreateText("H_Cash", headerRow.transform, "CASH", 13f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(100f, 0f), new Vector2(100f, 24f), MintColor);
            CreateText("H_NetWorth", headerRow.transform, "NET WORTH", 13f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(230f, 0f), new Vector2(120f, 24f), MintColor);
            CreateText("H_Status", headerRow.transform, "STATUS", 13f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(365f, 0f), new Vector2(110f, 24f), MintColor);

            // Standings Container
            GameObject standingsObj = CreatePanel("StandingsContainer", shell.transform, Color.clear);
            SetRect(standingsObj.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(860f, 250f));
            _standingsContainer = standingsObj.transform;

            // Bottom action buttons
            _rematchButton = CreateButton("RematchBtn", shell.transform, "PLAY AGAIN",
                new Vector2(-260f, -260f), new Vector2(220f, 50f), GreenColor, 18f, out _);
            _rematchButton.onClick.AddListener(() => _onRematch?.Invoke());

            _lobbyButton = CreateButton("LobbyBtn", shell.transform, "CHANGE PLAYERS",
                new Vector2(0f, -260f), new Vector2(220f, 50f), PurpleColor, 16f, out _);
            _lobbyButton.onClick.AddListener(() => _onReturnToLobby?.Invoke());

            _menuButton = CreateButton("MenuBtn", shell.transform, "MAIN MENU",
                new Vector2(260f, -260f), new Vector2(220f, 50f), CardColor, 16f, out _);
            _menuButton.onClick.AddListener(() =>
            {
                Hide();
                _onReturnToMainMenu?.Invoke();
            });

            _hostNoticeText = CreateText("HostNotice", shell.transform,
                "WAITING FOR HOST TO START REMATCH OR RETURN TO LOBBY", 14f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(-130f, -260f), new Vector2(500f, 40f), MintColor);
            _hostNoticeText.gameObject.SetActive(false);
        }

        public void SetMatchEndControlsEnabled(bool canManageMatchEnd)
        {
            _canManageMatchEnd = canManageMatchEnd;
            RefreshControlVisibility();
        }

        private void RefreshControlVisibility()
        {
            if (_rematchButton != null)
            {
                _rematchButton.gameObject.SetActive(_canManageMatchEnd);
                _rematchButton.interactable = _canManageMatchEnd;
            }

            if (_lobbyButton != null)
            {
                _lobbyButton.gameObject.SetActive(_canManageMatchEnd);
                _lobbyButton.interactable = _canManageMatchEnd;
            }

            if (_hostNoticeText != null)
            {
                _hostNoticeText.gameObject.SetActive(!_canManageMatchEnd);
            }
        }

        public void Show(MatchResult result)
        {
            if (result == null)
            {
                return;
            }

            _overlay.SetActive(true);
            RefreshControlVisibility();

            _winnerText.text = $"🏆 {result.WinnerDisplayName.ToUpperInvariant()} WINS THE MATCH!";
            _matchSubText.text = $"Total Rounds: {result.TotalTurns}  •  Victory by Elimination";

            foreach (Transform child in _standingsContainer)
            {
                Destroy(child.gameObject);
            }

            float startY = 90f;
            float stepY = 54f;

            for (int i = 0; i < result.Standings.Count; i++)
            {
                PlayerStanding standing = result.Standings[i];
                float y = startY - (i * stepY);
                BuildStandingRow(_standingsContainer, standing, y);
            }
        }

        private void BuildStandingRow(Transform container, PlayerStanding standing, float yPos)
        {
            Color rowColor = standing.IsWinner ? new Color(0.18f, 0.14f, 0.28f, 1f) : CardColor;
            GameObject row = CreatePanel($"Row_{standing.Rank}", container, rowColor);
            SetRect(row.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, yPos), new Vector2(860f, 48f));

            // Rank
            string rankStr = standing.Rank switch
            {
                1 => "1st 👑",
                2 => "2nd",
                3 => "3rd",
                _ => $"{standing.Rank}th"
            };
            Color rankColor = standing.Rank switch
            {
                1 => GoldColor,
                2 => SilverColor,
                3 => BronzeColor,
                _ => Color.white
            };
            CreateText("Rank", row.transform, rankStr, 16f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(-380f, 0f), new Vector2(70f, 30f), rankColor);

            // Player Name + Creature
            string creaturePart = !string.IsNullOrEmpty(standing.CreatureId) ? $" ({standing.CreatureId.ToUpperInvariant()})" : "";
            CreateText("Player", row.transform, $"{standing.DisplayName}{creaturePart}", 16f, FontStyles.Bold,
                TextAlignmentOptions.Left, new Vector2(-220f, 0f), new Vector2(180f, 30f), Color.white);

            // Properties
            CreateText("Props", row.transform, $"{standing.PropertiesCount}", 16f, FontStyles.Normal,
                TextAlignmentOptions.Center, new Vector2(-40f, 0f), new Vector2(120f, 30f), new Color(0.85f, 0.85f, 0.95f));

            // Cash
            CreateText("Cash", row.transform, $"${standing.Cash:N0}", 16f, FontStyles.Normal,
                TextAlignmentOptions.Center, new Vector2(100f, 0f), new Vector2(100f, 30f), MintColor);

            // Net Worth
            CreateText("NetWorth", row.transform, $"${standing.NetWorth:N0}", 17f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(230f, 0f), new Vector2(120f, 30f), GoldColor);

            // Status Badge
            string statusStr;
            Color statusColor;
            if (standing.IsWinner)
            {
                statusStr = "WINNER";
                statusColor = GreenColor;
            }
            else
            {
                statusStr = standing.EliminationReason switch
                {
                    EliminationReason.Bankruptcy => "BANKRUPT",
                    EliminationReason.DebtTimeout => "DEBT TIMEOUT",
                    EliminationReason.DisconnectTimeout => "DISCONNECTED",
                    EliminationReason.InactivityTimeout => "TIMED OUT",
                    _ => "ELIMINATED"
                };
                if (standing.EliminationTurn > 0)
                {
                    statusStr += $" (T{standing.EliminationTurn})";
                }
                statusColor = CoralColor;
            }

            CreateText("Status", row.transform, statusStr, 13f, FontStyles.Bold,
                TextAlignmentOptions.Center, new Vector2(365f, 0f), new Vector2(110f, 30f), statusColor);
        }

        public void Hide()
        {
            if (_overlay != null)
            {
                _overlay.SetActive(false);
            }
        }

        private GameObject CreatePanel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            if (name.EndsWith("Shell", StringComparison.Ordinal))
            {
                RopolyUiTheme.ApplyPanel(img, color);
            }
            else if (color.a > 0.05f && !name.EndsWith("Overlay", StringComparison.Ordinal))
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
            var button = go.AddComponent<Button>();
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
