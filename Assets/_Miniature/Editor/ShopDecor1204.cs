using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Miniature.EditorTools
{
    /// <summary>
    /// 1204b: ① 식물 퀄리티 (화분·창가 화단·문 앞 화분: 동그란 덩어리 → 잎·꽃잎 모양)
    ///        ② 상점마다 특색 있는 꾸밈 (돌출 간판 + 아이콘 + 랜턴, 가게 앞 소품)
    ///        ③ 미니어처 수리점 문 안쪽 출입 종
    /// 만든 것은 모두 "(1204b)" 이름의 오브젝트, 원래 것은 숨김(DecorHidden 표시) → 되돌리기 메뉴로 원래대로.
    /// 유료 에셋 없음: 모양은 전부 코드로 만든 로우폴리 메시.
    /// </summary>
    public static class ShopDecor1204
    {
        const string Menu = "Tools/Miniature/가게 꾸밈·식물 (1204b)/";
        const string MeshDir = "Assets/_Miniature/Meshes/Decor1204";
        const string MatDir = "Assets/_Miniature/Materials/Decor1204";
        const string Tag = " (1204b)";

        // ==================================================================
        [MenuItem(Menu + "전부 적용 (식물 + 상점 꾸밈 + 출입 종)")]
        public static void ApplyAll()
        {
            Revert(false);
            AssetDatabase.DeleteAsset(MeshDir);   // 예전에 구운 메시 정리
            meshes.Clear(); mats.Clear();
            EnsureFolders();
            int p = Plants();
            int d = Decorate();
            bool b = DoorBell();
            TomShop();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[꾸밈 1204b] 식물 {p}개 · 상점 꾸밈 {d}곳 · 출입 종 {(b ? "설치" : "못 찾음")}. 씬 저장(Ctrl+S) 필요");
        }

        [MenuItem(Menu + "미니어처 수리점 정면만 다시 꾸미기")]
        public static void TomShopOnly()
        {
            var old = GameObject.Find("--WORKSHOP (수리점)--/Room/TomFront" + Tag);
            if (old) Undo.DestroyObjectImmediate(old);
            EnsureFolders(); TomShop();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        [MenuItem(Menu + "상점 꾸밈만 다시 만들기 (부품 분리)")]
        public static void RebuildDecor()
        {
            EnsureFolders();
            var kill = new List<GameObject>();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t && (t.name == "Decor" + Tag || t.name == "TomFront" + Tag)) kill.Add(t.gameObject);
            foreach (var g in kill) Undo.DestroyObjectImmediate(g);
            int d = Decorate();
            TomShop();
            PotsMenu();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[꾸밈 1204h] 상점 {d}곳 + 미니어처 수리점 정면 다시 만듦 (간판·받침대·랜턴 등 부품 분리). 씬 저장(Ctrl+S) 필요");
        }

        [MenuItem(Menu + "되돌리기")]
        public static void RevertMenu() { Revert(true); }

        static void Revert(bool log)
        {
            int n = 0;
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in all)
                if (t && t.name.EndsWith(Tag)) { Undo.DestroyObjectImmediate(t.gameObject); n++; }
            foreach (var h in Object.FindObjectsByType<DecorHidden>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                h.gameObject.SetActive(true);
                Undo.DestroyObjectImmediate(h);
            }
            if (log)
            {
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                Debug.Log($"[꾸밈 1204b] 되돌림: 만든 오브젝트 {n}개 지움, 원래 식물 다시 보임. 씬 저장(Ctrl+S) 필요");
            }
        }

        static void Hide(GameObject g)
        {
            if (!g.GetComponent<DecorHidden>()) Undo.AddComponent<DecorHidden>(g);
            Undo.RecordObject(g, "hide"); g.SetActive(false);
        }

        static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.CreateFolder("Assets/_Miniature/Meshes", "Decor1204");
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/_Miniature/Materials", "Decor1204");
        }

        // ==================================================================
        // 재질 (단색, 로우폴리)
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static Material M(string name, Color c, float smooth = 0.25f, float metal = 0f, Color? emit = null)
        {
            if (mats.TryGetValue(name, out var cached) && cached) return cached;
            var path = $"{MatDir}/M_D_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            if (emit.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit.Value); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            EditorUtility.SetDirty(m);
            mats[name] = m;
            return m;
        }
        static Material Col(Color c, string hint = "c") => M(hint + "_" + ColorUtility.ToHtmlStringRGB(c), c);
        static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }

        static Material LeafA => M("LeafA", H("4E8A3A"), 0.3f);
        static Material LeafB => M("LeafB", H("3A6E2E"), 0.3f);
        static Material LeafC => M("LeafC", H("6FA347"), 0.3f);
        static Material Stem => M("Stem", H("4C6E2C"), 0.2f);
        static Material Terracotta => M("Terracotta", H("B8643C"), 0.2f);
        static Material Soil => M("Soil", H("4A3424"), 0.05f);
        static Material Iron => M("Iron", H("2E2E33"), 0.45f, 0.6f);
        static Material Brass => M("Brass", H("C9A042"), 0.7f, 0.85f);
        static Material WoodD => M("WoodD", H("5A3A24"), 0.3f);
        static Material WoodL => M("WoodL", H("A57A4E"), 0.3f);
        static Material White => M("White", H("F2EFE8"), 0.3f);
        static Material Black => M("Black", H("1E1E22"), 0.4f);
        static Material Glow => M("LanternGlow", H("FFE2A0"), 0.6f, 0f, H("FFC870") * 1.6f);

        // ==================================================================
        // 로우폴리 기본 메시 (각진 면 = 로우폴리 느낌)
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        static Mesh Flat(string key, List<Vector3> v, List<int> tri)
        {
            var fv = new List<Vector3>(); var ft = new List<int>();
            for (int i = 0; i < tri.Count; i++) { fv.Add(v[tri[i]]); ft.Add(i); }
            var m = new Mesh { name = key, hideFlags = HideFlags.HideAndDontSave }; // 저장하는 동안 Unity 가 '안 쓰는 메시'로 보고 해제하지 않게
            m.SetVertices(fv); m.SetTriangles(ft, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Mesh Box => Resources.GetBuiltinResource<Mesh>("Cube.fbx");

        /// 원기둥 (높이 1, 지름 1, 바닥이 y=0). top 비율로 원뿔대
        static Mesh Cyl(int n = 10, float top = 1f)
        {
            var key = $"cyl{n}_{top:F2}";
            if (meshes.TryGetValue(key, out var mm) && mm) return mm;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                v.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f));
                v.Add(new Vector3(Mathf.Cos(a) * 0.5f * top, 1f, Mathf.Sin(a) * 0.5f * top));
            }
            int c0 = v.Count; v.Add(Vector3.zero); int c1 = v.Count; v.Add(Vector3.up);
            for (int i = 0; i < n; i++)
            {
                int a = i * 2, b = ((i + 1) % n) * 2;
                t.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
                t.AddRange(new[] { c0, a, b });
                t.AddRange(new[] { c1, b + 1, a + 1 });
            }
            return meshes[key] = Flat(key, v, t);
        }

        /// 각진 공 (지름 1, 가운데 원점)
        static Mesh Ico
        {
            get
            {
                if (meshes.TryGetValue("ico", out var mm) && mm) return mm;
                float p = (1f + Mathf.Sqrt(5f)) / 2f;
                var v = new List<Vector3> {
                    new Vector3(-1,p,0), new Vector3(1,p,0), new Vector3(-1,-p,0), new Vector3(1,-p,0),
                    new Vector3(0,-1,p), new Vector3(0,1,p), new Vector3(0,-1,-p), new Vector3(0,1,-p),
                    new Vector3(p,0,-1), new Vector3(p,0,1), new Vector3(-p,0,-1), new Vector3(-p,0,1) };
                int[] f = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
                // 한 번 나눠서 조금 더 둥글게
                var tri = new List<int>(); var mid = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mid.TryGetValue(k, out var i)) return i;
                    v.Add(((v[a] + v[b]) * 0.5f)); return mid[k] = v.Count - 1;
                }
                for (int i = 0; i < f.Length; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    tri.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized * 0.5f;
                // Unity 는 시계 방향이 앞면 → 감는 방향 뒤집기
                for (int i = 0; i < tri.Count; i += 3) { int s = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = s; }
                return meshes["ico"] = Flat("ico", v, tri);
            }
        }

        /// 잎 (길이 1, +z 방향으로 뻗음, 아래로 휘어짐, 양면). w = 폭 비율, bend = 휘는 정도
        static Mesh Leaf(float w = 0.38f, float bend = 0.35f, int seg = 5)
        {
            var key = $"leaf{w:F2}_{bend:F2}_{seg}";
            if (meshes.TryGetValue(key, out var mm) && mm) return mm;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float s = i / (float)seg;
                float width = w * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.04f, 0.985f, s))), 0.75f) * 0.5f; // sin(π) 가 아주 작은 음수 → Pow 가 NaN 이 되던 문제
                float y = -bend * s * s;
                float fold = width * 0.35f; // 가운데 잎맥이 살짝 솟음
                v.Add(new Vector3(-width, y, s)); v.Add(new Vector3(0f, y + fold, s)); v.Add(new Vector3(width, y, s));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 3, b = a + 3;
                t.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b, a + 1, a + 2, b + 2, a + 1, b + 2, b + 1 });
            }
            int n = t.Count;
            for (int i = 0; i < n; i += 3) t.AddRange(new[] { t[i], t[i + 2], t[i + 1] }); // 뒷면
            return meshes[key] = Flat(key, v, t);
        }

        // ==================================================================
        /// 여러 조각을 재질별로 모아 한 메시로 굽기 (그리기 호출 줄이기)
        class Builder
        {
            readonly Dictionary<Material, List<CombineInstance>> parts = new Dictionary<Material, List<CombineInstance>>();
            /// 1204c: 이 소품의 기준점 (오브젝트 위치). 메시는 이 점 기준으로 구워져서 따로 옮길 수 있음
            public Vector3 pivot;
            /// 1204c: 이 소품의 충돌 상자 (부모 기준 좌표)
            public List<Bounds> cols = new List<Bounds>();
            public void Add(Mesh m, Matrix4x4 x, Material mat)
            {
                x = Matrix4x4.Translate(-pivot) * x;
                if (!parts.TryGetValue(mat, out var l)) parts[mat] = l = new List<CombineInstance>();
                l.Add(new CombineInstance { mesh = m, transform = x });
            }
            public void Box(Material mat, Vector3 c, Vector3 s, Quaternion? r = null) => Add(ShopDecor1204.Box, Matrix4x4.TRS(c, r ?? Quaternion.identity, s), mat);
            public void Ball(Material mat, Vector3 c, Vector3 s, Quaternion? r = null) => Add(Ico, Matrix4x4.TRS(c, r ?? Quaternion.identity, s), mat);
            /// 바닥 중심 c 에서 위로 높이 h, 지름 d 원기둥 (rot 로 눕히기)
            public void Cyl(Material mat, Vector3 c, float d, float h, Quaternion? r = null, int n = 10, float top = 1f) => Add(ShopDecor1204.Cyl(n, top), Matrix4x4.TRS(c, r ?? Quaternion.identity, new Vector3(d, h, d)), mat);
            public bool Empty => parts.Count == 0;

            /// 1204d: 이미 있는 오브젝트(사용자가 옮겼을 수 있음)의 모양만 바꿈 → 위치 유지
            public void Into(GameObject g, string name)
            {
                if (Empty || !g) return;
                var mesh = BuildMesh(name, out var ms);
                Undo.RecordObject(g.GetComponent<MeshFilter>(), "decor"); Undo.RecordObject(g.GetComponent<MeshRenderer>(), "decor");
                g.GetComponent<MeshFilter>().sharedMesh = mesh;
                g.GetComponent<MeshRenderer>().sharedMaterials = ms;
            }

            Mesh BuildMesh(string name, out Material[] matsOut)
            {
                var subs = new List<CombineInstance>(); var ms = new List<Material>();
                foreach (var kv in parts)
                {
                    var sub = new Mesh { indexFormat = IndexFormat.UInt32 };
                    sub.CombineMeshes(kv.Value.ToArray(), true, true);
                    subs.Add(new CombineInstance { mesh = sub, transform = Matrix4x4.identity });
                    ms.Add(kv.Key);
                }
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(subs.ToArray(), false, false);
                mesh.RecalculateBounds();
                if (mesh.vertexCount == 0) Debug.LogWarning("[꾸밈 1204b] 빈 메시: " + name);
                var safe = name.Replace("/", "_").Replace(" ", "_").Replace("(", "").Replace(")", "");
                AssetDatabase.CreateAsset(mesh, AssetDatabase.GenerateUniqueAssetPath($"{MeshDir}/{safe}.asset"));
                matsOut = ms.ToArray();
                return mesh;
            }

            public GameObject Bake(Transform parent, string name, bool collider = false)
            {
                if (Empty) return null;
                var subs = new List<CombineInstance>(); var ms = new List<Material>();
                foreach (var kv in parts)
                {
                    var sub = new Mesh { indexFormat = IndexFormat.UInt32 };
                    sub.CombineMeshes(kv.Value.ToArray(), true, true);
                    subs.Add(new CombineInstance { mesh = sub, transform = Matrix4x4.identity });
                    ms.Add(kv.Key);
                }
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(subs.ToArray(), false, false);
                mesh.RecalculateBounds();
                if (mesh.vertexCount == 0) Debug.LogWarning("[꾸밈 1204b] 빈 메시: " + name);
                var safe = name.Replace("/", "_").Replace(" ", "_").Replace("(", "").Replace(")", "");
                var path = AssetDatabase.GenerateUniqueAssetPath($"{MeshDir}/{safe}.asset");
                AssetDatabase.CreateAsset(mesh, path);
                var g = new GameObject(name + Tag);
                Undo.RegisterCreatedObjectUndo(g, "decor");
                g.transform.SetParent(parent, false);
                g.transform.localPosition = pivot;
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = g.AddComponent<MeshRenderer>();
                mr.sharedMaterials = ms.ToArray();
                if (collider) { var bc = g.AddComponent<BoxCollider>(); bc.center = mesh.bounds.center; bc.size = mesh.bounds.size; }
                foreach (var cb in cols) { var bc = g.AddComponent<BoxCollider>(); bc.center = cb.center - pivot; bc.size = cb.size; }
                return g;
            }
        }

        static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        // ==================================================================
        // ① 식물
        // ==================================================================
        static int Plants()
        {
            int n = 0;
            var rnd = new System.Random(1204);
            // (a) 창가 화단: 동그란 덩어리(PlanterLeaf) → 잎 무더기 + 꽃 + 늘어진 덩굴
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t.name != "Planter" || !t.parent || t.parent.name != "UP (1204)") continue;
                var shop = t.parent.parent;
                if (!Front(shop, out var origin, out var outDir)) continue;
                var blobs = new List<GameObject>(); var flowerMats = new List<Material>();
                foreach (Transform c in t.parent)
                    if (c.name == "PlanterLeaf")
                    {
                        var cr = c.GetComponent<Renderer>();
                        if (!cr || (cr.bounds.center - t.position).magnitude > 1.5f) continue;
                        if (!cr.bounds.Intersects(Grow(t.GetComponent<Renderer>().bounds, 0.15f))) continue;
                        blobs.Add(c.gameObject);
                        var fm = cr.sharedMaterial;
                        if (fm && fm.name.Contains("Flower")) flowerMats.Add(Col(fm.GetColor("_BaseColor"), "Petal"));
                    }
                if (blobs.Count == 0) continue;
                PlanterBox(t, outDir, flowerMats, rnd);
                foreach (var g in blobs) Hide(g);
                n++;
            }
            // (b) 가게 안 화분: 공 모양 잎 → 넓은 잎이 퍼진 관엽식물
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t.name != "PottedPlant") continue;
                var soil = t.Find("Soil"); if (!soil) continue;
                var leaves = new List<GameObject>(); Bounds lb = default; bool any = false;
                foreach (Transform c in t) if (c.name == "Leaf") { leaves.Add(c.gameObject); var b = c.GetComponent<Renderer>().bounds; if (!any) { lb = b; any = true; } else lb.Encapsulate(b); }
                if (!any) continue;
                var sb = soil.GetComponent<Renderer>().bounds;
                var b2 = new Builder();
                var baseP = t.InverseTransformPoint(new Vector3(sb.center.x, sb.max.y, sb.center.z));
                float hgt = (lb.max.y - sb.max.y) / Mathf.Abs(t.lossyScale.y);
                float rad = Mathf.Max(lb.size.x, lb.size.z) * 0.5f / Mathf.Abs(t.lossyScale.x);
                Rosette(b2, baseP, hgt, rad, rnd, 14);
                b2.Bake(t, "Plant");
                foreach (var g in leaves) Hide(g);
                n++;
            }
            // (c) 길가 문 앞 화분 나무·시청 앞 덤불 (한 덩어리 모델) → 화분 + 잎이 빽빽한 둥근 나무
            foreach (var name in new[] { "Pot_ShopDoor", "Bush_CityHall" })
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                {
                    if (t.name != name || t.GetComponent<DecorHidden>()) continue;
                    var r = t.GetComponent<Renderer>(); if (!r) continue;
                    var b = r.bounds;
                    var host = new GameObject(name + "_새 식물" + Tag).transform;
                    Undo.RegisterCreatedObjectUndo(host.gameObject, "decor");
                    host.SetParent(t.parent, false); host.position = new Vector3(b.center.x, b.min.y, b.center.z);
                    var bb = new Builder();
                    bool pot = name.StartsWith("Pot");
                    float potH = pot ? b.size.y * 0.32f : 0f, potD = pot ? Mathf.Min(b.size.x, b.size.z) * 0.62f : 0f;
                    if (pot)
                    {
                        bb.Cyl(Terracotta, Vector3.zero, potD, potH, null, 12, 1.18f);
                        bb.Cyl(Terracotta, new Vector3(0, potH - 0.05f, 0), potD * 1.25f, 0.06f, null, 12);
                        bb.Cyl(Soil, new Vector3(0, potH - 0.02f, 0), potD * 1.05f, 0.03f, null, 12);
                        bb.Cyl(WoodD, new Vector3(0, potH, 0), 0.05f, b.size.y * 0.25f, null, 6);
                    }
                    float crownR = Mathf.Min(b.size.x, b.size.z) * (pot ? 0.5f : 0.55f);
                    var crown = new Vector3(0, pot ? b.size.y - crownR * 0.95f : crownR * 0.85f, 0);
                    Crown(bb, crown, crownR, rnd, pot ? 70 : 90);
                    bb.Bake(host, "Shrub", true);
                    Hide(t.gameObject);
                    n++;
                }
            return n;
        }

        static Bounds Grow(Bounds b, float m) { b.Expand(m); return b; }

        /// 창가 화단 한 개: 화단 위쪽 면을 따라 잎 무더기 + 꽃, 바깥쪽 모서리로 덩굴이 늘어짐
        static void PlanterBox(Transform planter, Vector3 outDir, List<Material> flowers, System.Random rnd)
        {
            var b = planter.GetComponent<Renderer>().bounds;
            var host = new GameObject("PlanterPlants" + Tag).transform;
            Undo.RegisterCreatedObjectUndo(host.gameObject, "decor");
            host.SetParent(planter.parent, false);
            host.position = new Vector3(b.center.x, b.max.y - 0.01f, b.center.z);
            host.rotation = Quaternion.LookRotation(outDir, Vector3.up);
            // 화단 길이 방향 = 로컬 x, 바깥 = 로컬 z
            var size = Quaternion.Inverse(host.rotation) * b.size;
            float len = Mathf.Abs(size.x), dep = Mathf.Abs(size.z);
            var bb = new Builder();
            int clusters = Mathf.Max(3, Mathf.RoundToInt(len / 0.13f));
            for (int i = 0; i < clusters; i++)
            {
                float x = Mathf.Lerp(-len * 0.45f, len * 0.45f, (i + 0.5f) / clusters) + R(rnd, -0.03f, 0.03f);
                float z = R(rnd, -dep * 0.25f, dep * 0.2f);
                Rosette(bb, new Vector3(x, 0f, z), R(rnd, 0.08f, 0.14f), R(rnd, 0.07f, 0.11f), rnd, 7);
                if (flowers.Count > 0 && rnd.NextDouble() < 0.75)
                {
                    var fm = flowers[rnd.Next(flowers.Count)];
                    int stems = rnd.Next(1, 3);
                    for (int s = 0; s < stems; s++)
                        Flower(bb, new Vector3(x + R(rnd, -0.04f, 0.04f), 0f, z + R(rnd, -0.03f, 0.03f)), R(rnd, 0.1f, 0.18f), R(rnd, 0.045f, 0.065f), fm, rnd);
                }
                // 바깥 모서리로 늘어지는 덩굴
                if (rnd.NextDouble() < 0.45) Vine(bb, new Vector3(x, 0.01f, dep * 0.5f), R(rnd, 0.12f, 0.3f), rnd);
            }
            bb.Bake(host, "Planter");
        }

        /// 잎이 둥글게 퍼진 무더기 (가운데 base, 높이 h, 퍼짐 반지름 r)
        static void Rosette(Builder bb, Vector3 basePos, float h, float r, System.Random rnd, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float yaw = i * (360f / count) + R(rnd, -18f, 18f);
                bool inner = i % 3 == 0;
                float tilt = inner ? R(rnd, -70f, -50f) : R(rnd, -40f, -15f);   // 위로 든 각도
                float L = Mathf.Sqrt(h * h + r * r) * (inner ? R(rnd, 0.75f, 0.95f) : R(rnd, 0.85f, 1.1f));
                var rot = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(tilt, 0f, 0f);
                var mat = (i % 3) switch { 0 => LeafC, 1 => LeafA, _ => LeafB };
                bb.Add(Leaf(R(rnd, 0.32f, 0.45f), R(rnd, 0.25f, 0.5f)), Matrix4x4.TRS(basePos, rot, Vector3.one * L), mat);
            }
        }

        /// 줄기 + 꽃잎 5장 + 꽃술
        static void Flower(Builder bb, Vector3 basePos, float h, float d, Material petal, System.Random rnd)
        {
            var lean = Quaternion.Euler(R(rnd, -12f, 12f), 0f, R(rnd, -12f, 12f));
            bb.Cyl(Stem, basePos, 0.006f, h, lean, 5);
            var top = basePos + lean * Vector3.up * h;
            float yaw0 = R(rnd, 0f, 72f);
            for (int i = 0; i < 5; i++)
            {
                var rot = lean * Quaternion.Euler(0f, yaw0 + i * 72f, 0f) * Quaternion.Euler(-25f, 0f, 0f);
                bb.Add(Leaf(0.8f, -0.15f, 3), Matrix4x4.TRS(top, rot, Vector3.one * d * 0.55f), petal);
            }
            bb.Ball(M("FlowerCenter", H("F2C230"), 0.3f), top + lean * Vector3.up * 0.004f, Vector3.one * d * 0.3f);
            // 줄기 중간에 잎 하나
            var mid = basePos + lean * Vector3.up * h * 0.45f;
            bb.Add(Leaf(0.4f, 0.2f, 3), Matrix4x4.TRS(mid, Quaternion.Euler(-30f, R(rnd, 0f, 360f), 0f), Vector3.one * h * 0.35f), LeafA);
        }

        /// 화단 모서리에서 아래로 늘어지는 덩굴 (작은 잎이 줄줄이)
        static void Vine(Builder bb, Vector3 start, float length, System.Random rnd)
        {
            int n = Mathf.Max(3, Mathf.RoundToInt(length / 0.035f));
            var p = start;
            for (int i = 0; i < n; i++)
            {
                p += new Vector3(R(rnd, -0.008f, 0.008f), -length / n, 0.004f);
                var rot = Quaternion.Euler(R(rnd, -10f, 40f), (i % 2 == 0 ? 50f : -50f) + R(rnd, -20f, 20f), 0f);
                bb.Add(Leaf(0.6f, 0.15f, 3), Matrix4x4.TRS(p, rot, Vector3.one * R(rnd, 0.03f, 0.045f)), i % 2 == 0 ? LeafA : LeafB);
            }
        }

        /// 잎이 빽빽한 둥근 수관 (공 표면에서 바깥을 향해 잎을 꽂음)
        static void Crown(Builder bb, Vector3 c, float r, System.Random rnd, int count)
        {
            bb.Add(Clump(0), Matrix4x4.TRS(c, Quaternion.identity, Vector3.one * r * 1.2f), LeafB);   // 속 (작게: 잎을 덮지 않게)
            for (int i = 0; i < count; i++)
            {
                var dir = Random3(rnd);
                if (dir.y < -0.55f) dir.y = -dir.y * 0.4f;
                var p = c + dir.normalized * r * 0.72f;
                var rot = Quaternion.LookRotation(dir.normalized + Vector3.up * 0.25f) * Quaternion.Euler(-15f, 0f, R(rnd, 0f, 360f));
                var mat = dir.y > 0.3f ? LeafC : (rnd.NextDouble() < 0.5 ? LeafA : LeafB);
                bb.Add(Leaf(R(rnd, 0.45f, 0.6f), R(rnd, 0.1f, 0.3f)), Matrix4x4.TRS(p, rot, Vector3.one * r * R(rnd, 0.5f, 0.7f)), mat);
            }
        }

        static Vector3 Random3(System.Random r)
        {
            Vector3 v;
            do v = new Vector3(R(r, -1, 1), R(r, -1, 1), R(r, -1, 1)); while (v.sqrMagnitude > 1f || v.sqrMagnitude < 0.05f);
            return v.normalized;
        }

        // ==================================================================
        // ② 상점 꾸밈
        // ==================================================================
        /// 상점 정면: 문이 있는 쪽 벽면, 문 아래 바닥 높이의 한 점과 바깥 방향
        static bool Front(Transform shop, out Vector3 origin, out Vector3 outDir)
        {
            origin = default; outDir = default;
            if (!shop) return false;
            var body = shop.Find("Body"); var door = shop.Find("Door");
            if (!body || !door) return false;
            var b = body.GetComponent<Renderer>().bounds;
            var d = door.GetComponent<Renderer>().bounds.center;
            float[] dist = { Mathf.Abs(d.x - b.max.x), Mathf.Abs(d.x - b.min.x), Mathf.Abs(d.z - b.max.z), Mathf.Abs(d.z - b.min.z) };
            int k = 0; for (int i = 1; i < 4; i++) if (dist[i] < dist[k]) k = i;
            outDir = k switch { 0 => Vector3.right, 1 => Vector3.left, 2 => Vector3.forward, _ => Vector3.back };
            float face = k switch { 0 => b.max.x, 1 => b.min.x, 2 => b.max.z, _ => b.min.z };
            origin = k < 2 ? new Vector3(face, 0f, d.z) : new Vector3(d.x, 0f, face);
            // 바닥 높이 (인도)
            if (Physics.Raycast(origin + outDir * 0.6f + Vector3.up * 2f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)) origin.y = hit.point.y;
            return true;
        }

        class Shop
        {
            public Transform t; public string name; public Transform root;
            public float left, right;   // 문 기준 벽면 범위 (로컬 x)
            public int side;            // 넓은 쪽 방향 (+1/-1): 가게 앞 소품 놓는 쪽
            public System.Random rnd;
            public Builder b = new Builder();
            public List<Bounds> groundBoxes = new List<Bounds>();
            /// 1204c: 눈에 보이는 소품 하나 = 오브젝트 하나
            public List<KeyValuePair<string, Builder>> groups = new List<KeyValuePair<string, Builder>>();
            /// 1204h: 아이템(부모 오브젝트) = 부품(자식 오브젝트) 여러 개. 부모를 잡으면 통째로, 자식을 잡으면 그 부품만 옮길 수 있음
            public class Item { public string name; public Vector3 pivot; public List<KeyValuePair<string, Builder>> parts = new List<KeyValuePair<string, Builder>>(); }
            public List<Item> items = new List<Item>();
            public Builder New(string n, Vector3 pivot)
            {
                var it = new Item { name = n, pivot = pivot }; items.Add(it);
                b = new Builder { pivot = pivot }; it.parts.Add(new KeyValuePair<string, Builder>(n, b));
                groups.Add(new KeyValuePair<string, Builder>(n, b));
                return b;
            }
            /// 지금 아이템에 새 부품 추가 (첫 부품이 아직 비어 있으면 그 이름만 바꿈)
            public Builder Part(string n, Vector3 pivot)
            {
                if (items.Count == 0) return New(n, pivot);
                var it = items[items.Count - 1];
                if (it.parts.Count == 1 && it.parts[0].Value.Empty) { b = it.parts[0].Value; b.pivot = pivot; it.parts[0] = new KeyValuePair<string, Builder>(n, b); return b; }
                b = new Builder { pivot = pivot }; it.parts.Add(new KeyValuePair<string, Builder>(n, b));
                return b;
            }
            public Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        }

        static int Decorate()
        {
            var shops = GameObject.Find("--STREET (주변 번화가)--/Shops (상점)");
            if (!shops) return 0;
            int n = 0;
            foreach (Transform t in shops.transform)
            {
                if (!Front(t, out var origin, out var outDir)) continue;
                var s = new Shop { t = t, name = t.name, rnd = new System.Random(t.name.GetHashCode()) };
                var root = new GameObject("Decor" + Tag).transform;
                Undo.RegisterCreatedObjectUndo(root.gameObject, "decor");
                root.SetParent(t, true);
                root.SetPositionAndRotation(origin, Quaternion.LookRotation(outDir, Vector3.up));
                s.root = root;
                var bb = t.Find("Body").GetComponent<Renderer>().bounds;
                float a = root.InverseTransformPoint(bb.min).x, c = root.InverseTransformPoint(bb.max).x;
                s.left = Mathf.Min(a, c); s.right = Mathf.Max(a, c);
                s.side = Mathf.Abs(s.right) > Mathf.Abs(s.left) ? 1 : -1;
                Theme(s);
                n++;
            }
            return n;
        }

        // ---- 공통 조각 ----
        /// 돌출 간판: 벽에서 튀어나온 쇠 받침 + 양면 판 + 아래 매달린 랜턴. 아이콘은 icon 이 판 가운데 기준으로 그림
        static void BladeSign(Shop s, Color board, System.Action<Builder, Vector3> icon)
        {
            // 문 옆 좁은 쪽(벽 끝) 0.7m, 그쪽이 좁으면 넓은 쪽 1.6m
            float room = s.side > 0 ? -s.left : s.right;
            float x = room > 0.9f ? -s.side * Mathf.Min(0.75f, room - 0.25f) : s.side * 1.6f;
            float y = 3.05f;
            var b = s.New("돌출 간판", s.P(x, y, 0.3f));
            b = s.Part("받침대", s.P(x, y + 0.3f, 0.3f));
            b.Box(Iron, s.P(x, y + 0.36f, 0.4f), new Vector3(0.03f, 0.03f, 0.8f));            // 위 받침대
            b.Box(Iron, s.P(x, y + 0.2f, 0.06f), new Vector3(0.05f, 0.45f, 0.06f));           // 벽 고정판
            b.Box(Iron, s.P(x, y + 0.26f, 0.22f), new Vector3(0.025f, 0.025f, 0.36f), Quaternion.Euler(-25f, 0, 0)); // 사선 받침
            for (int i = 0; i < 2; i++) b.Box(Iron, s.P(x, y + 0.33f, 0.28f + i * 0.4f), new Vector3(0.01f, 0.06f, 0.01f)); // 고리
            var bc = s.P(x, y, 0.48f);
            b = s.Part("간판 판", bc);
            b.Box(Col(board, "Board"), bc, new Vector3(0.05f, 0.56f, 0.56f));
            b.Box(WoodD, bc, new Vector3(0.045f, 0.6f, 0.6f));                                 // 테두리
            icon?.Invoke(b, bc);
            // 랜턴 (받침대 끝에 매달림)
            b = s.Part("랜턴", s.P(x, y + 0.24f, 0.86f)); Lantern(b, s.P(x, y + 0.36f, 0.86f));
        }

        static void Lantern(Builder b, Vector3 hook)
        {
            b.Cyl(Iron, hook - new Vector3(0, 0.12f, 0), 0.008f, 0.12f, null, 4);
            var top = hook - new Vector3(0, 0.12f, 0);
            b.Cyl(Iron, top - new Vector3(0, 0.05f, 0), 0.13f, 0.05f, null, 6, 0.3f);           // 지붕
            b.Cyl(Glow, top - new Vector3(0, 0.2f, 0), 0.1f, 0.15f, null, 6);                  // 빛나는 유리
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                b.Box(Iron, top + new Vector3(Mathf.Cos(a) * 0.05f, -0.125f, Mathf.Sin(a) * 0.05f), new Vector3(0.008f, 0.15f, 0.008f));
            }
            b.Cyl(Iron, top - new Vector3(0, 0.22f, 0), 0.11f, 0.02f, null, 6);                 // 바닥
        }

        /// 아이콘을 간판 양면에 붙이는 도우미: 판 기준 (u=바깥쪽 z, v=위 y) 2D 좌표로 그림. 두께는 x
        static void IBox(Builder b, Vector3 c, Material m, float u, float v, float w, float h, float rot = 0f, float th = 0.075f)
            => b.Box(m, c + new Vector3(0, v, u), new Vector3(th, h, w), Quaternion.Euler(rot, 0, 0));
        static void IDisk(Builder b, Vector3 c, Material m, float u, float v, float d, float th = 0.075f, int n = 12)
            => b.Cyl(m, c + new Vector3(-th * 0.5f, v, u), d, th, Quaternion.Euler(0, 0, -90f), n);
        static void IBall(Builder b, Vector3 c, Material m, float u, float v, float d, float th = 0.08f)
            => b.Ball(m, c + new Vector3(0, v, u), new Vector3(th, d, d));

        static Material C(string hex) => Col(H(hex), "D");

        /// 가게 앞 바닥 소품 자리 (문에서 넓은 쪽으로 dist m, 벽에서 z m)
        static Vector3 Spot(Shop s, float dist, float z = 0.35f, float y = 0f) => new Vector3(s.side * dist, y, z);

        static void Theme(Shop s)
        {
            var n = s.name; var b = s.b; var r = s.rnd;
            if (n.Contains("카페")) { BladeSign(s, H("2F5D50"), (q, c) => { IBox(q, c, White, 0f, -0.05f, 0.24f, 0.2f); IDisk(q, c, White, 0.15f, -0.03f, 0.11f); IBox(q, c, WoodL, 0f, -0.17f, 0.32f, 0.03f); IBox(q, c, White, -0.04f, 0.12f, 0.03f, 0.08f, 15f); IBox(q, c, White, 0.04f, 0.13f, 0.03f, 0.08f, -15f); }); ABoard(s, 1.2f, H("23302C")); CafeSet(s, 2.6f); PotPair(s); }
            else if (n.Contains("서점")) { BladeSign(s, H("6B3B2A"), (q, c) => Book(q, c)); BookCart(s, 1.6f); Bench(s, 3.4f); }
            else if (n.Contains("백화점")) { BladeSign(s, H("8A1E2B"), (q, c) => { IDisk(q, c, Brass, 0, 0, 0.36f); IBox(q, c, C("8A1E2B"), 0, 0, 0.16f, 0.16f, 45f, 0.085f); }); Banners(s); PotPair(s); }
            else if (n.Contains("꽃집")) { BladeSign(s, H("F4E6E8"), (q, c) => FlowerIcon(q, c)); FlowerStand(s, 1.4f); Buckets(s, 2.6f); }
            else if (n.Contains("빵집") || n.Contains("제과점")) { BladeSign(s, H("F1DDB5"), (q, c) => { IBall(q, c, C("C98A3E"), 0, 0, 0.3f); IBall(q, c, C("A8692A"), -0.06f, 0.02f, 0.06f, 0.085f); IBall(q, c, C("A8692A"), 0.05f, 0.03f, 0.06f, 0.085f); }); BreadTable(s, 1.6f); ABoard(s, 3.0f, H("2B2420")); }
            else if (n.Contains("편의점")) { BladeSign(s, H("1F6FB2"), (q, c) => { IBox(q, c, White, 0, -0.04f, 0.12f, 0.26f); IBox(q, c, White, 0, 0.13f, 0.06f, 0.08f); IBox(q, c, C("E0402E"), 0, -0.02f, 0.125f, 0.07f, 0, 0.085f); }); Cooler(s, 1.5f); Trash(s, 2.6f); }
            else if (n.Contains("약국")) { BladeSign(s, H("FFFFFF"), (q, c) => { var g = M("PharmaGlow", H("2FB84E"), 0.4f, 0, H("2FB84E") * 1.2f); IBox(q, c, g, 0, 0, 0.36f, 0.12f); IBox(q, c, g, 0, 0, 0.12f, 0.36f); }); PotPair(s); Bench(s, 2.4f); }
            else if (n.Contains("장난감")) { BladeSign(s, H("FFD447"), (q, c) => { var star = C("E0402E"); for (int i = 0; i < 5; i++) IBox(q, c, star, 0, 0, 0.1f, 0.3f, i * 36f); }); Balloons(s, 1.4f); Crates(s, 2.6f, "toy"); }
            else if (n.Contains("시계방")) { BladeSign(s, H("2B2B33"), (q, c) => { IDisk(q, c, Brass, 0, 0, 0.44f); IDisk(q, c, White, 0, 0, 0.38f, 0.085f); IBox(q, c, Black, 0, 0.06f, 0.02f, 0.13f, 0, 0.095f); IBox(q, c, Black, 0.04f, 0f, 0.1f, 0.02f, 0, 0.095f); }); StreetClock(s, 2.2f); }
            else if (n.Contains("옷가게")) { BladeSign(s, H("E8E0D2"), (q, c) => { IBox(q, c, Black, -0.07f, 0.06f, 0.02f, 0.18f, 55f); IBox(q, c, Black, 0.07f, 0.06f, 0.02f, 0.18f, -55f); IBox(q, c, Black, 0, -0.03f, 0.3f, 0.02f); IDisk(q, c, Black, 0, 0.15f, 0.05f); }); ClothesRack(s, 1.6f); Mannequin(s, 2.8f); }
            else if (n.Contains("문구점")) { BladeSign(s, H("F2E9C9"), (q, c) => { IBox(q, c, C("F2B830"), 0, 0.02f, 0.07f, 0.3f, 35f); IBox(q, c, C("F1C9A5"), -0.09f, -0.11f, 0.07f, 0.06f, 35f); IBox(q, c, C("E76F8A"), 0.085f, 0.14f, 0.07f, 0.05f, 35f); }); PostcardRack(s, 1.5f); PotPair(s); }
            else if (n.Contains("분식집")) { BladeSign(s, H("F59E5C"), (q, c) => { IDisk(q, c, White, 0, -0.05f, 0.3f); IBox(q, c, C("D94A2E"), 0, -0.02f, 0.3f, 0.06f, 0, 0.085f); IBox(q, c, WoodL, 0.06f, 0.12f, 0.015f, 0.22f, -20f, 0.09f); IBox(q, c, WoodL, 0.1f, 0.12f, 0.015f, 0.22f, -25f, 0.09f); }); ABoard(s, 1.3f, H("2B2420")); Stools(s, 2.6f); }
            else if (n.Contains("세탁소")) { BladeSign(s, H("CFE6F0"), (q, c) => { IBox(q, c, Black, -0.08f, -0.02f, 0.02f, 0.2f, 60f); IBox(q, c, Black, 0.08f, -0.02f, 0.02f, 0.2f, -60f); IBox(q, c, Black, 0, -0.07f, 0.34f, 0.02f); IBox(q, c, Black, 0, 0.1f, 0.02f, 0.07f); }); Basket(s, 1.5f); }
            else if (n.Contains("철물점")) { BladeSign(s, H("D9D9D9"), (q, c) => { IBox(q, c, Iron, 0, -0.04f, 0.06f, 0.3f, 40f); IDisk(q, c, Iron, 0.1f, 0.1f, 0.14f); IDisk(q, c, C("D9D9D9"), 0.12f, 0.12f, 0.07f, 0.085f); }); Ladder(s, 1.4f); Crates(s, 2.3f, "tool"); }
            else if (n.Contains("안경점")) { BladeSign(s, H("F5F5F5"), (q, c) => { IDisk(q, c, Black, -0.1f, 0, 0.17f); IDisk(q, c, C("BFE3F2"), -0.1f, 0, 0.13f, 0.085f); IDisk(q, c, Black, 0.1f, 0, 0.17f); IDisk(q, c, C("BFE3F2"), 0.1f, 0, 0.13f, 0.085f); IBox(q, c, Black, 0, 0.02f, 0.06f, 0.02f); }); PotPair(s); }
            else if (n.Contains("미용실") || n.Contains("이발소")) { BladeSign(s, H("FFFFFF"), (q, c) => { IBox(q, c, Iron, -0.04f, 0.02f, 0.02f, 0.3f, 25f); IBox(q, c, Iron, 0.04f, 0.02f, 0.02f, 0.3f, -25f); IDisk(q, c, Iron, -0.07f, -0.13f, 0.08f); IDisk(q, c, Iron, 0.07f, -0.13f, 0.08f); }); BarberPole(s); PotPair(s); }
            else if (n.Contains("사진관")) { BladeSign(s, H("2B2B33"), (q, c) => { IBox(q, c, C("D9D9D9"), 0, -0.02f, 0.34f, 0.22f); IBox(q, c, C("D9D9D9"), -0.08f, 0.11f, 0.1f, 0.05f); IDisk(q, c, Black, 0.02f, -0.02f, 0.16f, 0.085f); IDisk(q, c, C("6FA3C9"), 0.02f, -0.02f, 0.09f, 0.09f); }); Tripod(s, 1.5f); }
            else if (n.Contains("정육점")) { BladeSign(s, H("8A1E2B"), (q, c) => { IBall(q, c, C("E8A0A0"), 0, 0.02f, 0.28f); IBall(q, c, C("C9524F"), 0.02f, 0.02f, 0.2f, 0.085f); IBox(q, c, White, -0.11f, -0.1f, 0.05f, 0.16f, 40f, 0.085f); }); Crates(s, 1.6f, "ice"); ABoard(s, 2.8f, H("2B2420")); }
            else if (n.Contains("레코드")) { BladeSign(s, H("F2D16B"), (q, c) => { IDisk(q, c, Black, 0, 0, 0.42f, 0.075f, 16); IDisk(q, c, C("D94A2E"), 0, 0, 0.13f, 0.085f); IDisk(q, c, White, 0, 0, 0.03f, 0.09f); }); Crates(s, 1.5f, "record"); Bench(s, 2.8f); }
            else if (n.Contains("구두방")) { BladeSign(s, H("E8DCC8"), (q, c) => { IBox(q, c, C("5A3424"), -0.04f, 0.04f, 0.12f, 0.26f); IBox(q, c, C("5A3424"), 0.06f, -0.08f, 0.24f, 0.1f); IBox(q, c, Black, 0.05f, -0.135f, 0.28f, 0.03f, 0, 0.085f); }); ShoeRack(s, 1.5f); }
            else if (n.Contains("모자")) { BladeSign(s, H("E6D5F0"), (q, c) => { IBox(q, c, Black, 0, -0.09f, 0.4f, 0.04f); IBox(q, c, Black, 0, 0.02f, 0.22f, 0.2f); IBox(q, c, C("D94A2E"), 0, -0.05f, 0.225f, 0.04f, 0, 0.085f); }); HatStand(s, 1.5f); }
            else if (n.Contains("우유")) { BladeSign(s, H("CFE3F2"), (q, c) => { IBox(q, c, White, 0, -0.04f, 0.16f, 0.26f); IBox(q, c, White, 0, 0.13f, 0.08f, 0.1f); IBox(q, c, C("2E6FB2"), 0, -0.04f, 0.165f, 0.08f, 0, 0.085f); }); MilkCrates(s, 1.4f); }
            else if (n.Contains("은행")) { BladeSign(s, H("1E3A5F"), (q, c) => { IDisk(q, c, Brass, 0, 0, 0.36f); IDisk(q, c, C("E2B84C"), 0, 0, 0.28f, 0.085f); IBox(q, c, C("1E3A5F"), 0, 0, 0.05f, 0.18f, 0, 0.09f); }); LampPosts(s); }
            else if (n.Contains("찻집")) { BladeSign(s, H("DDE8D0"), (q, c) => { IBall(q, c, C("5E8B6A"), 0, -0.04f, 0.28f); IBox(q, c, C("5E8B6A"), 0.17f, 0f, 0.05f, 0.14f, -45f); IDisk(q, c, C("5E8B6A"), 0, 0.12f, 0.06f); IBox(q, c, C("5E8B6A"), -0.16f, -0.02f, 0.05f, 0.12f); }); CafeSet(s, 1.6f); PotPair(s); }
            else if (n.Contains("화방")) { BladeSign(s, H("F2ECE0"), (q, c) => { IBall(q, c, C("C9A06A"), 0, 0, 0.36f); IDisk(q, c, C("E0402E"), -0.08f, 0.06f, 0.06f, 0.09f); IDisk(q, c, C("2E6FB2"), 0.02f, 0.1f, 0.06f, 0.09f); IDisk(q, c, C("F2C230"), 0.1f, 0.03f, 0.06f, 0.09f); IDisk(q, c, C("2FB84E"), 0.06f, -0.08f, 0.06f, 0.09f); }); Easel(s, 1.6f); }
            else if (n.Contains("악기")) { BladeSign(s, H("3A2A4A"), (q, c) => { IDisk(q, c, C("E2B84C"), -0.08f, -0.12f, 0.14f); IBox(q, c, C("E2B84C"), -0.02f, 0.03f, 0.03f, 0.3f); IBox(q, c, C("E2B84C"), 0.06f, 0.15f, 0.14f, 0.05f, -20f); }); Crates(s, 1.6f, "drum"); }
            else if (n.Contains("과일")) { BladeSign(s, H("F4E3C1"), (q, c) => { IBall(q, c, C("D93A2E"), 0, -0.02f, 0.3f); IBox(q, c, C("5A3424"), 0.01f, 0.15f, 0.02f, 0.07f); IBox(q, c, C("4E8A3A"), 0.06f, 0.15f, 0.08f, 0.04f, 30f); }); FruitStand(s, 1.6f); }
            else if (n.Contains("주얼리")) { BladeSign(s, H("2B2240"), (q, c) => { IBox(q, c, C("BFE3F2"), 0, 0.02f, 0.22f, 0.22f, 45f); IBox(q, c, White, 0, 0.1f, 0.3f, 0.04f, 0, 0.085f); }); RopePosts(s); }
            else { BladeSign(s, H("E8DCC8"), null); PotPair(s); }
            Flush(s);
        }

        static void AddGroundColliders(Shop s)
        {
            foreach (var sp in s.groundBoxes)
            {
                var g = new GameObject("Collider" + Tag);
                Undo.RegisterCreatedObjectUndo(g, "decor");
                g.transform.SetParent(s.root, false);
                var bc = g.AddComponent<BoxCollider>(); bc.center = sp.center; bc.size = sp.size;
            }
        }

        // ---- 바닥 소품들 (s.b 에 그림, 자리마다 충돌 상자 기록) ----
        /// 바닥 소품 충돌 상자: 지금 아이템의 첫 부품(몸통)에 붙임
        static void Ground(Shop s, Vector3 c, Vector3 size)
        {
            var host = s.items.Count > 0 ? s.items[s.items.Count - 1].parts[0].Value : s.b;
            host.cols.Add(new Bounds(c + Vector3.up * size.y * 0.5f, size));
        }

        /// 1204c: 소품마다 따로 구워 각각의 오브젝트로 (간판·화분·벤치 등을 하나씩 옮길 수 있게)
        static void Flush(Shop s)
        {
            var names = new Dictionary<string, int>();
            foreach (var it in s.items)
            {
                var parts = it.parts.FindAll(p => !p.Value.Empty);
                if (parts.Count == 0) continue;
                names.TryGetValue(it.name, out var k); names[it.name] = k + 1;
                var itemName = k == 0 ? it.name : $"{it.name} {k + 1}";
                if (parts.Count == 1) { parts[0].Value.Bake(s.root, itemName); continue; }
                var parent = new GameObject(itemName + Tag);
                Undo.RegisterCreatedObjectUndo(parent, "decor");
                parent.transform.SetParent(s.root, false);
                parent.transform.localPosition = it.pivot;
                var pn = new Dictionary<string, int>();
                foreach (var p in parts)
                {
                    pn.TryGetValue(p.Key, out var j); pn[p.Key] = j + 1;
                    var g = p.Value.Bake(parent.transform, j == 0 ? p.Key : $"{p.Key} {j + 1}");
                    if (g) g.transform.localPosition = p.Value.pivot - it.pivot;
                }
            }
        }

        static void ABoard(Shop s, float d, Color board)
        {
            var c = Spot(s, d, 0.45f); var b = s.New("칠판 입간판", c); var rot = Quaternion.Euler(0, 90f, 0);
            b.Box(WoodD, c + new Vector3(0, 0.4f, 0.09f), new Vector3(0.5f, 0.8f, 0.03f), Quaternion.Euler(-12f, 0, 0));
            b.Box(WoodD, c + new Vector3(0, 0.4f, -0.09f), new Vector3(0.5f, 0.8f, 0.03f), Quaternion.Euler(12f, 0, 0));
            b.Box(Col(board, "Chalk"), c + new Vector3(0, 0.42f, 0.106f), new Vector3(0.42f, 0.62f, 0.01f), Quaternion.Euler(-12f, 0, 0));
            b.Box(Col(board, "Chalk"), c + new Vector3(0, 0.42f, -0.106f), new Vector3(0.42f, 0.62f, 0.01f), Quaternion.Euler(12f, 0, 0));
            for (int i = 0; i < 3; i++) b.Box(White, c + new Vector3(R(s.rnd, -0.05f, 0.05f), 0.58f - i * 0.12f, 0.115f - i * 0.025f), new Vector3(R(s.rnd, 0.18f, 0.3f), 0.015f, 0.005f), Quaternion.Euler(-12f, 0, 0));
            Ground(s, c, new Vector3(0.5f, 0.8f, 0.3f));
        }

        static void PotPair(Shop s)
        {
            foreach (float x in new[] { -0.85f, 0.85f })
            {
                var c = new Vector3(x, 0, 0.3f);
                PottedShrub(s.New("화분", c), c, s.rnd, R(s.rnd, 0.6f, 0.85f));
                Ground(s, c, new Vector3(0.4f, 0.8f, 0.4f));
            }
        }

        static void PottedShrub(Builder b, Vector3 c, System.Random r, float h) => PotVariety(b, c, r, h / 0.75f, r.Next(PlantKinds), r.Next(PotKinds));

        // ==================================================================
        // 1204d: 화분 다양하게 — 화분 5종 × 식물 7종
        // ==================================================================
        const int PotKinds = 5, PlantKinds = 7;
        static readonly string[] PotNames = { "토분", "나무 화분", "흰 도자기", "유약 사발", "돌 화분" };
        static readonly string[] PlantNames = { "회양목 공", "올리브 나무", "산세베리아", "관엽식물", "제라늄", "선인장", "라벤더" };

        /// 화분 하나 (c = 바닥 가운데, k = 크기 배율). 흙 높이를 돌려줌
        static float Pot(Builder b, Vector3 c, System.Random r, float k, int kind)
        {
            switch (kind)
            {
                case 1: // 나무 화분 (네모, 판자)
                {
                    float w = 0.36f * k, h = 0.34f * k;
                    b.Box(WoodD, c + Vector3.up * h * 0.5f, new Vector3(w, h, w));
                    for (int i = 0; i < 3; i++) foreach (var d in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left })
                        b.Box(WoodL, c + Vector3.up * (h * (0.2f + i * 0.3f)) + d * w * 0.505f, Vector3.Scale(new Vector3(w * 1.0f, h * 0.22f, w * 1.0f), new Vector3(Mathf.Abs(d.z) > 0 ? 1 : 0.02f, 1, Mathf.Abs(d.x) > 0 ? 1 : 0.02f) + new Vector3(0.002f, 0, 0.002f)));
                    b.Box(Soil, c + Vector3.up * (h - 0.02f * k), new Vector3(w * 0.92f, 0.03f * k, w * 0.92f));
                    return h - 0.01f * k;
                }
                case 2: // 흰 도자기 (곧은 원통, 반짝)
                {
                    float d = 0.32f * k, h = 0.4f * k;
                    var white = M("Ceramic", H("F1EEE6"), 0.75f);
                    b.Cyl(white, c, d, h, null, 14);
                    b.Cyl(M("CeramicBand", H(new[] { "2E6FB2", "5E8B6A", "C0463A" }[r.Next(3)]), 0.7f), c + Vector3.up * h * 0.72f, d * 1.01f, h * 0.08f, null, 14);
                    b.Cyl(Soil, c + Vector3.up * (h - 0.03f * k), d * 0.92f, 0.03f * k, null, 14);
                    return h - 0.01f * k;
                }
                case 3: // 유약 사발 (넓고 낮음)
                {
                    float d = 0.44f * k, h = 0.22f * k;
                    var glaze = M("Glaze_" + r.Next(3), H(new[] { "2F4F6F", "3E6B5A", "6B3B5A" }[r.Next(3)]), 0.8f);
                    b.Cyl(glaze, c, d * 0.6f, h * 0.25f, null, 12, 1.6f);
                    b.Cyl(glaze, c + Vector3.up * h * 0.25f, d * 0.96f, h * 0.75f, null, 12, 1.08f);
                    b.Cyl(Soil, c + Vector3.up * (h - 0.025f * k), d * 0.95f, 0.03f * k, null, 12);
                    return h - 0.01f * k;
                }
                case 4: // 돌 화분 (받침 + 몸통 + 테)
                {
                    float d = 0.34f * k, h = 0.42f * k;
                    var stone = M("Stone", H("A8A49A"), 0.15f);
                    b.Cyl(stone, c, d * 0.75f, h * 0.15f, null, 8);
                    b.Cyl(stone, c + Vector3.up * h * 0.15f, d * 0.55f, h * 0.15f, null, 8, 1.6f);
                    b.Cyl(stone, c + Vector3.up * h * 0.3f, d * 0.9f, h * 0.6f, null, 8, 1.12f);
                    b.Cyl(stone, c + Vector3.up * h * 0.88f, d * 1.12f, h * 0.12f, null, 8);
                    b.Cyl(Soil, c + Vector3.up * (h - 0.02f * k), d * 0.95f, 0.03f * k, null, 8);
                    return h - 0.01f * k;
                }
                default: // 토분 (원래 것)
                {
                    float d = 0.34f * k, h = 0.3f * k;
                    b.Cyl(Terracotta, c, d, h, null, 10, 1.2f);
                    b.Cyl(Terracotta, c + Vector3.up * h * 0.9f, d * 1.24f, 0.05f * k, null, 10);
                    b.Cyl(Soil, c + Vector3.up * (h - 0.01f * k), d * 1.06f, 0.02f * k, null, 10);
                    return h;
                }
            }
        }

        static void PotVariety(Builder b, Vector3 c, System.Random r, float k, int plant, int pot)
        {
            float soil = Pot(b, c, r, k, pot);
            var top = c + Vector3.up * soil;
            switch (plant)
            {
                case 0: // 회양목 공 (둥글게 다듬은 작은 나무)
                    b.Cyl(WoodD, top, 0.03f * k, 0.18f * k, null, 5);
                    ClumpBall(b, top + Vector3.up * 0.36f * k, 0.22f * k, r, 9, Topiary);
                    break;
                case 1: // 올리브 나무 (가는 줄기 + 은빛 초록 잎 덩어리)
                {
                    var lean = Quaternion.Euler(R(r, -8f, 8f), 0, R(r, -8f, 8f));
                    float th = 0.75f * k;
                    b.Cyl(WoodD, top, 0.04f * k, th, lean, 6, 0.6f);
                    var head = top + lean * Vector3.up * th;
                    for (int i = 0; i < 5; i++)
                        b.Add(Clump(r.Next(4)), Matrix4x4.TRS(head + new Vector3(R(r, -0.16f, 0.16f), R(r, -0.08f, 0.14f), R(r, -0.16f, 0.16f)) * k, Quaternion.Euler(0, R(r, 0, 360), 0), new Vector3(0.24f, 0.18f, 0.24f) * k * R(r, 0.8f, 1.2f)), i % 2 == 0 ? Olive : OliveL);
                    break;
                }
                case 2: // 산세베리아 (위로 곧게 뻗은 칼 모양 잎)
                    for (int i = 0; i < 9; i++)
                    {
                        float yaw = i * 40f + R(r, -15, 15);
                        var rot = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(R(r, -86f, -72f), 0, 0);
                        var p = top + Quaternion.Euler(0, yaw, 0) * Vector3.forward * R(r, 0, 0.05f) * k;
                        b.Add(Leaf(0.16f, -0.02f, 4), Matrix4x4.TRS(p, rot, Vector3.one * R(r, 0.35f, 0.6f) * k), i % 3 == 0 ? M("SnakeLight", H("9DB54A"), 0.35f) : M("SnakeDark", H("2F5A2E"), 0.35f));
                    }
                    break;
                case 3: // 관엽식물 (넓은 잎)
                    Rosette(b, top, 0.4f * k, 0.22f * k, r, 12);
                    Rosette(b, top, 0.55f * k, 0.1f * k, r, 6);
                    break;
                case 4: // 제라늄 (잎 + 빨강·분홍 꽃 송이)
                {
                    Rosette(b, top, 0.12f * k, 0.16f * k, r, 10);
                    var pm = Col(H(new[] { "D93A2E", "E76F8A", "F2F2F2", "C0463A" }[r.Next(4)]), "Petal");
                    for (int i = 0; i < 6; i++) Flower(b, top + new Vector3(R(r, -0.1f, 0.1f), 0, R(r, -0.1f, 0.1f)) * k, R(r, 0.15f, 0.26f) * k, 0.08f * k, pm, r);
                    break;
                }
                case 5: // 선인장 (기둥 + 팔 + 작은 꽃)
                {
                    var cg = M("Cactus", H("4E8A4A"), 0.3f);
                    float h = 0.5f * k;
                    b.Cyl(cg, top, 0.14f * k, h, null, 8, 0.85f);
                    b.Ball(cg, top + Vector3.up * h, Vector3.one * 0.12f * k);
                    foreach (int sd in new[] { -1, 1 })
                    {
                        float y = R(r, 0.18f, 0.32f) * k;
                        var a0 = top + new Vector3(sd * 0.06f * k, y, 0);
                        b.Cyl(cg, a0, 0.07f * k, 0.1f * k, Quaternion.Euler(0, 0, -sd * 90f), 6);
                        var elbow = a0 + new Vector3(sd * 0.1f * k, 0, 0);
                        b.Cyl(cg, elbow, 0.07f * k, R(r, 0.12f, 0.2f) * k, null, 6);
                    }
                    b.Ball(M("CactusFlower", H("E76F8A"), 0.4f), top + Vector3.up * (h + 0.06f * k), new Vector3(0.06f, 0.04f, 0.06f) * k);
                    break;
                }
                default: // 라벤더 (보라 이삭)
                {
                    var stem = M("LavStem", H("7E9A6A"), 0.3f); var lav = M("Lavender", H("8B6CC2"), 0.3f);
                    for (int i = 0; i < 16; i++)
                    {
                        var lean = Quaternion.Euler(R(r, -18, 18), 0, R(r, -18, 18));
                        var p = top + new Vector3(R(r, -0.08f, 0.08f), 0, R(r, -0.08f, 0.08f)) * k;
                        float h = R(r, 0.22f, 0.34f) * k;
                        b.Cyl(stem, p, 0.008f * k, h, lean, 4);
                        b.Ball(lav, p + lean * Vector3.up * (h + 0.03f * k), new Vector3(0.03f, 0.09f, 0.03f) * k, lean);
                    }
                    Rosette(b, top, 0.08f * k, 0.12f * k, r, 8);
                    break;
                }
            }
        }

        static Material Topiary => M("Topiary", H("3F6E35"), 0.25f);
        static Material TopiaryL => M("TopiaryL", H("57864A"), 0.25f);
        static Material Olive => M("Olive", H("7C9264"), 0.25f);
        static Material OliveL => M("OliveL", H("97AB80"), 0.25f);

        /// 울퉁불퉁한 로우폴리 잎 덩어리를 공 모양으로 모음 (속을 채운 공 없이)
        static void ClumpBall(Builder b, Vector3 c, float r, System.Random rnd, int count, Material mat)
        {
            b.Add(Clump(rnd.Next(4)), Matrix4x4.TRS(c, Quaternion.Euler(0, R(rnd, 0, 360), 0), Vector3.one * r * 1.5f), mat);
            for (int i = 0; i < count; i++)
            {
                var d = Random3(rnd);
                b.Add(Clump(rnd.Next(4)), Matrix4x4.TRS(c + d * r * 0.55f, Quaternion.Euler(R(rnd, 0, 360), R(rnd, 0, 360), 0), Vector3.one * r * R(rnd, 0.75f, 1.05f)), d.y > 0.2f ? TopiaryL : mat);
            }
        }

        /// 울퉁불퉁 잎 덩어리 메시 (4종). 꼭짓점을 조금씩 밀고 당긴 각진 공
        static Mesh Clump(int variant)
        {
            var key = "clump" + variant;
            if (meshes.TryGetValue(key, out var mm) && mm) return mm;
            var src = Ico;
            var rnd = new System.Random(777 + variant * 31);
            var v = new List<Vector3>(src.vertices); var t = new List<int>(src.triangles);
            // 같은 위치의 꼭짓점은 같은 만큼 움직여야 구멍이 안 남
            var push = new Dictionary<Vector3Int, float>();
            for (int i = 0; i < v.Count; i++)
            {
                var q = Vector3Int.RoundToInt(v[i] * 1000f);
                if (!push.TryGetValue(q, out var f)) push[q] = f = R(rnd, 0.82f, 1.12f);
                v[i] *= f;
            }
            var m = new Mesh { name = key, hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return meshes[key] = m;
        }

        // ==================================================================
        // 1204d: 이미 놓인 화분(직접 옮긴 것 포함)의 모양만 가게마다 다르게
        // ==================================================================
        [MenuItem(Menu + "화분 가게마다 다양하게 (위치 유지)")]
        public static void PotsMenu()
        {
            EnsureFolders();
            int n = 0; var log = new System.Text.StringBuilder();
            string ShopOf(Transform t) => t.parent && t.parent.name.StartsWith("TomFront") ? "톰의 미니어처 가게" : (t.parent ? (t.parent.parent ? t.parent.parent.name : t.parent.name) : t.name);
            var pots = new List<Transform>();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name.StartsWith("화분") && t.name.EndsWith(Tag) && t.GetComponent<MeshFilter>()) pots.Add(t);
            var shops = new List<string>();
            foreach (var t in pots) { var sn = ShopOf(t); if (!shops.Contains(sn)) shops.Add(sn); }
            shops.Sort(System.StringComparer.Ordinal);
            foreach (var t in pots)
            {
                var shop = ShopOf(t);
                int idx = shops.IndexOf(shop);
                int plant = shop.StartsWith("톰") ? 3 : idx % PlantKinds, pot = shop.StartsWith("톰") ? 2 : (idx * 3 + idx / PlantKinds) % PotKinds;   // 같은 가게 화분끼리는 같은 짝
                var b = new Builder();
                PotVariety(b, Vector3.zero, new System.Random(t.GetSiblingIndex() * 7 + shop.Length), shop.StartsWith("톰") ? 1.1f : 1f, plant, pot);
                b.Into(t.gameObject, "Pot_" + shop);
                log.Append($"{shop}: {PotNames[pot]} + {PlantNames[plant]} / ");
                n++;
            }
            // 길가 문 앞 화분 나무 → 큰 화분 + 올리브 나무 / 시청 앞 덤불 → 다듬은 회양목 덤불
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name != "Shrub" + Tag || !t.parent) continue;
                var b = new Builder(); var r = new System.Random(5);
                if (t.parent.name.StartsWith("Pot_ShopDoor")) PotVariety(b, Vector3.zero, r, 1.9f, 1, 0);
                else { ClumpBall(b, new Vector3(-0.25f, 0.35f, 0), 0.38f, r, 8, Topiary); ClumpBall(b, new Vector3(0.3f, 0.3f, 0.1f), 0.32f, r, 7, Topiary); }
                b.Into(t.gameObject, "Shrub_" + t.parent.name);
                n++;
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[화분 1204d] {n}개 모양 바꿈 (위치 그대로). {log}");
        }

        // ==================================================================
        // 1204d 가로수 초안: 벚나무 (서쪽) · 은행나무 (동쪽)
        //   가지 = 줄기 → 큰 가지 → 잔가지 (점점 가늘어지는 원기둥), 끝에 울퉁불퉁한 잎 덩어리
        // ==================================================================
        [MenuItem(Menu + "가로수 초안 (벚나무·은행나무)")]
        public static void TreesMenu()
        {
            EnsureFolders();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t && t.name.StartsWith("가로수_") && t.name.EndsWith(Tag)) Undo.DestroyObjectImmediate(t.gameObject);
            var up = GameObject.Find("--STREET (주변 번화가)--/Props (가로등·나무·벤치)/UP (1204)");
            if (!up) return;
            int n = 0;
            var list = new List<Transform>();
            foreach (Transform c in up.transform) if (c.name.StartsWith("Tree_")) list.Add(c);
            foreach (var t in list)
            {
                bool cherry = t.name.StartsWith("Tree_W");
                var host = new GameObject((cherry ? "가로수_벚나무" : "가로수_은행나무") + Tag);
                Undo.RegisterCreatedObjectUndo(host, "tree");
                host.transform.SetParent(up.transform, false);
                host.transform.SetPositionAndRotation(new Vector3(t.position.x, t.position.y, t.position.z), Quaternion.Euler(0, (t.position.z * 37f) % 360f, 0));
                var b = new Builder(); var r = new System.Random(Mathf.RoundToInt(t.position.z * 10f));
                if (cherry) Cherry(b, r); else Ginkgo(b, r);
                var g = b.Bake(host.transform, cherry ? "벚나무" : "은행나무");
                var cap = host.AddComponent<CapsuleCollider>(); cap.center = new Vector3(0, 1.2f, 0); cap.height = 2.4f; cap.radius = 0.2f;
                if (t.gameObject.activeSelf) Hide(t.gameObject);
                n++;
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[가로수 1204d] {n}그루 (서쪽 벚나무 · 동쪽 은행나무). 씬 저장(Ctrl+S) 필요");
        }

        static Material Bark => M("BarkCherry", H("4A3430"), 0.2f);
        static Material BarkG => M("BarkGinkgo", H("5E5348"), 0.15f);
        static Material BlossomA => M("BlossomA", H("F7B9CE"), 0.3f);
        static Material BlossomB => M("BlossomB", H("F29DBB"), 0.3f);
        static Material BlossomC => M("BlossomC", H("FCE3EC"), 0.3f);
        static Material GinkgoA => M("GinkgoA", H("8DB83C"), 0.3f);
        static Material GinkgoB => M("GinkgoB", H("A9C94E"), 0.3f);
        static Material GinkgoC => M("GinkgoC", H("6F9A34"), 0.3f);

        /// 점점 가늘어지는 가지 (a → e, 굵기 r0 → r1)
        static void Limb(Builder b, Vector3 a, Vector3 e, float r0, float r1, Material bark)
        {
            var d = e - a; if (d.sqrMagnitude < 1e-6f) return;
            b.Add(Cyl(7, Mathf.Clamp(r1 / r0, 0.1f, 1f)), Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, d), new Vector3(r0 * 2f, d.magnitude, r0 * 2f)), bark);
            b.Ball(bark, e, Vector3.one * r1 * 2.05f); // 이음매 메우기
        }

        static Vector3 Dir(float yaw, float elevation) => new Vector3(Mathf.Cos(elevation * Mathf.Deg2Rad) * Mathf.Cos(yaw * Mathf.Deg2Rad), Mathf.Sin(elevation * Mathf.Deg2Rad), Mathf.Cos(elevation * Mathf.Deg2Rad) * Mathf.Sin(yaw * Mathf.Deg2Rad));

        /// 벚나무: 짧은 줄기 → 굵은 가지 3~4개가 비스듬히 넓게 → 잔가지 → 분홍 꽃 덩어리 (우산형 수관)
        static void Cherry(Builder b, System.Random r)
        {
            b.Cyl(Bark, Vector3.zero, 0.46f, 0.22f, null, 8, 0.65f);                     // 뿌리 쪽 퍼짐
            var top = new Vector3(R(r, -0.12f, 0.12f), 1.35f, R(r, -0.12f, 0.12f));
            Limb(b, Vector3.zero, top, 0.17f, 0.13f, Bark);
            int limbs = r.Next(3, 5); float yaw0 = R(r, 0, 360);
            for (int i = 0; i < limbs; i++)
            {
                float yaw = yaw0 + i * 360f / limbs + R(r, -20, 20);
                var e1 = top + Dir(yaw, R(r, 32f, 52f)) * R(r, 1.3f, 1.75f);
                Limb(b, top, e1, 0.12f, 0.07f, Bark);
                int subs = r.Next(2, 4);
                for (int k = 0; k < subs; k++)
                {
                    float y2 = yaw + R(r, -40f, 40f);
                    var e2 = e1 + Dir(y2, R(r, 15f, 45f)) * R(r, 0.8f, 1.2f);
                    Limb(b, e1, e2, 0.065f, 0.03f, Bark);
                    // 잔가지 끝 꽃 덩어리 (납작하게, 조금 늘어짐)
                    for (int f = 0; f < 6; f++)
                    {
                        var p = e2 + new Vector3(R(r, -0.55f, 0.55f), R(r, -0.3f, 0.35f), R(r, -0.55f, 0.55f));
                        var mat = f < 2 ? BlossomA : (r.NextDouble() < 0.45 ? BlossomB : BlossomC);
                        b.Add(Clump(r.Next(4)), Matrix4x4.TRS(p, Quaternion.Euler(R(r, -15, 15), R(r, 0, 360), 0), new Vector3(1f, 0.8f, 1f) * R(r, 0.75f, 1.1f)), mat);
                    }
                    // 잔가지 중간
                    b.Add(Clump(r.Next(4)), Matrix4x4.TRS(Vector3.Lerp(e1, e2, 0.5f) + Vector3.up * 0.2f, Quaternion.Euler(0, R(r, 0, 360), 0), new Vector3(0.9f, 0.7f, 0.9f)), BlossomA);
                }
                // 큰 가지 중간에도 꽃 조금
                for (int f = 0; f < 3; f++)
                    b.Add(Clump(r.Next(4)), Matrix4x4.TRS(Vector3.Lerp(top, e1, 0.55f + f * 0.2f) + new Vector3(R(r, -0.3f, 0.3f), 0.35f, R(r, -0.3f, 0.3f)), Quaternion.Euler(0, R(r, 0, 360), 0), new Vector3(1f, 0.75f, 1f) * R(r, 0.8f, 1.05f)), f == 1 ? BlossomB : BlossomC);
            }
            for (int i = 0; i < 7; i++)
            {
                float a = i * 51.4f + R(r, -10, 10), d = R(r, 0.3f, 1.3f);
                b.Add(Clump(r.Next(4)), Matrix4x4.TRS(top + new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * d, R(r, 1.3f, 1.9f), Mathf.Sin(a * Mathf.Deg2Rad) * d), Quaternion.Euler(0, R(r, 0, 360), 0), new Vector3(1.1f, 0.85f, 1.1f) * R(r, 0.85f, 1.15f)), i % 2 == 0 ? BlossomA : BlossomC);
            }
            // 바닥에 떨어진 꽃잎
            for (int i = 0; i < 40; i++)
            {
                float a = R(r, 0, Mathf.PI * 2f), d = Mathf.Sqrt((float)r.NextDouble()) * 2.3f;
                b.Cyl(i % 3 == 0 ? BlossomB : BlossomC, new Vector3(Mathf.Cos(a) * d, 0.012f, Mathf.Sin(a) * d), R(r, 0.04f, 0.07f), 0.004f, Quaternion.Euler(0, R(r, 0, 360), 0), 5);
            }
        }

        /// 은행나무: 곧은 줄기, 가지가 위로 비스듬히 돌려나며 위로 갈수록 짧아짐 → 원뿔형, 연두색 잎 덩어리
        static void Ginkgo(Builder b, System.Random r)
        {
            float H = 6.4f;
            b.Cyl(BarkG, Vector3.zero, 0.42f, 0.2f, null, 8, 0.7f);
            var lean = new Vector3(R(r, -0.08f, 0.08f), 0, R(r, -0.08f, 0.08f));
            Vector3 T(float y) => new Vector3(0, y, 0) + lean * (y / H);
            Limb(b, Vector3.zero, T(H * 0.55f), 0.16f, 0.11f, BarkG);
            Limb(b, T(H * 0.55f), T(H), 0.11f, 0.04f, BarkG);
            float yaw = R(r, 0, 360);
            for (float y = 1.9f; y < H - 0.5f; y += R(r, 0.36f, 0.5f))
            {
                float k = (y - 1.9f) / (H - 2.4f);               // 0 = 아래, 1 = 위
                int n = r.Next(2, 4);
                for (int i = 0; i < n; i++)
                {
                    yaw += 137.5f;                                 // 황금각으로 돌려나기
                    float len = Mathf.Lerp(1.55f, 0.45f, k) * R(r, 0.85f, 1.1f);
                    var a = T(y);
                    var e = a + Dir(yaw, R(r, 38f, 55f)) * len;
                    Limb(b, a, e, Mathf.Lerp(0.05f, 0.025f, k), 0.015f, BarkG);
                    // 가지를 따라 잎 덩어리 2~3개 (끝이 제일 큼)
                    int clumps = len > 1f ? 3 : 2;
                    for (int c = 1; c <= clumps; c++)
                    {
                        var p = Vector3.Lerp(a, e, c / (float)clumps) + Vector3.up * 0.1f;
                        float s = Mathf.Lerp(0.5f, 0.85f, c / (float)clumps) * Mathf.Lerp(1f, 0.75f, k);
                        var mat = r.NextDouble() < 0.4 ? GinkgoB : (r.NextDouble() < 0.5 ? GinkgoA : GinkgoC);
                        b.Add(Clump(r.Next(4)), Matrix4x4.TRS(p, Quaternion.Euler(0, R(r, 0, 360), 0), new Vector3(1f, 1.15f, 1f) * s), mat);
                    }
                }
            }
            b.Add(Clump(1), Matrix4x4.TRS(T(H) + Vector3.up * 0.1f, Quaternion.identity, new Vector3(0.7f, 1f, 0.7f)), GinkgoB);
        }

        static void CafeSet(Shop s, float d)
        {
            var c = Spot(s, d, 0.75f); var b = s.New("테이블 세트", c);
            b = s.Part("테이블", c);
            b.Cyl(Iron, c, 0.06f, 0.7f, null, 8); b.Cyl(Iron, c, 0.36f, 0.03f, null, 10);
            b.Cyl(WoodL, c + Vector3.up * 0.7f, 0.6f, 0.04f, null, 12);
            b.Cyl(White, c + Vector3.up * 0.74f, 0.07f, 0.07f, null, 8); b.Cyl(C("6B4A2E"), c + Vector3.up * 0.79f, 0.06f, 0.005f, null, 8);
            foreach (float x in new[] { -0.5f, 0.5f })
            {
                var cc = c + new Vector3(x, 0, 0);
                b = s.Part("의자", cc);
                b.Box(WoodL, cc + Vector3.up * 0.44f, new Vector3(0.36f, 0.04f, 0.36f));
                b.Box(WoodL, cc + new Vector3(x > 0 ? 0.17f : -0.17f, 0.68f, 0), new Vector3(0.03f, 0.45f, 0.34f));
                for (int i = 0; i < 4; i++) b.Box(Iron, cc + new Vector3((i % 2 == 0 ? -1 : 1) * 0.15f, 0.22f, (i < 2 ? -1 : 1) * 0.15f), new Vector3(0.025f, 0.44f, 0.025f));
            }
            Ground(s, c, new Vector3(1.4f, 0.8f, 0.6f));
        }

        static void Bench(Shop s, float d)
        {
            var c = Spot(s, d, 0.35f); var b = s.New("벤치", c); var rot = Quaternion.identity;
            for (int i = 0; i < 3; i++) b.Box(WoodL, c + new Vector3(0, 0.45f, -0.1f + i * 0.1f), new Vector3(1.3f, 0.035f, 0.085f));
            for (int i = 0; i < 2; i++) b.Box(WoodL, c + new Vector3(0, 0.62f + i * 0.13f, -0.17f), new Vector3(1.3f, 0.09f, 0.03f));
            foreach (float x in new[] { -0.55f, 0.55f }) { b.Box(Iron, c + new Vector3(x, 0.22f, 0), new Vector3(0.04f, 0.44f, 0.36f)); b.Box(Iron, c + new Vector3(x, 0.6f, -0.18f), new Vector3(0.04f, 0.36f, 0.04f)); }
            Ground(s, c, new Vector3(1.35f, 0.9f, 0.45f));
        }

        static void BookCart(Shop s, float d)
        {
            var c = Spot(s, d, 0.4f); var b = s.New("책 수레", c);
            b = s.Part("수레", c);
            b.Box(WoodD, c + Vector3.up * 0.45f, new Vector3(0.9f, 0.05f, 0.45f));
            b.Box(WoodD, c + Vector3.up * 0.15f, new Vector3(0.9f, 0.04f, 0.45f));
            foreach (float x in new[] { -0.43f, 0.43f }) b.Box(WoodD, c + new Vector3(x, 0.4f, 0), new Vector3(0.04f, 0.8f, 0.45f));
            var colors = new[] { "8A1E2B", "2E6FB2", "2FB84E", "F2C230", "6B3B2A", "E2E2E2", "3A2A4A" };
            b = s.Part("책", c + Vector3.up * 0.3f);
            foreach (float y in new[] { 0.47f, 0.17f })
                for (float x = -0.38f; x < 0.38f;)
                {
                    float w = R(s.rnd, 0.03f, 0.06f), h = R(s.rnd, 0.17f, 0.26f);
                    b.Box(C(colors[s.rnd.Next(colors.Length)]), c + new Vector3(x + w * 0.5f, y + h * 0.5f, R(s.rnd, -0.02f, 0.02f)), new Vector3(w, h, R(s.rnd, 0.16f, 0.22f)), Quaternion.Euler(0, 0, R(s.rnd, -4f, 4f)));
                    x += w + 0.004f;
                }
            b = s.Part("바퀴", c);
            for (int i = 0; i < 2; i++) b.Cyl(Black, c + new Vector3(i == 0 ? -0.35f : 0.35f, 0, 0.25f), 0.14f, 0.03f, Quaternion.Euler(0, 0, 90f), 10);
            Ground(s, c, new Vector3(0.95f, 0.85f, 0.5f));
        }

        static void Banners(Shop s)
        {
            Builder b;
            foreach (float x in new[] { s.side * 1.2f, s.side * 3.4f })
            { b = s.New("현수막", new Vector3(x, 3.75f, 0.5f));
                b.Cyl(Brass, new Vector3(x, 4.6f, 0.02f), 0.03f, 0.6f, Quaternion.Euler(90f, 0, 0), 6);
                b.Box(C("8A1E2B"), new Vector3(x, 3.75f, 0.5f), new Vector3(0.55f, 1.6f, 0.02f));
                b.Box(Brass, new Vector3(x, 3.75f, 0.512f), new Vector3(0.4f, 0.04f, 0.01f));
                b.Box(Brass, new Vector3(x, 4.35f, 0.512f), new Vector3(0.4f, 0.04f, 0.01f));
                b.Ball(Brass, new Vector3(x, 3.9f, 0.515f), new Vector3(0.18f, 0.18f, 0.01f));
            }
        }

        static void FlowerIcon(Builder q, Vector3 c)
        {
            var p = C("E76F8A");
            for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; IDisk(q, c, p, Mathf.Cos(a) * 0.09f, 0.05f + Mathf.Sin(a) * 0.09f, 0.11f); }
            IDisk(q, c, C("F2C230"), 0, 0.05f, 0.09f, 0.085f);
            IBox(q, c, C("4E8A3A"), 0, -0.13f, 0.025f, 0.2f);
            IBox(q, c, C("4E8A3A"), 0.05f, -0.14f, 0.09f, 0.04f, -30f);
        }

        static void Book(Builder q, Vector3 c)
        {
            IBox(q, c, C("F2ECE0"), -0.08f, 0, 0.17f, 0.26f, 8f);
            IBox(q, c, C("F2ECE0"), 0.08f, 0, 0.17f, 0.26f, -8f);
            IBox(q, c, C("6B3B2A"), 0, -0.01f, 0.02f, 0.27f, 0, 0.085f);
            for (int i = 0; i < 3; i++) { IBox(q, c, C("8C8C8C"), -0.08f, 0.07f - i * 0.06f, 0.11f, 0.012f, 8f, 0.085f); IBox(q, c, C("8C8C8C"), 0.08f, 0.07f - i * 0.06f, 0.11f, 0.012f, -8f, 0.085f); }
        }

        static void FlowerStand(Shop s, float d)
        {
            var c = Spot(s, d, 0.4f); var b = s.New("꽃 진열대", c);
            b = s.Part("진열대 틀", c); var frame = b;
            var petals = new[] { "E76F8A", "F2C230", "D93A2E", "FFFFFF", "B07CD8", "F59E5C" };
            for (int tier = 0; tier < 3; tier++)
            {
                float y = 0.25f + tier * 0.28f, z = -tier * 0.12f;
                frame.Box(WoodL, c + new Vector3(0, y, z), new Vector3(1.0f, 0.04f, 0.22f));
                for (int k = 0; k < 4; k++)
                {
                    var pc = c + new Vector3(-0.36f + k * 0.24f, y + 0.02f, z);
                    b = s.Part("꽃 화분", pc);
                    b.Cyl(Terracotta, pc, 0.13f, 0.12f, null, 8, 1.2f);
                    var pm = C(petals[s.rnd.Next(petals.Length)]);
                    Rosette(b, pc + Vector3.up * 0.12f, 0.08f, 0.07f, s.rnd, 6);
                    for (int f = 0; f < 3; f++) Flower(b, pc + new Vector3(R(s.rnd, -0.03f, 0.03f), 0.12f, R(s.rnd, -0.03f, 0.03f)), R(s.rnd, 0.06f, 0.12f), 0.045f, pm, s.rnd);
                }
            }
            foreach (float x in new[] { -0.48f, 0.48f }) frame.Box(WoodD, c + new Vector3(x, 0.45f, -0.12f), new Vector3(0.04f, 0.9f, 0.4f));
            Ground(s, c, new Vector3(1.05f, 0.95f, 0.5f));
        }

        static void Buckets(Shop s, float d)
        {
            Builder b; var petals = new[] { "E76F8A", "F2C230", "D93A2E", "FFFFFF", "B07CD8" };
            for (int i = 0; i < 3; i++)
            {
                var c = Spot(s, d + i * 0.38f, 0.3f); b = s.New("꽃 양동이", c);
                b.Cyl(C("9AA3AD"), c, 0.3f, 0.32f, null, 10, 1.25f);
                var pm = C(petals[s.rnd.Next(petals.Length)]);
                for (int f = 0; f < 9; f++) Flower(b, c + new Vector3(R(s.rnd, -0.09f, 0.09f), 0.25f, R(s.rnd, -0.09f, 0.09f)), R(s.rnd, 0.25f, 0.45f), 0.06f, pm, s.rnd);
                Ground(s, c, new Vector3(0.36f, 0.6f, 0.36f));
            }
        }

        static void BreadTable(Shop s, float d)
        {
            var c = Spot(s, d, 0.4f); var b = s.New("빵 테이블", c);
            b = s.Part("테이블", c);
            b.Box(WoodL, c + Vector3.up * 0.7f, new Vector3(0.9f, 0.04f, 0.45f));
            foreach (float x in new[] { -0.4f, 0.4f }) foreach (float z in new[] { -0.18f, 0.18f }) b.Box(WoodD, c + new Vector3(x, 0.35f, z), new Vector3(0.04f, 0.7f, 0.04f));
            b.Box(C("E8DCC8"), c + new Vector3(0, 0.725f, 0.02f), new Vector3(0.92f, 0.01f, 0.5f));
            for (int k = 0; k < 2; k++)
            {
                var bc = c + new Vector3(k == 0 ? -0.22f : 0.22f, 0.72f, 0);
                b = s.Part("빵 바구니", bc);
                b.Cyl(C("B5884F"), bc, 0.36f, 0.1f, null, 10, 1.15f);
                for (int i = 0; i < 4; i++)
                    b.Ball(C(i % 2 == 0 ? "C98A3E" : "A8692A"), bc + new Vector3(R(s.rnd, -0.08f, 0.08f), 0.12f, R(s.rnd, -0.07f, 0.07f)), new Vector3(0.16f, 0.07f, 0.08f), Quaternion.Euler(0, R(s.rnd, 0, 180f), 0));
            }
            Ground(s, c, new Vector3(0.95f, 0.9f, 0.5f));
        }

        static void Cooler(Shop s, float d)
        {
            var c = Spot(s, d, 0.35f); var b = s.New("음료 냉장고", c);
            b.Box(C("D94A2E"), c + Vector3.up * 0.7f, new Vector3(0.7f, 1.4f, 0.55f));
            b.Box(M("CoolerGlass", H("CFE6F0"), 0.9f, 0f, H("8FB8D0") * 0.25f), c + new Vector3(0, 0.75f, 0.28f), new Vector3(0.58f, 1.1f, 0.01f));
            var cans = new[] { "2E6FB2", "2FB84E", "F2C230", "E0402E", "FFFFFF" };
            for (int y = 0; y < 4; y++)
            {
                b.Box(White, c + new Vector3(0, 0.3f + y * 0.26f, 0.2f), new Vector3(0.56f, 0.015f, 0.12f));
                for (int x = 0; x < 6; x++) b.Cyl(C(cans[(x + y) % cans.Length]), c + new Vector3(-0.23f + x * 0.092f, 0.31f + y * 0.26f, 0.2f), 0.06f, 0.12f, null, 8);
            }
            Ground(s, c, new Vector3(0.72f, 1.4f, 0.58f));
        }

        static void Trash(Shop s, float d)
        {
            var c = Spot(s, d, 0.3f); var b = s.New("쓰레기통", c);
            b.Cyl(C("3E6B4A"), c, 0.42f, 0.8f, null, 10, 0.95f);
            b.Cyl(C("2E4F36"), c + Vector3.up * 0.8f, 0.46f, 0.06f, null, 10, 0.7f);
            Ground(s, c, new Vector3(0.45f, 0.9f, 0.45f));
        }

        static void Balloons(Shop s, float d)
        {
            var c = Spot(s, d, 0.35f); var b = s.New("풍선", c);
            b = s.Part("받침", c);
            b.Box(C("F2C230"), c + Vector3.up * 0.06f, new Vector3(0.3f, 0.12f, 0.3f));
            var cols = new[] { "E0402E", "2E6FB2", "F2C230", "2FB84E", "E76F8A", "B07CD8" };
            for (int i = 0; i < 6; i++)
            {
                var top = c + new Vector3(R(s.rnd, -0.35f, 0.35f), R(s.rnd, 1.5f, 2.1f), R(s.rnd, -0.15f, 0.25f));
                var from = c + Vector3.up * 0.12f; var dir = top - from;
                b = s.Part("풍선", top);
                b.Box(White, from + dir * 0.5f, new Vector3(0.006f, dir.magnitude, 0.006f), Quaternion.FromToRotation(Vector3.up, dir));
                b.Ball(C(cols[i]), top + Vector3.up * 0.14f, new Vector3(0.25f, 0.3f, 0.25f));
            }
            Ground(s, c, new Vector3(0.32f, 0.5f, 0.32f));
        }

        static void Crates(Shop s, float d, string kind)
        {
            Builder b;
            for (int i = 0; i < 2; i++)
            {
                var c = Spot(s, d + i * 0.55f, 0.32f); b = s.New(kind == "drum" ? "북" : "상자", c);
                if (kind == "drum")
                {
                    b.Cyl(C(i == 0 ? "D94A2E" : "2E6FB2"), c, 0.45f, 0.35f, null, 14);
                    b.Cyl(White, c + Vector3.up * 0.35f, 0.44f, 0.01f, null, 14);
                    b.Cyl(Brass, c + Vector3.up * 0.33f, 0.46f, 0.03f, null, 14);
                    Ground(s, c, new Vector3(0.46f, 0.4f, 0.46f));
                    continue;
                }
                b.Box(WoodL, c + Vector3.up * 0.18f, new Vector3(0.5f, 0.36f, 0.4f));
                for (int k = 0; k < 3; k++) b.Box(WoodD, c + new Vector3(0, 0.06f + k * 0.12f, 0.205f), new Vector3(0.5f, 0.04f, 0.01f));
                var top = c + Vector3.up * 0.36f;
                b = s.Part("내용물", top);
                if (kind == "record")
                    for (int k = 0; k < 9; k++) b.Box(C(k % 3 == 0 ? "D94A2E" : k % 3 == 1 ? "2E6FB2" : "F2C230"), top + new Vector3(-0.2f + k * 0.05f, 0.1f, 0), new Vector3(0.012f, 0.3f, 0.3f), Quaternion.Euler(0, 0, R(s.rnd, -12f, 12f)));
                else if (kind == "tool")
                {
                    for (int k = 0; k < 4; k++) b.Box(WoodL, top + new Vector3(-0.15f + k * 0.1f, 0.1f, R(s.rnd, -0.1f, 0.1f)), new Vector3(0.025f, 0.32f, 0.025f), Quaternion.Euler(R(s.rnd, -10, 10), 0, R(s.rnd, -15, 15)));
                    b.Box(Iron, top + new Vector3(-0.05f, 0.27f, 0), new Vector3(0.14f, 0.05f, 0.04f));
                }
                else if (kind == "ice")
                {
                    b.Box(C("E6F2F7"), top + Vector3.up * 0.01f, new Vector3(0.46f, 0.02f, 0.36f));
                    for (int k = 0; k < 4; k++) b.Ball(C("D9534F"), top + new Vector3(R(s.rnd, -0.15f, 0.15f), 0.04f, R(s.rnd, -0.1f, 0.1f)), new Vector3(0.12f, 0.05f, 0.09f));
                }
                else // toy
                {
                    b.Ball(C("C9A06A"), top + new Vector3(-0.1f, 0.1f, 0), Vector3.one * 0.16f);
                    b.Ball(C("C9A06A"), top + new Vector3(-0.1f, 0.22f, 0), Vector3.one * 0.11f);
                    b.Box(C("2E6FB2"), top + new Vector3(0.1f, 0.06f, 0), Vector3.one * 0.1f, Quaternion.Euler(0, 30, 0));
                    b.Box(C("F2C230"), top + new Vector3(0.12f, 0.15f, 0.02f), Vector3.one * 0.08f, Quaternion.Euler(0, 10, 0));
                }
                Ground(s, c, new Vector3(0.52f, 0.6f, 0.42f));
            }
        }

        static void StreetClock(Shop s, float d)
        {
            var c = Spot(s, d, 0.4f); var b = s.New("거리 시계", c);
            b.Cyl(C("2E4F36"), c, 0.3f, 0.12f, null, 10);
            b.Cyl(C("2E4F36"), c, 0.1f, 2.4f, null, 10);
            var head = c + Vector3.up * 2.55f;
            b.Cyl(C("2E4F36"), head - Vector3.forward * 0.08f, 0.42f, 0.16f, Quaternion.Euler(90f, 0, 0), 14);
            foreach (float z in new[] { 0.085f, -0.085f })
            {
                float sgn = Mathf.Sign(z);
                b.Cyl(White, head + new Vector3(0, 0, z - sgn * 0.005f), 0.36f, 0.01f, Quaternion.Euler(sgn * 90f, 0, 0), 14);
                b.Box(Black, head + new Vector3(0, 0.05f, z + sgn * 0.008f), new Vector3(0.015f, 0.11f, 0.005f));
                b.Box(Black, head + new Vector3(0.04f, 0, z + sgn * 0.008f), new Vector3(0.09f, 0.015f, 0.005f));
            }
            b.Ball(Brass, head + Vector3.up * 0.25f, Vector3.one * 0.07f);
            Ground(s, c, new Vector3(0.3f, 2.8f, 0.3f));
        }

        static void ClothesRack(Shop s, float d)
        {
            var c = Spot(s, d, 0.4f); var b = s.New("옷걸이 행거", c);
            b = s.Part("행거", c);
            foreach (float x in new[] { -0.5f, 0.5f }) { b.Box(Iron, c + new Vector3(x, 0.75f, 0), new Vector3(0.03f, 1.5f, 0.03f)); b.Box(Iron, c + new Vector3(x, 0.02f, 0), new Vector3(0.04f, 0.03f, 0.4f)); }
            b.Box(Iron, c + Vector3.up * 1.48f, new Vector3(1.02f, 0.025f, 0.025f));
            var cols = new[] { "E8E0D2", "2E6FB2", "D94A2E", "3E6B4A", "F2C230", "2B2B33", "E76F8A" };
            for (int i = 0; i < 7; i++)
            {
                float x = -0.4f + i * 0.13f; var cm = C(cols[i]);
                b = s.Part("옷", c + new Vector3(x, 1.2f, 0));
                b.Box(Iron, c + new Vector3(x, 1.43f, 0), new Vector3(0.008f, 0.08f, 0.008f));
                b.Box(cm, c + new Vector3(x, 1.12f, 0), new Vector3(0.025f, 0.55f, 0.38f));
                b.Box(cm, c + new Vector3(x, 1.32f, 0), new Vector3(0.024f, 0.14f, 0.5f));
            }
            Ground(s, c, new Vector3(1.05f, 1.5f, 0.42f));
        }

        static void Mannequin(Shop s, float d)
        {
            var c = Spot(s, d, 0.35f); var b = s.New("마네킹", c);
            b = s.Part("마네킹", c);
            b.Cyl(Black, c, 0.3f, 0.03f, null, 10); b.Cyl(Iron, c, 0.03f, 1.0f, null, 6);
            b.Cyl(C("D9C7B0"), c + Vector3.up * 1.0f, 0.32f, 0.5f, null, 10, 1.25f);
            b.Cyl(C("2E6FB2"), c + Vector3.up * 1.05f, 0.335f, 0.42f, null, 10, 1.25f);
            b.Cyl(C("D9C7B0"), c + Vector3.up * 1.5f, 0.08f, 0.08f, null, 8);
            b.Ball(C("D9C7B0"), c + Vector3.up * 1.68f, new Vector3(0.18f, 0.22f, 0.18f));
            b = s.Part("모자", c + Vector3.up * 1.76f);
            b.Cyl(C("F2C230"), c + Vector3.up * 1.76f, 0.3f, 0.02f, null, 12); b.Cyl(C("F2C230"), c + Vector3.up * 1.76f, 0.18f, 0.1f, null, 12, 0.9f);
            Ground(s, c, new Vector3(0.35f, 1.8f, 0.35f));
        }

        static void PostcardRack(Shop s, float d)
        {
            var c = Spot(s, d, 0.4f); var b = s.New("엽서 진열대", c);
            b.Cyl(Iron, c, 0.35f, 0.03f, null, 10); b.Cyl(Iron, c, 0.04f, 1.55f, null, 6);
            var cols = new[] { "6FA3C9", "F2C230", "E76F8A", "2FB84E", "F59E5C", "B07CD8" };
            for (int side = 0; side < 4; side++)
            {
                var rot = Quaternion.Euler(0, side * 90f, 0);
                for (int row = 0; row < 4; row++)
                    for (int k = 0; k < 2; k++)
                    {
                        var p = c + rot * new Vector3(-0.07f + k * 0.14f, 0.6f + row * 0.22f, 0.07f);
                        b.Box(C(cols[(side + row + k) % cols.Length]), p, new Vector3(0.12f, 0.17f, 0.006f), rot * Quaternion.Euler(-8f, 0, 0));
                    }
            }
            Ground(s, c, new Vector3(0.38f, 1.6f, 0.38f));
        }

        static void Stools(Shop s, float d)
        {
            Builder b;
            for (int i = 0; i < 2; i++)
            {
                var c = Spot(s, d + i * 0.5f, 0.35f); b = s.New("의자", c);
                b.Cyl(C("D94A2E"), c + Vector3.up * 0.42f, 0.32f, 0.05f, null, 10);
                for (int k = 0; k < 3; k++) { float a = k * Mathf.PI * 2f / 3f; b.Box(Iron, c + new Vector3(Mathf.Cos(a) * 0.1f, 0.21f, Mathf.Sin(a) * 0.1f), new Vector3(0.025f, 0.43f, 0.025f), Quaternion.Euler(Mathf.Sin(a) * 8f, 0, -Mathf.Cos(a) * 8f)); }
                Ground(s, c, new Vector3(0.34f, 0.48f, 0.34f));
            }
        }

        static void Basket(Shop s, float d)
        {
            var c = Spot(s, d, 0.35f); var b = s.New("빨래 바구니", c);
            b = s.Part("바구니", c);
            b.Cyl(C("C9A06A"), c, 0.5f, 0.42f, null, 12, 1.15f);
            for (int i = 0; i < 3; i++) b.Cyl(C("A8834F"), c + Vector3.up * (0.08f + i * 0.13f), 0.52f + i * 0.02f, 0.03f, null, 12);
            b = s.Part("빨래", c + Vector3.up * 0.44f);
            var cols = new[] { "FFFFFF", "6FA3C9", "E76F8A" };
            for (int i = 0; i < 3; i++) b.Ball(C(cols[i]), c + new Vector3(R(s.rnd, -0.1f, 0.1f), 0.44f, R(s.rnd, -0.1f, 0.1f)), new Vector3(0.28f, 0.1f, 0.22f), Quaternion.Euler(0, R(s.rnd, 0, 180), 0));
            Ground(s, c, new Vector3(0.55f, 0.5f, 0.55f));
        }

        static void Ladder(Shop s, float d)
        {
            var c = Spot(s, d, 0.35f); var b = s.New("사다리", c); var lean = Quaternion.Euler(-12f, 0, 0);
            foreach (float x in new[] { -0.22f, 0.22f }) b.Box(WoodL, c + new Vector3(x, 1.0f, -0.12f), new Vector3(0.05f, 2.05f, 0.05f), lean);
            for (int i = 0; i < 6; i++) b.Box(WoodL, c + lean * new Vector3(0, 0.25f + i * 0.32f, 0) + new Vector3(0, 0, 0.09f), new Vector3(0.44f, 0.035f, 0.035f));
            Ground(s, c, new Vector3(0.5f, 2f, 0.4f));
        }

        static void BarberPole(Shop s)
        {
            float room = s.side > 0 ? -s.left : s.right;
            float x = room > 0.6f ? -s.side * 0.65f : s.side * 0.75f;
            var c = new Vector3(x, 1.5f, 0.14f); var b = s.New("이발소 기둥", c);
            b.Box(Iron, c + new Vector3(0, 0, -0.07f), new Vector3(0.12f, 0.9f, 0.04f));
            b.Ball(Brass, c + Vector3.up * 0.55f, Vector3.one * 0.14f);
            b.Cyl(Brass, c + Vector3.down * 0.5f, 0.15f, 0.06f, null, 10);
            b.Cyl(M("PoleGlass", H("F2F2F2"), 0.8f, 0f, H("FFFFFF") * 0.35f), c + Vector3.down * 0.44f, 0.14f, 0.88f, null, 12);
            var red = M("PoleRed", H("D93A2E"), 0.6f, 0, H("D93A2E") * 0.3f); var blue = M("PoleBlue", H("2E6FB2"), 0.6f, 0, H("2E6FB2") * 0.3f);
            for (int i = 0; i < 18; i++)
            {
                float a = i * 50f; float y = -0.4f + i * 0.047f;
                var p = c + Quaternion.Euler(0, a, 0) * new Vector3(0.07f, y, 0);
                b.Box(i % 2 == 0 ? red : blue, p, new Vector3(0.012f, 0.05f, 0.05f), Quaternion.Euler(0, a, 0) * Quaternion.Euler(30f, 0, 0));
            }
        }

        static void Tripod(Shop s, float d)
        {
            var c = Spot(s, d, 0.45f); var b = s.New("사진기 삼각대", c);
            b = s.Part("삼각대", c);
            for (int k = 0; k < 3; k++) { float a = k * 120f; b.Box(Iron, c + Quaternion.Euler(0, a, 0) * new Vector3(0, 0.6f, 0.12f), new Vector3(0.025f, 1.25f, 0.025f), Quaternion.Euler(0, a, 0) * Quaternion.Euler(-11f, 0, 0)); }
            b = s.Part("사진기", c + Vector3.up * 1.32f);
            b.Box(WoodD, c + Vector3.up * 1.32f, new Vector3(0.28f, 0.22f, 0.32f));
            b.Box(Black, c + new Vector3(0, 1.32f, 0.2f), new Vector3(0.18f, 0.18f, 0.1f));
            b.Cyl(Black, c + new Vector3(0, 1.32f, 0.22f), 0.12f, 0.14f, Quaternion.Euler(90f, 0, 0), 10);
            b.Cyl(C("6FA3C9"), c + new Vector3(0, 1.32f, 0.36f), 0.08f, 0.005f, Quaternion.Euler(90f, 0, 0), 10);
            Ground(s, c, new Vector3(0.45f, 1.45f, 0.45f));
        }

        static void ShoeRack(Shop s, float d)
        {
            var c = Spot(s, d, 0.35f); var b = s.New("신발 진열대", c);
            b = s.Part("진열대", c);
            for (int t = 0; t < 3; t++) b.Box(WoodD, c + new Vector3(0, 0.15f + t * 0.25f, -t * 0.06f), new Vector3(0.8f, 0.03f, 0.28f), Quaternion.Euler(10f, 0, 0));
            foreach (float x in new[] { -0.39f, 0.39f }) b.Box(WoodD, c + new Vector3(x, 0.4f, -0.06f), new Vector3(0.03f, 0.8f, 0.34f));
            var cols = new[] { "5A3424", "2B2B33", "8A1E2B", "A57A4E" };
            for (int t = 0; t < 3; t++)
                for (int k = 0; k < 3; k++)
                {
                    var p = c + new Vector3(-0.24f + k * 0.24f, 0.2f + t * 0.25f, -t * 0.06f);
                    var cm = C(cols[(t + k) % cols.Length]);
                    b = s.Part("신발", p);
                    for (int f = 0; f < 2; f++)
                    {
                        b.Box(cm, p + new Vector3(-0.045f + f * 0.09f, 0.02f, 0), new Vector3(0.07f, 0.05f, 0.2f));
                        b.Box(cm, p + new Vector3(-0.045f + f * 0.09f, 0.06f, -0.06f), new Vector3(0.07f, 0.08f, 0.08f));
                    }
                }
            Ground(s, c, new Vector3(0.82f, 0.85f, 0.4f));
        }

        static void HatStand(Shop s, float d)
        {
            var c = Spot(s, d, 0.4f); var b = s.New("모자 걸이", c);
            b = s.Part("걸이", c); var stand = b;
            b.Cyl(WoodD, c, 0.36f, 0.04f, null, 10); b.Cyl(WoodD, c, 0.05f, 1.6f, null, 8);
            var cols = new[] { "2B2B33", "C9A06A", "8A1E2B" };
            for (int k = 0; k < 3; k++)
            {
                var rot = Quaternion.Euler(0, k * 120f, 0);
                var hook = c + Vector3.up * (1.3f + k * 0.1f) + rot * new Vector3(0, 0, 0.14f);
                stand.Box(WoodD, c + Vector3.up * (1.3f + k * 0.1f) + rot * new Vector3(0, 0.03f, 0.07f), new Vector3(0.025f, 0.025f, 0.16f), rot * Quaternion.Euler(-25f, 0, 0));
                b = s.Part("모자", hook);
                b.Cyl(C(cols[k]), hook, 0.3f, 0.015f, rot * Quaternion.Euler(-20f, 0, 0), 12);
                b.Cyl(C(cols[k]), hook, 0.17f, 0.13f, rot * Quaternion.Euler(-20f, 0, 0), 12, 0.9f);
            }
            Ground(s, c, new Vector3(0.38f, 1.7f, 0.38f));
        }

        static void MilkCrates(Shop s, float d)
        {
            Builder b;
            for (int i = 0; i < 2; i++)
            {
                var c = Spot(s, d + i * 0.5f, 0.3f); b = s.New("우유 상자", c);
                for (int lvl = 0; lvl < (i == 0 ? 2 : 1); lvl++)
                {
                    var cc = c + Vector3.up * lvl * 0.3f;
                    b.Box(C("2E6FB2"), cc + Vector3.up * 0.04f, new Vector3(0.42f, 0.08f, 0.32f));
                    foreach (float x in new[] { -0.2f, 0.2f }) b.Box(C("2E6FB2"), cc + new Vector3(x, 0.14f, 0), new Vector3(0.02f, 0.28f, 0.32f));
                    foreach (float z in new[] { -0.15f, 0.15f }) b.Box(C("2E6FB2"), cc + new Vector3(0, 0.24f, z), new Vector3(0.42f, 0.06f, 0.02f));
                    for (int x = 0; x < 3; x++) for (int z = 0; z < 2; z++)
                    {
                        var bp = cc + new Vector3(-0.12f + x * 0.12f, 0.08f, -0.07f + z * 0.14f);
                        b.Cyl(White, bp, 0.08f, 0.2f, null, 8); b.Cyl(White, bp + Vector3.up * 0.2f, 0.05f, 0.04f, null, 8); b.Cyl(C("2E6FB2"), bp + Vector3.up * 0.24f, 0.052f, 0.015f, null, 8);
                    }
                }
                Ground(s, c, new Vector3(0.44f, i == 0 ? 0.6f : 0.3f, 0.34f));
            }
        }

        static void LampPosts(Shop s)
        {
            Builder b;
            foreach (float x in new[] { -1.0f, 1.0f })
            {
                var c = new Vector3(x, 0, 0.45f); b = s.New("가로등", c);
                b = s.Part("기둥", c);
                b.Cyl(Black, c, 0.2f, 0.15f, null, 8); b.Cyl(Black, c, 0.06f, 1.9f, null, 8);
                b = s.Part("랜턴", c + Vector3.up * 2.1f);
                Lantern(b, c + Vector3.up * 2.25f);
                b.Box(Black, c + new Vector3(0, 2.0f, 0), new Vector3(0.03f, 0.3f, 0.03f));
                Ground(s, c, new Vector3(0.22f, 2f, 0.22f));
            }
        }

        static void Easel(Shop s, float d)
        {
            var c = Spot(s, d, 0.45f); var b = s.New("이젤", c);
            b = s.Part("이젤", c);
            b.Box(WoodL, c + new Vector3(-0.22f, 0.75f, 0), new Vector3(0.035f, 1.55f, 0.035f), Quaternion.Euler(-8f, 0, -8f));
            b.Box(WoodL, c + new Vector3(0.22f, 0.75f, 0), new Vector3(0.035f, 1.55f, 0.035f), Quaternion.Euler(-8f, 0, 8f));
            b.Box(WoodL, c + new Vector3(0, 0.7f, -0.28f), new Vector3(0.035f, 1.45f, 0.035f), Quaternion.Euler(18f, 0, 0));
            b.Box(WoodL, c + new Vector3(0, 0.6f, 0.06f), new Vector3(0.55f, 0.04f, 0.06f));
            b = s.Part("캔버스", c + new Vector3(0, 0.98f, 0.06f));
            b.Box(White, c + new Vector3(0, 0.98f, 0.06f), new Vector3(0.6f, 0.7f, 0.02f), Quaternion.Euler(-8f, 0, 0));
            var cols = new[] { "6FA3C9", "F2C230", "2FB84E", "E76F8A" };
            for (int i = 0; i < 6; i++) b.Box(C(cols[i % 4]), c + new Vector3(R(s.rnd, -0.2f, 0.2f), R(s.rnd, 0.8f, 1.2f), 0.075f), new Vector3(R(s.rnd, 0.1f, 0.25f), R(s.rnd, 0.06f, 0.15f), 0.005f), Quaternion.Euler(-8f, 0, R(s.rnd, -20, 20)));
            Ground(s, c, new Vector3(0.6f, 1.5f, 0.5f));
        }

        static void FruitStand(Shop s, float d)
        {
            var c = Spot(s, d, 0.45f); var b = s.New("과일 진열대", c);
            b = s.Part("진열대", c); var stand = b;
            b.Box(WoodD, c + Vector3.up * 0.35f, new Vector3(1.1f, 0.7f, 0.5f));
            var fruits = new[] { ("D93A2E", 0.08f), ("F59E5C", 0.085f), ("F2C230", 0.07f), ("6FA347", 0.08f), ("7A3B8F", 0.05f) };
            for (int k = 0; k < 4; k++)
            {
                var bc = c + new Vector3(-0.39f + k * 0.26f, 0.72f, 0.02f);
                b = s.Part("과일 상자", bc);
                b.Box(WoodL, bc + Vector3.up * 0.04f, new Vector3(0.24f, 0.08f, 0.42f), Quaternion.Euler(12f, 0, 0));
                var (hex, sz) = fruits[k % fruits.Length]; var fm = C(hex);
                for (int i = 0; i < 9; i++) b.Ball(fm, bc + new Vector3(R(s.rnd, -0.08f, 0.08f), 0.1f + R(s.rnd, 0, 0.04f), R(s.rnd, -0.15f, 0.15f)), Vector3.one * sz);
            }
            stand.Box(C("E8DCC8"), c + new Vector3(0, 0.62f, 0.26f), new Vector3(1.1f, 0.12f, 0.01f));
            Ground(s, c, new Vector3(1.12f, 0.9f, 0.55f));
        }

        static void RopePosts(Shop s)
        {
            var b = s.New("벨벳 줄", new Vector3(0, 0, 0.7f)); var velvet = C("8A1E2B");
            float[] xs = { -1.1f, 1.1f };
            foreach (float x in xs)
            {
                var c = new Vector3(x, 0, 0.7f);
                b = s.Part("기둥", c);
                b.Cyl(Brass, c, 0.22f, 0.04f, null, 10); b.Cyl(Brass, c, 0.05f, 0.9f, null, 8); b.Ball(Brass, c + Vector3.up * 0.93f, Vector3.one * 0.08f);
                Ground(s, c, new Vector3(0.22f, 0.95f, 0.22f));
            }
            b = s.Part("벨벳 줄", new Vector3(0, 0.8f, 0.7f));
            for (int i = 0; i < 8; i++)
            {
                float t0 = i / 8f, t1 = (i + 1) / 8f;
                Vector3 P(float t) => new Vector3(Mathf.Lerp(xs[0], xs[1], t), 0.86f - Mathf.Sin(t * Mathf.PI) * 0.18f, 0.7f);
                var a = P(t0); var e = P(t1);
                b.Box(velvet, (a + e) * 0.5f, new Vector3((e - a).magnitude, 0.03f, 0.03f), Quaternion.FromToRotation(Vector3.right, e - a));
            }
        }

        // ==================================================================
        // ④ 미니어처 수리점 정면 (톰의 가게)
        //    로컬 x = 정면을 바라볼 때 오른쪽(월드 -z), 0 = 문 가운데 / z = 바깥(+x) / y = 바닥
        //    문 x ±0.48 · 쇼윈도 x -1.05 ~ -3.65 · 벽 끝 x +1.25 / -5.05 · 글자 간판 y 2.29~2.51 · 지붕 끝 y 2.99
        // ==================================================================
        static void TomShop()
        {
            var room = GameObject.Find("--WORKSHOP (수리점)--/Room");
            var door = GameObject.Find("--WORKSHOP (수리점)--/Room/Entrance_Customer (손님 출입문)/Door");
            if (!room || !door) return;
            var db = door.GetComponent<Renderer>().bounds;
            var origin = new Vector3(5.15f, 0f, db.center.z);
            if (Physics.Raycast(origin + Vector3.right * 0.6f + Vector3.up * 2f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)) origin.y = hit.point.y;
            var root = new GameObject("TomFront" + Tag).transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "decor");
            root.SetParent(room.transform, true);
            root.SetPositionAndRotation(origin, Quaternion.LookRotation(Vector3.right, Vector3.up));
            var s = new Shop { t = room.transform, name = "톰의 미니어처 가게", root = root, rnd = new System.Random(1204), left = -5.05f, right = 1.25f, side = -1 };
            var b = s.b;
            float gy = -origin.y; // 바닥 높이 보정 (y 는 인도 기준)

            // (1) 돌출 간판: 작은 집 + 톱니바퀴 + 렌치 아이콘, 랜턴
            {
                float x = 1.02f, y = 2.5f;
                b = s.New("돌출 간판", s.P(x, y, 0.3f));
                b = s.Part("받침대", s.P(x, y + 0.3f, 0.3f));
                b.Box(Iron, s.P(x, y + 0.36f, 0.4f), new Vector3(0.03f, 0.03f, 0.8f));
                b.Box(Iron, s.P(x, y + 0.2f, 0.06f), new Vector3(0.05f, 0.45f, 0.06f));
                b.Box(Iron, s.P(x, y + 0.26f, 0.22f), new Vector3(0.025f, 0.025f, 0.36f), Quaternion.Euler(-25f, 0, 0));
                // 받침대 장식 소용돌이
                for (int i = 0; i < 6; i++) { float a = i * 60f * Mathf.Deg2Rad; b.Box(Iron, s.P(x, y + 0.27f + Mathf.Sin(a) * 0.05f, 0.62f + Mathf.Cos(a) * 0.05f), new Vector3(0.012f, 0.012f, 0.05f), Quaternion.Euler(-i * 60f, 0, 0)); }
                for (int i = 0; i < 2; i++) b.Box(Iron, s.P(x, y + 0.33f, 0.24f + i * 0.44f), new Vector3(0.01f, 0.06f, 0.01f));
                var bc = s.P(x, y, 0.46f);
                b = s.Part("간판 판", bc);
                b.Box(C("1F4E46"), bc, new Vector3(0.05f, 0.56f, 0.6f));
                b.Box(Brass, bc, new Vector3(0.045f, 0.6f, 0.64f));
                // 집
                IBox(b, bc, C("F2ECE0"), -0.06f, -0.06f, 0.24f, 0.18f);
                IBox(b, bc, C("C0463A"), -0.12f, 0.06f, 0.2f, 0.05f, 38f);
                IBox(b, bc, C("C0463A"), 0.0f, 0.06f, 0.2f, 0.05f, -38f);
                IBox(b, bc, C("6B3B2A"), -0.06f, -0.1f, 0.06f, 0.1f, 0, 0.085f);
                IBox(b, bc, C("6FA3C9"), -0.13f, -0.04f, 0.05f, 0.05f, 0, 0.085f);
                // 톱니
                var gear = Brass;
                IDisk(b, bc, gear, 0.15f, 0.08f, 0.14f);
                for (int i = 0; i < 8; i++) { float a = i * 45f; IBox(b, bc, gear, 0.15f + Mathf.Cos(a * Mathf.Deg2Rad) * 0.075f, 0.08f + Mathf.Sin(a * Mathf.Deg2Rad) * 0.075f, 0.035f, 0.035f, -a); }
                IDisk(b, bc, C("1F4E46"), 0.15f, 0.08f, 0.05f, 0.085f);
                // 렌치
                IBox(b, bc, C("D9D9D9"), 0.14f, -0.13f, 0.2f, 0.035f, 30f, 0.085f);
                IDisk(b, bc, C("D9D9D9"), 0.22f, -0.085f, 0.07f, 0.085f);
                b = s.Part("랜턴", s.P(x, y + 0.24f, 0.86f)); Lantern(b, s.P(x, y + 0.36f, 0.86f));
            }

            // (2) 문 양옆 벽등 (랜턴)
            foreach (float x in new[] { 0.78f, -0.78f })
            {
                float y = 1.95f;
                b = s.New("벽등", s.P(x, y, 0.1f));
                b = s.Part("벽 받침", s.P(x, y, 0.05f));
                b.Box(Iron, s.P(x, y, 0.015f), new Vector3(0.1f, 0.16f, 0.03f));
                b.Box(Iron, s.P(x, y + 0.06f, 0.1f), new Vector3(0.02f, 0.02f, 0.17f));
                b.Box(Iron, s.P(x, y - 0.01f, 0.07f), new Vector3(0.015f, 0.015f, 0.13f), Quaternion.Euler(40f, 0, 0));
                b = s.Part("랜턴", s.P(x, y - 0.06f, 0.18f)); Lantern(b, s.P(x, y + 0.06f, 0.18f));
            }

            // (3) 빨간 우편함 + 놋쇠 번지판
            {
                var c = s.P(-0.78f, 1.15f, 0.08f);
                b = s.New("우편함", c);
                b.Box(C("B8322A"), c, new Vector3(0.26f, 0.32f, 0.14f));
                b.Box(C("8E241E"), c + new Vector3(0, 0.18f, 0.01f), new Vector3(0.29f, 0.05f, 0.16f));
                b.Box(Black, c + new Vector3(0, 0.08f, 0.072f), new Vector3(0.16f, 0.015f, 0.005f));
                b.Box(Brass, c + new Vector3(0, -0.05f, 0.072f), new Vector3(0.08f, 0.05f, 0.005f));
                b = s.New("번지판", s.P(0.78f, 1.35f, 0.02f));
                b.Box(Brass, s.P(0.78f, 1.35f, 0.012f), new Vector3(0.16f, 0.1f, 0.02f));
                b.Box(C("1F4E46"), s.P(0.78f, 1.35f, 0.024f), new Vector3(0.13f, 0.07f, 0.005f));
            }

            // (4) 쇼윈도 아래 화단: 1204 요청으로 뺌

            // (5) 칠판 입간판 (문과 쇼윈도 사이 앞)
            {
                var c = s.P(-0.75f, 0f, 0.85f);
                b = s.New("칠판 입간판", c);
                b.Box(WoodD, c + new Vector3(0, 0.45f, 0.1f), new Vector3(0.55f, 0.9f, 0.03f), Quaternion.Euler(-12f, 0, 0));
                b.Box(WoodD, c + new Vector3(0, 0.45f, -0.1f), new Vector3(0.55f, 0.9f, 0.03f), Quaternion.Euler(12f, 0, 0));
                foreach (float z in new[] { 0.118f, -0.118f })
                {
                    float sg = Mathf.Sign(z); var rot = Quaternion.Euler(-12f * sg, 0, 0);
                    b.Box(C("23302C"), c + new Vector3(0, 0.48f, z), new Vector3(0.46f, 0.7f, 0.01f), rot);
                    // 분필 그림: 톱니 + 집 + 글씨 줄
                    b.Box(White, c + new Vector3(0, 0.74f, z + sg * 0.005f), new Vector3(0.3f, 0.02f, 0.004f), rot);
                    b.Box(White, c + new Vector3(-0.08f, 0.55f, z + sg * 0.006f - sg * 0.03f * 0f), new Vector3(0.12f, 0.1f, 0.004f), rot);
                    b.Box(C("F2C230"), c + new Vector3(0.09f, 0.56f, z + sg * 0.006f), new Vector3(0.09f, 0.09f, 0.004f), rot * Quaternion.Euler(0, 0, 45f));
                    for (int i = 0; i < 3; i++) b.Box(White, c + new Vector3(R(s.rnd, -0.04f, 0.04f), 0.38f - i * 0.08f, z + sg * 0.005f - sg * i * 0.017f), new Vector3(R(s.rnd, 0.2f, 0.32f), 0.015f, 0.004f), rot);
                }
                Ground(s, c, new Vector3(0.55f, 0.9f, 0.3f));
            }

            // (6) 쇼윈도 오른쪽 끝: 벤치 + 수리 끝난 장난감 상자 + 화분
            {
                var c = s.P(-4.35f, 0f, 0.35f);
                b = s.New("벤치", c);
                for (int i = 0; i < 3; i++) b.Box(WoodL, c + new Vector3(0, 0.45f, -0.1f + i * 0.1f), new Vector3(1.1f, 0.035f, 0.085f));
                for (int i = 0; i < 2; i++) b.Box(WoodL, c + new Vector3(0, 0.62f + i * 0.13f, -0.17f), new Vector3(1.1f, 0.09f, 0.03f));
                foreach (float x in new[] { -0.48f, 0.48f }) { b.Box(Iron, c + new Vector3(x, 0.22f, 0), new Vector3(0.04f, 0.44f, 0.36f)); b.Box(Iron, c + new Vector3(x, 0.6f, -0.18f), new Vector3(0.04f, 0.36f, 0.04f)); }
                // 벤치 위 장난감 상자: 1204 요청으로 뺌
                Ground(s, c, new Vector3(1.15f, 0.9f, 0.45f));
                var pc = s.P(-4.85f, 0f, 0.9f);
                b = s.New("화분", pc);
                PottedShrub(b, pc, s.rnd, 0.75f);
                Ground(s, pc, new Vector3(0.4f, 0.8f, 0.4f));
            }

            Flush(s);
        }

        // ==================================================================
        // ③ 출입 종 (미니어처 수리점 문 안쪽 위)
        // ==================================================================
        static bool DoorBell()
        {
            var door = GameObject.Find("--WORKSHOP (수리점)--/Room/Entrance_Customer (손님 출입문)/Door");
            var lintel = GameObject.Find("--WORKSHOP (수리점)--/Room/Entrance_Customer (손님 출입문)/Lintel");
            if (!door || !lintel) return false;
            var db = door.GetComponent<Renderer>().bounds; var lb = lintel.GetComponent<Renderer>().bounds;
            // 문 안쪽(가게 안 = -x) 인방 아래, 문 손잡이 쪽 (문이 열리면 위 모서리가 종을 툭 침)
            var knob = GameObject.Find("--WORKSHOP (수리점)--/Room/Entrance_Customer (손님 출입문)/Door_Knob");
            float z = knob ? Mathf.Lerp(db.center.z, knob.transform.position.z, 0.55f) : db.center.z;
            var mount = new Vector3(lb.min.x, lb.min.y + 0.12f, z);
            var root = new GameObject("DoorBell (출입 종)" + Tag).transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "decor");
            root.SetParent(lintel.transform.parent, true);
            root.SetPositionAndRotation(mount, Quaternion.LookRotation(Vector3.left, Vector3.up)); // 로컬 +z = 가게 안쪽
            var arm = new Builder();
            arm.Box(Iron, new Vector3(0, 0, 0.01f), new Vector3(0.05f, 0.09f, 0.02f));                                 // 벽 고정판
            // 둥글게 말린 쇠 받침 (작은 조각을 호 모양으로)
            for (int i = 0; i < 7; i++)
            {
                float a0 = i / 7f * 160f, a1 = (i + 1) / 7f * 160f;
                Vector3 P(float a) => new Vector3(0, Mathf.Sin(a * Mathf.Deg2Rad) * 0.045f, 0.02f + (1f - Mathf.Cos(a * Mathf.Deg2Rad)) * 0.06f);
                var p0 = P(a0); var p1 = P(a1);
                arm.Box(Iron, (p0 + p1) * 0.5f, new Vector3(0.012f, 0.012f, (p1 - p0).magnitude + 0.004f), Quaternion.LookRotation(p1 - p0));
            }
            arm.Box(Iron, new Vector3(0, -0.005f, 0.09f), new Vector3(0.012f, 0.012f, 0.16f));                          // 곧은 팔
            arm.Ball(Iron, new Vector3(0, 0.03f, 0.13f), Vector3.one * 0.02f);
            arm.Bake(root, "BellArm");
            // 매달린 종 (피벗 = 고리)
            var pivot = new GameObject("BellPivot" + Tag).transform;
            Undo.RegisterCreatedObjectUndo(pivot.gameObject, "decor");
            pivot.SetParent(root, false); pivot.localPosition = new Vector3(0, -0.01f, 0.15f);
            var bell = new Builder();
            bell.Box(Iron, new Vector3(0, -0.02f, 0), new Vector3(0.006f, 0.04f, 0.006f));
            bell.Ball(Brass, new Vector3(0, -0.045f, 0), new Vector3(0.03f, 0.025f, 0.03f));
            bell.Cyl(Brass, new Vector3(0, -0.105f, 0), 0.075f, 0.065f, null, 12, 0.5f);                                    // 종 몸통
            bell.Cyl(Brass, new Vector3(0, -0.11f, 0), 0.085f, 0.012f, null, 12);                                          // 종 입구 테
            bell.Ball(Iron, new Vector3(0, -0.115f, 0), Vector3.one * 0.016f);                                             // 추
            bell.Bake(pivot, "Bell");
            var ringer = Undo.AddComponent<DoorBellRinger>(root.gameObject);
            ringer.door = door.transform; ringer.bell = pivot;
            return true;
        }
    }
}
