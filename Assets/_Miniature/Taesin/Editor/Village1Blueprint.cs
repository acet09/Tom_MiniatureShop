// 태신 영역: 중세마을 1 — 태신이 준 설계도(한적한_작은_마을.glb / _3D.html) 그대로.
// - 지형·돌다리·바위섬·계단·나무·울타리: 설계도 메시 그대로 (Taesin/Meshes/Village1BP/BP_*.obj, _ref 의 html 에서 뽑음)
// - 집·탑: 설계도와 같은 자리·크기·방향으로 Quaternius Medieval Village MegaKit 부품으로 지음 (buildings.json)
// 좌표: 설계도(three.js) (x, y, z) → Unity (x, y + 2.2, -z). 설계도 1칸 = 1m
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Miniature.Missions.EditorTools
{
    public static class Village1Blueprint
    {
        const string BP = "Assets/_Miniature/Taesin/Meshes/Village1BP";
        const string MatDir = "Assets/_Miniature/Taesin/ThirdParty/MedievalVillageMegaKit/Materials";

        [System.Serializable] public class Opt { public float y, w, d, h, rh, @base = -1, found, dormer, r, s; public bool chimney, noDoor, orange, green, square; }
        [System.Serializable] public class Bld { public string kind; public float[] pos; public float[] fwd; public Opt o; public string roof; }
        [System.Serializable] class Wrap { public Bld[] items; }

        static Dictionary<string, GameObject> pieces;
        static Material greenTiles, foundStone;

        static readonly Dictionary<string, Color> colors = new Dictionary<string, Color>
        {
            { "cliff", Hex(0xb79c74) }, { "cliffDark", Hex(0x9c835e) }, { "dirt", Hex(0xcbaa7c) }, { "grass", Hex(0x86b33e) },
            { "stone", Hex(0xa9a49a) }, { "steps", Hex(0xa39d92) }, { "stoneDark", Hex(0x8d877c) }, { "bridge", Hex(0xa9a49a) }, { "leaf", Hex(0x6fae34) },
            { "leafDark", Hex(0x58922a) }, { "trunk", Hex(0x6b4a2c) }, { "wood", Hex(0x7a5232) },
        };
        static Color Hex(int h) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f);

        // 어느 무리에 넣을지
        static readonly HashSet<string> walkable = new HashSet<string> { "dirt", "grass", "stone", "bridge", "stoneDark", "steps" };
        static readonly HashSet<string> solid = new HashSet<string> { "cliff", "cliffDark", "retain" };

        public static void Build(Transform v, Dictionary<string, GameObject> kit)
        {
            pieces = kit;
            SetupImport();
            var walk = Child(v, "Walkable (텔레포트 바닥)");
            var land = Child(v, "Land (절벽·바위)");
            var houses = Child(v, "Buildings (건물)");
            var nature = Child(v, "Nature (나무·울타리)");

            // ---- 설계도 메시 그대로 ----
            foreach (var path in Directory.GetFiles(BP, "BP_*.obj"))
            {
                string key = Path.GetFileNameWithoutExtension(path).Substring(3);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path.Replace('\\', '/'));
                var mesh = model ? model.GetComponentInChildren<MeshFilter>()?.sharedMesh : null;
                if (!mesh) { Debug.LogWarning($"[Village1] 설계도 메시 없음: {path}"); continue; }
                bool isStair = key.StartsWith("steps_"), isFence = key.StartsWith("fence_");
                var parent = (walkable.Contains(key) || isStair) ? walk : solid.Contains(key) ? land : nature;
                var g = new GameObject(isStair ? $"Stairs_{key.Substring(6)} (계단 {key.Substring(6)})" : isFence ? $"Fence_{key.Substring(6)} (울타리 {key.Substring(6)})" : $"BP_{key}");
                g.transform.SetParent(parent, false);
                if (isStair || isFence)
                {
                    // 계단은 태신이 직접 옮길 수 있게 가운데를 기준점으로: 부모를 계단 가운데에 두고 메시는 자식으로
                    var center = mesh.bounds.center; center.y = mesh.bounds.min.y;
                    g.transform.localPosition = center;
                    var child = new GameObject("Mesh");
                    child.transform.SetParent(g.transform, false);
                    child.transform.localPosition = -center;
                    g = child;
                }
                Material mat;
                if (key == "retain")
                {
                    // 돌다리·단 옹벽·계단: 상자 투영 UV 를 만들어 돌 무늬를 입힘
                    mesh = BoxUV(mesh, $"{BP}/BP_{key}_UV.asset", 0.5f);
                    mat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_MVK_UnevenBrick.mat");
                }
                else mat = isStair ? ColorMat("M_BP_steps", Hex(0xa39d92)) : isFence ? ColorMat("M_BP_wood", Hex(0x7a5232)) : ColorMat("M_BP_" + key, colors.TryGetValue(key, out var c) ? c : Color.gray);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                g.AddComponent<MeshRenderer>().sharedMaterial = mat;
                if (parent != nature) g.AddComponent<MeshCollider>().sharedMesh = mesh;
            }

            // ---- 집·탑: 중세 에셋으로 ----
            var json = File.ReadAllText(BP + "/buildings.json");
            var list = JsonUtility.FromJson<Wrap>("{\"items\":" + json + "}").items;
            int n = 0;
            foreach (var b in list)
            {
                var pos = new Vector3(b.pos[0], b.pos[1] + 0.14f, b.pos[2]); // 설계도 바닥판(0.12) 위로
                if (b.pos[0] > 25f) pos.y = 4.6f + 0.14f; // 외딴 집: 설계도에서 바위섬 속(광장 높이)에 묻혀 있어서 섬 윗면(1.5층)으로 올림
                float yaw = Mathf.Atan2(-b.fwd[0], -b.fwd[2]) * Mathf.Rad2Deg; // 앞(로컬 -z)이 설계도 정면
                n++;
                if (b.kind == "house") KitHouse(houses, $"House_{n:00}", pos, yaw, b.o);
                else KitTower(houses, (b.kind == "tower" ? "Tower_" : "SquareTower_") + n.ToString("00"), pos, yaw, b.o, b.kind == "squareTower");
            }
            BridgeBlocks(walk);
            Boundary(v);
            int removed = RemoveHidden(houses);
            Debug.Log($"[Village1] 설계도 건물 {list.Length}채를 중세 에셋으로 지음 (다른 건물 속에 묻힌 부품 {removed}개 지움)");

            // 위치 표시 (빈 오브젝트): 진입 표시는 성문(정면) 앞, 도착은 성문 안 광장, 귀환은 광장 가운데
            Marker(v, "EntryMarker (미니어처 진입 표시 자리)", new Vector3(-0.5f, 2.2f, -16.6f));
            Marker(v, "ArrivalPoint (들어왔을 때 서는 곳)", new Vector3(-0.5f, 3.4f, -10.6f));
            Marker(v, "ReturnPoint (귀환 발판 자리)", new Vector3(1.5f, 3.4f, -4f));
            Marker(v, "KnightStatuePoint (기사 석상·검 자리)", new Vector3(-1.6f, 5.93f, 2.7f)); // 위 광장 높이. 태신 표시 (위에서 본 사진 43%,46%)
        }

        static void Marker(Transform p, string n, Vector3 pos)
        {
            var t = Child(p, n);
            t.localPosition = pos;
        }

        // ------------------------------------------------------------------
        static void SetupImport()
        {
            foreach (var path in Directory.GetFiles(BP, "BP_*.obj"))
            {
                var mi = AssetImporter.GetAtPath(path.Replace('\\', '/')) as ModelImporter;
                if (!mi) continue;
                bool dirty = false;
                if (mi.importNormals != ModelImporterNormals.Calculate) { mi.importNormals = ModelImporterNormals.Calculate; dirty = true; }
                if (Mathf.Abs(mi.normalSmoothingAngle) > 0.01f) { mi.normalSmoothingAngle = 0f; dirty = true; }
                if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
                if (!mi.isReadable) { mi.isReadable = true; dirty = true; }
                if (mi.globalScale != 1f) { mi.globalScale = 1f; dirty = true; }
                if (dirty) mi.SaveAndReimport();
            }
            var tiles = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_MVK_RoundTiles.mat");
            greenTiles = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_MVK_RoundTiles_Green.mat");
            if (!greenTiles && tiles) { greenTiles = new Material(tiles); AssetDatabase.CreateAsset(greenTiles, MatDir + "/M_MVK_RoundTiles_Green.mat"); }
            if (greenTiles) { greenTiles.SetColor("_BaseColor", new Color(0.62f, 0.72f, 0.38f)); EditorUtility.SetDirty(greenTiles); }
            foundStone = ColorMat("M_BP_stone", Hex(0xa9a49a));
        }

        /// 면 방향에 따라 옆에서 비춘 UV (텍스처 1장 = 1/scale m)
        static Mesh BoxUV(Mesh src, string path, float scale)
        {
            var v = src.vertices; var n = src.normals; var uv = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var a = n.Length > i ? n[i] : Vector3.up;
                float ax = Mathf.Abs(a.x), ay = Mathf.Abs(a.y), az = Mathf.Abs(a.z);
                uv[i] = ay >= ax && ay >= az ? new Vector2(v[i].x, v[i].z) : ax >= az ? new Vector2(v[i].z, v[i].y) : new Vector2(v[i].x, v[i].y);
                uv[i] *= scale;
            }
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = !m;
            if (isNew) m = new Mesh();
            m.Clear();
            m.name = Path.GetFileNameWithoutExtension(path);
            m.indexFormat = src.indexFormat;
            m.vertices = v; m.normals = n; m.uv = uv;
            m.subMeshCount = src.subMeshCount;
            for (int s2 = 0; s2 < src.subMeshCount; s2++) m.SetTriangles(src.GetTriangles(s2), s2);
            m.RecalculateBounds(); m.RecalculateTangents();
            if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            return m;
        }

        static Material ColorMat(string name, Color c)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.05f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------
        // 반목조 집 (설계도 house: w 가로, d 깊이, h 벽 높이(기단 포함), rh 지붕 높이, 용마루는 가로 방향)
        static void KitHouse(Transform parent, string name, Vector3 pos, float yaw, Opt o)
        {
            float w = o.w > 0 ? o.w : 4f, d = o.d > 0 ? o.d : 3.4f, h = o.h > 0 ? o.h : 3.2f, rh = o.rh > 0 ? o.rh : 2f;
            var root = Root(parent, name, pos, yaw);
            int nx = Mathf.Max(1, Mathf.RoundToInt(w / 1.6f)), nz = Mathf.Max(1, Mathf.RoundToInt(d / 1.6f));
            int nf = Mathf.Max(1, Mathf.RoundToInt(h / 2.3f));
            float sx = w / (2f * nx), sz = d / (2f * nz), fh = h / nf, sy = fh / 3f;
            int doorI = nx / 2;
            for (int f = 0; f < nf; f++)
            {
                float y = f * fh;
                for (int i = 0; i < nx; i++)
                {
                    float x = -w / 2f + sx * (1 + 2 * i);
                    string front, back;
                    if (f == 0)
                    {
                        bool door = i == doorI;
                        front = "Wall_Plaster_Straight_Base";
                        back = "Wall_Plaster_Straight_Base";
                    }
                    else
                    {
                        front = (i + f) % 2 == 0 ? "Wall_Plaster_Window_Wide_Round" : "Wall_Plaster_Window_Thin_Round";
                        back = (i + f) % 3 == 0 ? "Wall_Plaster_WoodGrid" : "Wall_Plaster_Window_Thin_Round";
                    }
                    Wall(root, front, new Vector3(x, y, -d / 2f), 0f, sx, sy, f == 0 && i == doorI && !o.noDoor);
                    Wall(root, back, new Vector3(-x, y, d / 2f), 180f, sx, sy, false);
                }
                for (int i = 0; i < nz; i++)
                {
                    float z = -d / 2f + sz * (1 + 2 * i);
                    string side = f == 0 ? "Wall_Plaster_Straight_Base" : "Wall_Plaster_Window_Thin_Round";
                    Wall(root, side, new Vector3(w / 2f, y, z), -90f, sz, sy, false);
                    Wall(root, side, new Vector3(-w / 2f, y, -z), 90f, sz, sy, false);
                }
                for (int cx = -1; cx <= 1; cx += 2)
                    for (int cz = -1; cz <= 1; cz += 2)
                        P("Corner_ExteriorWide_Wood", root, new Vector3(cx * w / 2f, y, cz * d / 2f), 0f, new Vector3(1f, sy, 1f));
            }
            // 지붕: 용마루가 가로(로컬 x). 키트 지붕은 용마루가 로컬 z 라서 90도 돌림
            int kw = 4; int[] lens = { 4, 6, 8 };
            int kl = lens[0]; foreach (var l in lens) if (Mathf.Abs(l - w) < Mathf.Abs(kl - w)) kl = l;
            float riseK = 3.7f;
            // 처마는 설계도처럼 0.35m 만 나오게 (키트 지붕 전체 폭 5.52, 길이 kl+1.6), 처마 끝이 벽 위에 오도록 살짝 올림
            float ry = rh / riseK, lift = 0.45f * ry;
            var roofScale = new Vector3((d + 0.7f) / 5.52f, ry, (w + 0.7f) / (kl + 1.6f));
            P($"Roof_RoundTiles_{kw}x{kl}", root, new Vector3(0f, h + lift, 0f), 90f, roofScale);
            P($"Roof_Front_Brick{kw}", root, new Vector3(w / 2f, h + lift * 0.3f, 0f), -90f, new Vector3(d / 4.4f, ry, 1f));
            P($"Roof_Front_Brick{kw}", root, new Vector3(-w / 2f, h + lift * 0.3f, 0f), 90f, new Vector3(d / 4.4f, ry, 1f));
            // 굴뚝은 벽에 박혀 보여서 뺌 (태신 요청 12-03)
            if (o.found > 0.01f) Found(root, w + 0.3f, o.found, d + 0.3f);
            var bc = root.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, (h + rh * 0.5f) * 0.5f, 0f); bc.size = new Vector3(w + 0.8f, h + rh * 0.5f, d + 0.8f); // 집 사이 틈으로 못 들어가게 조금 크게
            Inner(root, w, h, d);
        }

        // 탑 (둥근 탑·네모 탑 모두 키트의 네모 탑으로. 둥근 탑은 지붕 기본 초록)
        static void KitTower(Transform parent, string name, Vector3 pos, float yaw, Opt o, bool square)
        {
            float s = square ? (o.s > 0 ? o.s : 2.2f) : 2f * (o.r > 0 ? o.r : 1.3f);
            float h = o.h > 0 ? o.h : (square ? 8f : 6f), rh = o.rh > 0 ? o.rh : 2.6f;
            var root = Root(parent, name, pos, yaw);
            int nf = Mathf.Max(1, Mathf.RoundToInt(h / 2.3f));
            float fh = h / nf, sy = fh / 3f, sx = s / 2f;
            for (int f = 0; f < nf; f++)
            {
                float y = f * fh;
                for (int side = 0; side < 4; side++)
                {
                    string piece = f == 0 ? "Wall_UnevenBrick_Straight"
                                 : (f == nf - 1 ? "Wall_Plaster_Window_Wide_Round" : "Wall_Plaster_Window_Thin_Round");
                    float a = side * 90f;
                    var p = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, -s / 2f);
                    Wall(root, piece, new Vector3(p.x, y, p.z), -a, sx, sy, side == 0 && f == 0);
                }
                for (int cx = -1; cx <= 1; cx += 2)
                    for (int cz = -1; cz <= 1; cz += 2)
                        P("Corner_ExteriorWide_Wood", root, new Vector3(cx * s / 2f, y, cz * s / 2f), 0f, new Vector3(1f, sy, 1f));
            }
            bool green = square ? o.green : !o.orange;
            float tsy = (rh + 0.3f) / 6.8f;
            var roof = P("Roof_Tower_RoundTiles", root, new Vector3(0f, h + 0.5f * tsy, 0f), 0f, new Vector3((s + 0.7f) / 5.66f, tsy, (s + 0.7f) / 5.42f));
            if (green && roof && greenTiles)
                foreach (var r in roof.GetComponentsInChildren<Renderer>())
                {
                    var ms = r.sharedMaterials;
                    for (int i = 0; i < ms.Length; i++) if (ms[i] && ms[i].name.Contains("RoundTiles")) ms[i] = greenTiles;
                    r.sharedMaterials = ms;
                }
            if (o.found > 0.01f) Found(root, s + 0.5f, o.found, s + 0.5f);
            var bc = root.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, h * 0.5f, 0f); bc.size = new Vector3(s + 0.8f, h, s + 0.8f);
            Inner(root, s, h, s);
        }

        // ------------------------------------------------------------------
        static Transform Root(Transform parent, string name, Vector3 pos, float yaw)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        static Transform Child(Transform p, string n) { var t = new GameObject(n).transform; t.SetParent(p, false); return t; }

        /// 벽 한 칸 (가로 sx·높이 sy 로 늘림). 창·문 끼움
        static void Wall(Transform root, string name, Vector3 p, float yaw, float sx, float sy, bool doorLeaf)
        {
            float t = Mathf.Clamp((sx + sy) * 0.5f, 0.6f, 1.2f);
            var sc = new Vector3(sx, sy, t);
            P(name, root, p, yaw, sc);
            if (name.Contains("Window_Wide_Round")) P("Window_Wide_Round1", root, p, yaw, sc);
            else if (name.Contains("Window_Thin_Round")) P("Window_Thin_Round1", root, p, yaw, sc);
            if (doorLeaf) ClosedDoor(root, p, yaw, sx, sy, t);
        }

        /// 닫힌 나무문 (벽 구멍을 막음: 아래 네모 + 위 반원)
        static void ClosedDoor(Transform root, Vector3 p, float yaw, float sx, float sy, float t)
        {
            // 막힌 벽 바깥면에 문틀 + 닫힌 문짝을 붙임 (벽에 구멍 없음 → 안이 안 보임)
            var mat = ColorMat("M_V1_DoorWood", Hex(0x5a3a22));
            float face = -0.31f * t;
            var holder = new GameObject("Door (닫힌 문)").transform;
            holder.SetParent(root, false);
            holder.localPosition = p;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            holder.localScale = new Vector3(Mathf.Min(sx, sy), sy, 1f);
            P("DoorFrame_Round_WoodDark", holder, new Vector3(0f, 0f, face), 0f, Vector3.one);
            float w = 1.2f, hRect = 1.7f;
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.name = "Leaf"; box.transform.SetParent(holder, false);
            box.transform.localPosition = new Vector3(0f, hRect / 2f, face - 0.03f);
            box.transform.localScale = new Vector3(w, hRect, 0.06f);
            box.GetComponent<Renderer>().sharedMaterial = mat;
            var top = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(top.GetComponent<Collider>());
            top.name = "Arch"; top.transform.SetParent(holder, false);
            top.transform.localPosition = new Vector3(0f, hRect, face - 0.03f);
            top.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            top.transform.localScale = new Vector3(w, 0.03f, w);
            top.GetComponent<Renderer>().sharedMaterial = mat;
        }

        /// 돌다리 옆면·난간에 각진 돌블록을 한 줄씩 엇갈려 붙임 (로우폴리 느낌, 색 3가지)
        static void BridgeBlocks(Transform walk)
        {
            const float x1 = 14.2f, x2 = 26.6f, deck = 4.6f + 0.15f;
            var rnd = new System.Random(1202);
            var groups = new List<CombineInstance>[3] { new List<CombineInstance>(), new List<CombineInstance>(), new List<CombineInstance>() };
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            // 설계도 돌다리 아치 밑선 (양끝 1.4m 는 교대, 가운데는 2차 곡선, 아래끝 y=1.85)
            float ArchY(float x)
            {
                const float bl = 12.4f, ab = 1.4f, bottom = 1.85f, peak = 4.25f;
                float lx = x - x1;
                if (lx <= ab || lx >= bl - ab) return bottom;
                float t = (lx - ab) / (bl - 2f * ab);
                return bottom * ((1 - t) * (1 - t) + t * t) + peak * 2f * t * (1 - t) + 0.02f;
            }
            void Row(float y, float hgt, float z, float depth, float startOff, float minLen, float maxLen)
            {
                float x = x1 - startOff;
                while (x < x2 - 0.05f)
                {
                    float len = minLen + (float)rnd.NextDouble() * (maxLen - minLen);
                    float a = Mathf.Max(x, x1), b = Mathf.Min(x + len - 0.05f, x2);
                    float bot = y, top = y + hgt - 0.05f;
                    float arch = Mathf.Max(ArchY(a), ArchY(b), ArchY((a + b) / 2f));
                    if (bot < arch) bot = arch;   // 아치 구멍은 비움
                    if (b - a > 0.2f && top - bot > 0.12f)
                    {
                        var m = Matrix4x4.TRS(new Vector3((a + b) / 2f, (bot + top) / 2f, z), Quaternion.identity, new Vector3(b - a, top - bot, depth));
                        groups[rnd.Next(3)].Add(new CombineInstance { mesh = cube, transform = m });
                    }
                    x += len;
                }
            }
            for (int side = -1; side <= 1; side += 2)
            {
                // 다리 몸통 옆면 (아치 위 띠): 큰 돌 세 단
                // 다리 몸통 옆면: 아치 아래끝(1.85)부터 바닥까지 큰 돌 여섯 단 (아치 구멍은 잘라냄)
                for (int r = 0; r < 6; r++) Row(1.85f + r * 0.4833f, 0.4833f, side * 1.22f, 0.1f, r % 2 * 0.45f, 0.8f, 1.2f);
                // 난간벽: 통돌 두 단 + 덮개돌 (벽 두께 그대로 한 덩어리)
                for (int r = 0; r < 2; r++) Row(deck + r * 0.3f, 0.3f, side * 1.05f, 0.44f, r % 2 * 0.4f, 0.7f, 1.1f);
                Row(deck + 0.6f, 0.16f, side * 1.05f, 0.52f, 0.25f, 1.0f, 1.4f);
            }
            var cols = new[] { Hex(0xb3aea4), Hex(0x9a958b), Hex(0x85807a) };
            var root = new GameObject("BridgeBlocks (돌블록)").transform;
            root.SetParent(walk, false);
            for (int i = 0; i < 3; i++)
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{BP}/BP_bridgeBlocks{i}.asset");
                bool isNew = !mesh; if (isNew) mesh = new Mesh();
                mesh.Clear(); mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.CombineMeshes(groups[i].ToArray(), true, true);
                mesh.name = $"BP_bridgeBlocks{i}";
                if (isNew) AssetDatabase.CreateAsset(mesh, $"{BP}/BP_bridgeBlocks{i}.asset"); else EditorUtility.SetDirty(mesh);
                var g = new GameObject($"Blocks_{i}");
                g.transform.SetParent(root, false);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                g.AddComponent<MeshRenderer>().sharedMaterial = ColorMat($"M_BP_bridgeStone{i}", cols[i]);
            }
        }

        /// 소인 세계에서 밖으로 못 나가게 보이지 않는 벽 (본 마을 둘레, 외딴 섬 둘레, 다리 양옆). 다리 입구만 뚫어 둠
        static void Boundary(Transform v)
        {
            var root = new GameObject("Boundary (보이지 않는 벽)").transform;
            root.SetParent(v, false);
            // Default 레이어: 플레이어(CharacterController)와 항상 부딪힘
            const float H = 14f, T = 0.4f;
            void Seg(Vector3 a, Vector3 b)
            {
                var g = new GameObject("Wall");
                g.transform.SetParent(root, false);
                var mid = (a + b) / 2f; var d = b - a;
                g.transform.localPosition = new Vector3(mid.x, H / 2f, mid.z);
                g.transform.localRotation = Quaternion.LookRotation(new Vector3(d.x, 0f, d.z).normalized, Vector3.up);
                g.AddComponent<BoxCollider>().size = new Vector3(T, H, d.magnitude + 0.3f);
            }
            void Ring(Vector3 c, float rx, float rz, float gapAngle, float gapHalf)
            {
                const int n = 64;
                for (int i = 0; i < n; i++)
                {
                    float a0 = i * 360f / n, a1 = (i + 1) * 360f / n, am = (a0 + a1) / 2f;
                    if (Mathf.Abs(Mathf.DeltaAngle(am, gapAngle)) < gapHalf) continue;
                    Vector3 P(float a) => c + new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * rx, 0f, Mathf.Sin(a * Mathf.Deg2Rad) * rz);
                    Seg(P(a0), P(a1));
                }
            }
            // 본 마을 (설계도 중심 0,0 / 반지름 14.6 → 가장자리 조금 안쪽). 다리 쪽(동쪽, +x) 입구만 뚫음
            Ring(Vector3.zero, 14.7f, 14.7f, 0f, 6f);
            // 외딴 섬 (설계도 31.5, 0 / 5.5 x 4.7). 다리 쪽(서쪽) 입구만 뚫음
            Ring(new Vector3(31.5f, 0f, 0f), 5.4f, 4.6f, 180f, 18f);
            // 다리 양옆 (난간 바깥)
            for (int sgn = -1; sgn <= 1; sgn += 2)
                Seg(new Vector3(14.2f, 0f, sgn * 1.35f), new Vector3(26.6f, 0f, sgn * 1.35f));
        }

        static Material innerMat;
        /// 창문으로 안이 안 보이게 벽 바로 안쪽에 검은 상자 (벽보다 0.35m 안쪽이라 밖으로 안 나옴)
        static void Inner(Transform root, float w, float h, float d)
        {
            if (!innerMat)
            {
                string path = MatDir + "/M_V1_InnerBlack.mat";
                innerMat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!innerMat) { innerMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); innerMat.SetColor("_BaseColor", new Color(0.03f, 0.025f, 0.02f)); AssetDatabase.CreateAsset(innerMat, path); }
            }
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "Inner (속막)";
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(root, false);
            g.transform.localPosition = new Vector3(0f, h / 2f, 0f);
            g.transform.localScale = new Vector3(Mathf.Max(0.2f, w - 0.7f), Mathf.Max(0.2f, h - 0.1f), Mathf.Max(0.2f, d - 0.7f));
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = innerMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// 다른 건물 상자 안에 들어간 부품(벽·지붕·창 등)을 지움
        static int RemoveHidden(Transform houses)
        {
            var boxes = houses.GetComponentsInChildren<BoxCollider>();
            int n = 0;
            foreach (Transform b in houses)
            {
                var kill = new List<GameObject>();
                foreach (Transform part in b)
                {
                    var probe = part.TransformPoint(new Vector3(0f, 1.2f, 0f));
                    foreach (var other in boxes)
                    {
                        if (other.transform == b) continue;
                        var lp = other.transform.InverseTransformPoint(probe) - other.center;
                        var half = other.size * 0.5f - new Vector3(0.6f, 0.2f, 0.6f); // 콜라이더를 0.4 씩 키운 만큼 빼고 계산
                        if (Mathf.Abs(lp.x) < half.x && Mathf.Abs(lp.y) < half.y && Mathf.Abs(lp.z) < half.z) { kill.Add(part.gameObject); break; }
                    }
                }
                foreach (var k in kill) Object.DestroyImmediate(k);
                n += kill.Count;
            }
            return n;
        }

        static GameObject P(string name, Transform parent, Vector3 lp, float yaw, Vector3 scale)
        {
            if (!pieces.TryGetValue(name, out var src)) { Debug.LogWarning($"[Village1] 모델 없음: {name}"); return null; }
            // FBX 루트에 회전(-90 X 등)이 있어서 바로 늘리면 축이 섞임 → 빈 부모에서 늘림
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = lp;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            holder.localScale = scale;
            var g = (GameObject)PrefabUtility.InstantiatePrefab(src, holder);
            g.transform.localPosition = Vector3.zero;
            g.transform.localRotation = src.transform.localRotation;
            g.transform.localScale = src.transform.localScale;
            return holder.gameObject;
        }

        /// 절벽 끝 집의 기단 (아래로 found 만큼)
        static void Found(Transform root, float w, float hgt, float d)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "Foundation (기단)";
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(root, false);
            g.transform.localPosition = new Vector3(0f, -hgt / 2f + 0.05f, 0f);
            g.transform.localScale = new Vector3(w, hgt + 0.1f, d);
            g.GetComponent<Renderer>().sharedMaterial = foundStone;
        }
    }
}
