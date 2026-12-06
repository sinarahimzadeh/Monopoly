using UnityEngine;

namespace Ropoly.Presentation.Players
{
    public enum CreatureAccessoryType
    {
        None,
        LeafSprout,
        BearEars,
        SunTuft,
        SideBow,
        MochiAntennas,
        FinCrest,
        BunnyEars,
        BeanStem,
    }

    public readonly struct CreatureStyleProfile
    {
        public readonly CreatureAccessoryType Accessory;
        public readonly Color AccessoryColor;
        public readonly float LeftEyeScale;
        public readonly float RightEyeScale;
        public readonly float PupilScale;
        public readonly float MouthWidthScale;
        public readonly bool ChillEyelids;

        public CreatureStyleProfile(
            CreatureAccessoryType accessory,
            Color accessoryColor,
            float leftEyeScale = 1f,
            float rightEyeScale = 1f,
            float pupilScale = 1f,
            float mouthWidthScale = 1f,
            bool chillEyelids = false)
        {
            Accessory = accessory;
            AccessoryColor = accessoryColor;
            LeftEyeScale = leftEyeScale;
            RightEyeScale = rightEyeScale;
            PupilScale = pupilScale;
            MouthWidthScale = mouthWidthScale;
            ChillEyelids = chillEyelids;
        }
    }

    /// <summary>
    /// Procedurally generates and caches crisp, soft-shaded 2D sprites and per-creature
    /// personality profiles so every creature looks expressive and distinct.
    /// </summary>
    public static class CreatureArtwork
    {
        private static Sprite _bodySprite;
        private static Sprite _shadowSprite;
        private static Sprite _turnRingSprite;
        private static Sprite _turnAuraSprite;
        private static Sprite _eyeScleraSprite;
        private static Sprite _pupilSprite;
        private static Sprite _glintSprite;
        private static Sprite _cheekSprite;
        private static Sprite _mouthSprite;
        private static Sprite _eyelidSprite;

        private static Sprite _leafSproutSprite;
        private static Sprite _bearEarsSprite;
        private static Sprite _sunTuftSprite;
        private static Sprite _sideBowSprite;
        private static Sprite _mochiAntennasSprite;
        private static Sprite _finCrestSprite;
        private static Sprite _bunnyEarsSprite;
        private static Sprite _beanStemSprite;

        public static Sprite BodySprite => _bodySprite ??= CreateBodySprite(128);
        public static Sprite ShadowSprite => _shadowSprite ??= CreateShadowSprite(128, 64);
        public static Sprite TurnRingSprite => _turnRingSprite ??= CreateTurnRingSprite(128);
        public static Sprite TurnAuraSprite => _turnAuraSprite ??= CreateTurnAuraSprite(128);
        public static Sprite EyeScleraSprite => _eyeScleraSprite ??= CreateEyeScleraSprite(64);
        public static Sprite PupilSprite => _pupilSprite ??= CreatePupilSprite(64);
        public static Sprite GlintSprite => _glintSprite ??= CreateDiscSprite(32, "CreatureGlint");
        public static Sprite CheekSprite => _cheekSprite ??= CreateCheekSprite(64, 32);
        public static Sprite MouthSprite => _mouthSprite ??= CreateSmileSprite(64, 32);
        public static Sprite EyelidSprite => _eyelidSprite ??= CreateEyelidSprite(64, 32);

