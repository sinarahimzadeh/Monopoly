using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ropoly.Presentation.Players
{
    /// <summary>
    /// Upgrades flat UI creature circles (in Lobby cards & Match HUD rows) with soft-shaded
    /// chibi art, distinct character accessories/expressions, rosy cheeks, eye glints, and
    /// organic breathing & blinking motion.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CreatureUiAvatar : MonoBehaviour
    {
        private RectTransform _bodyRect;
        private Vector3 _baseBodyScale = Vector3.one;
        private readonly List<RectTransform> _eyeScleraRects = new();
        private readonly List<Vector3> _eyeBaseScales = new();
        private readonly List<RectTransform> _pupilRects = new();
        private readonly List<Vector3> _pupilBaseScales = new();
        private readonly List<GameObject> _pupilObjects = new();
        private readonly List<GameObject> _eyelidObjects = new();

        private RectTransform _mouthRect;
        private Vector2 _baseMouthSize;
        private Image _accessoryImage;
        private RectTransform _accessoryRect;
        private float _bodySize = 48f;

        private bool _isAlive = true;
        private float _breathPhase;
        private float _nextBlinkTime;
        private float _blinkElapsed = -1f;
        private int _pendingBlinks;
        private bool _initialized;

        private const float BlinkCloseDuration = 0.055f;
        private const float BlinkHoldDuration = 0.025f;
        private const float BlinkOpenDuration = 0.075f;

        /// <summary>
        /// Upgrades an existing UI creature portrait hierarchy cleanly without disturbing serialized bindings.
        /// </summary>
        public void Initialize(
            Image bodyImage,
            Image[] pupilImages,
            int seedIndex,
            string creatureId = null,
            Color bodyColor = default)
        {
            if (bodyImage == null)
            {
                return;
            }

            _bodyRect = bodyImage.rectTransform;
            if (!_initialized)
            {
                _baseBodyScale = _bodyRect.localScale;
                if (_baseBodyScale.sqrMagnitude < 0.001f)
                {
                    _baseBodyScale = Vector3.one;
                }

                _breathPhase = seedIndex * 1.47f;
                ScheduleNextBlink(Random.Range(0.6f, 3.4f));
                UpgradeVisuals(bodyImage, pupilImages);
                _initialized = true;
            }

            if (!string.IsNullOrEmpty(creatureId))
            {
                ApplyProfile(creatureId, bodyColor == default ? bodyImage.color : bodyColor);
            }
        }

        public void ApplyProfile(string creatureId, Color bodyColor)
        {
            if (!_initialized)
            {
                return;
            }

            CreatureStyleProfile profile = CreatureArtwork.GetProfile(creatureId, bodyColor);

            // Eye asymmetry / sizing
            if (_eyeScleraRects.Count >= 2 && _eyeBaseScales.Count >= 2)
            {
                _eyeBaseScales[0] = new Vector3(profile.LeftEyeScale, profile.LeftEyeScale, 1f);
                _eyeBaseScales[1] = new Vector3(profile.RightEyeScale, profile.RightEyeScale, 1f);
                SetEyesOpenScale(1f);
            }

            // Pupil size
            for (int i = 0; i < _pupilRects.Count && i < _pupilBaseScales.Count; i++)
            {
                if (_pupilRects[i] != null)
                {
                    _pupilRects[i].localScale = _pupilBaseScales[i] * profile.PupilScale;
                }
            }

            // Chill eyelids (e.g., Mochi)
            for (int i = 0; i < _eyelidObjects.Count; i++)
            {
                if (_eyelidObjects[i] != null)
                {
                    _eyelidObjects[i].SetActive(profile.ChillEyelids);
                    Image lidImg = _eyelidObjects[i].GetComponent<Image>();
                    if (lidImg != null)
                    {
                        lidImg.color = Color.Lerp(bodyColor, Color.black, 0.10f);
                    }
                }
            }

            // Mouth width
            if (_mouthRect != null)
            {
                _mouthRect.sizeDelta = new Vector2(_baseMouthSize.x * profile.MouthWidthScale, _baseMouthSize.y);
            }

            // Head accessory (ears, sprout, bow, fin, etc.)
            if (_accessoryImage != null && _accessoryRect != null)
            {
                Sprite accessorySprite = CreatureArtwork.GetAccessorySprite(profile.Accessory);
                _accessoryImage.sprite = accessorySprite;
                _accessoryImage.color = profile.AccessoryColor;
                _accessoryImage.gameObject.SetActive(accessorySprite != null);

                ConfigureAccessoryLayout(profile.Accessory);
            }
        }

        public void SetAlive(bool alive)
        {
            _isAlive = alive;
            if (!alive && _bodyRect != null)
            {
                _bodyRect.localScale = _baseBodyScale;
                SetEyesOpenScale(1f);
            }
        }

        private void OnEnable()
        {
            if (_initialized)
            {
                ScheduleNextBlink(Random.Range(0.5f, 3.0f));
            }
        }

        private void Update()
        {
            if (!_initialized || !_isAlive || _bodyRect == null || !_bodyRect.gameObject.activeInHierarchy)
            {
                return;
            }

            float wave = Mathf.Sin((Time.unscaledTime * 2.15f) + _breathPhase);
            float stretch = wave * 0.045f;
            _bodyRect.localScale = new Vector3(
                _baseBodyScale.x * (1f - (stretch * 0.42f)),
                _baseBodyScale.y * (1f + stretch),
                _baseBodyScale.z);

            if (_blinkElapsed < 0f)
            {
                if (Time.unscaledTime >= _nextBlinkTime)
                {
                    _blinkElapsed = 0f;
                    _pendingBlinks = Random.value < 0.22f ? 1 : 0;
                }

                return;
            }

            _blinkElapsed += Time.unscaledDeltaTime;
            float openScale = EvaluateBlinkCurve(_blinkElapsed, out bool finished);
            SetEyesOpenScale(openScale);

            if (finished)
            {
                if (_pendingBlinks > 0)
                {
                    _pendingBlinks--;
                    _blinkElapsed = -0.07f;
                    _nextBlinkTime = Time.unscaledTime + 0.08f;
                }
                else
                {
                    _blinkElapsed = -1f;
                    ScheduleNextBlink(Random.Range(2.1f, 5.1f));
                }
            }
        }

        private void UpgradeVisuals(Image bodyImage, Image[] pupilImages)
        {
            bodyImage.sprite = CreatureArtwork.BodySprite;
            bodyImage.type = Image.Type.Simple;
            bodyImage.preserveAspect = true;

            _eyeScleraRects.Clear();
            _eyeBaseScales.Clear();
            _pupilRects.Clear();
            _pupilBaseScales.Clear();
            _pupilObjects.Clear();
            _eyelidObjects.Clear();

            _bodySize = Mathf.Max(24f, bodyImage.rectTransform.rect.width);
            if (bodyImage.rectTransform.sizeDelta.x > 1f)
            {
                _bodySize = bodyImage.rectTransform.sizeDelta.x;
            }

            // Head accessory behind/on top of head
            GameObject accObj = CreateUiFeature(bodyImage.transform, "Accessory", CreatureArtwork.GetAccessorySprite(CreatureAccessoryType.LeafSprout),
                Color.white, new Vector2(0f, 0.48f * _bodySize), new Vector2(0.50f * _bodySize, 0.34f * _bodySize));
            if (accObj != null)
            {
                _accessoryImage = accObj.GetComponent<Image>();
                _accessoryRect = accObj.GetComponent<RectTransform>();
                accObj.SetActive(false);
            }

            if (pupilImages != null)
            {
                foreach (Image pupil in pupilImages)
                {
                    if (pupil == null)
                    {
                        continue;
                    }

                    pupil.sprite = CreatureArtwork.PupilSprite;
                    pupil.preserveAspect = true;
                    _pupilObjects.Add(pupil.gameObject);
                    _pupilRects.Add(pupil.rectTransform);
                    _pupilBaseScales.Add(pupil.rectTransform.localScale);

                    if (pupil.transform.parent is RectTransform eyeRect && eyeRect != _bodyRect)
                    {
                        Image eyeWhite = eyeRect.GetComponent<Image>();
                        if (eyeWhite != null)
                        {
                            eyeWhite.sprite = CreatureArtwork.EyeScleraSprite;
                            eyeWhite.preserveAspect = true;
                        }

                        _eyeScleraRects.Add(eyeRect);
                        _eyeBaseScales.Add(Vector3.one);

                        // Optional half-lidded eyelid overlay for chill creatures
                        GameObject lid = CreateUiFeature(eyeRect, "ChillEyelid", CreatureArtwork.EyelidSprite,
                            Color.white, Vector2.zero, eyeRect.sizeDelta * 1.05f);
                        if (lid != null)
                        {
                            lid.SetActive(false);
                            _eyelidObjects.Add(lid);
                        }
                    }

                    if (pupil.transform.Find("EyeGlint") == null)
                    {
                        GameObject glintObj = new GameObject("EyeGlint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                        glintObj.transform.SetParent(pupil.transform, false);
                        RectTransform gRect = glintObj.GetComponent<RectTransform>();
                        gRect.anchorMin = new Vector2(0.5f, 0.5f);
                        gRect.anchorMax = new Vector2(0.5f, 0.5f);
                        float glintSize = Mathf.Max(3f, pupil.rectTransform.sizeDelta.x * 0.42f);
                        gRect.sizeDelta = new Vector2(glintSize, glintSize);
                        gRect.anchoredPosition = new Vector2(-glintSize * 0.45f, glintSize * 0.55f);
                        Image gImg = glintObj.GetComponent<Image>();
                        gImg.sprite = CreatureArtwork.GlintSprite;
                        gImg.color = new Color(1f, 1f, 1f, 0.95f);
                        gImg.raycastTarget = false;
                    }
                }
            }

            CreateUiFeature(bodyImage.transform, "LeftCheek", CreatureArtwork.CheekSprite,
                new Color(1f, 0.46f, 0.58f, 0.56f),
                new Vector2(-0.25f * _bodySize, -0.05f * _bodySize),
                new Vector2(0.18f * _bodySize, 0.10f * _bodySize));
            CreateUiFeature(bodyImage.transform, "RightCheek", CreatureArtwork.CheekSprite,
                new Color(1f, 0.46f, 0.58f, 0.56f),
                new Vector2(0.25f * _bodySize, -0.05f * _bodySize),
                new Vector2(0.18f * _bodySize, 0.10f * _bodySize));

            GameObject mouthObj = CreateUiFeature(bodyImage.transform, "Smile", CreatureArtwork.MouthSprite,
                new Color(0.07f, 0.05f, 0.14f, 0.85f),
                new Vector2(0f, -0.095f * _bodySize),
                new Vector2(0.22f * _bodySize, 0.11f * _bodySize));
            if (mouthObj != null)
            {
                _mouthRect = mouthObj.GetComponent<RectTransform>();
                _baseMouthSize = _mouthRect.sizeDelta;
            }
        }

        private void ConfigureAccessoryLayout(CreatureAccessoryType type)
        {
            if (_accessoryRect == null)
            {
                return;
            }

            switch (type)
            {
                case CreatureAccessoryType.LeafSprout:
                    _accessoryRect.anchoredPosition = new Vector2(0f, 0.50f * _bodySize);
                    _accessoryRect.sizeDelta = new Vector2(0.42f * _bodySize, 0.30f * _bodySize);
                    break;
                case CreatureAccessoryType.BearEars:
                    _accessoryRect.anchoredPosition = new Vector2(0f, 0.38f * _bodySize);
                    _accessoryRect.sizeDelta = new Vector2(0.92f * _bodySize, 0.34f * _bodySize);
                    _accessoryRect.SetAsFirstSibling();
                    break;
                case CreatureAccessoryType.SunTuft:
                    _accessoryRect.anchoredPosition = new Vector2(0f, 0.49f * _bodySize);
                    _accessoryRect.sizeDelta = new Vector2(0.48f * _bodySize, 0.28f * _bodySize);
                    break;
                case CreatureAccessoryType.SideBow:
                    _accessoryRect.anchoredPosition = new Vector2(0.28f * _bodySize, 0.38f * _bodySize);
                    _accessoryRect.sizeDelta = new Vector2(0.38f * _bodySize, 0.26f * _bodySize);
                    break;
                case CreatureAccessoryType.MochiAntennas:
                    _accessoryRect.anchoredPosition = new Vector2(0f, 0.49f * _bodySize);
                    _accessoryRect.sizeDelta = new Vector2(0.46f * _bodySize, 0.28f * _bodySize);
                    break;
                case CreatureAccessoryType.FinCrest:
                    _accessoryRect.anchoredPosition = new Vector2(-0.02f * _bodySize, 0.49f * _bodySize);
                    _accessoryRect.sizeDelta = new Vector2(0.36f * _bodySize, 0.32f * _bodySize);
                    break;
                case CreatureAccessoryType.BunnyEars:
                    _accessoryRect.anchoredPosition = new Vector2(0f, 0.44f * _bodySize);
                    _accessoryRect.sizeDelta = new Vector2(0.68f * _bodySize, 0.42f * _bodySize);
                    _accessoryRect.SetAsFirstSibling();
                    break;
                case CreatureAccessoryType.BeanStem:
                    _accessoryRect.anchoredPosition = new Vector2(0.04f * _bodySize, 0.50f * _bodySize);
                    _accessoryRect.sizeDelta = new Vector2(0.34f * _bodySize, 0.28f * _bodySize);
                    break;
            }
        }

        private static GameObject CreateUiFeature(
            Transform parent,
            string name,
            Sprite sprite,
            Color color,
            Vector2 anchoredPos,
            Vector2 size)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                return existing.gameObject;
            }

            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;
            Image img = obj.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return obj;
        }

        private void SetEyesOpenScale(float openScale)
        {
            bool pupilsVisible = openScale > 0.25f;
            for (int i = 0; i < _eyeScleraRects.Count; i++)
            {
                if (_eyeScleraRects[i] != null)
                {
                    Vector3 baseScale = i < _eyeBaseScales.Count ? _eyeBaseScales[i] : Vector3.one;
                    _eyeScleraRects[i].localScale = new Vector3(baseScale.x, baseScale.y * openScale, baseScale.z);
                }
            }

            for (int i = 0; i < _pupilObjects.Count; i++)
            {
                if (_pupilObjects[i] != null && _pupilObjects[i].activeSelf != pupilsVisible)
                {
                    _pupilObjects[i].SetActive(pupilsVisible);
                }
            }
        }

        private static float EvaluateBlinkCurve(float elapsed, out bool finished)
        {
            finished = false;
            if (elapsed < BlinkCloseDuration)
            {
                float t = Mathf.Clamp01(elapsed / BlinkCloseDuration);
                return Mathf.Lerp(1f, 0.08f, t * t);
            }

            float holdEnd = BlinkCloseDuration + BlinkHoldDuration;
            if (elapsed < holdEnd)
            {
                return 0.08f;
            }

            float total = holdEnd + BlinkOpenDuration;
            if (elapsed < total)
            {
                float t = Mathf.Clamp01((elapsed - holdEnd) / BlinkOpenDuration);
                return Mathf.Lerp(0.08f, 1f, 1f - ((1f - t) * (1f - t)));
            }

            finished = true;
            return 1f;
        }

        private void ScheduleNextBlink(float delay)
        {
            _nextBlinkTime = Time.unscaledTime + delay;
        }
    }
}
