using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Ropoly.Presentation.Board
{
    /// <summary>
    /// Generates and caches rounded-bevel 3D board meshes, stylized tabletop artwork textures
    /// (world map watermark, card deck backs, soft drop shadows, landing rings), and lightweight
    /// world-space floating feedback popups.
    /// </summary>
    public static class ProceduralBoardVisuals
    {
        private static readonly Dictionary<string, Mesh> RoundedMeshes = new();
        private static Texture2D _boardShadowTexture;
        private static Texture2D _worldMapTexture;
        private static Texture2D _opportunityDeckTexture;
        private static Texture2D _worldEventDeckTexture;
        private static Texture2D _landingRingTexture;
        private static Texture2D _flagBadgeBorderTexture;
        private static Texture2D _pillBackdropTexture;

        public static Texture2D BoardShadowTexture => _boardShadowTexture ??= CreateBoardShadowTexture(256);
        public static Texture2D WorldMapTexture => _worldMapTexture ??= CreateCenterWorldMapTexture(512);
        public static Texture2D OpportunityDeckTexture => _opportunityDeckTexture ??= CreateCardBackTexture(isOpportunity: true);
        public static Texture2D WorldEventDeckTexture => _worldEventDeckTexture ??= CreateCardBackTexture(isOpportunity: false);
        public static Texture2D LandingRingTexture => _landingRingTexture ??= CreateRingTexture(128);
        public static Texture2D FlagBadgeBorderTexture => _flagBadgeBorderTexture ??= CreateRoundedFrameTexture(128, 84, 14f, 4.5f);
        public static Texture2D PillBackdropTexture => _pillBackdropTexture ??= CreateRoundedSolidTexture(256, 64, 28f);

        /// <summary>
        /// Builds and caches a rounded-corner 3D slab with a subtle top bevel chamfer.
        /// Local bounds span [-width/2..width/2, -height/2..height/2, -depth/2..depth/2].
        /// </summary>
        public static Mesh GetRoundedBoxMesh(
            float width,
            float height,
            float depth,
            float cornerRadius,
            float bevelSize = 0.025f)
        {
            string key = $"{width:F3}_{height:F3}_{depth:F3}_{cornerRadius:F3}_{bevelSize:F3}";
            if (RoundedMeshes.TryGetValue(key, out Mesh cached) && cached != null)
            {
                return cached;
            }

            float halfW = width * 0.5f;
            float halfH = height * 0.5f;
            float halfD = depth * 0.5f;
            float r = Mathf.Clamp(cornerRadius, 0.01f, Mathf.Min(halfW, halfD) * 0.48f);
            float b = Mathf.Clamp(bevelSize, 0f, Mathf.Min(r * 0.45f, halfH * 0.6f));
            float innerTopY = halfH;
            float bevelStartY = halfH - b;

            const int segsPerCorner = 4;
            List<Vector2> outerLoop = BuildRoundedRectPerimeter(halfW, halfD, r, segsPerCorner);
            List<Vector2> innerLoop = b > 0.001f
                ? BuildRoundedRectPerimeter(halfW - b, halfD - b, Mathf.Max(0.005f, r - b), segsPerCorner)
                : outerLoop;

            int count = outerLoop.Count;
            List<Vector3> verts = new();
            List<int> tris = new();

            // Vertical side walls: bottom -> bevelStartY
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                Vector2 p0 = outerLoop[i];
                Vector2 p1 = outerLoop[next];
                AddQuad(verts, tris,
                    new Vector3(p0.x, -halfH, p0.y),
                    new Vector3(p0.x, bevelStartY, p0.y),
                    new Vector3(p1.x, bevelStartY, p1.y),
                    new Vector3(p1.x, -halfH, p1.y));
            }

            // Top bevel chamfer skirt: (outer @ bevelStartY) -> (inner @ innerTopY)
            if (b > 0.001f)
            {
                for (int i = 0; i < count; i++)
                {
                    int next = (i + 1) % count;
                    Vector2 o0 = outerLoop[i];
                    Vector2 o1 = outerLoop[next];
                    Vector2 i0 = innerLoop[i];
                    Vector2 i1 = innerLoop[next];
                    AddQuad(verts, tris,
                        new Vector3(o0.x, bevelStartY, o0.y),
                        new Vector3(i0.x, innerTopY, i0.y),
                        new Vector3(i1.x, innerTopY, i1.y),
                        new Vector3(o1.x, bevelStartY, o1.y));
                }
            }

            // Top flat cap fan
            int topCenterIndex = verts.Count;
            verts.Add(new Vector3(0f, innerTopY, 0f));
            int topRingStart = verts.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = innerLoop[i];
                verts.Add(new Vector3(p.x, innerTopY, p.y));
            }

            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                tris.Add(topCenterIndex);
                tris.Add(topRingStart + next);
                tris.Add(topRingStart + i);
            }

            // Bottom cap fan (keeps mesh closed cleanly)
            int botCenterIndex = verts.Count;
            verts.Add(new Vector3(0f, -halfH, 0f));
            int botRingStart = verts.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = outerLoop[i];
                verts.Add(new Vector3(p.x, -halfH, p.y));
            }

            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                tris.Add(botCenterIndex);
                tris.Add(botRingStart + i);
                tris.Add(botRingStart + next);
            }

            Mesh mesh = new Mesh { name = $"RoundedBox_{key}" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            RoundedMeshes[key] = mesh;
            return mesh;
        }

        private static List<Vector2> BuildRoundedRectPerimeter(float halfW, float halfD, float r, int segs)
        {
            List<Vector2> pts = new((segs + 1) * 4);
            // +X,+Z -> -X,+Z -> -X,-Z -> +X,-Z (CCW in XZ viewed from +Y)
            Vector2[] centers =
            {
                new Vector2(halfW - r, halfD - r),
                new Vector2(-halfW + r, halfD - r),
                new Vector2(-halfW + r, -halfD + r),
                new Vector2(halfW - r, -halfD + r),
            };
            float[] startAngles = { 0f, Mathf.PI * 0.5f, Mathf.PI, Mathf.PI * 1.5f };

            for (int c = 0; c < 4; c++)
            {
                Vector2 center = centers[c];
                float a0 = startAngles[c];
                for (int s = 0; s <= segs; s++)
                {
                    float a = a0 + ((Mathf.PI * 0.5f) * (s / (float)segs));
                    pts.Add(new Vector2(center.x + (Mathf.Cos(a) * r), center.y + (Mathf.Sin(a) * r)));
                }
            }

            return pts;
        }

        private static void AddQuad(List<Vector3> verts, List<int> tris, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3)
        {
            int idx = verts.Count;
            verts.Add(v0);
            verts.Add(v1);
            verts.Add(v2);
            verts.Add(v3);
            tris.Add(idx);
            tris.Add(idx + 1);
            tris.Add(idx + 2);
            tris.Add(idx);
            tris.Add(idx + 2);
            tris.Add(idx + 3);
        }

        private static Texture2D CreateBoardShadowTexture(int size)
        {
            Texture2D tex = NewTex(size, size, "BoardTableShadow");
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = ((y + 0.5f) / size - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x + 0.5f) / size - 0.5f) * 2f;
                    float dx = Mathf.Max(Mathf.Abs(nx) - 0.78f, 0f);
                    float dy = Mathf.Max(Mathf.Abs(ny) - 0.78f, 0f);
                    float d = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float a = Mathf.SmoothStep(0.22f, 0f, d) * 0.65f;
                    px[(y * size) + x] = new Color(0.01f, 0.008f, 0.03f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateCenterWorldMapTexture(int size)
        {
            Texture2D tex = NewTex(size, size, "CenterWorldMapWatermark");
            Color[] px = new Color[size * size];

            // Subtle continent blobs (normalized [-1..1]) + global flight arcs + center compass ring
            Vector4[] blobs =
            {
                // Americas
                new(-0.56f, 0.28f, 0.20f, 0.16f),
                new(-0.46f, 0.08f, 0.14f, 0.12f),
                new(-0.38f, -0.24f, 0.13f, 0.22f),
                // Europe & Africa
                new(-0.02f, 0.30f, 0.18f, 0.11f),
                new(0.02f, -0.06f, 0.16f, 0.24f),
                // Asia & Australia
                new(0.42f, 0.24f, 0.28f, 0.18f),
                new(0.54f, 0.02f, 0.14f, 0.12f),
                new(0.60f, -0.34f, 0.13f, 0.09f),
            };

            Vector2[] hubs =
            {
                new(-0.52f, 0.26f),
                new(-0.38f, -0.22f),
                new(-0.02f, 0.28f),
                new(0.04f, -0.04f),
                new(0.44f, 0.22f),
                new(0.62f, 0.18f),
            };

            for (int y = 0; y < size; y++)
            {
                float ny = ((y + 0.5f) / size - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x + 0.5f) / size - 0.5f) * 2f;

                    // Vignette fade near outer edges of center field
                    float edgeFade = Mathf.SmoothStep(0.96f, 0.72f, Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny)));
                    if (edgeFade <= 0.001f)
                    {
                        px[(y * size) + x] = Color.clear;
                        continue;
                    }

                    // Subtle latitude / longitude grid lines
                    float latDist = Mathf.Abs(Mathf.Repeat((ny * 2.5f) + 0.5f, 1f) - 0.5f);
                    float lonDist = Mathf.Abs(Mathf.Repeat((nx * 2.5f) + 0.5f, 1f) - 0.5f);
                    float grid = Mathf.Max(
                        Mathf.SmoothStep(0.014f, 0.0f, latDist),
                        Mathf.SmoothStep(0.014f, 0.0f, lonDist)) * 0.045f;

                    // Subtle stylized continent silhouettes
                    float land = 0f;
                    for (int b = 0; b < blobs.Length; b++)
                    {
                        Vector4 blob = blobs[b];
                        float dx = (nx - blob.x) / blob.z;
                        float dy = (ny - blob.y) / blob.w;
                        float wobble = 0.08f * Mathf.Sin((nx * 14f) + b) * Mathf.Cos((ny * 12f) - b);
                        float d = Mathf.Sqrt((dx * dx) + (dy * dy)) + wobble;
                        land = Mathf.Max(land, Mathf.SmoothStep(1.05f, 0.85f, d));
                    }

                    // Gold/mint city hub glows & gentle flight arcs
                    float glow = 0f;
                    for (int h = 0; h < hubs.Length; h++)
                    {
                        float hd = Vector2.Distance(new Vector2(nx, ny), hubs[h]);
                        glow = Mathf.Max(glow, Mathf.SmoothStep(0.045f, 0.0f, hd) * 0.36f);
                    }

                    float arc = Mathf.Max(
                        ArcLine(nx, ny, hubs[0], hubs[2], 0.14f),
                        Mathf.Max(
                            ArcLine(nx, ny, hubs[2], hubs[4], 0.12f),
                            ArcLine(nx, ny, hubs[1], hubs[3], 0.10f)));

                    Color tint = new Color(0.62f, 0.58f, 0.94f, (land * 0.19f) + grid);
                    Color arcCol = new Color(0.95f, 0.78f, 0.36f, Mathf.Max(glow * 1.15f, arc * 0.30f));
                    Color combined = Color.Lerp(tint, arcCol, Mathf.Clamp01(arcCol.a * 2.2f));
                    combined.a = Mathf.Clamp01((tint.a + arcCol.a) * edgeFade);
                    px[(y * size) + x] = combined;
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static float ArcLine(float px, float py, Vector2 a, Vector2 b, float arch)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f)
            {
                return 0f;
            }

            float t = Vector2.Dot(new Vector2(px, py) - a, ab) / lenSq;
            if (t < 0f || t > 1f)
            {
                return 0f;
            }

            Vector2 curvePt = Vector2.Lerp(a, b, t) + (Vector2.up * (Mathf.Sin(t * Mathf.PI) * arch));
            float dist = Vector2.Distance(new Vector2(px, py), curvePt);
            float dash = Mathf.Sin(t * Mathf.PI * 16f) > -0.15f ? 1f : 0.25f;
            return Mathf.SmoothStep(0.012f, 0.002f, dist) * dash;
        }

        private static Texture2D CreateCardBackTexture(bool isOpportunity)
        {
            const int w = 160;
            const int h = 224;
            Texture2D tex = NewTex(w, h, isOpportunity ? "OpportunityCardDeck" : "WorldEventCardDeck");
            Color[] px = new Color[w * h];

            Color fillA = isOpportunity ? new Color(0.92f, 0.66f, 0.18f, 1f) : new Color(0.45f, 0.24f, 0.86f, 1f);
            Color fillB = isOpportunity ? new Color(0.76f, 0.44f, 0.10f, 1f) : new Color(0.28f, 0.14f, 0.62f, 1f);
            Color border = isOpportunity ? new Color(1f, 0.90f, 0.62f, 1f) : new Color(0.78f, 0.68f, 1f, 1f);

            for (int y = 0; y < h; y++)
            {
                float ny = ((y + 0.5f) / h - 0.5f) * 2f;
                float vt = (y + 0.5f) / h;
                Color baseCol = Color.Lerp(fillB, fillA, vt);

                for (int x = 0; x < w; x++)
                {
                    float nx = ((x + 0.5f) / w - 0.5f) * 2f;
                    float dx = Mathf.Max(Mathf.Abs(nx) - 0.80f, 0f);
                    float dy = Mathf.Max(Mathf.Abs(ny) - 0.84f, 0f);
                    float r = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float alpha = Mathf.SmoothStep(0.18f, 0.14f, r);
                    if (alpha <= 0.001f)
                    {
                        px[(y * w) + x] = Color.clear;
                        continue;
                    }

                    // Inner cream/gold framed border
                    float idX = Mathf.Abs(nx);
                    float idY = Mathf.Abs(ny);
                    bool inInnerFrame = (idX > 0.72f && idX < 0.79f && idY < 0.84f) ||
                                        (idY > 0.77f && idY < 0.83f && idX < 0.79f);

                    // Subtle center diamond/star emblem
                    float diamond = (Mathf.Abs(nx) * 1.4f) + Mathf.Abs(ny);
                    bool inEmblem = diamond > 0.34f && diamond < 0.43f;

                    Color c = baseCol;
                    if (inInnerFrame || inEmblem)
                    {
                        c = Color.Lerp(c, border, 0.82f);
                    }

                    c.a = alpha;
                    px[(y * w) + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateRingTexture(int size)
        {
            Texture2D tex = NewTex(size, size, "BoardLandingRing");
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = ((y + 0.5f) / size - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x + 0.5f) / size - 0.5f) * 2f;
                    float d = Mathf.Sqrt((nx * nx) + (ny * ny));
                    float ring = Mathf.Exp(-Mathf.Pow((d - 0.74f) / 0.10f, 2f));
                    px[(y * size) + x] = new Color(1f, 1f, 1f, ring * 0.90f);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateRoundedFrameTexture(int w, int h, float cornerPx, float strokePx)
        {
            Texture2D tex = NewTex(w, h, "FlagBadgeFrame");
            Color[] px = new Color[w * h];
            float hw = w * 0.5f;
            float hh = h * 0.5f;
            for (int y = 0; y < h; y++)
            {
                float py = Mathf.Abs(y + 0.5f - hh);
                for (int x = 0; x < w; x++)
                {
                    float pxCoord = Mathf.Abs(x + 0.5f - hw);
                    float dx = Mathf.Max(pxCoord - (hw - cornerPx), 0f);
                    float dy = Mathf.Max(py - (hh - cornerPx), 0f);
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy)) - cornerPx;

                    float outerAlpha = Mathf.Clamp01(0.75f - dist);
                    float innerMask = Mathf.Clamp01((dist + strokePx) + 0.75f);
                    float alpha = outerAlpha * innerMask;
                    px[(y * w) + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateRoundedSolidTexture(int w, int h, float cornerPx)
        {
            Texture2D tex = NewTex(w, h, "RoundedSolid");
            Color[] px = new Color[w * h];
            float hw = w * 0.5f;
            float hh = h * 0.5f;
            for (int y = 0; y < h; y++)
            {
                float py = Mathf.Abs(y + 0.5f - hh);
                for (int x = 0; x < w; x++)
                {
                    float pxCoord = Mathf.Abs(x + 0.5f - hw);
                    float dx = Mathf.Max(pxCoord - (hw - cornerPx), 0f);
                    float dy = Mathf.Max(py - (hh - cornerPx), 0f);
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy)) - cornerPx;
                    float alpha = Mathf.Clamp01(0.75f - dist);
                    px[(y * w) + x] = alpha > 0.001f ? new Color(1f, 1f, 1f, alpha) : Color.clear;
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D NewTex(int w, int h, string name)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
        }
    }

    /// <summary>
    /// Lightweight world-space floating feedback text (e.g. "+$200", "-$140  OWNED", card summaries).
    /// </summary>
    public sealed class BoardFloatingPopup : MonoBehaviour
    {
        private TextMeshPro _label;
        private Vector3 _startPosition;
        private Color _baseColor;
        private float _elapsed;
        private float _duration = 1.25f;

        public static void Spawn(Vector3 position, string message, Color color, TMP_FontAsset font)
        {
            if (font == null || string.IsNullOrEmpty(message))
            {
                return;
            }

            GameObject go = new GameObject("BoardFloatingPopup", typeof(RectTransform), typeof(TextMeshPro));
            go.transform.position = position;
            BoardFloatingPopup popup = go.AddComponent<BoardFloatingPopup>();
            popup.Initialize(position, message, color, font);
        }

        private void Initialize(Vector3 startPos, string message, Color color, TMP_FontAsset font)
        {
            _startPosition = startPos;
            _baseColor = color;
            bool isDetailed = message.Contains("\n") || message.Length > 15;
            _duration = isDetailed ? 1.95f : 1.28f;

            _label = GetComponent<TextMeshPro>();
            _label.font = font;
            _label.text = message;
            _label.fontSize = isDetailed ? 0.50f : 0.64f;
            _label.fontStyle = FontStyles.Bold;
            _label.alignment = TextAlignmentOptions.Center;
            _label.color = color;
            _label.textWrappingMode = isDetailed ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            _label.isOrthographic = true;
            _label.sortingOrder = 50;
            _label.rectTransform.sizeDelta = isDetailed ? new Vector2(6.6f, 2.8f) : new Vector2(4.8f, 1.1f);

            Camera cam = Camera.main;
            if (cam != null)
            {
                transform.rotation = cam.transform.rotation;
            }
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            float rise = (1f - Mathf.Pow(1f - t, 2.5f)) * 1.15f;
            transform.position = _startPosition + (Vector3.up * rise);

            Camera cam = Camera.main;
            if (cam != null)
            {
                transform.rotation = cam.transform.rotation;
            }

            float scalePop = t < 0.18f ? Mathf.Lerp(0.65f, 1.12f, t / 0.18f) : Mathf.Lerp(1.12f, 1f, (t - 0.18f) / 0.82f);
            transform.localScale = Vector3.one * scalePop;

            float alpha = t > 0.55f ? Mathf.InverseLerp(1f, 0.55f, t) : 1f;
            _label.color = new Color(_baseColor.r, _baseColor.g, _baseColor.b, alpha * _baseColor.a);
        }
    }

    /// <summary>
    /// Expanding soft landing ripple rendered flat on a tile when a player finishes hopping onto it.
    /// </summary>
    public sealed class BoardLandingRing : MonoBehaviour
    {
        private MeshRenderer _renderer;
        private Material _material;
        private Color _baseColor;
        private float _elapsed;
        private float _duration = 0.48f;

        public static void Spawn(Vector3 position, Color color)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "BoardLandingRing";
            quad.transform.position = position;
            quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = Vector3.one * 0.45f;

            Collider col = quad.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            BoardLandingRing ring = quad.AddComponent<BoardLandingRing>();
            ring.Initialize(color);
        }

        private void Initialize(Color color)
        {
            _baseColor = color;
            _renderer = GetComponent<MeshRenderer>();

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            if (_material.HasProperty("_BaseMap"))
            {
                _material.SetTexture("_BaseMap", ProceduralBoardVisuals.LandingRingTexture);
            }
            else if (_material.HasProperty("_MainTex"))
            {
                _material.SetTexture("_MainTex", ProceduralBoardVisuals.LandingRingTexture);
            }

            if (_material.HasProperty("_Surface"))
            {
                _material.SetFloat("_Surface", 1f);
                _material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _material.SetInt("_ZWrite", 0);
                _material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }

            _renderer.sharedMaterial = _material;
            SetColor(0.85f);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            float ease = 1f - Mathf.Pow(1f - t, 2.2f);
            float scale = Mathf.Lerp(0.45f, 1.38f, ease);
            transform.localScale = new Vector3(scale, scale, 1f);
            SetColor((1f - t) * 0.75f);
        }

        private void SetColor(float alpha)
        {
            if (_material == null)
            {
                return;
            }

            Color c = new Color(_baseColor.r, _baseColor.g, _baseColor.b, alpha);
            if (_material.HasProperty("_BaseColor"))
            {
                _material.SetColor("_BaseColor", c);
            }
            else if (_material.HasProperty("_Color"))
            {
                _material.SetColor("_Color", c);
            }
        }

        private void OnDestroy()
        {
            if (_material != null)
            {
                Destroy(_material);
            }
        }
    }
}
