using System;
using Ropoly.Infrastructure.Content.Players;
using Ropoly.Presentation.Players;
using Ropoly.Presentation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ropoly.Presentation.Lobby
{
    [DisallowMultipleComponent]
    public sealed class CreatureChoiceView : MonoBehaviour
    {
        [SerializeField]
        private Button _button;

        [SerializeField]
        private Image _background;

        [SerializeField]
        private Image _body;

        [SerializeField]
        private Image[] _eyes;

        [SerializeField]
        private TMP_Text _nameLabel;

        [SerializeField]
        private TMP_Text _stateLabel;

        [SerializeField]
        private Color _availableColor = new Color(0.108f, 0.122f, 0.214f, 0.96f);

        [SerializeField]
        private Color _selectedColor = new Color(0.200f, 0.230f, 0.440f, 1f);

        [SerializeField]
        private Color _unavailableColor = new Color(0.062f, 0.068f, 0.116f, 0.84f);

        private CreatureDefinition _definition;
        private CreatureUiAvatar _avatar;

        public CreatureDefinition Definition => _definition;
        public Button Button => _button;

        public void Bind(CreatureDefinition definition, Action<CreatureDefinition> selected)
        {
            _definition = definition;
            _button.onClick.RemoveAllListeners();
            _button.onClick.AddListener(() => selected?.Invoke(_definition));

            if (_background != null)
            {
                RopolyUiTheme.ApplyCard(_background, _availableColor);
            }

            if (_button != null)
            {
                RopolyUiTheme.ApplyButton(_button, _availableColor);
            }

            if (_avatar == null && _body != null)
            {
                _avatar = _body.gameObject.GetComponent<CreatureUiAvatar>()
                    ?? _body.gameObject.AddComponent<CreatureUiAvatar>();
                _avatar.Initialize(_body, _eyes, Mathf.Abs(definition.CreatureId.GetHashCode()) % 8, definition.CreatureId, definition.BodyColor);
            }
            else
            {
                _avatar?.ApplyProfile(definition.CreatureId, definition.BodyColor);
            }

            _body.color = definition.BodyColor;
            foreach (Image eye in _eyes)
            {
                if (eye != null)
                {
                    eye.color = definition.PupilColor;
                }
            }

            _nameLabel.text = definition.DisplayName.ToUpperInvariant();
        }

        public void Refresh(bool selectedByActivePlayer, bool selectedByAnotherPlayer)
        {
            _button.interactable = !selectedByAnotherPlayer;
            _avatar?.SetAlive(!selectedByAnotherPlayer);

            if (selectedByActivePlayer)
            {
                _background.color = RopolyUiTheme.ActiveCardBackground;
                _stateLabel.text = "SELECTED";
                _stateLabel.color = RopolyUiTheme.MintAccent;
            }
            else if (selectedByAnotherPlayer)
            {
                _background.color = RopolyUiTheme.DisabledCardBackground;
                _stateLabel.text = "TAKEN";
                _stateLabel.color = RopolyUiTheme.MutedTextColor;
            }
            else
            {
                _background.color = RopolyUiTheme.CardBackground;
                _stateLabel.text = string.Empty;
                _stateLabel.color = RopolyUiTheme.MintAccent;
            }

            Color bodyColor = _definition.BodyColor;
            bodyColor.a = selectedByAnotherPlayer ? 0.34f : 1f;
            _body.color = bodyColor;
        }
    }
}
