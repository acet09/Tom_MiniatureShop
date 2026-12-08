// 중세마을 1 돌다리 수리 미션 만들기 (태신 영역)
// 1) P_TownA (보이는 것만): 돌다리를 5조각으로 나눔 — 양 끝(그대로 남는 부분) + 가운데 연속 3조각
//    돌블록은 블록 하나하나를 통째로 나눠서(가운데 x 로) 조각 경계가 돌 무늬를 따라감. 바탕(BP_bridge)은 곧게 자르고 끝면을 막음
//    다리 위 흙길(BP_dirt 의 다리 부분)과 짙은 돌 테두리(BP_stoneDark)도 조각마다 같이 들어감
//    원래 BP_bridge·BridgeBlocks·BP_stoneDark 는 지우지 않고 꺼 둠, BP_dirt 는 다리 부분만 뺀 메시(BP_dirt_noBridge)로 바꿈
//    (되돌리려면 셋을 켜고 BP_dirt 메시를 BP_dirt.obj 로 돌리고 Bridge_Split 을 지우면 됨)
// 2) P_W1_Missions 의 Task_Bridge 아래 "StoneBridge (다리 수리)" — 작업대 위에 놓일 잡는 조각 3개 + StoneBridgeRepair
// 메뉴: Tools/Taesin/중세마을1 다리 수리 만들기
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions.EditorTools
{
    public static class StoneBridgeBuilder
    {
        const string Root = "Assets/_Miniature/Taesin";
        const string TownPrefab = "Assets/_Miniature/Taesin/Town/P_TownA.prefab";
        const string MissionsPrefab = Root + "/Missions/P_W1_Missions.prefab";
        const string MeshDir = Root + "/Meshes/Village1BP/BridgeSplit";
        const string BaseMeshPath = Root + "/Meshes/Village1BP/BP_bridge.obj";
        const string GhostMatPath = Root + "/Materials/M_KS_Ghost.mat";
        const string VillageName = "Village1 (태신)";
        const string WalkName = "Walkable (텔레포트 바닥)";
        const string SplitName = "Bridge_Split (다리 3조각)";
        const string TaskName = "Task_Bridge (다리)";
        const string RepairName = "StoneBridge (다리 수리)";

        // ---- 고칠 수 있는 값 (마을 좌표 x, 다리는 14.2 ~ 26.6) ----
        /// 조각 경계. [0]~[1] = 왼쪽(1번), [1]~[2] = 가운데(3번), [2]~[3] = 오른쪽(2번). 그 바깥은 그대로 남는 끝부분
        public static float[] Cuts = { 16.4f, 19.0667f, 21.7333f, 24.4f };

        // 바탕 모양 (원본 BP_bridge 값)
        const float DeckTop = 4.75f, DeckZ = 1.2f, ParTop = 5.5f, ParIn = 0.85f, ParOut = 1.25f;
        // 다리 위 흙길 띠 (원본 BP_dirt 값)
        const float DirtTop = 4.83f, DirtZ = 1.05f;
        // 다리 위 양쪽 짙은 돌 테두리 (원본 BP_stoneDark 값)
        const float CurbBottom = 4.71f, CurbTop = 4.89f, CurbIn = 1.02f, CurbOut = 1.22f;
        const string DirtMeshPath = Root + "/Meshes/Village1BP/BP_dirt.obj";

        /// 원본 흙길에서 다리 위 띠(x 14.2~26.6, y 4.75~4.83, |z|≤1.05 안의 삼각형)만 뺀 메시
        static Mesh WithoutBridgeDirt(Mesh src)
        {
            var m = Object.Instantiate(src);
            var v = src.vertices; var tri = src.triangles; var keep = new List<int>();
            int removed = 0;
            for (int t = 0; t < tri.Length; t += 3)
            {
                bool inBox = true;
                for (int k = 0; k < 3; k++)
                {
                    var p = v[tri[t + k]];
                    if (p.x < 14.19f || p.x > 26.61f || p.y < DeckTop - 0.01f || p.y > DirtTop + 0.01f || Mathf.Abs(p.z) > DirtZ + 0.01f) { inBox = false; break; }
                }
                if (inBox) { removed++; continue; }
                keep.Add(tri[t]); keep.Add(tri[t + 1]); keep.Add(tri[t + 2]);
            }
            m.subMeshCount = 1;
            m.SetTriangles(keep, 0);
            m.RecalculateBounds();
            Debug.Log($"[다리] 흙길에서 다리 위 삼각형 {removed}개 뺌");
            return m;
        }

        struct Seg { public string name, label; public float x0, x1; public bool piece, middle; }

        [MenuItem("Tools/Taesin/중세마을1 다리 수리 만들기")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[다리] Play 를 끄고 실행하세요"); return; }
            Directory.CreateDirectory(MeshDir);

            var town = PrefabUtility.LoadPrefabContents(TownPrefab);
            var made = new Dictionary<string, Mesh>();
            Material[] mats = null;
            try
            {
                var walk = town.transform.Find(VillageName + "/" + WalkName);
                var bp = walk ? walk.Find("BP_bridge") : null;
                var blocks = walk ? walk.Find("BridgeBlocks (돌블록)") : null;
                if (!bp || !blocks) { Debug.LogError("[다리] P_TownA 에서 BP_bridge / BridgeBlocks 를 못 찾음"); return; }

                var baseMesh = bp.GetComponent<MeshFilter>().sharedMesh;
                var blockMf = new MeshFilter[3];
                for (int i = 0; i < 3; i++) blockMf[i] = blocks.Find("Blocks_" + i).GetComponent<MeshFilter>();
                var dirt = walk.Find("BP_dirt");
                if (!dirt) { Debug.LogError("[다리] P_TownA 에서 BP_dirt 를 못 찾음"); return; }
                var curb = walk.Find("BP_stoneDark");   // 다리 위 양쪽 짙은 돌 테두리 (다리에만 있음)
                mats = new Material[curb ? 6 : 5];
                mats[0] = bp.GetComponent<MeshRenderer>().sharedMaterial;
                for (int i = 0; i < 3; i++) mats[i + 1] = blockMf[i].GetComponent<MeshRenderer>().sharedMaterial;
                mats[4] = dirt.GetComponent<MeshRenderer>().sharedMaterial;
                if (curb) mats[5] = curb.GetComponent<MeshRenderer>().sharedMaterial;

                // 흙길: 다리 위 흙 띠(상자)만 빼고 나머지는 그대로 → 다리 위 흙은 조각마다 따로
                Mesh dirtSrc = null;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(DirtMeshPath)) if (o is Mesh) { dirtSrc = (Mesh)o; break; }
                var dirtRest = SaveMesh(WithoutBridgeDirt(dirtSrc), "BP_dirt_noBridge");
                dirt.GetComponent<MeshFilter>().sharedMesh = dirtRest;
                var dmc = dirt.GetComponent<MeshCollider>();
                if (dmc) dmc.sharedMesh = dirtRest;

                var bottom = ArchBottom(baseMesh);
                var grid = new SortedSet<float>();
                foreach (var b in bottom) grid.Add(b.x);
                var bricks = new List<Brick>[3];
                for (int i = 0; i < 3; i++) bricks[i] = SplitBricks(blockMf[i].sharedMesh);

                float xmin = baseMesh.bounds.min.x, xmax = baseMesh.bounds.max.x;
                var segs = new[]
                {
                    new Seg { name = "BridgeEnd_L (왼쪽 끝)", x0 = xmin, x1 = Cuts[0] },
                    new Seg { name = "BridgePiece_1 (왼쪽)", label = "다리 왼쪽 조각", x0 = Cuts[0], x1 = Cuts[1], piece = true },
                    new Seg { name = "BridgePiece_3 (가운데)", label = "다리 가운데 조각", x0 = Cuts[1], x1 = Cuts[2], piece = true, middle = true },
                    new Seg { name = "BridgePiece_2 (오른쪽)", label = "다리 오른쪽 조각", x0 = Cuts[2], x1 = Cuts[3], piece = true },
                    new Seg { name = "BridgeEnd_R (오른쪽 끝)", x0 = Cuts[3], x1 = xmax },
                };

                var old = walk.Find(SplitName);
                if (old) Object.DestroyImmediate(old.gameObject);
                var split = new GameObject(SplitName).transform;
                split.SetParent(walk, false);
                split.gameObject.layer = bp.gameObject.layer;

                foreach (var s in segs)
                {
                    var baseGeo = BuildBase(s.x0, s.x1, bottom, grid);
                    var center = baseGeo.Bounds().center;
                    var dirtGeo = new MeshData();
                    dirtGeo.Box(new Vector3(s.x0, DeckTop, -DirtZ), new Vector3(s.x1, DirtTop, DirtZ));
                    var visual = new MeshData();
                    visual.Append(baseGeo, 0);
                    for (int i = 0; i < 3; i++)
                        foreach (var br in bricks[i])
                            if (br.cx >= s.x0 && br.cx < s.x1) visual.Append(br.data, i + 1);
                    visual.Append(dirtGeo, 4);
                    var colGeo = new MeshData();
                    colGeo.Append(baseGeo, 0);
                    colGeo.Append(dirtGeo, 0);
                    if (curb)
                    {
                        var curbGeo = new MeshData();
                        curbGeo.Box(new Vector3(s.x0, CurbBottom, CurbIn), new Vector3(s.x1, CurbTop, CurbOut));
                        curbGeo.Box(new Vector3(s.x0, CurbBottom, -CurbOut), new Vector3(s.x1, CurbTop, -CurbIn));
                        visual.Append(curbGeo, 5);
                        colGeo.Append(curbGeo, 0);
                    }
                    string key = Key(s.name);
                    var vm = SaveMesh(visual.ToMesh(key, center, mats.Length), key);
                    var cm = SaveMesh(colGeo.ToMesh(key + "_col", center, 1), key + "_col");
                    made[s.name] = vm;

                    var g = new GameObject(s.name);
                    g.layer = bp.gameObject.layer;
                    g.transform.SetParent(split, false);
                    g.transform.localPosition = center;
                    g.AddComponent<MeshFilter>().sharedMesh = vm;
                    g.AddComponent<MeshRenderer>().sharedMaterials = mats;
                    g.AddComponent<MeshCollider>().sharedMesh = cm;
                }

                bp.gameObject.SetActive(false);
                blocks.gameObject.SetActive(false);
                if (curb) curb.gameObject.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(town, TownPrefab);
                Debug.Log("[다리] P_TownA 돌다리를 5조각으로 나눔 (가운데 3조각 = 수리 조각)");

                // ---- 미션 묶음 ----
                var root = PrefabUtility.LoadPrefabContents(MissionsPrefab);
                try
                {
                    var task = root.transform.Find(TaskName);
                    if (!task) { Debug.LogError("[다리] P_W1_Missions 에 " + TaskName + " 없음"); return; }
                    var oldRep = task.Find(RepairName);
                    if (oldRep) Object.DestroyImmediate(oldRep.gameObject);
                    var rep = new GameObject(RepairName);
                    rep.transform.SetParent(task, false);
                    var repair = rep.AddComponent<StoneBridgeRepair>();
                    var villageOffset = town.transform.Find(VillageName).localPosition;   // 미션 묶음 = 마을 부모와 같은 기준
                    var list = new List<StoneBridgePiece>();
                    foreach (var s in segs)
                    {
                        if (!s.piece) continue;
                        var vm = made[s.name];
                        var g = new GameObject("BenchPiece_" + s.name.Split(' ')[0].Replace("BridgePiece_", ""));
                        g.transform.SetParent(rep.transform, false);
                        var center = split.Find(s.name).localPosition;
                        g.transform.position = root.transform.TransformPoint(villageOffset + center);
                        g.AddComponent<MeshFilter>().sharedMesh = vm;
                        g.AddComponent<MeshRenderer>().sharedMaterials = mats;
                        var col = g.AddComponent<BoxCollider>();
                        col.center = vm.bounds.center; col.size = vm.bounds.size;
                        var rb = g.AddComponent<Rigidbody>();
                        rb.mass = 0.3f;
                        rb.interpolation = RigidbodyInterpolation.Interpolate;
                        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                        var grab = g.AddComponent<XRGrabInteractable>();
                        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
                        grab.useDynamicAttach = true;
                        grab.throwOnDetach = false;
                        var p = g.AddComponent<StoneBridgePiece>();
                        p.townPieceName = s.name;
                        p.label = s.label;
                        p.needsOthersFirst = s.middle;
                        list.Add(p);
                    }
                    repair.pieces = list.ToArray();
                    repair.ghostMaterial = AssetDatabase.LoadAssetAtPath<Material>(GhostMatPath);
                    var rt = task.GetComponent<RepairTask>();
                    if (rt) rt.title = "다리";
                    PrefabUtility.SaveAsPrefabAsset(root, MissionsPrefab);
                    Debug.Log("[다리] P_W1_Missions 에 다리 수리(작업대 조각 3개) 만듦. Play 에서 F4 = 조각 자동 끼우기");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            finally { PrefabUtility.UnloadPrefabContents(town); }
            AssetDatabase.SaveAssets();
        }

        static string Key(string name) => "Bridge_" + name.Split(' ')[0].Replace("Bridge", "");

        // ------------------------------------------------------------------
        /// 아치 밑면 높이 (x → y), 원본 옆면(z=1.2)의 가장 낮은 점
        static List<Vector2> ArchBottom(Mesh m)
        {
            var d = new SortedDictionary<float, float>();
            foreach (var v in m.vertices)
            {
                if (Mathf.Abs(Mathf.Abs(v.z) - DeckZ) > 0.01f || v.y > DeckTop - 0.01f) continue;
                float x = Mathf.Round(v.x * 1000f) / 1000f;
                d[x] = d.TryGetValue(x, out var y) ? Mathf.Min(y, v.y) : v.y;
            }
            var list = new List<Vector2>();
            foreach (var kv in d) list.Add(new Vector2(kv.Key, kv.Value));
            return list;
        }

        static float Bot(List<Vector2> b, float x)
        {
            if (x <= b[0].x) return b[0].y;
            for (int i = 1; i < b.Count; i++)
                if (x <= b[i].x) return Mathf.Lerp(b[i - 1].y, b[i].y, (x - b[i - 1].x) / Mathf.Max(1e-5f, b[i].x - b[i - 1].x));
            return b[b.Count - 1].y;
        }

        /// 바탕 덩어리 (다리 바닥판 + 양쪽 난간) — 닫힌 모양, 끝면 포함
        static MeshData BuildBase(float x0, float x1, List<Vector2> bottom, SortedSet<float> grid)
        {
            var g = new MeshData();
            var xs = new List<float> { x0 };
            foreach (var x in grid) if (x > x0 + 0.01f && x < x1 - 0.01f) xs.Add(x);
            xs.Add(x1);
            float zA = -DeckZ, zB = DeckZ;
            // 윗면
            g.Quad(new Vector3(x0, DeckTop, zA), new Vector3(x1, DeckTop, zA), new Vector3(x1, DeckTop, zB), new Vector3(x0, DeckTop, zB), Vector3.up);
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                float a = xs[i], b = xs[i + 1], ya = Bot(bottom, a), yb = Bot(bottom, b);
                // 아랫면 (아치)
                g.Quad(new Vector3(a, ya, zA), new Vector3(b, yb, zA), new Vector3(b, yb, zB), new Vector3(a, ya, zB), Vector3.down);
                // 옆면
                g.Quad(new Vector3(a, ya, zB), new Vector3(b, yb, zB), new Vector3(b, DeckTop, zB), new Vector3(a, DeckTop, zB), Vector3.forward);
                g.Quad(new Vector3(a, ya, zA), new Vector3(b, yb, zA), new Vector3(b, DeckTop, zA), new Vector3(a, DeckTop, zA), Vector3.back);
            }
            // 끝면
            float y0 = Bot(bottom, x0), y1 = Bot(bottom, x1);
            g.Quad(new Vector3(x0, y0, zA), new Vector3(x0, y0, zB), new Vector3(x0, DeckTop, zB), new Vector3(x0, DeckTop, zA), Vector3.left);
            g.Quad(new Vector3(x1, y1, zA), new Vector3(x1, y1, zB), new Vector3(x1, DeckTop, zB), new Vector3(x1, DeckTop, zA), Vector3.right);
            // 난간
            g.Box(new Vector3(x0, DeckTop, ParIn), new Vector3(x1, ParTop, ParOut));
            g.Box(new Vector3(x0, DeckTop, -ParOut), new Vector3(x1, ParTop, -ParIn));
            return g;
        }

        // ------------------------------------------------------------------
        class Brick { public float cx; public MeshData data; }

        /// 돌블록 메시를 블록 하나씩으로 (같은 위치를 공유하는 면끼리 묶음)
        static List<Brick> SplitBricks(Mesh m)
        {
            var v = m.vertices; var n = m.normals; var uv = m.uv; var tg = m.tangents; var tri = m.triangles;
            var uf = new int[v.Length];
            for (int i = 0; i < uf.Length; i++) uf[i] = i;
            System.Func<int, int> find = null;
            find = x => { while (uf[x] != x) { uf[x] = uf[uf[x]]; x = uf[x]; } return x; };
            var byPos = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++)
            {
                var k = new Vector3Int(Mathf.RoundToInt(v[i].x * 1000f), Mathf.RoundToInt(v[i].y * 1000f), Mathf.RoundToInt(v[i].z * 1000f));
                if (byPos.TryGetValue(k, out var o)) uf[find(i)] = find(o); else byPos[k] = i;
            }
            for (int t = 0; t < tri.Length; t += 3)
            {
                int a = find(tri[t]);
                uf[find(tri[t + 1])] = a;
                uf[find(tri[t + 2])] = find(a);
            }
            var groups = new Dictionary<int, List<int>>();
            for (int t = 0; t < tri.Length; t += 3)
            {
                int r = find(tri[t]);
                if (!groups.TryGetValue(r, out var l)) groups[r] = l = new List<int>();
                l.Add(t);
            }
            var res = new List<Brick>();
            foreach (var kv in groups)
            {
                var d = new MeshData();
                float mn = float.MaxValue, mx = float.MinValue;
                foreach (int t in kv.Value)
                    for (int k = 0; k < 3; k++)
                    {
                        int vi = tri[t + k];
                        d.Add(v[vi], n.Length > 0 ? n[vi] : Vector3.up, uv.Length > 0 ? uv[vi] : Vector2.zero, tg.Length > 0 ? tg[vi] : new Vector4(1, 0, 0, 1));
                        mn = Mathf.Min(mn, v[vi].x); mx = Mathf.Max(mx, v[vi].x);
                    }
                res.Add(new Brick { cx = (mn + mx) * 0.5f, data = d });
            }
            return res;
        }

        // ------------------------------------------------------------------
        /// 삼각형 목록 (꼭짓점 3개씩, 면마다 따로)
        class MeshData
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Vector4> tg = new List<Vector4>();
            public readonly List<int> sub = new List<int>();   // 삼각형마다 서브메시 번호

            public void Add(Vector3 p, Vector3 nn, Vector2 u, Vector4 t) { v.Add(p); n.Add(nn); uv.Add(u); tg.Add(t); if (v.Count % 3 == 0) sub.Add(0); }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                var nn = Vector3.Cross(b - a, c - a);
                if (nn.sqrMagnitude < 1e-12f) return;
                if (Vector3.Dot(nn, outward) < 0f) { var t = b; b = c; c = t; nn = -nn; }
                nn.Normalize();
                foreach (var p in new[] { a, b, c })
                {
                    var u = Mathf.Abs(nn.x) > 0.7f ? new Vector2(p.z, p.y) : Mathf.Abs(nn.y) > 0.7f ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y);
                    Add(p, nn, u * 0.5f, new Vector4(1, 0, 0, 1));
                }
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward) { Tri(a, b, c, outward); Tri(a, c, d, outward); }

            public void Box(Vector3 mn, Vector3 mx)
            {
                Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
                Quad(P(mn.x, mx.y, mn.z), P(mx.x, mx.y, mn.z), P(mx.x, mx.y, mx.z), P(mn.x, mx.y, mx.z), Vector3.up);
                Quad(P(mn.x, mn.y, mn.z), P(mx.x, mn.y, mn.z), P(mx.x, mn.y, mx.z), P(mn.x, mn.y, mx.z), Vector3.down);
                Quad(P(mn.x, mn.y, mx.z), P(mx.x, mn.y, mx.z), P(mx.x, mx.y, mx.z), P(mn.x, mx.y, mx.z), Vector3.forward);
                Quad(P(mn.x, mn.y, mn.z), P(mx.x, mn.y, mn.z), P(mx.x, mx.y, mn.z), P(mn.x, mx.y, mn.z), Vector3.back);
                Quad(P(mn.x, mn.y, mn.z), P(mn.x, mn.y, mx.z), P(mn.x, mx.y, mx.z), P(mn.x, mx.y, mn.z), Vector3.left);
                Quad(P(mx.x, mn.y, mn.z), P(mx.x, mn.y, mx.z), P(mx.x, mx.y, mx.z), P(mx.x, mx.y, mn.z), Vector3.right);
            }

            public void Append(MeshData o, int submesh)
            {
                int start = sub.Count;
                for (int i = 0; i < o.v.Count; i++) Add(o.v[i], o.n[i], o.uv[i], o.tg[i]);
                for (int i = start; i < sub.Count; i++) sub[i] = submesh;
            }

            public Bounds Bounds()
            {
                var b = new Bounds(v[0], Vector3.zero);
                foreach (var p in v) b.Encapsulate(p);
                return b;
            }

            public Mesh ToMesh(string name, Vector3 center, int subCount)
            {
                var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                var vv = new List<Vector3>(v.Count);
                foreach (var p in v) vv.Add(p - center);
                m.SetVertices(vv); m.SetNormals(n); m.SetUVs(0, uv); m.SetTangents(tg);
                m.subMeshCount = subCount;
                for (int s = 0; s < subCount; s++)
                {
                    var idx = new List<int>();
                    for (int t = 0; t < sub.Count; t++) if (sub[t] == s) { idx.Add(t * 3); idx.Add(t * 3 + 1); idx.Add(t * 3 + 2); }
                    m.SetTriangles(idx, s);
                }
                m.RecalculateBounds();
                return m;
            }
        }

        static Mesh SaveMesh(Mesh m, string name)
        {
            string path = MeshDir + "/" + name + ".asset";
            m.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) { EditorUtility.CopySerialized(m, existing); existing.name = name; EditorUtility.SetDirty(existing); return existing; }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }
}
