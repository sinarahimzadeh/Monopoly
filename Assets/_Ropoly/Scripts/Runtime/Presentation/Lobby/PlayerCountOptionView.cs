using System;
using Ropoly.Presentation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ropoly.Presentation.Lobby
{
    [DisallowMultipleComponent]
    public sealed class PlayerCountOptionView : MonoBehaviour
    {
        [SerializeField]
        private int _playerCount = 2;

        [SerializeField]
        private Button _button;

        [SerializeField]
        private Image _background;

        [SerializeField]
        private TMP_Text _label;

        [SerializeField]
        private Color _idleColor = new Color(0.108f, 0.122f, 0.214f, 0.96f);

        [SerializeField]
        private Color _selectedColor = new Color(0.357f, 0.365f, 0.910f, 1f);

        public int PlayerCount => _playerCount;

        public void Bind(Action<int> selected)
        {
            _label.text = _playerCount.ToString();
            _button.onClick.RemoveAllListeners();
            _button.onClick.AddListener(() => selected?.Invoke(_playerCount));

            if (_button != null)
            {
                RopolyUiTheme.ApplyButton(_button, RopolyUiTheme.SecondaryActionColor, usePill: true);
            }
        }

        public void Refresh(bool isSelected)
        {
            _background.color = isSelected
                ? RopolyUiTheme.PrimaryActionColor
                : RopolyUiTheme.SecondaryActionColor;
        }
    }
}