        public static CreatureStyleProfile GetProfile(string creatureId, Color bodyColor)
        {
            string id = (creatureId ?? string.Empty).Trim().ToLowerInvariant();
            return id switch
            {
                "pip" => new CreatureStyleProfile(
                    CreatureAccessoryType.LeafSprout,
                    new Color(0.28f, 0.85f, 0.36f, 1f),
                    pupilScale: 1.04f,
                    mouthWidthScale: 1.12f),
                "bubu" => new CreatureStyleProfile(
                    CreatureAccessoryType.BearEars,
                    Color.Lerp(bodyColor, Color.black, 0.14f),
                    leftEyeScale: 1.05f,
                    rightEyeScale: 1.05f,
                    pupilScale: 1.12f,
                    mouthWidthScale: 0.84f),
                "sunny" => new CreatureStyleProfile(
                    CreatureAccessoryType.SunTuft,
                    new Color(1f, 0.78f, 0.18f, 1f),
                    leftEyeScale: 0.96f,
                    rightEyeScale: 0.96f,
                    pupilScale: 1.0f,
                    mouthWidthScale: 1.20f),
                "peach" => new CreatureStyleProfile(
                    CreatureAccessoryType.SideBow,
                    new Color(1f, 0.92f, 0.96f, 1f),
                    leftEyeScale: 1.02f,
                    rightEyeScale: 1.02f,
                    pupilScale: 1.08f,
                    mouthWidthScale: 0.92f),
                "mochi" => new CreatureStyleProfile(
                    CreatureAccessoryType.MochiAntennas,
                    Color.Lerp(bodyColor, Color.white, 0.25f),
                    leftEyeScale: 1.0f,
                    rightEyeScale: 1.0f,
                    pupilScale: 0.96f,
                    mouthWidthScale: 0.82f,
                    chillEyelids: true),
                "nibi" => new CreatureStyleProfile(
                    CreatureAccessoryType.FinCrest,
                    Color.Lerp(bodyColor, new Color(0.08f, 0.95f, 0.85f), 0.35f),
                    leftEyeScale: 0.96f,
                    rightEyeScale: 0.96f,
                    pupilScale: 0.92f,
                    mouthWidthScale: 1.05f),
                "poppy" => new CreatureStyleProfile(
                    CreatureAccessoryType.BunnyEars,
                    Color.Lerp(bodyColor, Color.white, 0.15f),
                    leftEyeScale: 1.06f,
                    rightEyeScale: 1.06f,
                    pupilScale: 1.14f,
                    mouthWidthScale: 1.0f),
                "bean" => new CreatureStyleProfile(
                    CreatureAccessoryType.BeanStem,
                    new Color(0.45f, 0.78f, 0.24f, 1f),
                    leftEyeScale: 1.10f,
                    rightEyeScale: 0.88f,
                    pupilScale: 0.96f,
                    mouthWidthScale: 1.10f),
                _ => new CreatureStyleProfile(CreatureAccessoryType.None, bodyColor),
            };
        }

        public static Sprite GetAccessorySprite(CreatureAccessoryType type)
        {
            return type switch
            {
                CreatureAccessoryType.LeafSprout => _leafSproutSprite ??= CreateLeafSproutSprite(64, 48),
                CreatureAccessoryType.BearEars => _bearEarsSprite ??= CreateBearEarsSprite(96, 40),
                CreatureAccessoryType.SunTuft => _sunTuftSprite ??= CreateSunTuftSprite(72, 40),
                CreatureAccessoryType.SideBow => _sideBowSprite ??= CreateSideBowSprite(56, 40),
                CreatureAccessoryType.MochiAntennas => _mochiAntennasSprite ??= CreateMochiAntennasSprite(72, 40),
                CreatureAccessoryType.FinCrest => _finCrestSprite ??= CreateFinCrestSprite(56, 48),
                CreatureAccessoryType.BunnyEars => _bunnyEarsSprite ??= CreateBunnyEarsSprite(88, 56),
                CreatureAccessoryType.BeanStem => _beanStemSprite ??= CreateBeanStemSprite(56, 48),
                _ => null,
            };
        }

