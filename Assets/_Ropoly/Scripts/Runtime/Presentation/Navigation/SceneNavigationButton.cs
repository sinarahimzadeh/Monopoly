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
            Image panelImage = panelTransform.GetComponent<Image>();
            if (panelImage != null)
            {
                Color glassPanel = RopolyUiTheme.PanelBackground;
                glassPanel.a = 0.84f;
                RopolyUiTheme.ApplyPanel(panelImage, glassPanel);
            }

            if (panelTransform is RectTransform panelRect)
            {
                panelRect.sizeDelta = new Vector2(560f, 520f);
            }

            Transform milestone = panelTransform.Find("MilestoneLabel");
            if (milestone != null)
            {
                milestone.gameObject.SetActive(false);
            }

            Transform title = panelTransform.Find("Title");
            if (title != null && title is RectTransform titleRect)
            {
                titleRect.anchoredPosition = new Vector2(0f, -86f);
            }

            Transform subtitle = panelTransform.Find("Subtitle");
            if (subtitle != null && subtitle is RectTransform subRect)
            {
                subRect.anchoredPosition = new Vector2(0f, -158f);
                TMP_Text subText = subtitle.GetComponent<TMP_Text>();
                if (subText != null)
                {
                    subText.color = RopolyUiTheme.MintAccent;
                }
            }

            Transform welcome = panelTransform.Find("Welcome");
            if (welcome != null && welcome is RectTransform welcomeRect)
            {
                welcomeRect.anchoredPosition = new Vector2(0f, 38f);
                TMP_Text welcomeText = welcome.GetComponent<TMP_Text>();
                if (welcomeText != null)
                {
                    welcomeText.color = RopolyUiTheme.MutedTextColor;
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
