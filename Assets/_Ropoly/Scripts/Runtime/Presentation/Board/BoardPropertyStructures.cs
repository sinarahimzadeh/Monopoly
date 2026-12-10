using System.Collections.Generic;
using UnityEngine;

namespace Ropoly.Presentation.Board
{
    public static class ProceduralStructureMeshFactory
    {
        private static Mesh _houseMesh;
        private static Mesh _hotelMesh;
        private static Mesh _flagpoleMesh;
        private static Mesh _wavingFlagMesh;
        private static Mesh _hotelFlagpoleMesh;
        private static Mesh _hotelWavingFlagMesh;

        private static Material _wallMaterial;
        private static Material _poleMaterial;
        private static Material _hotelBodyMaterial;

        public static Mesh GetHouseMesh()
        {
            if (_houseMesh == null)
            {
                _houseMesh = CreateHouseMesh();
            }

            return _houseMesh;
        }

        public static Mesh GetHotelMesh()
        {
            if (_hotelMesh == null)
            {
                _hotelMesh = CreateHotelMesh();
            }

            return _hotelMesh;
        }

        public static Mesh GetFlagpoleMesh()
        {
            if (_flagpoleMesh == null)
            {
                _flagpoleMesh = CreateFlagpoleMesh(0.42f, 0.018f);
            }

            return _flagpoleMesh;
        }

        public static Mesh GetWavingFlagMesh()
        {
            if (_wavingFlagMesh == null)
            {
                _wavingFlagMesh = CreateWavingFlagMesh(0.20f, 0.12f, 0.24f);
            }

            return _wavingFlagMesh;
        }

        public static Mesh GetHotelFlagpoleMesh()
        {
            if (_hotelFlagpoleMesh == null)
            {
                _hotelFlagpoleMesh = CreateFlagpoleMesh(0.22f, 0.014f);
            }

            return _hotelFlagpoleMesh;
        }

        public static Mesh GetHotelWavingFlagMesh()
        {
            if (_hotelWavingFlagMesh == null)
            {
                _hotelWavingFlagMesh = CreateWavingFlagMesh(0.16f, 0.10f, 0.12f);
            }

            return _hotelWavingFlagMesh;
        }

        public static Material GetWallMaterial()
        {
            if (_wallMaterial == null)
            {
                _wallMaterial = CreateMaterial(new Color(0.99f, 0.97f, 0.93f, 1f), "HouseWallMaterial");
            }

            return _wallMaterial;
        }

        public static Material GetPoleMaterial()
        {
            if (_poleMaterial == null)
            {
                _poleMaterial = CreateMaterial(new Color(0.94f, 0.80f, 0.34f, 1f), "PoleMaterial");
            }

            return _poleMaterial;
        }

        public static Material GetHotelBodyMaterial()
        {
            if (_hotelBodyMaterial == null)
            {
                _hotelBodyMaterial = CreateMaterial(new Color(0.98f, 0.96f, 0.91f, 1f), "HotelBodyMaterial");
            }

            return _hotelBodyMaterial;
        }

        private static Material CreateMaterial(Color color, string name)
        {
            Shader shader = Shader.Find("Ropoly/Soft Toon Surface");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Lit");
            }

            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            Material material = new Material(shader)
            {
                name = name,
                enableInstancing = true
            };

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_ShadeColor"))
            {
                material.SetColor("_ShadeColor", Color.Lerp(color, new Color(0.28f, 0.24f, 0.42f), 0.18f));
            }

            if (material.HasProperty("_RimColor"))
            {
                material.SetColor("_RimColor", Color.white);
            }

            if (material.HasProperty("_RimStrength"))
            {
                material.SetFloat("_RimStrength", 0.10f);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }

            return material;
        }