        private static Sprite CreateBodySprite(int size)
        {
            Texture2D tex = NewTexture(size, size, "CreatureBody3D");
            Color[] pixels = new Color[size * size];
            float inv = 1f / size;

            for (int y = 0; y < size; y++)
            {
                float ny = ((y + 0.5f) * inv - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x + 0.5f) * inv - 0.5f) * 2f;

                    float cheekWiden = 1f + Mathf.Clamp(-ny, -0.35f, 0.6f) * 0.08f;
                    float sx = Mathf.Abs(nx) / cheekWiden;
                    float sy = Mathf.Abs(ny);

                    float r = Mathf.Pow(Mathf.Pow(sx, 2.35f) + Mathf.Pow(sy, 2.35f), 1f / 2.35f);
                    float edge = 0.90f;
                    float alpha = Mathf.Clamp01((edge - r) * (size * 0.24f));
                    if (alpha <= 0.001f)
                    {
                        pixels[(y * size) + x] = Color.clear;
                        continue;
                    }

                    float nz = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Min(0.98f, (r / edge) * (r / edge))));
                    Vector3 normal = new Vector3(nx * 0.85f, ny * 0.85f, nz).normalized;
                    Vector3 lightDir = new Vector3(-0.38f, 0.56f, 0.73f).normalized;
                    float ndotl = Mathf.Clamp01(Vector3.Dot(normal, lightDir));

                    float shade = Mathf.Lerp(0.76f, 1.0f, Mathf.Pow(ndotl, 0.72f));
                    float rim = Mathf.Pow(1f - nz, 2.4f);
                    shade += rim * 0.06f * Mathf.Clamp01(-ny * 0.5f + 0.5f);

                    float outlineT = Mathf.Clamp01((r - (edge - 0.055f)) / 0.045f);
                    shade *= Mathf.Lerp(1f, 0.66f, outlineT);

                    float gx = (nx + 0.25f) * 1.45f;
                    float gy = (ny - 0.36f) * 2.15f;
                    float glossDist = Mathf.Sqrt((gx * gx) + (gy * gy));
                    float gloss = Mathf.SmoothStep(0.45f, 0.0f, glossDist) * 0.24f;

