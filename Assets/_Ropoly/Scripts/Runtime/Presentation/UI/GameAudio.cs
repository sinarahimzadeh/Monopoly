using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ropoly.Presentation.UI
{
    /// <summary>Local audio preferences and playback shared by local and online games.</summary>
    public sealed class GameAudio : MonoBehaviour
    {
        private const string MusicKey = "Ropoly.Audio.Music";
        private const string EffectsKey = "Ropoly.Audio.Effects";
        private const string MutedKey = "Ropoly.Audio.Muted";
        private static GameAudio _instance;
        private AudioSource _music;
        private AudioSource _effects;
        private AudioClip _dice;
        private AudioClip _step;
        private GameObject _panel;
        private Slider _musicSlider;
        private Slider _effectsSlider;
        private TMP_Text _musicValue;
        private TMP_Text _effectsValue;
        private TMP_Text _muteLabel;
        private TMP_Text _buttonLabel;
        private TMP_FontAsset _font;
        private float _nextStepTime;

        public static GameAudio Instance => _instance;
        public float MusicVolume { get; private set; }
        public float EffectsVolume { get; private set; }
        public bool IsMuted { get; private set; }
        public bool HasMusic => _music != null && _music.clip != null;
        public bool HasEffects => _dice != null && _step != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstance() => _instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (_instance == null)
                new GameObject("Game Audio").AddComponent<GameAudio>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 0.5f));
            EffectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, 0.5f));
            IsMuted = PlayerPrefs.GetInt(MutedKey, 0) != 0;
            _music = gameObject.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.loop = true;
            _music.spatialBlend = 0f;
            _music.clip = Resources.Load<AudioClip>("Audio/BoardMusic");
            _effects = gameObject.AddComponent<AudioSource>();
            _effects.playOnAwake = false;
            _effects.spatialBlend = 0f;
            _dice = Resources.Load<AudioClip>("Audio/DiceRoll");
            _step = Resources.Load<AudioClip>("Audio/TokenStep");
            ApplyVolume();
            if (_music.clip != null) _music.Play();
            BuildControls();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _panel.SetActive(false);
            SavePreferences();
        }

        private void OnDestroy()
        {
            if (_instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _instance = null;
        }

        public void SetMusicVolume(float value)
        {
            MusicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MusicKey, MusicVolume);
            ApplyVolume();
        }

        public void SetEffectsVolume(float value)
        {
            EffectsVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(EffectsKey, EffectsVolume);
            ApplyVolume();
        }

        public void SetMuted(bool muted)
        {
            IsMuted = muted;
            PlayerPrefs.SetInt(MutedKey, muted ? 1 : 0);
            ApplyVolume();
            SavePreferences();
        }

        private void ApplyVolume()
        {
            // Keep the background mild even with its slider in the middle.
            _music.volume = MusicVolume * 0.28f;
            _effects.volume = EffectsVolume;
            _music.mute = _effects.mute = IsMuted;
            if (_musicValue != null) _musicValue.text = $"{Mathf.RoundToInt(MusicVolume * 100f)}%";
            if (_effectsValue != null) _effectsValue.text = $"{Mathf.RoundToInt(EffectsVolume * 100f)}%";
            _musicSlider?.SetValueWithoutNotify(MusicVolume);
            _effectsSlider?.SetValueWithoutNotify(EffectsVolume);
            if (_muteLabel != null) _muteLabel.text = IsMuted ? "UNMUTE ALL" : "MUTE ALL";
            if (_buttonLabel != null) _buttonLabel.text = IsMuted ? "SOUND OFF" : "SOUND";
        }

        public static void PlayDice()
        {
            if (_instance == null || _instance._dice == null || _instance.IsMuted) return;
            _instance._effects.PlayOneShot(_instance._dice, 0.8f);
        }

        public static void PlayStep(bool landing = false)
        {
            if (_instance == null || _instance._step == null || _instance.IsMuted) return;
            if (Time.unscaledTime < _instance._nextStepTime) return;
            _instance._nextStepTime = Time.unscaledTime + 0.045f;
            _instance._effects.PlayOneShot(_instance._step, landing ? 0.8f : 0.45f);
        }

        private void SavePreferences() => PlayerPrefs.Save();
        private void OnApplicationQuit() => SavePreferences();
        private void OnApplicationPause(bool paused) { if (paused) SavePreferences(); }

        private void BuildControls()
        {
            foreach (TMP_Text text in FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
                if (text.font != null) { _font = text.font; break; }
            var canvasObject = new GameObject("Audio Controls", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            canvas.pixelPerfect = true;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            Button sound = Button("SoundButton", canvasObject.transform, "SOUND", new Vector2(84f, -89f),
                new Vector2(124f, 38f), out _buttonLabel);
            sound.onClick.AddListener(() =>
            {
                _panel.SetActive(!_panel.activeSelf);
                if (!_panel.activeSelf) SavePreferences();
            });
            _panel = Rect("AudioPanel", canvasObject.transform, new Vector2(204f, -258f), new Vector2(364f, 280f));
            RopolyUiTheme.ApplyPanel(_panel.AddComponent<Image>(), RopolyUiTheme.PanelBackground);
            Text("Title", _panel.transform, "AUDIO", new Vector2(-110f, 108f), new Vector2(100f, 30f), 20f);
            Button close = Button("Close", _panel.transform, "X", new Vector2(150f, 108f), new Vector2(30f, 30f), out _);
            close.onClick.AddListener(() => { _panel.SetActive(false); SavePreferences(); });
            _effectsSlider = VolumeRow("SoundEffects", "SOUND EFFECTS", 50f, EffectsVolume, SetEffectsVolume, out _effectsValue);
            _musicSlider = VolumeRow("Music", "BACKGROUND MUSIC", -30f, MusicVolume, SetMusicVolume, out _musicValue);
            Button mute = Button("Mute", _panel.transform, "MUTE ALL", new Vector2(0f, -104f), new Vector2(314f, 36f), out _muteLabel);
            mute.onClick.AddListener(() => SetMuted(!IsMuted));
            ApplyVolume();
            _panel.SetActive(false);
        }

        private Slider VolumeRow(string name, string title, float y, float value, UnityEngine.Events.UnityAction<float> changed, out TMP_Text valueText)
        {
            Text(name + "Title", _panel.transform, title, new Vector2(-40f, y + 20f), new Vector2(238f, 24f), 14f);
            valueText = Text(name + "Value", _panel.transform, "50%", new Vector2(130f, y + 20f), new Vector2(58f, 24f), 14f);
            GameObject sliderObject = Rect(name + "Slider", _panel.transform, new Vector2(0f, y - 10f), new Vector2(314f, 28f));
            Image target = sliderObject.AddComponent<Image>();
            target.color = Color.clear;
            Slider slider = sliderObject.AddComponent<Slider>();
            GameObject track = Rect("Track", sliderObject.transform, Vector2.zero, new Vector2(294f, 6f));
            RopolyUiTheme.ApplyCard(track.AddComponent<Image>(), RopolyUiTheme.SecondaryActionColor, addShadow: false);
            GameObject fillArea = Rect("FillArea", sliderObject.transform, Vector2.zero, new Vector2(294f, 6f));
            GameObject fill = Rect("Fill", fillArea.transform, Vector2.zero, Vector2.zero);
            var fillRect = fill.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            fill.AddComponent<Image>().color = RopolyUiTheme.MintAccent;
            GameObject handleArea = Rect("HandleArea", sliderObject.transform, Vector2.zero, new Vector2(294f, 28f));
            GameObject handle = Rect("Handle", handleArea.transform, Vector2.zero, new Vector2(18f, 24f));
            Image handleImage = handle.AddComponent<Image>();
            RopolyUiTheme.ApplyCard(handleImage, RopolyUiTheme.Brass, addShadow: false);
            slider.fillRect = fillRect;
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handleImage;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = value;
            slider.onValueChanged.AddListener(changed);
            return slider;
        }

        private GameObject Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = parent.GetComponent<Canvas>() != null ? new Vector2(0f, 1f) : new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return go;
        }

        private TMP_Text Text(string name, Transform parent, string value, Vector2 position, Vector2 size, float fontSize)
        {
            GameObject go = Rect(name, parent, position, size);
            var text = go.AddComponent<TextMeshProUGUI>();
            if (_font != null) text.font = _font;
            text.text = value;
            text.fontSize = fontSize;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = RopolyUiTheme.Paper;
            text.raycastTarget = false;
            return text;
        }

        private Button Button(string name, Transform parent, string value, Vector2 position, Vector2 size, out TMP_Text label)
        {
            GameObject go = Rect(name, parent, position, size);
            go.AddComponent<Image>();
            Button button = go.AddComponent<Button>();
            label = Text("Label", go.transform, value, Vector2.zero, size, 13f);
            RopolyUiTheme.ApplyButton(button, RopolyUiTheme.SecondaryActionColor);
            return button;
        }
    }
}