        private static Mesh CreateHouseMesh()
        {
            Mesh mesh = new Mesh { name = "HouseMesh" };

            // Clean miniature Monopoly cottage with ridge running along X
            const float w = 0.24f;
            const float d = 0.19f;
            const float hw = 0.135f;
            const float hr = 0.235f;
            const float overhang = 0.025f;

            // Submesh 0: Crisp ivory walls, base plinth, and side gable triangles
            var verts0 = new List<Vector3>();
            var tris0 = new List<int>();

            AddBox(verts0, tris0, new Vector3(0f, 0.012f, 0f), new Vector3(w + 0.025f, 0.024f, d + 0.025f));
            AddBox(verts0, tris0, new Vector3(0f, hw * 0.5f, 0f), new Vector3(w, hw, d));

            // Left gable triangle (x = -w/2, normal = -X)
            AddTri(verts0, tris0,
                new Vector3(-w * 0.5f, hw, +d * 0.5f),
                new Vector3(-w * 0.5f, hr, 0f),
                new Vector3(-w * 0.5f, hw, -d * 0.5f));

            // Right gable triangle (x = +w/2, normal = +X)
            AddTri(verts0, tris0,
                new Vector3(+w * 0.5f, hw, -d * 0.5f),
                new Vector3(+w * 0.5f, hr, 0f),
                new Vector3(+w * 0.5f, hw, +d * 0.5f));

            // Submesh 1: Owner-colored pitched roof (front & back slopes + ridge cap + chimney)
            var verts1 = new List<Vector3>();
            var tris1 = new List<int>();

            float rx = (w * 0.5f) + overhang;
            float rz = (d * 0.5f) + overhang;
            float eaveY = hw - 0.01f;
            float peakY = hr + 0.012f;

            // Front roof slope (normal points -Z & +Y)
            AddQuad(verts1, tris1,
                new Vector3(-rx, eaveY, -rz),
                new Vector3(-rx, peakY, 0f),
                new Vector3(+rx, peakY, 0f),
                new Vector3(+rx, eaveY, -rz));

            // Back roof slope (normal points +Z & +Y)
            AddQuad(verts1, tris1,
                new Vector3(+rx, eaveY, +rz),
                new Vector3(+rx, peakY, 0f),
                new Vector3(-rx, peakY, 0f),
                new Vector3(-rx, eaveY, +rz));

            // Eave undersides so angled edges never look paper-thin
            AddQuad(verts1, tris1,
                new Vector3(+rx, eaveY, -rz),
                new Vector3(+rx, peakY, 0f),
                new Vector3(-rx, peakY, 0f),
                new Vector3(-rx, eaveY, -rz));
            AddQuad(verts1, tris1,
                new Vector3(-rx, eaveY, +rz),
                new Vector3(-rx, peakY, 0f),
                new Vector3(+rx, peakY, 0f),
                new Vector3(+rx, eaveY, +rz));

            // Small chimney accent
            AddBox(verts1, tris1, new Vector3(w * 0.24f, hr - 0.01f, +d * 0.14f), new Vector3(0.045f, 0.09f, 0.045f));

            return BuildDualSubmesh(mesh, verts0, tris0, verts1, tris1);
        }