                    float lum = Mathf.Clamp01(shade);
                    Color baseCol = new Color(lum, lum, lum, alpha);
                    pixels[(y * size) + x] = Color.Lerp(baseCol, new Color(1f, 1f, 1f, alpha), gloss);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateShadowSprite(int w, int h)
        {
            Texture2D tex = NewTexture(w, h, "CreatureShadow");
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = ((y + 0.5f) / h - 0.5f) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float nx = ((x + 0.5f) / w - 0.5f) * 2f;
                    float d = Mathf.Sqrt((nx * nx) + (ny * ny));
                    float a = Mathf.SmoothStep(1f, 0f, d);
                    pixels[(y * w) + x] = new Color(0.03f, 0.02f, 0.08f, a * a * 0.44f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), w);
        }

        private static Sprite CreateTurnRingSprite(int size)
        {
            Texture2D tex = NewTexture(size, size, "CreatureTurnRing");
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = ((y + 0.5f) / size - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x + 0.5f) / size - 0.5f) * 2f;
                    float d = Mathf.Sqrt((nx * nx) + (ny * ny));
                    float crispRim = Mathf.Exp(-Mathf.Pow((d - 0.74f) / 0.052f, 2f));
                    float softHalo = d >= 0.70f
                        ? Mathf.Exp(-Mathf.Pow((d - 0.74f) / 0.14f, 2f)) * 0.42f
                        : Mathf.Exp(-Mathf.Pow((d - 0.74f) / 0.10f, 2f)) * 0.22f;
                    float edgeFade = Mathf.SmoothStep(1.0f, 0.88f, d);
                    float a = Mathf.Clamp01((crispRim + softHalo) * edgeFade);
                    pixels[(y * size) + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateTurnAuraSprite(int size)
        {
            Texture2D tex = NewTexture(size, size, "CreatureTurnAura");
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = ((y + 0.5f) / size - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x + 0.5f) / size - 0.5f) * 2f;
                    float d = Mathf.Clamp01(Mathf.Sqrt((nx * nx) + (ny * ny)));
                    float core = Mathf.SmoothStep(0.98f, 0.18f, d);
                    float falloff = Mathf.Pow(core, 1.75f) * 0.85f;
                    pixels[(y * size) + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(falloff));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateEyeScleraSprite(int size)
        {
            Texture2D tex = NewTexture(size, size, "CreatureEyeSclera");
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = ((y + 0.5f) / size - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x + 0.5f) / size - 0.5f) * 2f;
                    float d = Mathf.Sqrt((nx * nx) + (ny * ny));
                    float alpha = Mathf.Clamp01((0.90f - d) * (size * 0.30f));
                    if (alpha <= 0.001f)
                    {
                        pixels[(y * size) + x] = Color.clear;
                        continue;
                    }

                    float topShade = Mathf.Lerp(1f, 0.91f, Mathf.SmoothStep(0.25f, 0.85f, ny));
                    pixels[(y * size) + x] = new Color(topShade, topShade * 1.005f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreatePupilSprite(int size)
        {
            Texture2D tex = NewTexture(size, size, "CreaturePupil");
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = ((y + 0.5f) / size - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x + 0.5f) / size - 0.5f) * 2f;
                    float d = Mathf.Sqrt((nx * nx) + (ny * ny));
                    float alpha = Mathf.Clamp01((0.90f - d) * (size * 0.30f));
                    pixels[(y * size) + x] = alpha > 0.001f ? new Color(1f, 1f, 1f, alpha) : Color.clear;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateDiscSprite(int size, string name)
        {
            Texture2D tex = NewTexture(size, size, name);
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = ((y + 0.5f) / size - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x + 0.5f) / size - 0.5f) * 2f;
                    float d = Mathf.Sqrt((nx * nx) + (ny * ny));
                    float alpha = Mathf.Clamp01((0.88f - d) * (size * 0.32f));
                    pixels[(y * size) + x] = alpha > 0.001f ? new Color(1f, 1f, 1f, alpha) : Color.clear;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateCheekSprite(int w, int h)
        {
            Texture2D tex = NewTexture(w, h, "CreatureCheek");
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = ((y + 0.5f) / h - 0.5f) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float nx = ((x + 0.5f) / w - 0.5f) * 2f;
                    float d = Mathf.Sqrt((nx * nx) + (ny * ny));
                    float a = Mathf.SmoothStep(0.95f, 0.1f, d) * 0.72f;
                    pixels[(y * w) + x] = new Color(1f, 0.44f, 0.56f, a);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), w);
        }

        private static Sprite CreateSmileSprite(int w, int h)
        {
            Texture2D tex = NewTexture(w, h, "CreatureSmile");
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float py = ((y + 0.5f) / h - 0.5f) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float px = ((x + 0.5f) / w - 0.5f) * 2f;
                    float clampedX = Mathf.Clamp(px, -0.55f, 0.55f);
                    float curveY = (clampedX * clampedX * 1.45f) - 0.36f;
                    float dist = Mathf.Sqrt(((px - clampedX) * (px - clampedX)) + ((py - curveY) * (py - curveY)));
                    float alpha = Mathf.Clamp01((0.18f - dist) * (h * 0.36f));
                    pixels[(y * w) + x] = alpha > 0.001f ? new Color(0.08f, 0.06f, 0.14f, alpha) : Color.clear;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), w);
        }

        private static Sprite CreateEyelidSprite(int w, int h)
        {
            Texture2D tex = NewTexture(w, h, "CreatureEyelid");
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float py = (y + 0.5f) / h; // 0 bottom .. 1 top
                for (int x = 0; x < w; x++)
                {
                    float px = ((x + 0.5f) / w - 0.5f) * 2f;
                    float arch = 0.25f + (0.14f * (px * px));
                    float mask = Mathf.Clamp01((py - arch) * h * 0.45f);
                    pixels[(y * w) + x] = mask > 0.001f ? new Color(0.85f, 0.85f, 0.90f, mask) : Color.clear;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), w);
        }

        private static Sprite CreateLeafSproutSprite(int w, int h)
        {
            Texture2D tex = NewTexture(w, h, "CreatureLeafSprout");
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float py = ((y + 0.5f) / h - 0.5f) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float px = ((x + 0.5f) / w - 0.5f) * 2f;
                    float stem = CapsuleDist(px, py, 0f, -0.85f, 0f, 0.1f, 0.09f);
                    float leftLeaf = RotatedOvalDist(px + 0.34f, py - 0.25f, -0.55f, 0.36f, 0.18f);
                    float rightLeaf = RotatedOvalDist(px - 0.34f, py - 0.28f, 0.55f, 0.36f, 0.18f);
                    float d = Mathf.Min(stem, Mathf.Min(leftLeaf, rightLeaf));
                    pixels[(y * w) + x] = ShadedMask(d, py, h * 0.35f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), w);
        }

        private static Sprite CreateBearEarsSprite(int w, int h)
        {
            Texture2D tex = NewTexture(w, h, "CreatureBearEars");
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float py = ((y + 0.5f) / h - 0.5f) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float px = ((x + 0.5f) / w - 0.5f) * 2f;
                    float dLeft = OvalDist((px + 0.62f) / 0.26f, (py - 0.0f) / 0.68f);
                    float dRight = OvalDist((px - 0.62f) / 0.26f, (py - 0.0f) / 0.68f);
                    float d = Mathf.Min(dLeft, dRight);
                    pixels[(y * w) + x] = ShadedMask(d, py, h * 0.4f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), w);
        }

        private static Sprite CreateSunTuftSprite(int w, int h)
        {
            Texture2D tex = NewTexture(w, h, "CreatureSunTuft");
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float py = ((y + 0.5f) / h - 0.5f) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float px = ((x + 0.5f) / w - 0.5f) * 2f;
                    float center = CapsuleDist(px, py, 0f, -0.5f, 0f, 0.58f, 0.14f);
                    float left = CapsuleDist(px, py, -0.18f, -0.55f, -0.44f, 0.34f, 0.12f);
                    float right = CapsuleDist(px, py, 0.18f, -0.55f, 0.44f, 0.34f, 0.12f);
                    float d = Mathf.Min(center, Mathf.Min(left, right));
                    pixels[(y * w) + x] = ShadedMask(d, py, h * 0.4f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), w);
        }

        private static Sprite CreateSideBowSprite(int w, int h)
        {
            Texture2D tex = NewTexture(w, h, "CreatureSideBow");
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float py = ((y + 0.5f) / h - 0.5f) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float px = ((x + 0.5f) / w - 0.5f) * 2f;
                    float leftWing = RotatedOvalDist(px + 0.40f, py, 0.2f, 0.38f, 0.32f);
                    float rightWing = RotatedOvalDist(px - 0.40f, py, -0.2f, 0.38f, 0.32f);
                    float knot = OvalDist(px / 0.22f, py / 0.25f);
                    float d = Mathf.Min(knot, Mathf.Min(leftWing, rightWing));
                    pixels[(y * w) + x] = ShadedMask(d, py, h * 0.4f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), w);
        }

        private static Sprite CreateMochiAntennasSprite(int w, int h)
        {
            Texture2D tex = NewTexture(w, h, "CreatureMochiAntennas");
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float py = ((y + 0.5f) / h - 0.5f) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float px = ((x + 0.5f) / w - 0.5f) * 2f;
                    float lStem = CapsuleDist(px, py, -0.30f, -0.75f, -0.45f, 0.35f, 0.08f);
                    float rStem = CapsuleDist(px, py, 0.30f, -0.75f, 0.45f, 0.35f, 0.08f);
                    float lBob = OvalDist((px + 0.45f) / 0.16f, (py - 0.42f) / 0.24f);
                    float rBob = OvalDist((px - 0.45f) / 0.16f, (py - 0.42f) / 0.24f);
                    float d = Mathf.Min(Mathf.Min(lStem, rStem), Mathf.Min(lBob, rBob));
                    pixels[(y * w) + x] = ShadedMask(d, py, h * 0.4f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), w);
        }

        private static Sprite CreateFinCrestSprite(int w, int h)
        {
            Texture2D tex = NewTexture(w, h, "CreatureFinCrest");
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float py = ((y + 0.5f) / h - 0.5f) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float px = ((x + 0.5f) / w - 0.5f) * 2f;
                    float mainFin = RotatedOvalDist(px + 0.05f, py - 0.02f, -0.35f, 0.32f, 0.62f);
                    float subFin = RotatedOvalDist(px - 0.26f, py + 0.25f, -0.45f, 0.20f, 0.36f);
                    float d = Mathf.Min(mainFin, subFin);
                    pixels[(y * w) + x] = ShadedMask(d, py, h * 0.4f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), w);
        }

        private static Sprite CreateBunnyEarsSprite(int w, int h)
        {
            Texture2D tex = NewTexture(w, h, "CreatureBunnyEars");
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float py = ((y + 0.5f) / h - 0.5f) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float px = ((x + 0.5f) / w - 0.5f) * 2f;
                    float leftEar = RotatedOvalDist(px + 0.42f, py - 0.02f, 0.20f, 0.20f, 0.72f);
                    float rightEar = RotatedOvalDist(px - 0.42f, py - 0.02f, -0.20f, 0.20f, 0.72f);
                    float d = Mathf.Min(leftEar, rightEar);
                    pixels[(y * w) + x] = ShadedMask(d, py, h * 0.35f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), w);
        }

        private static Sprite CreateBeanStemSprite(int w, int h)
        {
            Texture2D tex = NewTexture(w, h, "CreatureBeanStem");
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float py = ((y + 0.5f) / h - 0.5f) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float px = ((x + 0.5f) / w - 0.5f) * 2f;
                    float stem = CapsuleDist(px, py, 0f, -0.78f, 0.14f, 0.22f, 0.10f);
                    float leaf = RotatedOvalDist(px - 0.22f, py - 0.28f, 0.45f, 0.34f, 0.20f);
                    float d = Mathf.Min(stem, leaf);
                    pixels[(y * w) + x] = ShadedMask(d, py, h * 0.38f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), w);
        }

        private static float CapsuleDist(float px, float py, float ax, float ay, float bx, float by, float r)
        {
            float pax = px - ax;
            float pay = py - ay;
            float bax = bx - ax;
            float bay = by - ay;
            float h = Mathf.Clamp01(((pax * bax) + (pay * bay)) / Mathf.Max(0.0001f, (bax * bax) + (bay * bay)));
            float dx = pax - (bax * h);
            float dy = pay - (bay * h);
            return Mathf.Sqrt((dx * dx) + (dy * dy)) - r;
        }

        private static float OvalDist(float xNorm, float yNorm)
        {
            return Mathf.Sqrt((xNorm * xNorm) + (yNorm * yNorm)) - 1f;
        }

        private static float RotatedOvalDist(float px, float py, float angleRad, float rx, float ry)
        {
            float c = Mathf.Cos(angleRad);
            float s = Mathf.Sin(angleRad);
            float rxCoord = ((px * c) - (py * s)) / rx;
            float ryCoord = ((px * s) + (py * c)) / ry;
            return (Mathf.Sqrt((rxCoord * rxCoord) + (ryCoord * ryCoord)) - 1f) * Mathf.Min(rx, ry);
        }

        private static Color ShadedMask(float signedDist, float py, float sharpness)
        {
            float alpha = Mathf.Clamp01(-signedDist * sharpness);
            if (alpha <= 0.001f)
            {
                return Color.clear;
            }

            float lum = Mathf.Lerp(0.80f, 1.0f, Mathf.Clamp01((py + 1f) * 0.5f));
            return new Color(lum, lum, lum, alpha);
        }

        private static Texture2D NewTexture(int width, int height, string name)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
        }
    }
}
