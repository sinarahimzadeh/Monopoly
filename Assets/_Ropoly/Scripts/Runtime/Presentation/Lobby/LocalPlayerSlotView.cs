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

        public int PlayerIndex => _playerIndex;
        public Button Button => _button;

        public void Bind(int playerIndex, Action<int> selected)
        {
            _playerIndex = playerIndex;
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
