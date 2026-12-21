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
    public sealed class PlayerHudRowView : MonoBehaviour
    {
        [SerializeField]
        private Image _creatureBody;

        [SerializeField]
        private Image[] _creatureEyes;

        [SerializeField]
        private TMP_Text _playerName;

        [SerializeField]
        private TMP_Text _cashLabel;

        private Image _cardImage;
        private Image _turnAccentBar;
        private Color _playerAccentColor = RopolyUiTheme.MintAccent;
        private CreatureUiAvatar _avatar;
        private Button _button;
        private System.Action<int> _onClick;
        private int _playerIndex = -1;

        private void Awake()
        {
            EnsureCardStyled();
        }

        /// <summary>
        /// Highlights this player card and reveals a colored left accent bar when it is their turn.
        /// </summary>
        public void SetTurnActive(bool isActive)
        {
            EnsureCardStyled();
            if (_cardImage != null)
            {
                _cardImage.color = isActive
                    ? RopolyUiTheme.ActiveCardBackground
                    : RopolyUiTheme.CardBackground;
            }

            if (_turnAccentBar != null)
            {
                _turnAccentBar.enabled = isActive;
                if (isActive)
                {
                    _turnAccentBar.color = _playerAccentColor;
                }
            }
        }

        public void Refresh(PlayerState player, CreatureDefinition creature)
        {
            if (player == null || creature == null)
            {
                return;
            }

            EnsureCardStyled();
            _playerAccentColor = creature.BodyColor;

            if (_avatar == null && _creatureBody != null)
            {
                _avatar = _creatureBody.gameObject.GetComponent<CreatureUiAvatar>()
                    ?? _creatureBody.gameObject.AddComponent<CreatureUiAvatar>();
                _avatar.Initialize(_creatureBody, _creatureEyes, Mathf.Max(0, _playerIndex), creature.CreatureId, creature.BodyColor);
            }
            else
            {
                _avatar?.ApplyProfile(creature.CreatureId, creature.BodyColor);
            }

            _avatar?.SetAlive(!player.IsEliminated);

            foreach (Image eye in _creatureEyes)
            {
                if (eye != null)
                {
                    eye.color = creature.PupilColor;
                }
            }

            string roleTag = player.IsBot ? " (BOT)" : string.Empty;
            if (player.IsEliminated)
            {
                _playerName.text = $"{player.DisplayName}{roleTag}  •  OUT";
                _playerName.color = RopolyUiTheme.MutedTextColor;
            }
            else if (player.IsDisconnected)
            {
                _playerName.text = $"{player.DisplayName}{roleTag}  •  AWAY";
                _playerName.color = RopolyUiTheme.MutedTextColor;
            }
            else
            {
                _playerName.text = $"{player.DisplayName}{roleTag}";
                _playerName.color = Color.white;
            }

            _cashLabel.text = player.IsEliminated
                ? "OUT"
                : $"${player.Cash:N0}";
            _cashLabel.color = player.IsEliminated
                ? RopolyUiTheme.DangerActionColor
                : RopolyUiTheme.MintAccent;

            Color bodyColor = creature.BodyColor;
            if (player.IsEliminated)
            {
                bodyColor.a = 0.35f;
            }

            _creatureBody.color = bodyColor;
        }

        public void BindClick(int playerIndex, System.Action<int> onClick)
        {
            _playerIndex = playerIndex;
            _onClick = onClick;

            if (_avatar == null && _creatureBody != null)
            {
                _avatar = _creatureBody.gameObject.GetComponent<CreatureUiAvatar>()
                    ?? _creatureBody.gameObject.AddComponent<CreatureUiAvatar>();
                _avatar.Initialize(_creatureBody, _creatureEyes, Mathf.Max(0, _playerIndex));
            }

            if (_button == null)
            {
                _button = GetComponent<Button>();
                if (_button == null)
                {
                    _button = gameObject.AddComponent<Button>();
                    RopolyUiTheme.ApplyButton(_button, RopolyUiTheme.CardBackground);
                }

                _button.onClick.RemoveAllListeners();
                _button.onClick.AddListener(() =>
                {
                    if (_playerIndex >= 0)
                    {
                        _onClick?.Invoke(_playerIndex);
                    }
                });
            }
        }

        private void EnsureCardStyled()
        {
            if (_cardImage == null)
            {
                _cardImage = GetComponent<Image>();
                if (_cardImage != null)
                {
                    RopolyUiTheme.ApplyCard(_cardImage, RopolyUiTheme.CardBackground);
                    _creatureBody.rectTransform.anchoredPosition = new Vector2(-108f, 0f);
                    _creatureBody.rectTransform.sizeDelta = new Vector2(46f, 46f);
                    _playerName.rectTransform.anchoredPosition = new Vector2(-17f, 0f);
                    _playerName.rectTransform.sizeDelta = new Vector2(122f, 52f);
                    _playerName.alignment = TextAlignmentOptions.Left;
                    _playerName.enableAutoSizing = true;
                    _playerName.fontSizeMin = 11f;
                    _playerName.fontSizeMax = 16f;
                    _cashLabel.rectTransform.anchoredPosition = new Vector2(92f, 0f);
                    _cashLabel.rectTransform.sizeDelta = new Vector2(86f, 40f);
                    _cashLabel.alignment = TextAlignmentOptions.Right;
                    _cashLabel.enableAutoSizing = true;
                    _cashLabel.fontSizeMin = 12f;
                    _cashLabel.fontSizeMax = 19f;
                }
            }

            if (_turnAccentBar == null)
            {
                Transform existing = transform.Find("TurnAccentBar");
                GameObject accentObj;
                if (existing != null)
                {
                    accentObj = existing.gameObject;
                }
                else
                {
                    accentObj = new GameObject("TurnAccentBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    accentObj.transform.SetParent(transform, false);
                }

                RectTransform accentRect = accentObj.GetComponent<RectTransform>();
                accentRect.anchorMin = new Vector2(0f, 0.16f);
                accentRect.anchorMax = new Vector2(0f, 0.84f);
                accentRect.pivot = new Vector2(0f, 0.5f);
                accentRect.anchoredPosition = new Vector2(5f, 0f);
                accentRect.sizeDelta = new Vector2(4.5f, 0f);

                _turnAccentBar = accentObj.GetComponent<Image>();
                _turnAccentBar.sprite = RopolyUiTheme.PillSprite;
                _turnAccentBar.type = Image.Type.Sliced;
                _turnAccentBar.pixelsPerUnitMultiplier = 2.0f;
                _turnAccentBar.raycastTarget = false;
                _turnAccentBar.enabled = false;
            }
        }
    }
}
