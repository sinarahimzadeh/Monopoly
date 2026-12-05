using System;
using Ropoly.Core.Match;
using Ropoly.Infrastructure.Content.Players;
using Ropoly.Presentation.Players;
using Ropoly.Presentation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ropoly.Presentation.Lobby
{
    [DisallowMultipleComponent]
    public sealed class LocalPlayerSlotView : MonoBehaviour
    {
        [SerializeField]
        private Button _button;

        [SerializeField]
        private Image _background;

        [SerializeField]
        private Image _creatureBody;

        [SerializeField]
        private Image[] _creatureEyes;

        [SerializeField]
        private TMP_Text _playerName;

        [SerializeField]
        private TMP_Text _selectionName;

        [SerializeField]
        private Color _idleColor = new Color(0.108f, 0.122f, 0.214f, 0.96f);

        [SerializeField]
        private Color _activeColor = new Color(0.200f, 0.230f, 0.440f, 1f);

        private int _playerIndex;
        private CreatureUiAvatar _avatar;
        private Button _botToggleButton;
        private Image _botToggleImage;
        private TMP_Text _botToggleLabel;
        private Action<int> _onToggleBot;

        public int PlayerIndex => _playerIndex;
        public Button Button => _button;

        public void Bind(int playerIndex, Action<int> selected, Action<int> toggleBot = null)
        {
            _playerIndex = playerIndex;
            _onToggleBot = toggleBot;
            _button.onClick.RemoveAllListeners();
            _button.onClick.AddListener(() => selected?.Invoke(_playerIndex));

            if (_background != null)
            {
                RopolyUiTheme.ApplyCard(_background, RopolyUiTheme.CardBackground);
            }

            if (_button != null)
            {
                RopolyUiTheme.ApplyButton(_button, RopolyUiTheme.CardBackground);
            }

            if (_avatar == null && _creatureBody != null)
            {
                _avatar = _creatureBody.gameObject.GetComponent<CreatureUiAvatar>()
                    ?? _creatureBody.gameObject.AddComponent<CreatureUiAvatar>();
                _avatar.Initialize(_creatureBody, _creatureEyes, _playerIndex);
            }

            EnsureBotToggleButton();
        }

        private void EnsureBotToggleButton()
        {
            if (_botToggleButton != null || _playerName == null)
            {
                return;
            }

            if (_playerName.transform is RectTransform nameRect)
            {
                nameRect.sizeDelta = new Vector2(96f, nameRect.sizeDelta.y);
                nameRect.anchoredPosition = new Vector2(-4f, nameRect.anchoredPosition.y);
            }

            _playerName.raycastTarget = false;
            if (_selectionName != null)
            {
                _selectionName.raycastTarget = false;
            }

            var toggleObj = new GameObject(
                "BotToggleButton",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button));
            toggleObj.transform.SetParent(transform, false);
            toggleObj.transform.SetAsLastSibling();
            RectTransform rect = toggleObj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(-42f, -20f);
            rect.sizeDelta = new Vector2(72f, 24f);

            _botToggleImage = toggleObj.GetComponent<Image>();
            _botToggleButton = toggleObj.GetComponent<Button>();
            _botToggleButton.targetGraphic = _botToggleImage;
            _botToggleButton.onClick.RemoveAllListeners();
            _botToggleButton.onClick.AddListener(() => _onToggleBot?.Invoke(_playerIndex));
            RopolyUiTheme.ApplyButton(_botToggleButton, RopolyUiTheme.PrimaryActionColor, usePill: true);

            var labelObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObj.transform.SetParent(toggleObj.transform, false);
            RectTransform lblRect = labelObj.GetComponent<RectTransform>();
            lblRect.anchorMin = Vector2.zero;
            lblRect.anchorMax = Vector2.one;
            lblRect.offsetMin = Vector2.zero;
            lblRect.offsetMax = Vector2.zero;

            TextMeshProUGUI label = labelObj.GetComponent<TextMeshProUGUI>();
            if (_playerName.font != null)
            {
                label.font = _playerName.font;
            }

            label.text = "SET BOT";
            label.fontSize = 10f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.raycastTarget = false;
            _botToggleLabel = label;
        }

        public void Refresh(
            bool isIncluded,
            bool isActive,
            PlayerState player,
            CreatureDefinition creature)
        {
            gameObject.SetActive(isIncluded);
            if (!isIncluded)
            {
                return;
            }

            _background.color = isActive
                ? RopolyUiTheme.ActiveCardBackground
                : RopolyUiTheme.CardBackground;
            _playerName.text = player.DisplayName;

            if (_botToggleButton != null)
            {
                bool showToggle = _onToggleBot != null;
                _botToggleButton.gameObject.SetActive(showToggle);
                if (showToggle)
                {
                    Color toggleColor = player.IsBot
                        ? RopolyUiTheme.PositiveActionColor
                        : RopolyUiTheme.PrimaryActionColor;
                    _botToggleImage.color = toggleColor;
                    RopolyUiTheme.ApplyButton(_botToggleButton, toggleColor, usePill: true);
                    _botToggleLabel.text = player.IsBot ? "BOT (AI)" : "SET BOT";
                    _botToggleLabel.color = Color.white;
                }
            }

            bool hasCreature = creature != null;
            _creatureBody.gameObject.SetActive(hasCreature);
            _avatar?.SetAlive(hasCreature);

            foreach (Image eye in _creatureEyes)
            {
                eye.gameObject.SetActive(hasCreature);
                if (hasCreature)
                {
                    eye.color = creature.PupilColor;
                }
            }

            if (hasCreature)
            {
                _creatureBody.color = creature.BodyColor;
                _avatar?.ApplyProfile(creature.CreatureId, creature.BodyColor);
                _selectionName.text = creature.DisplayName.ToUpperInvariant();
                _selectionName.color = RopolyUiTheme.MintAccent;
            }
            else
            {
                _selectionName.text = "CHOOSE A CREATURE";
                _selectionName.color = RopolyUiTheme.MutedTextColor;
            }
        }
    }
}
