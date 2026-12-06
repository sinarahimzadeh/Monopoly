using Ropoly.Infrastructure.Content.Players;
using UnityEngine;

namespace Ropoly.Presentation.Players
{
    /// <summary>
    /// Expressive, camera-facing 2D creature portrait living in the 3D board world.
    /// Upgrades placeholder sprites with soft-shaded chibi artwork, contact shadows,
    /// active-turn glow ring, natural blinking, idle glances, and squishy breathing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CreatureTokenView : MonoBehaviour
    {
        private const float BlinkCloseDuration = 0.055f;
        private const float BlinkHoldDuration = 0.025f;
        private const float BlinkOpenDuration = 0.075f;

        [Header("2D portrait visual")]
        [SerializeField]
        private Transform _visualRoot;

        [SerializeField]
        private SpriteRenderer _bodySprite;

        [SerializeField]
        private SpriteRenderer[] _eyeSprites;

        [SerializeField]
        private SpriteRenderer[] _pupilSprites;

        [SerializeField]
        private SpriteRenderer[] _pupilHighlights;

        [SerializeField]
        private SphereCollider _bodyCollider;

        [Header("Breathing")]
        [SerializeField]
        [Range(0f, 0.1f)]
        private float _breathAmount = 0.055f;

        [SerializeField]
        [Range(0.1f, 6f)]
        private float _breathSpeed = 2.15f;

        [SerializeField]
        [Range(0f, 0.08f)]
        private float _breathLift = 0.025f;

        [Header("Directional gaze")]
        [SerializeField]
        [Range(0f, 0.12f)]
        private float _lookDistance = 0.042f;

        [SerializeField]
        [Range(1f, 30f)]
        private float _lookResponsiveness = 16f;

        [SerializeField]
        private string _creatureId;

        [SerializeField]
        private int _playerIndex = -1;

        private Camera _boardCamera;
        private Vector3 _visualRestPosition;
        private Vector3[] _baseEyeRestScales;
        private Vector3[] _eyeRestScales;
        private Vector3[] _basePupilRestScales;
        private Vector3[] _pupilRestPositions;
        private Vector3[] _highlightRestPositions;
        private SpriteRenderer _accessoryRenderer;
        private SpriteRenderer[] _chillEyelidRenderers;
        private Transform _mouthTransform;
        private Vector3 _baseMouthScale = Vector3.one;
        private Vector2 _targetLookDirection;
        private Vector2 _currentLookDirection;
        private Vector2 _idleGlanceDirection;
        private float _animationPhase;

        private bool _visualsUpgraded;
        private bool _isTurnActive;
        private bool _isEliminated;
        private Color _bodyTint = Color.white;

        private float _nextBlinkTime;
        private float _blinkElapsed = -1f;
        private int _pendingBlinks;
        private float _nextGlanceTime;
        private float _glanceReturnTime;

        private Transform _shadowTransform;
        private SpriteRenderer _shadowRenderer;
        private Vector3 _shadowRestScale = Vector3.one;
        private Transform _turnAuraTransform;
        private SpriteRenderer _turnAuraRenderer;
        private Vector3 _turnAuraRestScale = Vector3.one;
        private Transform _turnRingTransform;
        private SpriteRenderer _turnRingRenderer;
        private Vector3 _turnRingRestScale = Vector3.one;

        private SpriteRenderer[] _allRenderers;
        private int[] _initialSortingOrders;

        public string CreatureId => _creatureId;
        public int PlayerIndex => _playerIndex;
        public SphereCollider BodyCollider => _bodyCollider;
        public Transform VisualRoot => _visualRoot;
        public SpriteRenderer BodySprite => _bodySprite;
        public Vector2 TargetLookDirection => _targetLookDirection;

        private void Awake()
        {
            EnsureEnhancedVisuals();
            CacheRestPose();
            _boardCamera = Camera.main;
            ScheduleNextBlink(Random.Range(0.8f, 3.6f));
            ScheduleNextGlance(Random.Range(1.5f, 4.5f));
        }

        private void LateUpdate()
        {
            if (_visualRoot == null)
            {
                return;
            }

            if (_boardCamera == null || !_boardCamera.isActiveAndEnabled)
            {
                _boardCamera = Camera.main;
            }

            if (_boardCamera != null)
            {
                // Sprite artwork lies in local XY. Matching the camera rotation keeps
                // the portrait circular instead of foreshortening it on the 3D board.
                _visualRoot.rotation = _boardCamera.transform.rotation;
            }

            if (_isEliminated)
            {
                _visualRoot.localPosition = _visualRestPosition;
                _visualRoot.localScale = Vector3.one * 0.92f;
                SetTurnGlowVisible(false);
                return;
            }

            // Soft squishy breathing (subtle horizontal widen on exhale, vertical lift on inhale)
            float wave = Mathf.Sin((Time.time * _breathSpeed) + _animationPhase);
            float breath = wave * _breathAmount;
            _visualRoot.localPosition = _visualRestPosition + (Vector3.up * (wave * _breathLift));
            _visualRoot.localScale = new Vector3(
                1f - (breath * 0.38f),
                1f + breath,
                1f);

            // Ground shadow scales subtly opposite to breath lift
            if (_shadowTransform != null)
            {
                float shadowScale = 1f - (wave * 0.055f);
                _shadowTransform.localScale = new Vector3(
                    _shadowRestScale.x * shadowScale,
                    _shadowRestScale.y * shadowScale,
                    _shadowRestScale.z);
            }

            // Active turn radial aura + luminous rim glow on the tile floor (kept subtle/transparent)
            bool showRing = _isTurnActive && !_isEliminated;
            SetTurnGlowVisible(showRing);
            if (showRing)
            {
                float pulse = 0.5f + (0.5f * Mathf.Sin(Time.time * 3.0f));
                if (_turnAuraTransform != null && _turnAuraRenderer != null)
                {
                    float auraScale = Mathf.Lerp(0.84f, 0.96f, pulse);
                    _turnAuraTransform.localScale = _turnAuraRestScale * auraScale;
                    Color auraColor = Color.Lerp(_bodyTint, Color.white, 0.16f);
                    auraColor.a = Mathf.Lerp(0.12f, 0.22f, pulse);
                    _turnAuraRenderer.color = auraColor;
                }

                if (_turnRingTransform != null && _turnRingRenderer != null)
                {
                    float ringScale = Mathf.Lerp(0.90f, 0.98f, pulse);
                    _turnRingTransform.localScale = _turnRingRestScale * ringScale;
                    Color ringColor = Color.Lerp(_bodyTint, Color.white, 0.28f);
                    ringColor.a = Mathf.Lerp(0.22f, 0.36f, pulse);
                    _turnRingRenderer.color = ringColor;
                }
            }

            // Update idle eye glances when not actively traveling
            UpdateIdleGlance();
            Vector2 desiredLook = _targetLookDirection.sqrMagnitude > 0.01f
                ? _targetLookDirection
                : _idleGlanceDirection;

            float lookBlend = 1f - Mathf.Exp(-_lookResponsiveness * Time.deltaTime);
            _currentLookDirection = Vector2.Lerp(_currentLookDirection, desiredLook, lookBlend);
            Vector3 lookOffset = new Vector3(
                _currentLookDirection.x,
                _currentLookDirection.y,
                0f) * _lookDistance;
            ApplyLookOffset(_pupilSprites, _pupilRestPositions, lookOffset);
            ApplyLookOffset(_pupilHighlights, _highlightRestPositions, lookOffset);

            // Update organic eyelid blink
            UpdateBlinkAnimation();
        }

        public void LookTowards(Vector3 worldMovement)
        {
            if (_boardCamera == null || !_boardCamera.isActiveAndEnabled)
            {
                _boardCamera = Camera.main;
            }

            Vector2 direction = GetCardinalLookDirection(worldMovement, _boardCamera);
            if (direction != Vector2.zero)
            {
                _targetLookDirection = direction;
                _idleGlanceDirection = Vector2.zero;
                _nextGlanceTime = Time.time + Random.Range(2.4f, 5.2f);
            }
        }

        public static Vector2 GetCardinalLookDirection(
            Vector3 worldMovement,
            Camera boardCamera)
        {
            worldMovement.y = 0f;
            if (worldMovement.sqrMagnitude <= 0.000001f)
            {
                return Vector2.zero;
            }

            Vector2 screenMovement = boardCamera == null
                ? new Vector2(worldMovement.x, worldMovement.z)
                : new Vector2(
                    Vector3.Dot(worldMovement, boardCamera.transform.right),
                    Vector3.Dot(worldMovement, boardCamera.transform.up));

            return Mathf.Abs(screenMovement.x) >= Mathf.Abs(screenMovement.y)
                ? new Vector2(Mathf.Sign(screenMovement.x), 0f)
                : new Vector2(0f, Mathf.Sign(screenMovement.y));
        }

        public void Configure(CreatureDefinition definition, int playerIndex)
        {
            if (definition == null)
            {
                throw new System.ArgumentNullException(nameof(definition));
            }

            EnsureEnhancedVisuals();

            _creatureId = definition.CreatureId;
            _playerIndex = playerIndex;
            _animationPhase = playerIndex * 1.73f;
            _bodyTint = definition.BodyColor;

            SetColor(_bodySprite, definition.BodyColor);
            SetColor(_eyeSprites, definition.EyeColor);
            SetColor(_pupilSprites, definition.PupilColor);

            CacheRestPose();
            ApplyStyleProfile(CreatureArtwork.GetProfile(definition.CreatureId, definition.BodyColor), definition.BodyColor);
            RefreshRendererCache();
            ScheduleNextBlink(Random.Range(0.5f, 3.0f) + (playerIndex * 0.45f));
            ScheduleNextGlance(Random.Range(1.4f, 4.0f) + (playerIndex * 0.35f));
            gameObject.name = $"Player {playerIndex + 1} - {definition.DisplayName}";
        }

        /// <summary>
        /// Shows a soft pulsing halo ring beneath the token when it is this player's turn.
        /// </summary>
        public void SetTurnActive(bool isActive)
        {
            _isTurnActive = isActive;
            if (!isActive)
            {
                _targetLookDirection = Vector2.zero;
            }
        }

        private void SetTurnGlowVisible(bool visible)
        {
            if (_turnAuraRenderer != null && _turnAuraRenderer.enabled != visible)
            {
                _turnAuraRenderer.enabled = visible;
            }

            if (_turnRingRenderer != null && _turnRingRenderer.enabled != visible)
            {
                _turnRingRenderer.enabled = visible;
            }
        }

        /// <summary>
        /// Visually dims the token if the player has been eliminated.
        /// </summary>
        public void SetEliminated(bool eliminated)
        {
            _isEliminated = eliminated;
            Color c = _bodyTint;
            c.a = eliminated ? 0.4f : 1f;
            SetColor(_bodySprite, c);
        }

        public void SetStackOrder(int rank)
        {
            if (_allRenderers == null)
            {
                RefreshRendererCache();
            }

            int orderOffset = Mathf.Max(0, rank) * 10;
            for (int i = 0; i < _allRenderers.Length; i++)
            {
                if (_allRenderers[i] != null)
                {
                    _allRenderers[i].sortingOrder = _initialSortingOrders[i] + orderOffset;
                }
            }
        }

        private void EnsureEnhancedVisuals()
        {
            if (_visualsUpgraded || _visualRoot == null)
            {
                return;
            }

            // Upgrade existing 7 SpriteRenderers preserving exact world sizing
            ReplaceSpritePreservingSize(_bodySprite, CreatureArtwork.BodySprite, scaleMultiplier: 1.08f);

            if (_eyeSprites != null)
            {
                for (int i = 0; i < _eyeSprites.Length; i++)
                {
                    ReplaceSpritePreservingSize(_eyeSprites[i], CreatureArtwork.EyeScleraSprite);
                }
            }

            if (_pupilSprites != null)
            {
                for (int i = 0; i < _pupilSprites.Length; i++)
                {
                    ReplaceSpritePreservingSize(_pupilSprites[i], CreatureArtwork.PupilSprite, scaleMultiplier: 1.08f);
                }
            }

            if (_pupilHighlights != null)
            {
                for (int i = 0; i < _pupilHighlights.Length; i++)
                {
                    ReplaceSpritePreservingSize(_pupilHighlights[i], CreatureArtwork.GlintSprite, scaleMultiplier: 1.35f);
                }
            }

            // Add soft contact shadow on the board floor
            GameObject shadowObj = new GameObject("Contact Shadow");
            shadowObj.transform.SetParent(transform, false);
            shadowObj.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            shadowObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadowObj.transform.localScale = new Vector3(0.84f, 0.62f, 1f);
            _shadowRenderer = shadowObj.AddComponent<SpriteRenderer>();
            _shadowRenderer.sprite = CreatureArtwork.ShadowSprite;
            _shadowRenderer.sortingOrder = -3;
            _shadowTransform = shadowObj.transform;
            _shadowRestScale = shadowObj.transform.localScale;

            // Add soft wide radial spotlight aura + luminous ring on the board floor
            GameObject auraObj = new GameObject("Active Turn Aura");
            auraObj.transform.SetParent(transform, false);
            auraObj.transform.localPosition = new Vector3(0f, 0.032f, 0f);
            auraObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            auraObj.transform.localScale = new Vector3(1.56f, 1.56f, 1f);
            _turnAuraRenderer = auraObj.AddComponent<SpriteRenderer>();
            _turnAuraRenderer.sprite = CreatureArtwork.TurnAuraSprite;
            _turnAuraRenderer.sortingOrder = -2;
            _turnAuraRenderer.enabled = false;
            _turnAuraTransform = auraObj.transform;
            _turnAuraRestScale = auraObj.transform.localScale;

            // Add active-turn glowing ring on the board floor
            GameObject ringObj = new GameObject("Active Turn Ring");
            ringObj.transform.SetParent(transform, false);
            ringObj.transform.localPosition = new Vector3(0f, 0.042f, 0f);
            ringObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ringObj.transform.localScale = new Vector3(1.24f, 1.24f, 1f);
            _turnRingRenderer = ringObj.AddComponent<SpriteRenderer>();
            _turnRingRenderer.sprite = CreatureArtwork.TurnRingSprite;
            _turnRingRenderer.sortingOrder = -1;
            _turnRingRenderer.enabled = false;
            _turnRingTransform = ringObj.transform;
            _turnRingRestScale = ringObj.transform.localScale;

            // Add rosy cheeks and cute smile to _visualRoot
            CreateFeatureSprite(_visualRoot, "Left Cheek", CreatureArtwork.CheekSprite,
                new Color(1f, 0.45f, 0.58f, 0.56f),
                new Vector3(-0.22f, -0.055f, 0f),
                new Vector3(0.15f, 0.085f, 1f),
                sortingOrder: 1);
            CreateFeatureSprite(_visualRoot, "Right Cheek", CreatureArtwork.CheekSprite,
                new Color(1f, 0.45f, 0.58f, 0.56f),
                new Vector3(0.22f, -0.055f, 0f),
                new Vector3(0.15f, 0.085f, 1f),
                sortingOrder: 1);
            CreateFeatureSprite(_visualRoot, "Smile", CreatureArtwork.MouthSprite,
                new Color(0.07f, 0.05f, 0.14f, 0.85f),
                new Vector3(0f, -0.085f, 0f),
                new Vector3(0.17f, 0.085f, 1f),
                sortingOrder: 2);
            Transform smileT = _visualRoot.Find("Smile");
            if (smileT != null)
            {
                _mouthTransform = smileT;
                _baseMouthScale = smileT.localScale;
            }

            // Head accessory & optional chill eyelids (per creature)
            GameObject accObj = new GameObject("Accessory");
            accObj.transform.SetParent(_visualRoot, false);
            _accessoryRenderer = accObj.AddComponent<SpriteRenderer>();
            _accessoryRenderer.sortingOrder = -1;
            accObj.SetActive(false);

            if (_eyeSprites != null)
            {
                _chillEyelidRenderers = new SpriteRenderer[_eyeSprites.Length];
                for (int i = 0; i < _eyeSprites.Length; i++)
                {
                    if (_eyeSprites[i] == null)
                    {
                        continue;
                    }

                    GameObject lidObj = new GameObject("ChillEyelid");
                    lidObj.transform.SetParent(_eyeSprites[i].transform, false);
                    lidObj.transform.localPosition = Vector3.zero;
                    lidObj.transform.localScale = Vector3.one * 1.05f;
                    SpriteRenderer lidSr = lidObj.AddComponent<SpriteRenderer>();
                    lidSr.sprite = CreatureArtwork.EyelidSprite;
                    lidSr.sortingOrder = 3;
                    lidObj.SetActive(false);
                    _chillEyelidRenderers[i] = lidSr;
                }
            }

            _visualsUpgraded = true;
            RefreshRendererCache();
        }

        private void ApplyStyleProfile(CreatureStyleProfile profile, Color bodyColor)
        {
            if (_eyeSprites != null && _baseEyeRestScales != null && _baseEyeRestScales.Length >= 2)
            {
                _eyeRestScales[0] = _baseEyeRestScales[0] * profile.LeftEyeScale;
                _eyeRestScales[1] = _baseEyeRestScales[1] * profile.RightEyeScale;
                ApplyBlinkScale(1f);
            }

            if (_pupilSprites != null && _basePupilRestScales != null)
            {
                int count = Mathf.Min(_pupilSprites.Length, _basePupilRestScales.Length);
                for (int i = 0; i < count; i++)
                {
                    if (_pupilSprites[i] != null)
                    {
                        _pupilSprites[i].transform.localScale = _basePupilRestScales[i] * profile.PupilScale;
                    }
                }
            }

            if (_chillEyelidRenderers != null)
            {
                Color lidColor = Color.Lerp(bodyColor, Color.black, 0.10f);
                for (int i = 0; i < _chillEyelidRenderers.Length; i++)
                {
                    if (_chillEyelidRenderers[i] != null)
                    {
                        _chillEyelidRenderers[i].color = lidColor;
                        _chillEyelidRenderers[i].gameObject.SetActive(profile.ChillEyelids);
                    }
                }
            }

            if (_mouthTransform != null)
            {
                _mouthTransform.localScale = new Vector3(
                    _baseMouthScale.x * profile.MouthWidthScale,
                    _baseMouthScale.y,
                    _baseMouthScale.z);
            }

            if (_accessoryRenderer != null)
            {
                Sprite accSprite = CreatureArtwork.GetAccessorySprite(profile.Accessory);
                _accessoryRenderer.sprite = accSprite;
                _accessoryRenderer.color = profile.AccessoryColor;
                _accessoryRenderer.gameObject.SetActive(accSprite != null);

                Transform accT = _accessoryRenderer.transform;
                _accessoryRenderer.sortingOrder = profile.Accessory is CreatureAccessoryType.BearEars or CreatureAccessoryType.BunnyEars ? -1 : 1;
                switch (profile.Accessory)
                {
                    case CreatureAccessoryType.LeafSprout:
                        accT.localPosition = new Vector3(0f, 0.42f, 0f);
                        accT.localScale = new Vector3(0.34f, 0.25f, 1f);
                        break;
                    case CreatureAccessoryType.BearEars:
                        accT.localPosition = new Vector3(0f, 0.31f, 0f);
                        accT.localScale = new Vector3(0.76f, 0.28f, 1f);
                        break;
                    case CreatureAccessoryType.SunTuft:
                        accT.localPosition = new Vector3(0f, 0.41f, 0f);
                        accT.localScale = new Vector3(0.39f, 0.23f, 1f);
                        break;
                    case CreatureAccessoryType.SideBow:
                        accT.localPosition = new Vector3(0.24f, 0.32f, 0f);
                        accT.localScale = new Vector3(0.32f, 0.22f, 1f);
                        break;
                    case CreatureAccessoryType.MochiAntennas:
                        accT.localPosition = new Vector3(0f, 0.41f, 0f);
                        accT.localScale = new Vector3(0.38f, 0.23f, 1f);
                        break;
                    case CreatureAccessoryType.FinCrest:
                        accT.localPosition = new Vector3(-0.02f, 0.41f, 0f);
                        accT.localScale = new Vector3(0.30f, 0.26f, 1f);
                        break;
                    case CreatureAccessoryType.BunnyEars:
                        accT.localPosition = new Vector3(0f, 0.37f, 0f);
                        accT.localScale = new Vector3(0.56f, 0.35f, 1f);
                        break;
                    case CreatureAccessoryType.BeanStem:
                        accT.localPosition = new Vector3(0.03f, 0.41f, 0f);
                        accT.localScale = new Vector3(0.28f, 0.23f, 1f);
                        break;
                }
            }
        }

        private void RefreshRendererCache()
        {
            _allRenderers = GetComponentsInChildren<SpriteRenderer>(true);
            _initialSortingOrders = new int[_allRenderers.Length];
            for (int i = 0; i < _allRenderers.Length; i++)
            {
                _initialSortingOrders[i] = _allRenderers[i].sortingOrder;
            }
        }

        private static void ReplaceSpritePreservingSize(
            SpriteRenderer renderer,
            Sprite newSprite,
            float scaleMultiplier = 1f)
        {
            if (renderer == null || newSprite == null)
            {
                return;
            }

            Vector2 oldBounds = renderer.sprite != null ? (Vector2)renderer.sprite.bounds.size : Vector2.one;
            Vector3 oldScale = renderer.transform.localScale;
            Vector2 targetWorldSize = new Vector2(
                oldBounds.x * oldScale.x * scaleMultiplier,
                oldBounds.y * oldScale.y * scaleMultiplier);

            renderer.sprite = newSprite;
            Vector2 newBounds = newSprite.bounds.size;
            renderer.transform.localScale = new Vector3(
                newBounds.x > 0.0001f ? targetWorldSize.x / newBounds.x : oldScale.x,
                newBounds.y > 0.0001f ? targetWorldSize.y / newBounds.y : oldScale.y,
                oldScale.z);
        }

        private static void CreateFeatureSprite(
            Transform parent,
            string name,
            Sprite sprite,
            Color color,
            Vector3 localPosition,
            Vector3 localScale,
            int sortingOrder)
        {
            if (parent.Find(name) != null)
            {
                return;
            }

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
        }

        private void UpdateBlinkAnimation()
        {
            if (_blinkElapsed < 0f)
            {
                if (Time.time >= _nextBlinkTime)
                {
                    _blinkElapsed = 0f;
                    _pendingBlinks = Random.value < 0.24f ? 1 : 0;
                }

                return;
            }

            _blinkElapsed += Time.deltaTime;
            float openScale = EvaluateBlinkCurve(_blinkElapsed, out bool finished);
            ApplyBlinkScale(openScale);

            if (finished)
            {
                if (_pendingBlinks > 0)
                {
                    _pendingBlinks--;
                    _blinkElapsed = -0.07f;
                    _nextBlinkTime = Time.time + 0.08f;
                }
                else
                {
                    _blinkElapsed = -1f;
                    ScheduleNextBlink(Random.Range(2.1f, 5.1f));
                }
            }
        }

        private void ApplyBlinkScale(float openScale)
        {
            if (_eyeSprites != null && _eyeRestScales != null)
            {
                int count = Mathf.Min(_eyeSprites.Length, _eyeRestScales.Length);
                for (int i = 0; i < count; i++)
                {
                    if (_eyeSprites[i] != null)
                    {
                        _eyeSprites[i].transform.localScale = new Vector3(
                            _eyeRestScales[i].x,
                            _eyeRestScales[i].y * openScale,
                            _eyeRestScales[i].z);
                    }
                }
            }

            bool showPupils = openScale > 0.25f;
            SetRenderersEnabled(_pupilSprites, showPupils);
            SetRenderersEnabled(_pupilHighlights, showPupils);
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

        private void UpdateIdleGlance()
        {
            if (_targetLookDirection.sqrMagnitude > 0.01f)
            {
                return;
            }

            if (_idleGlanceDirection.sqrMagnitude > 0.01f && Time.time >= _glanceReturnTime)
            {
                _idleGlanceDirection = Vector2.zero;
                ScheduleNextGlance(Random.Range(2.2f, 5.4f));
            }
            else if (_idleGlanceDirection.sqrMagnitude <= 0.01f && Time.time >= _nextGlanceTime)
            {
                float pick = Random.value;
                _idleGlanceDirection = pick < 0.38f
                    ? new Vector2(-0.65f, 0.1f)
                    : pick < 0.76f
                        ? new Vector2(0.65f, 0.1f)
                        : new Vector2(0f, 0.55f);
                _glanceReturnTime = Time.time + Random.Range(0.75f, 1.45f);
            }
        }

        private void ScheduleNextBlink(float delay)
        {
            _nextBlinkTime = Time.time + delay;
        }

        private void ScheduleNextGlance(float delay)
        {
            _nextGlanceTime = Time.time + delay;
        }

        private void CacheRestPose()
        {
            if (_visualRoot == null)
            {
                return;
            }

            _visualRestPosition = _visualRoot.localPosition;
            _visualRoot.localScale = Vector3.one;
            if (_baseEyeRestScales == null)
            {
                _baseEyeRestScales = CacheLocalScales(_eyeSprites);
                _basePupilRestScales = CacheLocalScales(_pupilSprites);
            }
            _eyeRestScales = CacheLocalScales(_eyeSprites);
            _pupilRestPositions = CacheLocalPositions(_pupilSprites);
            _highlightRestPositions = CacheLocalPositions(_pupilHighlights);
        }

        private static Vector3[] CacheLocalScales(SpriteRenderer[] renderers)
        {
            if (renderers == null)
            {
                return System.Array.Empty<Vector3>();
            }

            Vector3[] scales = new Vector3[renderers.Length];
            for (int index = 0; index < renderers.Length; index++)
            {
                scales[index] = renderers[index] != null
                    ? renderers[index].transform.localScale
                    : Vector3.one;
            }

            return scales;
        }

        private static Vector3[] CacheLocalPositions(SpriteRenderer[] renderers)
        {
            if (renderers == null)
            {
                return System.Array.Empty<Vector3>();
            }

            Vector3[] positions = new Vector3[renderers.Length];
            for (int index = 0; index < renderers.Length; index++)
            {
                if (renderers[index] != null)
                {
                    positions[index] = renderers[index].transform.localPosition;
                }
            }

            return positions;
        }

        private static void ApplyLookOffset(
            SpriteRenderer[] renderers,
            Vector3[] restPositions,
            Vector3 offset)
        {
            if (renderers == null || restPositions == null)
            {
                return;
            }

            int count = Mathf.Min(renderers.Length, restPositions.Length);
            for (int index = 0; index < count; index++)
            {
                if (renderers[index] != null)
                {
                    renderers[index].transform.localPosition = restPositions[index] + offset;
                }
            }
        }

        private static void SetRenderersEnabled(SpriteRenderer[] renderers, bool enabled)
        {
            if (renderers == null)
            {
                return;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && renderers[i].enabled != enabled)
                {
                    renderers[i].enabled = enabled;
                }
            }
        }

        private static void SetColor(SpriteRenderer renderer, Color color)
        {
            if (renderer != null)
            {
                renderer.color = color;
            }
        }

        private static void SetColor(SpriteRenderer[] renderers, Color color)
        {
            if (renderers == null)
            {
                return;
            }

            foreach (SpriteRenderer renderer in renderers)
            {
                SetColor(renderer, color);
            }
        }
    }
}
