using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ropoly.Presentation.UI
{
    /// <summary>
    /// Adds subtle, modern tactile hover-lift and click-squish spring motion to UI buttons.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RopolyButtonAnimator : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerDownHandler,
        IPointerUpHandler
    {
        private const float HoverScale = 1.03f;
        private const float PressScale = 0.965f;
        private const float SmoothSpeed = 18f;

        private Button _button;
        private Vector3 _baseScale = Vector3.one;
        private bool _baseScaleCaptured;
        private bool _isHovered;
        private bool _isPressed;
        private float _currentScaleMultiplier = 1f;

        private void Awake()
        {
            _button = GetComponent<Button>();
            CaptureBaseScale();
        }

        private void OnEnable()
        {
            CaptureBaseScale();
            _isHovered = false;
            _isPressed = false;
            _currentScaleMultiplier = 1f;
            transform.localScale = _baseScale;
        }

        private void OnDisable()
        {
            _isHovered = false;
            _isPressed = false;
            _currentScaleMultiplier = 1f;
            if (_baseScaleCaptured)
            {
                transform.localScale = _baseScale;
            }
        }

        private void Update()
        {
            bool interactable = _button == null || _button.IsInteractable();
            float targetMultiplier = 1f;
            if (interactable)
            {
                if (_isPressed)
                {
                    targetMultiplier = PressScale;
                }
                else if (_isHovered)
                {
                    targetMultiplier = HoverScale;
                }
            }

            if (Mathf.Abs(_currentScaleMultiplier - targetMultiplier) <= 0.0005f)
            {
                if (!Mathf.Approximately(_currentScaleMultiplier, targetMultiplier))
                {
                    _currentScaleMultiplier = targetMultiplier;
                    transform.localScale = _baseScale * _currentScaleMultiplier;
                }

                return;
            }

            float blend = 1f - Mathf.Exp(-SmoothSpeed * Time.unscaledDeltaTime);
            _currentScaleMultiplier = Mathf.Lerp(_currentScaleMultiplier, targetMultiplier, blend);
            transform.localScale = _baseScale * _currentScaleMultiplier;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            _isPressed = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                _isPressed = true;
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _isPressed = false;
        }

        private void CaptureBaseScale()
        {
            if (!_baseScaleCaptured)
            {
                _baseScale = transform.localScale;
                if (_baseScale.sqrMagnitude < 0.0001f)
                {
                    _baseScale = Vector3.one;
                }

                _baseScaleCaptured = true;
            }
        }
    }
}
