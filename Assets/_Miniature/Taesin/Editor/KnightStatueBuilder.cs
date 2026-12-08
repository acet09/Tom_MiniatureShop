// 중세마을 1 석상 수리 미션 만들기 (태신 영역)
// - 에셋: Taesin/ThirdParty/KnightStatue (Unity Asset Store "Knight Statue", Infinity3DGame)
// - 석상 몸에서 투구(목까지 머리 통째로)·사진 기준 오른쪽 팔을 떼어 내고, 방패는 따로 있는 모델 그대로 씀
// - 떼어 낸 자리(목·팔 끝)는 막음 (뚜껑 면)
// - 결과는 P_W1_Missions 의 Task_Statue 아래 "KnightStatue (석상 수리)" 에만 들어감 (씬은 안 건드림)
// 메뉴: Tools/Taesin/중세마을1 석상 수리 만들기
using System.Collections.Generic;
using System.IO;
using Miniature.Missions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions.EditorTools
{
    public static class KnightStatueBuilder
    {
        const string Root = "Assets/_Miniature/Taesin";
        const string KsDir = Root + "/ThirdParty/KnightStatue";
        const string StatueFbx = KsDir + "/Models/Knight_Statue_Shield.fbx";
        const string ShieldFbx = KsDir + "/Models/Shield.fbx";
        const string MeshDir = Root + "/Meshes/KnightStatue";
        const string GhostMatPath = Root + "/Materials/M_KS_Ghost.mat";
        const string PlinthMatPath = Root + "/ThirdParty/MedievalVillageMegaKit/Materials/M_BP_stone.mat";
        const string MissionsPrefab = Root + "/Missions/P_W1_Missions.prefab";
        const string TaskName = "Task_Statue (조각상)";
        const string StatueRootName = "KnightStatue (석상 수리)";

        // ---- 고칠 수 있는 값 ----
        /// 모델 배율 (원본 높이 5.3 → 약 2.4m)
        public static float S = 0.45f;
        /// 석상 자리 (P_W1_Missions 기준 = 마을 KnightStatuePoint 자리, 땅 높이 4.93)
        public static Vector3 SpotInMissions = new Vector3(-1.6f, 4.93f, 2.7f);
        /// 석상이 보는 방향 (Y 회전). 180 = 사진의 화살표(아래쪽 나무 쪽)
        public static float Yaw = 180f;
        /// 받침판 반지름·높이 (m)
        public static float PlinthRadius = 0.85f, PlinthHeight = 0.25f;
        /// 투구: 원본 좌표에서 이 높이 위, 가운데 범위 안 삼각형 = 머리(목 포함)
        public static float HeadCutY = 4.5f, HeadHalfX = 0.33f, HeadHalfZ = 0.36f;
        /// 떼어 낼 팔: -1 = 정면 사진에서 오른쪽(모델 -X), +1 = 왼쪽
        public static int ArmSide = -1;

        // 떨어진 부품 자리 (석상 기준: +Z = 석상 앞쪽) 와 놓인 방향
        static readonly Vector3 HelmetSpot = new Vector3(0.95f, 0f, 1.15f), HelmetRest = new Vector3(0f, 35f, 95f);
        static readonly Vector3 ArmSpot = new Vector3(-1.15f, 0f, 0.75f), ArmRest = new Vector3(0f, -40f, 0f);
        static readonly Vector3 ShieldSpot = new Vector3(0.1f, 0f, 2.0f), ShieldRest = new Vector3(-90f, 12f, 0f);

        [MenuItem("Tools/Taesin/중세마을1 석상 수리 만들기")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Play 를 끄고 실행하세요"); return; }
            var statueSrc = AssetDatabase.LoadAssetAtPath<GameObject>(StatueFbx);
            var shieldSrc = AssetDatabase.LoadAssetAtPath<GameObject>(ShieldFbx);
            if (!statueSrc || !shieldSrc) { Debug.LogError("KnightStatue 모델이 없습니다: " + KsDir); return; }
            var srcMesh = statueSrc.GetComponentInChildren<MeshFilter>().sharedMesh;
            var mat = statueSrc.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            var shieldMeshSrc = shieldSrc.GetComponentInChildren<MeshFilter>().sharedMesh;
            var shieldMat = shieldSrc.GetComponentInChildren<MeshRenderer>().sharedMaterial;

            Directory.CreateDirectory(MeshDir);
            var split = Split(srcMesh);
            var bodyMesh = SaveMesh(split.body, "KS_Body");
            var helmetMesh = SaveMesh(split.helmet, "KS_Helmet");
            var armMesh = SaveMesh(split.arm, "KS_Arm");
            Vector3 shieldCenter;
            var shieldMesh = SaveMesh(Recentered(shieldMeshSrc, out shieldCenter), "KS_Shield");

            var ghostMat = GetGhostMaterial();
            var plinthMat = AssetDatabase.LoadAssetAtPath<Material>(PlinthMatPath);

            var root = PrefabUtility.LoadPrefabContents(MissionsPrefab);
            try
            {
                var task = root.transform.Find(TaskName);
                if (!task) { Debug.LogError(TaskName + " 를 못 찾음"); return; }
                var old = task.Find(StatueRootName);
                if (old) Object.DestroyImmediate(old.gameObject);

                var ks = new GameObject(StatueRootName).transform;
                ks.SetParent(task, false);
                ks.position = root.transform.TransformPoint(SpotInMissions);
                ks.rotation = root.transform.rotation * Quaternion.Euler(0f, Yaw, 0f);

                // 받침판
                var plinth = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                plinth.name = "Plinth (받침판)";
                plinth.transform.SetParent(ks, false);
                plinth.transform.localPosition = new Vector3(0f, PlinthHeight * 0.5f, 0f);
                plinth.transform.localScale = new Vector3(PlinthRadius * 2f, PlinthHeight * 0.5f, PlinthRadius * 2f);
                Object.DestroyImmediate(plinth.GetComponent<Collider>());
                var pmc = plinth.AddComponent<MeshCollider>();
                pmc.sharedMesh = plinth.GetComponent<MeshFilter>().sharedMesh; pmc.convex = true;
                if (plinthMat) plinth.GetComponent<MeshRenderer>().sharedMaterial = plinthMat;

                // 석상 몸
                var body = new GameObject("Statue (석상 몸)").transform;
                body.SetParent(ks, false);
                body.localPosition = new Vector3(0f, PlinthHeight, 0f);
                body.gameObject.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
                body.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
                var bc = body.gameObject.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, HeadCutY * S * 0.5f, -0.05f * S);
                bc.size = new Vector3(1.25f * S, HeadCutY * S, 1.15f * S);

                // 끼울 자리
                var targets = new GameObject("Targets (끼울 자리)").transform;
                targets.SetParent(body, false);
                Transform T(string n, Vector3 p) { var t = new GameObject(n).transform; t.SetParent(targets, false); t.localPosition = p; return t; }
                var tHelmet = T("Target_Helmet", split.helmetCenter);
                var tArm = T("Target_Arm", split.armCenter);
                var tShield = T("Target_Shield", shieldCenter);

                // 떨어진 부품
                var pieces = new GameObject("Pieces (떨어진 부품)").transform;
                pieces.SetParent(ks, false);
                var pHelmet = MakePiece(pieces, "Piece_Helmet (투구)", "투구", helmetMesh, mat, tHelmet, HelmetSpot, HelmetRest, 1f);
                var pArm = MakePiece(pieces, "Piece_Arm (팔)", "팔", armMesh, mat, tArm, ArmSpot, ArmRest, 1.5f);
                var pShield = MakePiece(pieces, "Piece_Shield (방패)", "방패", shieldMesh, shieldMat ? shieldMat : mat, tShield, ShieldSpot, ShieldRest, 2f);

                var repair = ks.gameObject.AddComponent<StatueRepair>();
                repair.pieces = new[] { pHelmet, pArm, pShield };
                repair.stuckArea = bc;
                repair.ghostMaterial = ghostMat;

                PrefabUtility.SaveAsPrefabAsset(root, MissionsPrefab);
                Debug.Log("[석상] P_W1_Missions 에 석상 수리 만듦");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static StatuePiece MakePiece(Transform parent, string name, string label, Mesh mesh, Material mat, Transform target, Vector3 spot, Vector3 restEuler, float mass)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            var rot = Quaternion.Euler(restEuler);
            float minY = float.MaxValue;
            foreach (var v in mesh.vertices) minY = Mathf.Min(minY, (rot * v).y);
            g.transform.localPosition = new Vector3(spot.x, -minY + 0.02f, spot.z);
            g.transform.localRotation = rot;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var col = g.AddComponent<BoxCollider>();
            col.center = mesh.bounds.center;
            col.size = Vector3.Max(mesh.bounds.size, Vector3.one * 0.05f);
            var rb = g.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var grab = g.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.useDynamicAttach = true;
            grab.throwOnDetach = false;
            var p = g.AddComponent<StatuePiece>();
            p.target = target;
            p.label = label;
            return p;
        }

        // ==================================================================
        // 메시 나누기
        // ==================================================================
        struct SplitResult { public Mesh body, helmet, arm; public Vector3 helmetCenter, armCenter; }

        static Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 1000f), Mathf.RoundToInt(p.y * 1000f), Mathf.RoundToInt(p.z * 1000f));

        static Vector2 capUV;
        /// 뚜껑 면(목·팔 자른 곳) 색을 가져올 텍스처 자리 (KS_1 텍스처의 밝은 돌 색 = 망토 가운데)
        public static Vector2 CapUV = new Vector2(0.07f, 0.5f);

        static SplitResult Split(Mesh src)
        {
            var v = src.vertices; var tri = src.triangles; int n = v.Length;
            capUV = CapUV;
            // 같은 위치 정점 묶기 → 섬(따로 떨어진 조각) 찾기
            var keyId = new int[n];
            var keys = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < n; i++) { var k = Key(v[i]); if (!keys.TryGetValue(k, out int id)) { id = keys.Count; keys[k] = id; } keyId[i] = id; }
            var uf = new UnionFind(keys.Count);
            for (int t = 0; t < tri.Length; t += 3) { uf.Union(keyId[tri[t]], keyId[tri[t + 1]]); uf.Union(keyId[tri[t + 1]], keyId[tri[t + 2]]); }
            var isSum = new Dictionary<int, Vector3>(); var isCnt = new Dictionary<int, int>();
            for (int i = 0; i < n; i++) { int r = uf.Find(keyId[i]); isSum.TryGetValue(r, out var s); isCnt.TryGetValue(r, out var c); isSum[r] = s + v[i]; isCnt[r] = c + 1; }
            int bodyIsland = -1, armIsland = -1, best = 0; float armBest = 0f;
            foreach (var kv in isCnt) if (kv.Value > best) { best = kv.Value; bodyIsland = kv.Key; }
            // 팔 = 가운데 높이(3.2~4.4)·앞쪽에 있는 섬 중 ArmSide 쪽
            foreach (var kv in isCnt)
            {
                if (kv.Key == bodyIsland) continue;
                var c = isSum[kv.Key] / kv.Value;
                if (c.y > 3.2f && c.y < 4.4f && c.z > 0.2f && c.x * ArmSide > armBest) { armBest = c.x * ArmSide; armIsland = kv.Key; }
            }

            var bodyT = new List<int>(); var headT = new List<int>(); var armT = new List<int>();
            for (int t = 0; t < tri.Length; t += 3)
            {
                int r = uf.Find(keyId[tri[t]]);
                Vector3 a = v[tri[t]], b = v[tri[t + 1]], c = v[tri[t + 2]], cen = (a + b + c) / 3f;
                var list = bodyT;
                if (r == armIsland) list = armT;
                else if (r == bodyIsland && Mathf.Min(a.y, Mathf.Min(b.y, c.y)) >= HeadCutY && Mathf.Abs(cen.x) < HeadHalfX && Mathf.Abs(cen.z) < HeadHalfZ) list = headT;
                list.Add(tri[t]); list.Add(tri[t + 1]); list.Add(tri[t + 2]);
            }

            // 머리와 몸이 함께 쓰는 정점 = 자른 선
            var headKeys = new HashSet<int>(); foreach (var i in headT) headKeys.Add(keyId[i]);
            var cutKeys = new HashSet<int>(); foreach (var i in bodyT) if (headKeys.Contains(keyId[i])) cutKeys.Add(keyId[i]);

            var res = new SplitResult();
            res.body = BuildMesh(src, bodyT, keyId, (a, b) => cutKeys.Contains(a) && cutKeys.Contains(b), false, out _);
            res.helmet = BuildMesh(src, headT, keyId, (a, b) => cutKeys.Contains(a) && cutKeys.Contains(b), true, out res.helmetCenter);
            res.arm = BuildMesh(src, armT, keyId, (a, b) => true, true, out res.armCenter);
            return res;
        }

        /// 삼각형 목록으로 메시 만들기 + 열린 가장자리 막기(뚜껑). 배율 S 적용, recenter 면 가운데를 피벗으로
        static Mesh BuildMesh(Mesh src, List<int> tris, int[] keyId, System.Func<int, int, bool> capEdge, bool recenter, out Vector3 center)
        {
            var sv = src.vertices; var sn = src.normals; var suv = src.uv; var stan = src.tangents;
            bool hasT = stan != null && stan.Length == sv.Length, hasUV = suv != null && suv.Length == sv.Length;
            var V = new List<Vector3>(); var N = new List<Vector3>(); var UV = new List<Vector2>(); var TG = new List<Vector4>(); var I = new List<int>();
            var map = new Dictionary<int, int>();
            int Use(int i)
            {
                if (map.TryGetValue(i, out int j)) return j;
                j = V.Count; map[i] = j;
                V.Add(sv[i] * S); N.Add(sn[i]); UV.Add(hasUV ? suv[i] : Vector2.zero); TG.Add(hasT ? stan[i] : new Vector4(1, 0, 0, 1));
                return j;
            }
            foreach (var i in tris) I.Add(Use(i));

            // 열린 가장자리 찾기 (같은 위치 기준으로 한 번만 쓰인 변)
            var edgeCount = new Dictionary<long, int>();
            long EK(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            for (int t = 0; t < tris.Count; t += 3)
                for (int e = 0; e < 3; e++) { long k = EK(keyId[tris[t + e]], keyId[tris[t + (e + 1) % 3]]); edgeCount.TryGetValue(k, out int c); edgeCount[k] = c + 1; }
            var open = new List<(int a, int b)>();   // 원본 정점 번호, 삼각형 안의 방향 그대로
            for (int t = 0; t < tris.Count; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = tris[t + e], b = tris[t + (e + 1) % 3];
                    if (edgeCount[EK(keyId[a], keyId[b])] == 1 && capEdge(keyId[a], keyId[b])) open.Add((a, b));
                }
            if (open.Count > 0)
            {
                // 이어진 가장자리끼리 묶어서 각 구멍의 가운데를 구함
                var ids = new Dictionary<int, int>();
                int Id(int k) { if (!ids.TryGetValue(k, out int x)) { x = ids.Count; ids[k] = x; } return x; }
                foreach (var e in open) { Id(keyId[e.a]); Id(keyId[e.b]); }
                var uf = new UnionFind(ids.Count);
                foreach (var e in open) uf.Union(Id(keyId[e.a]), Id(keyId[e.b]));
                var gSum = new Dictionary<int, Vector3>(); var gCnt = new Dictionary<int, int>(); var gUV = new Dictionary<int, Vector2>();
                var seen = new HashSet<int>();
                foreach (var e in open)
                    foreach (var i in new[] { e.a, e.b })
                    {
                        if (!seen.Add(keyId[i])) continue;
                        int g = uf.Find(Id(keyId[i]));
                        gSum.TryGetValue(g, out var s); gCnt.TryGetValue(g, out var c);
                        gSum[g] = s + sv[i]; gCnt[g] = c + 1;
                        if (!gUV.ContainsKey(g)) gUV[g] = capUV;
                    }
                foreach (var e in open)
                {
                    int g = uf.Find(Id(keyId[e.a]));
                    Vector3 c = gSum[g] / gCnt[g] * S, pa = sv[e.b] * S, pb = sv[e.a] * S;   // 방향 뒤집어서 바깥을 보게
                    var nrm = Vector3.Cross(pb - pa, c - pa).normalized;
                    foreach (var p in new[] { pa, pb, c })
                    {
                        var tg = Vector3.Cross(nrm, Mathf.Abs(nrm.y) < 0.9f ? Vector3.up : Vector3.forward).normalized;
                        I.Add(V.Count); V.Add(p); N.Add(nrm); UV.Add(gUV[g]); TG.Add(new Vector4(tg.x, tg.y, tg.z, -1f));   // 이 모델 노멀맵은 w=-1 이어야 밝게 보임
                    }
                }
            }

            center = Vector3.zero;
            if (recenter)
            {
                var b = new Bounds(V[0], Vector3.zero); foreach (var p in V) b.Encapsulate(p);
                center = b.center;
                for (int i = 0; i < V.Count; i++) V[i] -= center;
            }
            var m = new Mesh();
            m.indexFormat = V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, UV); m.SetTangents(TG); m.SetTriangles(I, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh Recentered(Mesh src, out Vector3 center)
        {
            var m = Object.Instantiate(src);
            var v = m.vertices;
            for (int i = 0; i < v.Length; i++) v[i] *= S;
            var b = new Bounds(v[0], Vector3.zero); foreach (var p in v) b.Encapsulate(p);
            center = b.center;
            for (int i = 0; i < v.Length; i++) v[i] -= center;
            m.vertices = v; m.RecalculateBounds();
            return m;
        }

        static Mesh SaveMesh(Mesh m, string name)
        {
            string path = MeshDir + "/" + name + ".asset";
            m.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) { EditorUtility.CopySerialized(m, existing); existing.name = name; EditorUtility.SetDirty(existing); AssetDatabase.SaveAssets(); return existing; }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Material GetGhostMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(GhostMatPath);
            if (m) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 2f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.35f));
            AssetDatabase.CreateAsset(m, GhostMatPath);
            return m;
        }

        class UnionFind
        {
            readonly int[] p;
            public UnionFind(int n) { p = new int[n]; for (int i = 0; i < n; i++) p[i] = i; }
            public int Find(int x) { while (p[x] != x) { p[x] = p[p[x]]; x = p[x]; } return x; }
            public void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) p[a] = b; }
        }

        // ==================================================================
        // 미리보기 사진 (씬 안 건드림): Temp/KnightStatueShots/*.png
        // ==================================================================
        [MenuItem("Tools/Taesin/중세마을1 석상 미리보기 사진")]
        public static string Shots()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MissionsPrefab);
            var src = prefab.transform.Find(TaskName + "/" + StatueRootName);
            if (!src) return "석상 없음 — 먼저 만들기 메뉴";
            var ps = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var inst = Object.Instantiate(src.gameObject);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(inst, ps);
            inst.transform.SetPositionAndRotation(Vector3.zero, src.localRotation);
            var camGo = new GameObject("cam"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, ps);
            var cam = camGo.AddComponent<Camera>(); cam.scene = ps; cam.cameraType = CameraType.Preview;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.62f, 0.52f, 0.38f); cam.fieldOfView = 35;
            var lightGo = new GameObject("light"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(lightGo, ps);
            var l = lightGo.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.4f; lightGo.transform.rotation = Quaternion.Euler(40, 160, 0);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ground, ps);
            ground.transform.localScale = Vector3.one * 2f;
            string dir = "Temp/KnightStatueShots"; Directory.CreateDirectory(dir);
            // 석상 정면 = 루트의 +Z
            var fwd = inst.transform.forward;
            var views = new (string n, float yaw, float pitch, float dist, float h)[] {
                ("front", 0, 12, 6.5f, 1.3f), ("side", -70, 15, 6f, 1.3f), ("chest", 0, 25, 2.4f, 1.95f), ("top", 20, 55, 6f, 0.6f) };
            lightGo.transform.rotation = Quaternion.LookRotation((-fwd + Vector3.down * 1.2f + inst.transform.right * 0.4f).normalized);
            var outTex = new Texture2D(1600, 500, TextureFormat.RGB24, false);
            for (int i = 0; i < views.Length; i++)
            {
                var c = new Vector3(0, views[i].h, 0) + fwd * (views[i].n == "chest" ? 0.1f : 0.6f);
                var dirv = Quaternion.AngleAxis(views[i].yaw, Vector3.up) * fwd;
                dirv = Quaternion.AngleAxis(-views[i].pitch, Vector3.Cross(Vector3.up, dirv).normalized) * dirv;
                cam.transform.position = c + dirv * views[i].dist; cam.transform.LookAt(c);
                var rt = new RenderTexture(400, 500, 24); cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt; var t2 = new Texture2D(400, 500, TextureFormat.RGB24, false); t2.ReadPixels(new Rect(0, 0, 400, 500), 0, 0); t2.Apply();
                outTex.SetPixels(i * 400, 0, 400, 500, t2.GetPixels());
                RenderTexture.active = null; rt.Release();
            }
            outTex.Apply();
            string path = Path.GetFullPath(dir + "/statue.png");
            File.WriteAllBytes(path, outTex.EncodeToPNG());
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(ps);
            Debug.Log("[석상] 사진: " + path);
            return path;
        }
    }
}
