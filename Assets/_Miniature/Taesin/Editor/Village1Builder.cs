// 태신 영역: 중세마을 1 (Quaternius Medieval Village MegaKit, CC0) 을 P_TownA 안에 만든다.
// 메뉴: Tools/Taesin/중세마을1 만들기 (P_TownA)
// - P_TownA 의 기존 임시 미니어처(옛 마을 전체)는 지우지 않고 끈다 (씬이 그 안의 오브젝트를 참조하고 있어서).
// - 새 마을은 P_TownA/Village1 (태신) 아래에 만든다. 다시 돌리면 Village1 만 지우고 새로 만든다.
// - 보이는 것 + 콜라이더만 넣는다 (XR 인터랙터블 없음). 텔레포트·진입은 런타임 스크립트 Village1Entry 가 붙인다.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Miniature.Missions.EditorTools
{
    public static class Village1Builder
    {
        const string Kit = "Assets/_Miniature/Taesin/ThirdParty/MedievalVillageMegaKit";
        const string MatDir = Kit + "/Materials";
        const string MeshDir = "Assets/_Miniature/Taesin/Meshes/Village1";
        const string TownPath = "Assets/_Miniature/Taesin/Town/P_TownA.prefab";
        const string MissionsPath = "Assets/_Miniature/Taesin/Missions/P_W1_Missions.prefab";
        public const string RootName = "Village1 (태신)";
        public const string OldName = "OldMiniature (임시, 사용 안 함)";

        // 마을 배치 (P_TownA 로컬 좌표, 미터). 3단: 아래층(앞) LOW / 가운데 광장 MID / 위층(뒤) UP
        static readonly Vector3 P = new Vector3(-6f, 0f, 0f);       // 본 마을 중심
        static readonly Vector3 PlazaC = new Vector3(-6f, 0f, -0.5f);
        const float LOW = 2f, MID = 5f, UP = 8f, Bottom = -1f;
        const float PlazaR = 5f;
        static readonly Vector3 RockC = new Vector3(16f, 0f, -1f);
        const float RockR = 4.5f;
        const float RockTop = 3f;
        const float TopY = MID;

        static readonly Dictionary<string, GameObject> pieces = new Dictionary<string, GameObject>();
        static float kitScale = 1f;
        static Material mGrass, mRock, mDirt, mBase, mBeam;

        [MenuItem("Tools/Taesin/중세마을1 만들기 (P_TownA)")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("[Village1] Play 모드를 끄고 실행하세요"); return; }
            SetupKit();
            LoadPieces();
            var root = PrefabUtility.LoadPrefabContents(TownPath);
            try
            {
                HideOld(root.transform);
                var old = root.transform.Find(RootName);
                if (old) Object.DestroyImmediate(old.gameObject);
                var v = new GameObject(RootName).transform;
                v.SetParent(root.transform, false);
                MeasureScale(v);
                Village1Blueprint.Build(v, pieces);
                // 본 마을 절벽 밑면(설계도 y=-2.2 → 0)을 받침판 높이(P_TownA 로컬 y=-1, 옛 땅 밑면)에 맞춤. 섬 아래 돌은 받침판 속으로 조금 들어감
                YOffset = -1f; v.localPosition = new Vector3(0f, YOffset, 0f);
                Debug.Log($"[Village1] 받침판에 붙이려고 마을을 {YOffset:0.00}m 옮김");
                PrefabUtility.SaveAsPrefabAsset(root, TownPath);
                Debug.Log("[Village1] P_TownA 에 중세마을 1 을 만들었습니다");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            MoveMissionPoints();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------
        // 에셋 준비: 텍스처 크기, URP 머티리얼, FBX 머티리얼 연결
        // ------------------------------------------------------------------
        static void SetupKit()
        {
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Kit, "Materials");
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Kit + "/Textures" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (!ti) continue;
                bool normal = p.Contains("_Normal");
                bool dirty = false;
                if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; dirty = true; }
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (p.Contains("VineLeaf") && !ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }

            var mats = new Dictionary<string, Material>
            {
                { "MI_Brick", KitMat("Brick", "T_Brick") },
                { "MI_RedBrick", KitMat("RedBrick", "T_RedBrick", null) },
                { "MI_UnevenBrick", KitMat("UnevenBrick", "T_UnevenBrick") },
                { "MI_Plaster", KitMat("Plaster", "T_Plaster") },
                { "MI_RockTrim", KitMat("RockTrim", "T_RockTrim") },
                { "MI_RoundTiles", KitMat("RoundTiles", "T_RoundTiles") },
                { "MI_WoodTrim", KitMat("WoodTrim", "T_WoodTrim") },
                { "MI_WoodTrim_Wear", KitMat("WoodTrim", "T_WoodTrim") },
                { "MI_MetalOrnaments", KitMat("MetalOrnaments", "T_MetalOrnaments", null) },
                { "MI_Vine", KitMat("Vine", "T_VineLeaf", null, cutout: true) },
                { "MI_WindowGlass", ColorMat("M_MVK_WindowGlass", new Color(0.55f, 0.68f, 0.78f), 0.8f) },
            };

            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Kit + "/FBX" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                var mi = AssetImporter.GetAtPath(p) as ModelImporter;
                if (!mi) continue;
                bool dirty = false;
                if (mi.materialImportMode != ModelImporterMaterialImportMode.ImportStandard) { mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; dirty = true; }
                if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
                if (mi.importCameras || mi.importLights) { mi.importCameras = false; mi.importLights = false; dirty = true; }
                var map = mi.GetExternalObjectMap();
                foreach (var kv in mats)
                {
                    var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key);
                    if (map.TryGetValue(id, out var cur) && cur == kv.Value) continue;
                    mi.AddRemap(id, kv.Value);
                    dirty = true;
                }
                if (dirty) mi.SaveAndReimport();
            }

            mGrass = ColorMat("M_V1_Grass", new Color(0.47f, 0.62f, 0.30f), 0.1f);
            mRock = ColorMat("M_V1_Cliff", new Color(0.66f, 0.55f, 0.42f), 0.05f);
            mDirt = ColorMat("M_V1_Dirt", new Color(0.74f, 0.62f, 0.45f), 0.05f);
            mBase = ColorMat("M_V1_Base", new Color(0.30f, 0.20f, 0.13f), 0.35f);
            mBeam = KitMat("WoodTrim", "T_WoodTrim");
        }

        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

        static Material KitMat(string name, string tex, string normalSuffix = "_Normal", bool cutout = false)
        {
            string path = $"{MatDir}/M_MVK_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Lit); AssetDatabase.CreateAsset(m, path); }
            var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Kit}/Textures/{tex}_BaseColor.png")
                       ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{Kit}/Textures/{tex}.png");
            if (baseTex) m.SetTexture("_BaseMap", baseTex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.15f);
            if (normalSuffix != null)
            {
                var n = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Kit}/Textures/{tex}{normalSuffix}.png");
                if (n) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
            }
            if (cutout)
            {
                m.SetFloat("_AlphaClip", 1f); m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cutoff", 0.4f); m.SetFloat("_Cull", 0f);
                m.renderQueue = 2450;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material ColorMat(string name, Color c, float smooth)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Lit); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void LoadPieces()
        {
            pieces.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Kit + "/FBX" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go) pieces[Path.GetFileNameWithoutExtension(p)] = go;
            }
            Debug.Log($"[Village1] 모델 {pieces.Count}개");
        }

        // 벽 한 칸(2m) 크기로 FBX 단위를 맞춤
        static void MeasureScale(Transform v)
        {
            kitScale = 1f;
            var w = Piece("Wall_Plaster_Straight", v, Vector3.zero, 0f);
            if (!w) return;
            var b = Bounds(w);
            if (b.size.x > 0.01f) kitScale = 2f / b.size.x;
            Object.DestroyImmediate(w);
            if (Mathf.Abs(kitScale - 1f) > 0.01f) Debug.Log($"[Village1] 모델 크기 보정 x{kitScale}");
        }

        static Bounds Bounds(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        // ------------------------------------------------------------------
        // 옛 임시 미니어처 끄기 (지우지 않음: 씬이 그 안을 참조)
        // ------------------------------------------------------------------
        static void HideOld(Transform root)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c.name == RootName) continue;
                if (c.gameObject.activeSelf) c.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------------
        // 마을
        // ------------------------------------------------------------------
        // (이전 v1 배치, 사용 안 함 — 보관본: Taesin/Archive)
        static void BuildVillageV1(Transform v)
        {
            var walk = Child(v, "Walkable (텔레포트 바닥)");
            var land = Child(v, "Land (절벽)");
            var houses = Child(v, "Buildings (건물)");
            var props = Child(v, "Props (소품)");
            var nature = Child(v, "Nature (나무·풀)");

            // ---- 지형 3단 + 외딴 바위 (네모 받침 없이 바위 바닥) ----
            Terrain(walk, land, "Low", "아래층", P, 3, LOW, a =>
            {
                float east = Mathf.Max(0f, Mathf.Sin(a));
                float south = Mathf.Max(0f, -Mathf.Cos(a));
                return 14.3f + south * south * 1.2f - east * east * 3.5f + Mathf.Sin(a * 3f + 0.7f) * 0.6f + Mathf.Sin(a * 7f) * 0.3f;
            });
            Terrain(walk, land, "Mid", "가운데층", P + new Vector3(0f, 0f, 1f), 5, MID, a =>
            {
                float south = Mathf.Max(0f, -Mathf.Cos(a));
                return 11.5f - south * south * 3.5f + Mathf.Sin(a * 5f + 1.1f) * 0.4f;
            });
            Terrain(walk, land, "Up", "위층", P + new Vector3(0f, 0f, 8.5f), 9, UP, a =>
            {
                float sx = Mathf.Sin(a) * 8f, cz = Mathf.Cos(a) * 4.5f;
                return Mathf.Sqrt(sx * sx + cz * cz) + Mathf.Sin(a * 4f) * 0.3f;
            });
            Terrain(walk, land, "LoneRock", "외딴 바위", RockC, 11, RockTop, a => RockR + Mathf.Sin(a * 4f + 1.3f) * 0.4f + Mathf.Sin(a * 9f) * 0.2f);

            // 광장 (흙) + 길
            MeshObj("Plaza (광장)", walk, DiscMesh("V1_Plaza", PlazaR, 28), mDirt, new Vector3(PlazaC.x, MID + 0.02f, PlazaC.z), collider: false);
            Strip(walk, "Path_Gate (문 길)", new Vector3(P.x, LOW + 0.015f, -13.8f), 3f, 2.4f, 0f);
            Strip(walk, "Path_Bridge (다리 길)", new Vector3(P.x + 8.5f, MID + 0.015f, RockC.z), 3f, 6f, 90f);

            // 계단: 아래층 → 광장 (앞), 광장 → 위층 (왼쪽 뒤)
            Stairs(walk, "Stairs_Front (앞 계단)", new Vector3(P.x, LOW, -13f), 3);
            Stairs(walk, "Stairs_Up (위층 계단)", new Vector3(P.x - 4f, MID, -1.4f), 3);

            // 다리 (가운데층 ↔ 외딴 집)
            BuildBridge(walk, props, new Vector3(P.x + 10.8f, MID, RockC.z), new Vector3(RockC.x - RockR + 0.5f, RockTop, RockC.z));

            // ---- 건물 ----
            // 위층: 마을 회관 + 시계탑 + 망루 (광장 쪽을 봄)
            House(houses, "Hall (마을 회관)", P + new Vector3(0f, UP, 9.5f), 0f, 8, 8, 2, 1);
            Tower(houses, "ClockTower (시계탑)", P + new Vector3(6f, UP, 7.5f), -25f, 5);
            Tower(houses, "Tower_NW (망루)", P + new Vector3(-7f, UP, 9f), 20f, 4);
            // 가운데층: 광장을 둘러싼 집
            Ring(houses, "House_E (집)", 50f, 8.8f, MID, 6, 6, 2, 0, false);
            Ring(houses, "House_W (집)", 290f, 8.8f, MID, 6, 6, 3, 1, false);
            Ring(houses, "House_SW (작은 집)", 238f, 8.8f, MID, 4, 6, 2, 0, false);
            // 아래층(앞): 바깥을 보는 집 + 망루, 가운데는 비워서 계단·절벽이 보이게
            Ring(houses, "House_FrontW (앞집)", 222f, 12.4f, LOW, 6, 6, 2, 0, true, P);
            Ring(houses, "House_FrontE (앞집)", 138f, 12.4f, LOW, 6, 6, 2, 1, true, P);
            Tower(houses, "Tower_Front (앞 망루)", P + new Vector3(-3.6f, LOW, -12.4f), 0f, 3);
            Piece("Wall_Arch", props, P + new Vector3(0f, LOW, -14.2f), 0f);
            // 외딴 집 (다리 쪽을 봄)
            House(houses, "LoneHouse (외딴 집)", RockC + new Vector3(0.6f, RockTop, 0f), 90f, 6, 6, 2, 0);
            Fence(props, RockC + new Vector3(-3f, RockTop, -3.2f), 0f, 3);
            Fence(props, RockC + new Vector3(-3f, RockTop, 3.2f), 0f, 3);

            // 광장 소품
            Piece("Prop_Wagon", props, PlazaC + new Vector3(2.5f, MID, 1.5f), 140f);
            Piece("Prop_Crate", props, PlazaC + new Vector3(-2.8f, MID, -2.5f), 20f);
            Piece("Prop_Crate", props, PlazaC + new Vector3(-3.5f, MID, -1.6f), 55f);
            // 울타리: 가운데층 앞 절벽 가장자리, 위층 가장자리
            Fence(props, P + new Vector3(-5.5f, MID, -6.4f), 0f, 2);
            Fence(props, P + new Vector3(1.5f, MID, -6.4f), 0f, 2);
            Fence(props, P + new Vector3(-1.5f, UP, 4.4f), 0f, 3);

            // 나무·풀
            var trees = new[] { "tree", "Fir trees/fir tree medium" };
            var treeSpots = new (Vector3 p, float y)[]
            {
                (P + new Vector3(-12f, 0, -8f), LOW), (P + new Vector3(11.5f, 0, -4.5f), LOW), (P + new Vector3(-13.5f, 0, 2f), LOW),
                (P + new Vector3(-11.5f, 0, 9f), LOW), (P + new Vector3(8f, 0, 10.5f), LOW), (P + new Vector3(3.5f, 0, 11.5f), UP),
                (RockC + new Vector3(2.8f, 0, -2.6f), RockTop), (RockC + new Vector3(2.6f, 0, 2.8f), RockTop),
            };
            for (int i = 0; i < treeSpots.Length; i++)
            {
                var p = treeSpots[i].p; p.y = treeSpots[i].y;
                Palmov("Trees/" + trees[i % 2], nature, p, i * 47f, 1.0f + (i % 3) * 0.15f);
            }
            var bushSpots = new (Vector3 p, float y)[]
            {
                (P + new Vector3(-3f, 0, -14.6f), LOW), (P + new Vector3(3f, 0, -14.6f), LOW), (P + new Vector3(4.5f, 0, -4f), MID),
                (P + new Vector3(-7f, 0, 4.6f), UP), (RockC + new Vector3(-1f, 0, -3f), RockTop),
            };
            for (int i = 0; i < bushSpots.Length; i++)
            {
                var p = bushSpots[i].p; p.y = bushSpots[i].y;
                Palmov("Plants/bush plant", nature, p, i * 61f, 0.3f);
            }

            // 위치 표시 (빈 오브젝트: 보이지 않음)
            Marker(v, "EntryMarker (미니어처 진입 표시 자리)", P + new Vector3(0f, LOW, -15f), 0f);
            Marker(v, "ArrivalPoint (들어왔을 때 서는 곳)", ArrivalPos, 0f);
            Marker(v, "ReturnPoint (귀환 발판 자리)", ReturnPos, 0f);

            // 모형 고정: 정적 배칭은 끔 (작업대 모형이 움직이면 조각이 남는 문제)
            foreach (var t in v.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        }

        static Vector3 ArrivalPos => new Vector3(-0.5f, 3.4f, -10.6f);   // 설계도 성문 안쪽 광장
        static Vector3 ReturnPos => new Vector3(1.5f, 3.4f, -4f);        // 광장 가운데 근처

        /// center 기준 각도(북=0, 동=90)·거리에 집. outward 면 바깥을 봄
        static void Ring(Transform parent, string name, float ang, float rad, float y, int W, int D, int floors, int variant, bool outward, Vector3? center = null)
        {
            var c = center ?? PlazaC;
            float a = ang * Mathf.Deg2Rad;
            var pos = c + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * rad;
            pos.y = y;
            House(parent, name, pos, outward ? ang + 180f : ang, W, D, floors, variant);
        }

        static void Terrain(Transform walk, Transform land, string id, string kor, Vector3 center, int seed, float top, System.Func<float, float> radius)
        {
            var m = CliffMesh("V1_" + id, 0f, 0f, seed, radius, top, Bottom);
            MeshObj($"{id}_Top ({kor} 윗면)", walk, m[0], mGrass, new Vector3(center.x, 0f, center.z));
            MeshObj($"{id}_Cliff ({kor} 절벽)", land, m[1], mRock, new Vector3(center.x, 0f, center.z));
        }

        /// 2m 폭 계단. start = 아래 시작점(+z 쪽으로 올라감), steps = 1m 단 개수
        static void Stairs(Transform walk, string name, Vector3 start, int steps)
        {
            var root = new GameObject(name).transform;
            root.SetParent(walk, false);
            root.localPosition = start;
            for (int i = 0; i < steps; i++)
            {
                Piece("Stairs_Exterior_Straight", root, new Vector3(0f, i * 1f, 1f + i * 2f), StairYaw);
                for (int k = 0; k < i; k++) Piece("Stairs_Exterior_Platform", root, new Vector3(0f, k * 1f, 1f + i * 2f), StairYaw);
            }
            // 걷기·텔레포트용 경사 콜라이더
            var ramp = new GameObject("Ramp").transform;
            ramp.SetParent(root, false);
            float len = steps * 2f, h = steps * 1f;
            ramp.localPosition = new Vector3(0f, h * 0.5f - 0.1f, len * 0.5f);
            ramp.localRotation = Quaternion.Euler(-Mathf.Atan2(h, len) * Mathf.Rad2Deg, 0f, 0f);
            var bc = ramp.gameObject.AddComponent<BoxCollider>();
            bc.size = new Vector3(2f, 0.2f, Mathf.Sqrt(len * len + h * h));
        }
        const float StairYaw = 180f;

        // ---- 건물 -----------------------------------------------------------
        static readonly Dictionary<int, int[]> roofLens = new Dictionary<int, int[]>
        {
            { 4, new[] { 4, 6, 8 } }, { 6, new[] { 4, 6, 8, 10, 12, 14 } }, { 8, new[] { 8, 10, 12, 14 } },
        };

        /// 앞면(로컬 -z)이 광장 쪽. yawDeg = 광장 중심에서 본 방향 각도
        static void House(Transform parent, string name, Vector3 pos, float yawDeg, int W, int D, int floors, int variant)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            float s = kitScale;

            for (int f = 0; f < floors; f++)
            {
                float y = f * 3f;
                bool ground = f == 0;
                Walls(root, W, D, y, (side, i, n) =>
                {
                    bool front = side == 0;
                    bool mid = i == n / 2;
                    if (ground)
                    {
                        if (front && mid) return "Wall_UnevenBrick_Door_Round";
                        return (i + side) % 2 == 0 ? "Wall_UnevenBrick_Window_Wide_Round" : "Wall_UnevenBrick_Straight";
                    }
                    if ((i + side + f + variant) % 3 == 0) return "Wall_Plaster_WoodGrid";
                    return (i + side + f) % 2 == 0 ? "Wall_Plaster_Window_Wide_Round" : "Wall_Plaster_Window_Thin_Round";
                });
                Corners(root, W, D, y);
                FloorTiles(root, W, D, y);
            }
            float top = floors * 3f;
            int len = PickLen(W, D);
            Piece($"Roof_RoundTiles_{W}x{len}", root, new Vector3(0f, top, 0f), 0f);
            if (W == 4 || W == 6 || W == 8)
            {
                Piece($"Roof_Front_Brick{W}", root, new Vector3(0f, top, -len * 0.5f), 0f);
                Piece($"Roof_Front_Brick{W}", root, new Vector3(0f, top, len * 0.5f), 180f);
            }
            // 짧은 쪽 벽이 지붕 길이보다 짧으면 뒷부분을 벽 한 칸 더 (지붕 아래 빈틈 방지는 생략)
            Piece(variant == 0 ? "Prop_Chimney" : "Prop_Chimney2", root, new Vector3(W * 0.5f - 1f, top + 0.6f, D * 0.25f), 0f);
            Box(root, W, top + 2.5f, D);
        }

        static void Tower(Transform parent, string name, Vector3 pos, float yawDeg, int floors)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            for (int f = 0; f < floors; f++)
            {
                float y = f * 3f;
                int ff = f;
                Walls(root, 4, 4, y, (side, i, n) =>
                {
                    if (ff == 0) return side == 0 && i == 0 ? "Wall_UnevenBrick_Door_Round" : "Wall_UnevenBrick_Straight";
                    if (ff < floors - 1) return (side + i + ff) % 2 == 0 ? "Wall_UnevenBrick_Window_Thin_Round" : "Wall_UnevenBrick_Straight";
                    return "Wall_Plaster_Window_Wide_Round";
                });
                Corners(root, 4, 4, y);
                FloorTiles(root, 4, 4, y);
            }
            Piece("Roof_Tower_RoundTiles", root, new Vector3(0f, floors * 3f, 0f), 0f);
            Box(root, 4, floors * 3f + 4f, 4);
        }

        delegate string WallPick(int side, int index, int count);

        /// side 0=앞(-z) 1=오른쪽(+x) 2=뒤(+z) 3=왼쪽(-x). 벽 바깥면이 로컬 -z 라고 가정
        static void Walls(Transform root, int W, int D, float y, WallPick pick)
        {
            int nx = W / 2, nz = D / 2;
            for (int i = 0; i < nx; i++)
            {
                float x = -W * 0.5f + 1f + i * 2f;
                Wall(root, pick(0, i, nx), new Vector3(x, y, -D * 0.5f), 0f);
                Wall(root, pick(2, i, nx), new Vector3(-x, y, D * 0.5f), 180f);
            }
            for (int i = 0; i < nz; i++)
            {
                float z = -D * 0.5f + 1f + i * 2f;
                Wall(root, pick(1, i, nz), new Vector3(W * 0.5f, y, z), -90f);
                Wall(root, pick(3, i, nz), new Vector3(-W * 0.5f, y, -z), 90f);
            }
        }

        static void Wall(Transform root, string name, Vector3 p, float yaw)
        {
            Piece(name, root, p, yaw);
            if (name.Contains("Window_Wide_Round")) Piece("Window_Wide_Round1", root, p, yaw);
            else if (name.Contains("Window_Thin_Round")) Piece("Window_Thin_Round1", root, p, yaw);
            else if (name.Contains("Door_Round")) Piece("Door_1_Round", root, p + Quaternion.Euler(0f, yaw, 0f) * new Vector3(-0.53f, 0f, 0f), yaw);
        }

        static void Corners(Transform root, int W, int D, float y)
        {
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Piece("Corner_ExteriorWide_Wood", root, new Vector3(sx * W * 0.5f, y, sz * D * 0.5f), 0f);
        }

        static void FloorTiles(Transform root, int W, int D, float y)
        {
            for (int ix = 0; ix < W / 2; ix++)
                for (int iz = 0; iz < D / 2; iz++)
                    Piece("Floor_WoodDark", root, new Vector3(-W * 0.5f + 1f + ix * 2f, y + 0.02f, -D * 0.5f + 1f + iz * 2f), 0f);
        }

        static int PickLen(int W, int D)
        {
            if (!roofLens.TryGetValue(W, out var ls)) return D;
            int best = ls[0];
            foreach (var l in ls) if (Mathf.Abs(l - D) < Mathf.Abs(best - D)) best = l;
            return best;
        }

        static void Box(Transform root, float W, float H, float D)
        {
            var bc = root.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, H * 0.5f, 0f);
            bc.size = new Vector3(W, H, D);
        }

        // ---- 다리·울타리 ------------------------------------------------------
        static void BuildBridge(Transform walk, Transform props, Vector3 a, Vector3 b)
        {
            var root = new GameObject("Bridge (외딴 집 다리)").transform;
            root.SetParent(walk, false);
            var dir = b - a; dir.y = 0f;
            float len = dir.magnitude;
            root.localPosition = a;
            root.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            int n = Mathf.CeilToInt(len / 2f);
            float step = len / n;
            for (int i = 0; i < n; i++)
            {
                var t = Piece("Floor_WoodDark", root, new Vector3(0f, 0.05f, step * (i + 0.5f)), 0f);
                if (t) t.transform.localScale = new Vector3(1.4f, 1f, step / 2f) * kitScale;
            }
            // 난간
            for (int i = 0; i < n; i++)
                for (int sx = -1; sx <= 1; sx += 2)
                    Piece("Prop_WoodenFence_Single", root, new Vector3(sx * 1.35f, 0.05f, step * (i + 0.5f)), 90f);
            // 아래 들보 + 받침 기둥
            Beam(root, new Vector3(0f, -0.25f, len * 0.5f), new Vector3(2.6f, 0.4f, len + 0.4f));
            Beam(root, new Vector3(-1f, -1.6f, len * 0.5f), new Vector3(0.35f, 2.6f, 0.35f));
            Beam(root, new Vector3(1f, -1.6f, len * 0.5f), new Vector3(0.35f, 2.6f, 0.35f));
            var col = root.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, -0.15f, len * 0.5f);
            col.size = new Vector3(2.8f, 0.4f, len + 1.2f);
        }

        static void Beam(Transform parent, Vector3 p, Vector3 size)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "Beam";
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = p;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = mBeam;
        }

        static void Fence(Transform parent, Vector3 start, float yaw, int count)
        {
            var r = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 0; i < count; i++)
                Piece("Prop_WoodenFence_Single", parent, start + r * new Vector3(i * 2.05f, 0f, 0f), yaw);
        }

        // ---- 지형 메시 --------------------------------------------------------
        /// [0] 윗면, [1] 절벽 옆면. 아래로 갈수록 살짝 좁아지는 낮은 폴리 바위
        static Mesh[] CliffMesh(string name, float r0, float unused, int seed, System.Func<float, float> radius, float top, float bottom)
        {
            const int seg = 40;
            const int rings = 4;
            var rnd = new System.Random(seed);
            var ringPts = new Vector3[rings + 1, seg];
            for (int k = 0; k <= rings; k++)
            {
                float t = k / (float)rings;
                float y = Mathf.Lerp(top, bottom, t);
                for (int i = 0; i < seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    float r = radius(a);
                    float shrink = k == 0 ? 0f : (0.01f + 0.035f * t) * r;
                    float jitter = k == 0 ? 0f : (float)(rnd.NextDouble() - 0.5) * 1.1f;
                    float yj = (k == 0 || k == rings) ? 0f : (float)(rnd.NextDouble() - 0.5) * 0.5f;
                    float rr = r - shrink + jitter + (k == 1 ? 0.35f : 0f);
                    ringPts[k, i] = new Vector3(Mathf.Sin(a) * rr, y + yj, Mathf.Cos(a) * rr);
                }
            }
            // 윗면 (부채꼴)
            var tv = new List<Vector3>(); var tt = new List<int>();
            tv.Add(new Vector3(0f, top, 0f));
            for (int i = 0; i < seg; i++) tv.Add(ringPts[0, i]);
            for (int i = 0; i < seg; i++) { tt.Add(0); tt.Add(1 + i); tt.Add(1 + (i + 1) % seg); }
            var topMesh = Flat(name + "_Top", tv, tt);
            // 옆면
            var sv = new List<Vector3>(); var st = new List<int>();
            for (int k = 0; k < rings; k++)
                for (int i = 0; i < seg; i++)
                {
                    int j = (i + 1) % seg;
                    var p00 = ringPts[k, i]; var p01 = ringPts[k, j]; var p10 = ringPts[k + 1, i]; var p11 = ringPts[k + 1, j];
                    int b = sv.Count;
                    sv.Add(p00); sv.Add(p10); sv.Add(p11); sv.Add(p01);
                    st.Add(b); st.Add(b + 1); st.Add(b + 2);
                    st.Add(b); st.Add(b + 2); st.Add(b + 3);
                }
            var sideMesh = Flat(name + "_Cliff", sv, st);
            return new[] { SaveMesh(topMesh), SaveMesh(sideMesh) };
        }

        static Mesh DiscMesh(string name, float r, int seg)
        {
            var v = new List<Vector3> { Vector3.zero }; var t = new List<int>();
            for (int i = 0; i < seg; i++) { float a = i / (float)seg * Mathf.PI * 2f; v.Add(new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r)); }
            for (int i = 0; i < seg; i++) { t.Add(0); t.Add(1 + i); t.Add(1 + (i + 1) % seg); }
            return SaveMesh(Flat(name, v, t));
        }

        static void Strip(Transform parent, string name, Vector3 center, float width, float length, float yaw)
        {
            var v = new List<Vector3> { new Vector3(-width / 2, 0, -length / 2), new Vector3(-width / 2, 0, length / 2), new Vector3(width / 2, 0, length / 2), new Vector3(width / 2, 0, -length / 2) };
            var t = new List<int> { 0, 1, 2, 0, 2, 3 };
            var m = SaveMesh(Flat("V1_" + name.Split(' ')[0], v, t));
            var g = MeshObj(name, parent, m, mDirt, center, collider: false);
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// 삼각형마다 정점을 나눠 각진(플랫) 셰이딩
        static Mesh Flat(string name, List<Vector3> v, List<int> t)
        {
            var fv = new List<Vector3>(); var fu = new List<Vector2>(); var ft = new List<int>();
            for (int i = 0; i < t.Count; i++) { fv.Add(v[t[i]]); fu.Add(new Vector2(v[t[i]].x, v[t[i]].z) * 0.1f); ft.Add(i); }
            var m = new Mesh { name = name };
            m.indexFormat = fv.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            m.SetVertices(fv); m.SetUVs(0, fu); m.SetTriangles(ft, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Mesh SaveMesh(Mesh m)
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Miniature/Taesin/Meshes")) AssetDatabase.CreateFolder("Assets/_Miniature/Taesin", "Meshes");
            if (!AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.CreateFolder("Assets/_Miniature/Taesin/Meshes", "Village1");
            string path = $"{MeshDir}/{m.name}.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old)
            {
                old.Clear();
                old.indexFormat = m.indexFormat;
                old.SetVertices(m.vertices); old.SetUVs(0, m.uv); old.SetTriangles(m.triangles, 0);
                old.RecalculateNormals(); old.RecalculateBounds();
                EditorUtility.SetDirty(old);
                return old;
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static GameObject MeshObj(string name, Transform parent, Mesh m, Material mat, Vector3 pos, bool collider = true)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.AddComponent<MeshFilter>().sharedMesh = m;
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) g.AddComponent<MeshCollider>().sharedMesh = m;
            return g;
        }

        // ---- 공통 -----------------------------------------------------------
        static Transform Child(Transform p, string n) { var t = new GameObject(n).transform; t.SetParent(p, false); return t; }

        static void Marker(Transform p, string n, Vector3 pos, float yaw)
        {
            var t = Child(p, n);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        static GameObject Piece(string name, Transform parent, Vector3 localPos, float yaw)
        {
            if (!pieces.TryGetValue(name, out var src)) { Debug.LogWarning($"[Village1] 모델 없음: {name}"); return null; }
            var g = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            g.transform.localPosition = localPos;
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * src.transform.localRotation;
            g.transform.localScale = src.transform.localScale * kitScale;
            return g;
        }

        const string PalmovDir = "Assets/Palmov Island/Low Poly Atmospheric Locations Pack/Prefabs/";
        static void Palmov(string rel, Transform parent, Vector3 pos, float yaw, float scale)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(PalmovDir + rel + ".prefab");
            if (!src) { Debug.LogWarning($"[Village1] Palmov 에셋 없음: {rel}"); return; }
            var g = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * src.transform.localRotation;
            g.transform.localScale = src.transform.localScale * scale;
            PrefabUtility.UnpackPrefabInstance(g, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var c in g.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var mb in g.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
        }

        // ------------------------------------------------------------------
        // 미션 묶음의 시작 지점·귀환 발판을 새 마을에 맞춤
        // ------------------------------------------------------------------
        static float YOffset;
        static readonly Vector3 BlueprintArrival = new Vector3(-0.5f, 3.4f, -10.6f);
        static readonly Vector3 BlueprintReturn = new Vector3(1.5f, 3.4f, -4f);
        static void MoveMissionPoints()
        {
            var root = PrefabUtility.LoadPrefabContents(MissionsPath);
            try
            {
                var sp = root.transform.Find("StartPoint");
                var rp = root.transform.Find("ReturnPadPoint");
                if (sp) { sp.localPosition = BlueprintArrival + Vector3.up * YOffset; sp.localRotation = Quaternion.identity; }
                if (rp) { rp.localPosition = BlueprintReturn + Vector3.up * YOffset; }
                PrefabUtility.SaveAsPrefabAsset(root, MissionsPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
