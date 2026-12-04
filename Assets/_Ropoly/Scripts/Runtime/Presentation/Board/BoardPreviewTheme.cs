using TMPro;
using UnityEngine;

namespace Ropoly.Presentation.Board
{
    [CreateAssetMenu(fileName = "BoardPreviewTheme", menuName = "Ropoly/Presentation/Board Preview Theme")]
    public sealed class BoardPreviewTheme : ScriptableObject
    {
        [Header("Board geometry")]
        [SerializeField]
        [Min(10f)]
        private float _boardSize = 18f;

        [SerializeField]
        [Range(1.2f, 4f)]
        private float _cornerSize = 2.4f;

        [SerializeField]
        [Range(0f, 0.2f)]
        private float _tileGap = 0.06f;

        [SerializeField]
        [Range(0.05f, 0.5f)]
        private float _tileDepth = 0.18f;

        [SerializeField]
        [Range(0.15f, 0.65f)]
        private float _accentDepth = 0.34f;

        [Header("Board colors")]
        [SerializeField]
        private Color _boardColor = new Color(0.135f, 0.095f, 0.245f, 1f);

        [SerializeField]
        private Color _centerColor = new Color(0.105f, 0.075f, 0.215f, 1f);

        [SerializeField]
        private Color _tileColor = new Color(0.961f, 0.941f, 0.898f, 1f);

        [SerializeField]
        private Color _tileAlternateColor = new Color(0.925f, 0.898f, 0.843f, 1f);

        [Header("Category colors")]
        [SerializeField]
        private Color _airportColor = new Color(0.16f, 0.45f, 0.86f, 1f);

        [SerializeField]
        private Color _utilityColor = new Color(0.08f, 0.62f, 0.64f, 1f);

        [SerializeField]
        private Color _eventColor = new Color(0.56f, 0.30f, 0.88f, 1f);

        [SerializeField]
        private Color _feeColor = new Color(0.86f, 0.24f, 0.34f, 1f);

        [SerializeField]
        private Color _cornerColor = new Color(0.36f, 0.24f, 0.78f, 1f);

        [Header("Typography")]
        [SerializeField]
        private TMP_FontAsset _font;

        [SerializeField]
        private Color _primaryTextColor = new Color(0.118f, 0.094f, 0.212f, 1f);

        [SerializeField]
        private Color _secondaryTextColor = new Color(0.38f, 0.34f, 0.50f, 1f);

        [SerializeField]
        private Color _priceTextColor = new Color(0.08f, 0.44f, 0.38f, 1f);

        public float BoardSize => _boardSize;
        public float CornerSize => _cornerSize;
        public float TileGap => _tileGap;
        public float TileDepth => _tileDepth;
        public float AccentDepth => _accentDepth;
        public Color BoardColor => _boardColor;
        public Color CenterColor => _centerColor;
        public Color TileColor => _tileColor;
        public Color TileAlternateColor => _tileAlternateColor;
        public Color AirportColor => _airportColor;
        public Color UtilityColor => _utilityColor;
        public Color EventColor => _eventColor;
        public Color FeeColor => _feeColor;
        public Color CornerColor => _cornerColor;
        public TMP_FontAsset Font => _font;
        public Color PrimaryTextColor => _primaryTextColor;
        public Color SecondaryTextColor => _secondaryTextColor;
        public Color PriceTextColor => _priceTextColor;

        private void OnValidate()
        {
            _boardSize = Mathf.Max(10f, _boardSize);
            _cornerSize = Mathf.Clamp(_cornerSize, 1.2f, _boardSize / 3f);
            _tileGap = Mathf.Clamp(_tileGap, 0f, 0.2f);
            _tileDepth = Mathf.Clamp(_tileDepth, 0.05f, 0.5f);
            _accentDepth = Mathf.Clamp(_accentDepth, 0.15f, _cornerSize * 0.4f);
        }
    }
}