        private static Mesh CreateHotelMesh()
        {
            Mesh mesh = new Mesh { name = "HotelMesh" };

            // Tiered miniature Grand Hotel sized to fit cleanly inside a tile's inner border strip
            const float plinthH = 0.03f;
            const float mainW = 0.48f;
            const float mainD = 0.22f;
            const float mainH = 0.18f;
            const float upperW = 0.30f;
            const float upperD = 0.19f;
            const float upperH = 0.10f;

            float mainCenterY = plinthH + (mainH * 0.5f);
            float upperBaseY = plinthH + mainH;
            float upperCenterY = upperBaseY + (upperH * 0.5f);
            float crownBaseY = upperBaseY + upperH;
            float crownPeakY = crownBaseY + 0.10f;

            // Submesh 0: Crisp ivory hotel tiers
            var verts0 = new List<Vector3>();
            var tris0 = new List<int>();

            AddBox(verts0, tris0, new Vector3(0f, plinthH * 0.5f, 0f), new Vector3(mainW + 0.04f, plinthH, mainD + 0.04f));
            AddBox(verts0, tris0, new Vector3(0f, mainCenterY, 0f), new Vector3(mainW, mainH, mainD));
            AddBox(verts0, tris0, new Vector3(0f, upperCenterY, 0f), new Vector3(upperW, upperH, upperD));

            // Submesh 1: Owner-colored wing roof collar + penthouse mansard pyramid crown
            var verts1 = new List<Vector3>();
            var tris1 = new List<int>();

            AddBox(verts1, tris1, new Vector3(0f, upperBaseY + 0.014f, 0f), new Vector3(mainW + 0.03f, 0.028f, mainD + 0.03f));

            float cw = (upperW + 0.03f) * 0.5f;
            float cd = (upperD + 0.03f) * 0.5f;
            Vector3 apex = new Vector3(0f, crownPeakY, 0f);

            // All 4 roof slopes wound clockwise outward & upward
            AddTri(verts1, tris1, new Vector3(-cw, crownBaseY, -cd), apex, new Vector3(+cw, crownBaseY, -cd)); // Front (-Z)
            AddTri(verts1, tris1, new Vector3(+cw, crownBaseY, -cd), apex, new Vector3(+cw, crownBaseY, +cd)); // Right (+X)
            AddTri(verts1, tris1, new Vector3(+cw, crownBaseY, +cd), apex, new Vector3(-cw, crownBaseY, +cd)); // Back (+Z)
            AddTri(verts1, tris1, new Vector3(-cw, crownBaseY, +cd), apex, new Vector3(-cw, crownBaseY, -cd)); // Left (-X)

            return BuildDualSubmesh(mesh, verts0, tris0, verts1, tris1);
        }

