// 태신 영역: 사막 피라미드 디오라마를 층별로 나눠 "피라미드 수리 테스트" 프리팹을 만든다.
// - 원본(Palmov Island 의 desert pyramids with environment)은 건드리지 않음
// - 큰 피라미드(pyramid 2)를 계단 높이마다 6층으로 분리 → Taesin/Meshes/Pyramid/PYR_Desert.asset
// - 나머지 풍경은 한 덩어리 바닥 메시로 합침 (같은 에셋 안)
// - 프리팹: Taesin/Resources/PyramidRepairTest/P_PyramidRepairTest.prefab (작업대 기준 좌표)
// 다시 돌리면 메시는 같은 에셋 안에서 갱신되고 프리팹은 새로 만든다.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Miniature.Missions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions.EditorTools
{
    public static class PyramidRepairBuilder
    {
        const string SrcPrefab = "Assets/Palmov Island/Low Poly Atmospheric Locations Pack/Prefabs/Location with environment/desert pyramids with environment.prefab";
        const string TargetName = "pyramid 2";               // 수리할 피라미드 (큰 것)
        const string MeshDir = "Assets/_Miniature/Taesin/Meshes/Pyramid";
        const string MeshAsset = MeshDir + "/PYR_Desert.asset";
        const string MatDir = "Assets/_Miniature/Taesin/Materials";
        const string GhostMat = MatDir + "/M_PyramidGhost.mat";
        const string PrefabDir = "Assets/_Miniature/Taesin/Resources/PyramidRepairTest";
        const string PrefabPath = PrefabDir + "/P_PyramidRepairTest.prefab";

        // 작업대(Workbench) 기준 배치. 작업대 윗면 높이 0.9, 플레이어는 +x 쪽에 서서 -x 를 봄
        const float Footprint = 0.8f;                                  // 디오라마 한 변 (m)
        const float TopY = 0.9f;
        static readonly Vector3 DioCenter = new Vector3(0.35f, TopY, 0.6f); // 작업대 중심(-2.6,0,-1.1) 기준
        const float BoardH = 0.02f;
        // 흩어진 층 위치 (작업대 기준 x,z). 순서를 섞어 둠: [층 번호] = 자리
        static readonly Vector2[] Scatter =
        {
            new Vector2(0.35f, -0.05f),  // 1층 (가장 큼)
            new Vector2(0.35f, -0.50f),  // 2층
            new Vector2(0.72f, -0.05f),  // 3층
            new Vector2(0.62f, -0.75f),  // 4층
            new Vector2(0.65f, -0.45f),  // 5층
            new Vector2(0.84f, -0.40f),  // 6층 (꼭대기)
        };

        [MenuItem("Tools/Taesin/피라미드 수리 테스트 만들기")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[Pyramid] Play 모드를 끄고 실행하세요."); return; }
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(SrcPrefab);
            if (!pf) { Debug.LogError("[Pyramid] 원본 프리팹 없음: " + SrcPrefab); return; }
            Directory.CreateDirectory(MeshDir); Directory.CreateDirectory(MatDir); Directory.CreateDirectory(PrefabDir);

            var inst = (GameObject)Object.Instantiate(pf);
            inst.transform.position = Vector3.zero;
            try { BuildFrom(inst); }
            finally { Object.DestroyImmediate(inst); }
        }

        static void BuildFrom(GameObject inst)
        {
            var filters = new List<MeshFilter>();
            MeshFilter target = null;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (!mf.sharedMesh || !mr || !mr.enabled || !mf.gameObject.activeInHierarchy) continue;
                if (mf.name == TargetName) target = mf; else filters.Add(mf);
            }
            if (!target) { Debug.LogError("[Pyramid] '" + TargetName + "' 를 못 찾음"); return; }
            var mat = target.GetComponent<MeshRenderer>().sharedMaterial;

            // 전체 크기 → 축척
            var b = target.GetComponent<MeshRenderer>().bounds;
            foreach (var mf in filters) b.Encapsulate(mf.GetComponent<MeshRenderer>().bounds);
            float s = Footprint / Mathf.Max(b.size.x, b.size.z);
            var M = Matrix4x4.Scale(Vector3.one * s) * Matrix4x4.Translate(new Vector3(-b.center.x, -b.min.y, -b.center.z));

            // 메시 에셋 (있으면 같은 오브젝트를 갱신해서 GUID·참조 유지)
            var existing = AssetDatabase.LoadAllAssetsAtPath(MeshAsset).OfType<Mesh>().ToDictionary(m => m.name);
            bool newAsset = existing.Count == 0;
            Mesh baseMesh = GetMesh(existing, "PYR_Desert");
            baseMesh.indexFormat = IndexFormat.UInt32;
            var cis = new List<CombineInstance>();
            foreach (var mf in filters)
                for (int i = 0; i < mf.sharedMesh.subMeshCount; i++)
                    cis.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = i, transform = M * mf.transform.localToWorldMatrix });
            baseMesh.CombineMeshes(cis.ToArray(), true, true);
            baseMesh.RecalculateBounds();

            // 피라미드 층 나누기 (계단 높이 기준, 삼각형을 자르지 않음)
            var T = M * target.transform.localToWorldMatrix;
            var layers = SplitLayers(target.sharedMesh, T, existing, out var origins);

            if (newAsset)
            {
                AssetDatabase.CreateAsset(baseMesh, MeshAsset);
                foreach (var m in layers) AssetDatabase.AddObjectToAsset(m, baseMesh);
            }
            else
            {
                foreach (var m in layers.Concat(new[] { baseMesh }))
                {
                    if (!AssetDatabase.Contains(m)) AssetDatabase.AddObjectToAsset(m, MeshAsset);
                    EditorUtility.SetDirty(m);
                }
            }
            var ghost = GetGhostMaterial();
            AssetDatabase.SaveAssets();

            MakePrefab(baseMesh, layers, origins, mat, ghost, s);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Pyramid] 완료: {layers.Count}층, 축척 {s:F4} → {PrefabPath}");
        }

        static Mesh GetMesh(Dictionary<string, Mesh> existing, string name)
        {
            Mesh m;
            if (!existing.TryGetValue(name, out m)) m = new Mesh { name = name };
            m.Clear();
            return m;
        }

        /// 계단 높이(정점 y 값들)마다 층을 나눈다. 각 층의 원점 = 그 층 바닥 중앙 (피벗)
        static List<Mesh> SplitLayers(Mesh src, Matrix4x4 T, Dictionary<string, Mesh> existing, out List<Vector3> origins)
        {
            var v = src.vertices; var n = src.normals; var uv = src.uv; var tri = src.triangles;
            var levels = v.Select(p => Mathf.Round(p.y * 100f) / 100f).Distinct().OrderBy(y => y).ToList();
            int L = levels.Count - 1;
            System.Func<float, int> levelIdx = y => { int best = 0; for (int i = 1; i < levels.Count; i++) if (Mathf.Abs(levels[i] - y) < Mathf.Abs(levels[best] - y)) best = i; return best; };

            var center = src.bounds.center;
            var res = new List<Mesh>(); origins = new List<Vector3>();
            for (int k = 0; k < L; k++)
            {
                var pos = new List<Vector3>(); var nor = new List<Vector3>(); var uvs = new List<Vector2>(); var ids = new List<int>();
                var map = new Dictionary<int, int>();
                Vector2 anyUv = Vector2.zero; bool hasUv = false;
                for (int t = 0; t < tri.Length; t += 3)
                {
                    float maxY = Mathf.Max(v[tri[t]].y, Mathf.Max(v[tri[t + 1]].y, v[tri[t + 2]].y));
                    int band = Mathf.Max(0, levelIdx(maxY) - 1);
                    if (band != k) continue;
                    for (int j = 0; j < 3; j++)
                    {
                        int vi = tri[t + j]; int ni;
                        if (!map.TryGetValue(vi, out ni))
                        {
                            ni = pos.Count; map[vi] = ni;
                            pos.Add(v[vi]); nor.Add(n.Length == v.Length ? n[vi] : Vector3.up);
                            var u = uv.Length == v.Length ? uv[vi] : Vector2.zero; uvs.Add(u);
                            if (!hasUv) { anyUv = u; hasUv = true; }
                        }
                        ids.Add(ni);
                    }
                }
                // 떼어 놓았을 때 속이 비어 보이지 않게 아래·위 뚜껑 추가
                float y0 = levels[k], y1 = levels[k + 1];
                float outer0 = 0f, inner1 = float.MaxValue;
                foreach (var p in pos)
                {
                    float e = Mathf.Max(Mathf.Abs(p.x - center.x), Mathf.Abs(p.z - center.z));
                    if (Mathf.Abs(p.y - y0) < 0.01f) outer0 = Mathf.Max(outer0, e);
                    if (Mathf.Abs(p.y - y1) < 0.01f) inner1 = Mathf.Min(inner1, e);
                }
                if (k > 0 && outer0 > 0f) Cap(pos, nor, uvs, ids, center, y0, outer0, false, anyUv);
                if (k < L - 1 && inner1 < float.MaxValue && inner1 > 0.001f) Cap(pos, nor, uvs, ids, center, y1, inner1, true, anyUv);

                // 디오라마 좌표로 옮기고, 층 바닥 중앙을 원점으로
                var origin = T.MultiplyPoint3x4(new Vector3(center.x, y0, center.z));
                for (int i = 0; i < pos.Count; i++)
                {
                    pos[i] = T.MultiplyPoint3x4(pos[i]) - origin;
                    nor[i] = T.MultiplyVector(nor[i]).normalized;
                }
                var m = GetMesh(existing, "PYR_Layer_" + (k + 1));
                m.SetVertices(pos); m.SetNormals(nor); m.SetUVs(0, uvs); m.SetTriangles(ids, 0);
                m.RecalculateBounds(); m.RecalculateTangents();
                res.Add(m); origins.Add(origin);
            }
            return res;
        }

        static void Cap(List<Vector3> pos, List<Vector3> nor, List<Vector2> uvs, List<int> ids, Vector3 c, float y, float e, bool up, Vector2 uv)
        {
            int b0 = pos.Count;
            var nn = up ? Vector3.up : Vector3.down;
            pos.Add(new Vector3(c.x - e, y, c.z - e)); pos.Add(new Vector3(c.x - e, y, c.z + e));
            pos.Add(new Vector3(c.x + e, y, c.z + e)); pos.Add(new Vector3(c.x + e, y, c.z - e));
            for (int i = 0; i < 4; i++) { nor.Add(nn); uvs.Add(uv); }
            if (up) ids.AddRange(new[] { b0, b0 + 1, b0 + 2, b0, b0 + 2, b0 + 3 });
            else ids.AddRange(new[] { b0, b0 + 2, b0 + 1, b0, b0 + 3, b0 + 2 });
        }

        static Material GetGhostMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(GhostMat);
            bool isNew = !m;
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (isNew) m = new Material(sh); else m.shader = sh;
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 2f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(0.55f, 0.9f, 1f, 0.3f));
            if (isNew) AssetDatabase.CreateAsset(m, GhostMat); else EditorUtility.SetDirty(m);
            return m;
        }

        static Material FindMat(string name)
        {
            foreach (var g in AssetDatabase.FindAssets(name + " t:Material"))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<Material>(p);
            }
            return null;
        }

        static void MakePrefab(Mesh baseMesh, List<Mesh> layers, List<Vector3> origins, Material mat, Material ghost, float scale)
        {
            var root = new GameObject("P_PyramidRepairTest");
            var repair = root.AddComponent<PyramidRepair>();
            repair.ghostMaterial = ghost;

            // 받침 + 디오라마 바닥
            var dio = new GameObject("Diorama (사막 피라미드)").transform;
            dio.SetParent(root.transform, false);
            dio.localPosition = DioCenter;

            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Board (받침)";
            board.transform.SetParent(dio, false);
            board.transform.localPosition = new Vector3(0, BoardH * 0.5f, 0);
            board.transform.localScale = new Vector3(Footprint + 0.04f, BoardH, Footprint + 0.04f);
            var bm = FindMat("M_Plinth") ?? FindMat("M_Frame");
            if (bm) board.GetComponent<MeshRenderer>().sharedMaterial = bm;

            var scene = new GameObject("Scene (풍경)");
            scene.transform.SetParent(dio, false);
            scene.transform.localPosition = new Vector3(0, BoardH, 0);
            scene.AddComponent<MeshFilter>().sharedMesh = baseMesh;
            scene.AddComponent<MeshRenderer>().sharedMaterial = mat;
            scene.AddComponent<MeshCollider>().sharedMesh = baseMesh;   // 층을 위에 내려놓아도 빠지지 않게

            // 층이 들어갈 자리
            var anchor = new GameObject("PyramidSlots (층 자리)").transform;
            anchor.SetParent(scene.transform, false);
            var targets = new Transform[layers.Count];
            for (int i = 0; i < layers.Count; i++)
            {
                var t = new GameObject("Slot_" + (i + 1)).transform;
                t.SetParent(anchor, false);
                t.localPosition = origins[i];
                targets[i] = t;
            }

            // 흩어진 층 (잡을 수 있음)
            var parts = new GameObject("Layers (흩어진 층)").transform;
            parts.SetParent(root.transform, false);
            var pl = new PyramidLayer[layers.Count];
            var rnd = new System.Random(7);
            for (int i = 0; i < layers.Count; i++)
            {
                var g = new GameObject("Layer_" + (i + 1) + (i == 0 ? " (맨 아래)" : i == layers.Count - 1 ? " (꼭대기)" : ""));
                g.transform.SetParent(parts, false);
                var sc = Scatter[Mathf.Min(i, Scatter.Length - 1)];
                g.transform.localPosition = new Vector3(sc.x, TopY + 0.003f, sc.y);
                g.transform.localRotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 40f - 20f, 0);
                g.AddComponent<MeshFilter>().sharedMesh = layers[i];
                g.AddComponent<MeshRenderer>().sharedMaterial = mat;
                var col = g.AddComponent<MeshCollider>(); col.sharedMesh = layers[i]; col.convex = true;
                var rb = g.AddComponent<Rigidbody>();
                rb.mass = 0.3f + 0.2f * (layers.Count - i);
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                var grab = g.AddComponent<XRGrabInteractable>();
                grab.useDynamicAttach = true;
                grab.throwOnDetach = false;
                var layer = g.AddComponent<PyramidLayer>();
                layer.index = i;
                pl[i] = layer;
            }
            repair.layers = pl;
            repair.targets = targets;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
        }
    }
}
