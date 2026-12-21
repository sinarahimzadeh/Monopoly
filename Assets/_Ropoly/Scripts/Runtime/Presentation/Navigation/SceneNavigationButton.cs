using Ropoly.Application.Navigation;
using Ropoly.Presentation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ropoly.Presentation.Navigation
{
    /// <summary>
    /// Inspector-configurable scene navigation for UI buttons.
    /// </summary>
    public sealed class SceneNavigationButton : MonoBehaviour
    {
        [SerializeField]
        private string _destinationScene = string.Empty;

        private ISceneFlowService _sceneFlow;

        private void Awake()
        {
            Button button = GetComponent<Button>();
            bool isBackToMenu = string.Equals(_destinationScene, AppSceneNames.MainMenu, System.StringComparison.OrdinalIgnoreCase);

            if (button != null)
            {
                Color tint = isBackToMenu
                    ? RopolyUiTheme.SecondaryActionColor
                    : RopolyUiTheme.PrimaryActionColor;
                RopolyUiTheme.ApplyButton(button, tint, usePill: isBackToMenu);
            }

            if (!isBackToMenu && transform.parent != null && transform.parent.name == "MenuPanel")
            {
                StyleMainMenuPanel(transform.parent);
            }
        }

        private void StyleMainMenuPanel(Transform panelTransform)
        {
            Transform canvas = panelTransform.parent;
            RawImage backdrop = canvas.Find("GeneratedPlaceholderBackground")?.GetComponent<RawImage>();
            Texture2D panorama = Resources.Load<Texture2D>("WorldTourPanorama");
            if (backdrop != null && panorama != null)
            {
                backdrop.texture = panorama;
                var fitter = backdrop.GetComponent<AspectRatioFitter>() ?? backdrop.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectRatio = (float)panorama.width / panorama.height;
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                Image wash = canvas.Find("AtmosphereOverlay")?.GetComponent<Image>();
                if (wash != null)
                {
                    wash.color = new Color32(4, 24, 38, 28);
                }
            }

            Image panelImage = panelTransform.GetComponent<Image>();
            if (panelImage != null)
            {
                Color glassPanel = RopolyUiTheme.PanelBackground;
                glassPanel.a = 0.96f;
                RopolyUiTheme.ApplyPanel(panelImage, glassPanel, addShadow: true);
            }

            if (panelTransform is RectTransform panelRect)
            {
                panelRect.sizeDelta = new Vector2(530f, 452f);
                panelRect.anchoredPosition = Vector2.zero;
            }

            Transform milestone = panelTransform.Find("MilestoneLabel");
            if (milestone != null)
            {
                milestone.gameObject.SetActive(false);
            }

            Transform title = panelTransform.Find("Title");
            if (title != null && title is RectTransform titleRect)
            {
                titleRect.anchoredPosition = new Vector2(0f, -82f);
                TMP_Text wordmark = title.GetComponent<TMP_Text>();
                wordmark.color = RopolyUiTheme.Paper;
                wordmark.characterSpacing = 7f;
                wordmark.fontSize = 74f;
            }

            Transform subtitle = panelTransform.Find("Subtitle");
            if (subtitle != null && subtitle is RectTransform subRect)
            {
                subRect.anchoredPosition = new Vector2(0f, -139f);
                TMP_Text subText = subtitle.GetComponent<TMP_Text>();
                if (subText != null)
                {
                    subText.text = "W O R L D   T O U R";
                    subText.fontSize = 18f;
                    subText.characterSpacing = 7f;
                    subText.color = RopolyUiTheme.Brass;
                }
            }

            Transform welcome = panelTransform.Find("Welcome");
            if (welcome != null && welcome is RectTransform welcomeRect)
            {
                welcomeRect.anchoredPosition = new Vector2(0f, 25f);
                TMP_Text welcomeText = welcome.GetComponent<TMP_Text>();
                if (welcomeText != null)
                {
                    welcomeText.color = RopolyUiTheme.MutedTextColor;
                    welcomeText.text = "Buy cities. Make deals. Own the map.";
                    welcomeText.fontSize = 20f;
                }
            }

            if (transform is RectTransform buttonRect)
            {
                buttonRect.sizeDelta = new Vector2(320f, 58f);
                TMP_Text label = GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.fontSize = 22f;
                }
            }
        }

        public void Initialize(ISceneFlowService sceneFlow)
        {
            _sceneFlow = sceneFlow;
        }

        public void LoadDestination()
        {
            if (_sceneFlow == null)
            {
                Debug.LogError("Scene navigation has not been initialized by AppRoot.", this);
                return;
            }

            _sceneFlow.TryLoad(_destinationScene);
        }
    }
}