        private static Mesh BuildDualSubmesh(
            Mesh mesh,
            List<Vector3> verts0,
            List<int> tris0,
            List<Vector3> verts1,
            List<int> tris1)
        {
            var allVerts = new List<Vector3>(verts0.Count + verts1.Count);
            allVerts.AddRange(verts0);
            int offset = allVerts.Count;
            allVerts.AddRange(verts1);

            var offsetTris1 = new List<int>(tris1.Count);
            for (int i = 0; i < tris1.Count; i++)
            {
                offsetTris1.Add(tris1[i] + offset);
            }

            mesh.SetVertices(allVerts);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(tris0, 0);
            mesh.SetTriangles(offsetTris1, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateFlagpoleMesh(float height, float radius)
        {
            Mesh mesh = new Mesh { name = "FlagpoleMesh" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            AddBox(verts, tris, new Vector3(0f, 0.015f, 0f), new Vector3(0.08f, 0.03f, 0.08f));

            const int sides = 8;
            for (int i = 0; i < sides; i++)
            {
                float a1 = (float)i / sides * Mathf.PI * 2f;
                float a2 = (float)(i + 1) / sides * Mathf.PI * 2f;

                Vector3 b1 = new Vector3(Mathf.Cos(a1) * radius, 0.03f, Mathf.Sin(a1) * radius);
                Vector3 b2 = new Vector3(Mathf.Cos(a2) * radius, 0.03f, Mathf.Sin(a2) * radius);
                Vector3 t1 = new Vector3(b1.x, height, b1.z);
                Vector3 t2 = new Vector3(b2.x, height, b2.z);

                // Clockwise outward in Unity's left-handed coordinates
                AddQuad(verts, tris, b1, t1, t2, b2);
            }

            AddBox(verts, tris, new Vector3(0f, height + 0.022f, 0f), new Vector3(0.05f, 0.05f, 0.05f));

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateWavingFlagMesh(float length, float height, float yElevation)
        {
            Mesh mesh = new Mesh { name = "WavingFlagMesh" };
            var verts = new List<Vector3>();
            var tris = new List<int>();

            const int segments = 6;
            float tiltAngle = 38f * Mathf.Deg2Rad;
            float sinTilt = Mathf.Sin(tiltAngle);
            float cosTilt = Mathf.Cos(tiltAngle);

            for (int i = 0; i < segments; i++)
            {
                float t0 = (float)i / segments;
                float t1 = (float)(i + 1) / segments;

                float x0 = t0 * length;
                float x1 = t1 * length;

                float h0 = Mathf.Lerp(height, height * 0.40f, t0);
                float h1 = Mathf.Lerp(height, height * 0.40f, t1);

                float wave0 = Mathf.Sin(t0 * Mathf.PI * 2.2f) * 0.035f;
                float wave1 = Mathf.Sin(t1 * Mathf.PI * 2.2f) * 0.035f;

                Vector3 p0Top = new Vector3(x0, yElevation + (h0 * 0.5f * sinTilt) + wave0, -(h0 * 0.5f * cosTilt));
                Vector3 p0Bot = new Vector3(x0, yElevation - (h0 * 0.5f * sinTilt) + wave0, +(h0 * 0.5f * cosTilt));
                Vector3 p1Top = new Vector3(x1, yElevation + (h1 * 0.5f * sinTilt) + wave1, -(h1 * 0.5f * cosTilt));
                Vector3 p1Bot = new Vector3(x1, yElevation - (h1 * 0.5f * sinTilt) + wave1, +(h1 * 0.5f * cosTilt));

                AddQuad(verts, tris, p0Bot, p1Bot, p1Top, p0Top);
                AddQuad(verts, tris, p0Top, p1Top, p1Bot, p0Bot);
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddTri(List<Vector3> verts, List<int> tris, Vector3 v0, Vector3 v1, Vector3 v2)
        {
            int baseIdx = verts.Count;
            verts.Add(v0);
            verts.Add(v1);
            verts.Add(v2);

            tris.Add(baseIdx);
            tris.Add(baseIdx + 1);
            tris.Add(baseIdx + 2);
        }

        private static void AddQuad(List<Vector3> verts, List<int> tris, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3)
        {
            int baseIdx = verts.Count;
            verts.Add(v0);
            verts.Add(v1);
            verts.Add(v2);
            verts.Add(v3);

            tris.Add(baseIdx);
            tris.Add(baseIdx + 1);
            tris.Add(baseIdx + 2);

            tris.Add(baseIdx);
            tris.Add(baseIdx + 2);
            tris.Add(baseIdx + 3);
        }

        private static void AddBox(List<Vector3> verts, List<int> tris, Vector3 center, Vector3 size)
        {
            Vector3 ext = size * 0.5f;

            Vector3 v0 = center + new Vector3(-ext.x, -ext.y, -ext.z);
            Vector3 v1 = center + new Vector3(ext.x, -ext.y, -ext.z);
            Vector3 v2 = center + new Vector3(ext.x, ext.y, -ext.z);
            Vector3 v3 = center + new Vector3(-ext.x, ext.y, -ext.z);

            Vector3 v4 = center + new Vector3(ext.x, -ext.y, ext.z);
            Vector3 v5 = center + new Vector3(-ext.x, -ext.y, ext.z);
            Vector3 v6 = center + new Vector3(-ext.x, ext.y, ext.z);
            Vector3 v7 = center + new Vector3(ext.x, ext.y, ext.z);

            // Outward-facing clockwise winding in Unity's left-handed coordinate space
            AddQuad(verts, tris, v0, v3, v2, v1); // Front (-Z)
            AddQuad(verts, tris, v4, v7, v6, v5); // Back (+Z)
            AddQuad(verts, tris, v3, v6, v7, v2); // Top (+Y)
            AddQuad(verts, tris, v5, v0, v1, v4); // Bottom (-Y)
            AddQuad(verts, tris, v5, v6, v3, v0); // Left (-X)
            AddQuad(verts, tris, v1, v2, v7, v4); // Right (+X)
        }
    }

    [DisallowMultipleComponent]
    public sealed class PropertyStructureView : MonoBehaviour
    {
        private GameObject _flagObject;
        private MeshRenderer _flagPennantRenderer;

        private readonly List<GameObject> _houses = new();
        private readonly List<MeshRenderer> _houseRenderers = new();

        private GameObject _hotelObject;
        private MeshRenderer _hotelRenderer;
        private MeshRenderer _hotelFlagRenderer;

        private Material _ownerMaterial;
        private int _upgradeLevel;
        private bool _isOwned;
        private bool _isHorizontal;
        private bool _showOwnershipFlag = true;

        public int UpgradeLevel => _upgradeLevel;
        public bool IsOwned => _isOwned;

        public void SetShowOwnershipFlag(bool show)
        {
            _showOwnershipFlag = show;
            if (_isOwned)
            {
                RefreshActiveStructures();
            }
        }

        public void Initialize(bool isHorizontal, Transform parent, Vector3 localPosition)
        {
            _isHorizontal = isHorizontal;
            transform.SetParent(parent, false);
            transform.localPosition = localPosition;
            transform.localRotation = Quaternion.identity;

            BuildStructures();
            Clear();
        }

        public void SetOwnerMaterial(Material material)
        {
            if (material == null)
            {
                return;
            }

            _ownerMaterial = material;
            _isOwned = true;

            ApplyOwnerMaterial();
            RefreshActiveStructures();
        }

        public void SetUpgradeLevel(int level)
        {
            _upgradeLevel = Mathf.Clamp(level, 0, 5);
            if (_isOwned)
            {
                RefreshActiveStructures();
            }
        }

        public void Clear()
        {
            _isOwned = false;
            _upgradeLevel = 0;
            _ownerMaterial = null;

            if (_flagObject != null)
            {
                _flagObject.SetActive(false);
            }

            for (int i = 0; i < _houses.Count; i++)
            {
                if (_houses[i] != null)
                {
                    _houses[i].SetActive(false);
                }
            }

            if (_hotelObject != null)
            {
                _hotelObject.SetActive(false);
            }
        }

        private void BuildStructures()
        {
            // 1. Base Flagpole & Waving Owner Pennant
            _flagObject = new GameObject("OwnerFlag");
            _flagObject.transform.SetParent(transform, false);
            _flagObject.transform.localPosition = Vector3.zero;

            GameObject pole = new GameObject("Pole");
            pole.transform.SetParent(_flagObject.transform, false);
            pole.AddComponent<MeshFilter>().sharedMesh = ProceduralStructureMeshFactory.GetFlagpoleMesh();
            pole.AddComponent<MeshRenderer>().sharedMaterial = ProceduralStructureMeshFactory.GetPoleMaterial();

            GameObject pennant = new GameObject("Pennant");
            pennant.transform.SetParent(_flagObject.transform, false);
            pennant.AddComponent<MeshFilter>().sharedMesh = ProceduralStructureMeshFactory.GetWavingFlagMesh();
            _flagPennantRenderer = pennant.AddComponent<MeshRenderer>();

            // 2. Four Compact 3D Miniature Monopoly Cottages
            Mesh houseMesh = ProceduralStructureMeshFactory.GetHouseMesh();
            Material wallMat = ProceduralStructureMeshFactory.GetWallMaterial();
            Quaternion tileOrientedRot = _isHorizontal ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);

            for (int i = 0; i < 4; i++)
            {
                GameObject house = new GameObject($"House_{i + 1}");
                house.transform.SetParent(transform, false);
                house.transform.localScale = Vector3.one;
                house.transform.localRotation = tileOrientedRot;

                house.AddComponent<MeshFilter>().sharedMesh = houseMesh;
                MeshRenderer mr = house.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { wallMat, wallMat };

                _houses.Add(house);
                _houseRenderers.Add(mr);
            }

            // 3. Grand Hotel Landmark
            _hotelObject = new GameObject("Hotel");
            _hotelObject.transform.SetParent(transform, false);
            _hotelObject.transform.localPosition = Vector3.zero;
            _hotelObject.transform.localScale = Vector3.one;
            _hotelObject.transform.localRotation = tileOrientedRot;

            _hotelObject.AddComponent<MeshFilter>().sharedMesh = ProceduralStructureMeshFactory.GetHotelMesh();
            _hotelRenderer = _hotelObject.AddComponent<MeshRenderer>();
            _hotelRenderer.sharedMaterials = new[] { ProceduralStructureMeshFactory.GetHotelBodyMaterial(), wallMat };

            // Rooftop flagpole & pennant
            GameObject hotelPole = new GameObject("HotelPole");
            hotelPole.transform.SetParent(_hotelObject.transform, false);
            hotelPole.transform.localPosition = new Vector3(0f, 0.41f, 0f);

            hotelPole.AddComponent<MeshFilter>().sharedMesh = ProceduralStructureMeshFactory.GetHotelFlagpoleMesh();
            hotelPole.AddComponent<MeshRenderer>().sharedMaterial = ProceduralStructureMeshFactory.GetPoleMaterial();

            GameObject hotelPennant = new GameObject("HotelPennant");
            hotelPennant.transform.SetParent(hotelPole.transform, false);
            hotelPennant.AddComponent<MeshFilter>().sharedMesh = ProceduralStructureMeshFactory.GetHotelWavingFlagMesh();
            _hotelFlagRenderer = hotelPennant.AddComponent<MeshRenderer>();
        }

        private void ApplyOwnerMaterial()
        {
            if (_ownerMaterial == null)
            {
                return;
            }

            if (_flagPennantRenderer != null)
            {
                _flagPennantRenderer.sharedMaterial = _ownerMaterial;
            }

            Material wallMat = ProceduralStructureMeshFactory.GetWallMaterial();
            Material hotelBodyMat = ProceduralStructureMeshFactory.GetHotelBodyMaterial();

            for (int i = 0; i < _houseRenderers.Count; i++)
            {
                if (_houseRenderers[i] != null)
                {
                    _houseRenderers[i].sharedMaterials = new[] { wallMat, _ownerMaterial };
                }
            }

            if (_hotelRenderer != null)
            {
                _hotelRenderer.sharedMaterials = new[] { hotelBodyMat, _ownerMaterial };
            }

            if (_hotelFlagRenderer != null)
            {
                _hotelFlagRenderer.sharedMaterial = _ownerMaterial;
            }
        }

        private void RefreshActiveStructures()
        {
            if (!_isOwned)
            {
                Clear();
                return;
            }

            if (_upgradeLevel <= 0)
            {
                _flagObject.SetActive(_showOwnershipFlag);
                _flagObject.transform.localPosition = Vector3.zero;
                _flagObject.transform.localRotation = _isHorizontal ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);

                for (int i = 0; i < _houses.Count; i++)
                {
                    _houses[i].SetActive(false);
                }

                _hotelObject.SetActive(false);
                return;
            }

            if (_upgradeLevel >= 5)
            {
                _flagObject.SetActive(false);
                for (int i = 0; i < _houses.Count; i++)
                {
                    _houses[i].SetActive(false);
                }

                _hotelObject.SetActive(true);
                return;
            }

            _hotelObject.SetActive(false);
            _flagObject.SetActive(_showOwnershipFlag);
            _flagObject.transform.localRotation = _isHorizontal ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);

            int houseCount = _upgradeLevel;
            for (int i = 0; i < 4; i++)
            {
                bool active = i < houseCount;
                _houses[i].SetActive(active);
                if (active)
                {
                    _houses[i].transform.localPosition = GetHouseOffset(i, houseCount);
                }
            }

            _flagObject.transform.localPosition = GetFlagOffsetForHouses(houseCount);
        }

        private Vector3 GetHouseOffset(int index, int totalCount)
        {
            if (totalCount == 1)
            {
                return Vector3.zero;
            }

            float pitch = totalCount switch
            {
                2 => 0.32f,
                3 => 0.30f,
                _ => 0.28f
            };
            float offset = (index - ((totalCount - 1) * 0.5f)) * pitch;
            return _isHorizontal ? new Vector3(offset, 0f, 0f) : new Vector3(0f, 0f, offset);
        }

        private Vector3 GetFlagOffsetForHouses(int houseCount)
        {
            float spanHalf = ((houseCount - 1) * 0.14f) + 0.18f;
            return _isHorizontal ? new Vector3(spanHalf, 0f, 0f) : new Vector3(0f, 0f, -spanHalf);
        }
    }
}
