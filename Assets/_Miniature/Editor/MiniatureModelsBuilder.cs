using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using VRPark;
using Object = UnityEngine.Object;

/// <summary>
/// Tools > Miniature > Build Miniature Models (진열장 미니어처)
///  1) 로우폴리 미니어처 메쉬 생성 (면마다 정점 분리 = 각진 음영, 팔레트 텍스처 1장, 모델 1개 = 메쉬 1개)
///     자동차·비행기·배·성당·교회·집·나무·오리지널 게임 캐릭터 + 고장난 변형
///  2) 상품진열장 A(탈것)·B(건축물·캐릭터)·윗면(대표작)을 받침대 + 이름표와 함께 채움
///     Palmov Island 로우폴리 에셋(기차·자동차·배·사원·역사·건물·나무)도 축소해서 함께 진열
/// 다시 실행하면 "--진열 모형 (Miniature Models)--" 를 지우고 새로 만든다.
/// 다른 빌더(WorkshopPropsBuilder)는 Place() 로 모델을 가져다 쓴다.
/// </summary>
public static partial class MiniatureModelsBuilder
{
    const string MeshDir = "Assets/_Miniature/Meshes/Models";
    const string MatDir = "Assets/_Miniature/Materials";
    const string TexDir = "Assets/_Miniature/Textures";
    const string RootName = "--진열 모형 (Miniature Models)--";
    const string PA = "Assets/Palmov Island/Low Poly Atmospheric Locations Pack/Prefabs/";

    // ---------------- 팔레트 ----------------
    const int WHITE = 0, OFFWHITE = 1, BLACK = 2, DARKGREY = 3, GREY = 4, CHROME = 5, RED = 6, DARKRED = 7,
        ORANGE = 8, YELLOW = 9, CREAM = 10, BEIGE = 11, STONE = 12, STONEDARK = 13, SLATE = 14, NAVY = 15,
        BLUE = 16, GLASS = 17, GLASSDARK = 18, TEAL = 19, GREEN = 20, DARKGREEN = 21, LEAF = 22, BROWN = 23,
        WOOD = 24, WOODDARK = 25, SKIN = 26, PURPLE = 27, PINK = 28, GOLD = 29, WARM = 30, STAINBLUE = 31,
        STAINRED = 32, SAIL = 33, LIGHTBLUE = 34, MINT = 35, TERRACOTTA = 36, LIME = 37, DARKPURPLE = 38, MAROON = 39,
        THATCH = 40, STRAW = 41, DARKSTONE = 42, IRON = 43, FLAME = 44, LEATHER = 45, LEATHERDARK = 46, PLASTER = 47,
        MOSS = 48, ROOFTILE = 49, CLOTHBLUE = 50, TIMBER = 51, EMBER = 52, CANVAS = 53;

    static readonly Color32[] Pal =
    {
        new Color32(236, 228, 212, 255), new Color32(222, 212, 194, 255), new Color32(28, 28, 32, 255), new Color32(70, 72, 78, 255),
        new Color32(140, 144, 150, 255), new Color32(200, 205, 212, 255), new Color32(190, 62, 48, 255), new Color32(132, 36, 30, 255),
        new Color32(226, 128, 52, 255), new Color32(236, 190, 74, 255), new Color32(244, 232, 205, 255), new Color32(222, 196, 150, 255),
        new Color32(205, 192, 168, 255), new Color32(150, 138, 118, 255), new Color32(82, 92, 110, 255), new Color32(38, 52, 92, 255),
        new Color32(64, 104, 168, 255), new Color32(150, 190, 214, 255), new Color32(40, 55, 70, 255), new Color32(40, 170, 170, 255),
        new Color32(88, 140, 66, 255), new Color32(42, 84, 46, 255), new Color32(108, 142, 64, 255), new Color32(120, 78, 45, 255),
        new Color32(190, 140, 90, 255), new Color32(100, 62, 38, 255), new Color32(245, 205, 170, 255), new Color32(120, 70, 170, 255),
        new Color32(240, 150, 175, 255), new Color32(230, 180, 60, 255), new Color32(255, 220, 140, 255), new Color32(60, 100, 200, 255),
        new Color32(190, 50, 70, 255), new Color32(246, 240, 222, 255), new Color32(140, 180, 220, 255), new Color32(160, 196, 170, 255),
        new Color32(195, 105, 75, 255), new Color32(158, 176, 78, 255), new Color32(70, 40, 110, 255), new Color32(110, 40, 50, 255),
        new Color32(196, 160, 86, 255), new Color32(232, 206, 120, 255), new Color32(112, 106, 100, 255), new Color32(92, 96, 104, 255),
        new Color32(255, 176, 50, 255), new Color32(139, 88, 50, 255), new Color32(92, 56, 32, 255), new Color32(238, 228, 205, 255),
        new Color32(110, 132, 70, 255), new Color32(176, 84, 58, 255), new Color32(58, 80, 150, 255), new Color32(78, 52, 36, 255),
        new Color32(255, 110, 30, 255), new Color32(222, 210, 180, 255),
    };

    static Material lpMat;
    static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();

    /// 모델 이름 → 만드는 함수
    static readonly Dictionary<string, Action<LP>> Models = new Dictionary<string, Action<LP>>
    {
        { "Sedan_Red", lp => Sedan(lp, RED, false) },
        { "Sedan_Green", lp => Sedan(lp, GREEN, false) },
        { "Sedan_Broken", lp => Sedan(lp, RED, true) },
        { "Bus_Yellow", lp => Bus(lp, YELLOW) },
        { "FireTruck", FireTruck },
        { "RaceCar_Blue", lp => RaceCar(lp, BLUE, WHITE) },
        { "PropPlane_Red", lp => PropPlane(lp, RED, WHITE) },
        { "PropPlane_Blue", lp => PropPlane(lp, BLUE, YELLOW) },
        { "PropPlane_Broken", lp => PropPlane(lp, ORANGE, WHITE, true) },
        { "Wing_Fallen", WingFallen },
        { "FrameChunk", lp => { lp.Col(WOOD); lp.Box(V(0, 0.01, 0), V(0.045, 0.02, 0.014), 0.002); lp.Col(WOODDARK); lp.Box(V(0.03, 0.004, 0.01), V(0.02, 0.008, 0.012), 0.002); } },
        { "TicketCard", lp => { lp.Col(CREAM); lp.Box(V(0, 0, 0), V(0.1, 0.062, 0.002), 0); lp.Col(RED); lp.Box(V(-0.042, 0.024, -0.0011), V(0.012, 0.012, 0.0004), 0); } },
        { "PartsBag", PartsBag },
        { "Airliner", Airliner },
        { "Biplane_Yellow", lp => Biplane(lp, YELLOW, RED) },
        { "Sailboat_White", lp => Sailboat(lp, WHITE, false) },
        { "Sailboat_Red", lp => Sailboat(lp, DARKRED, false) },
        { "Sailboat_Broken", lp => Sailboat(lp, NAVY, true) },
        { "Steamship", Steamship },
        { "FishingBoat_Blue", lp => FishingBoat(lp, BLUE) },
        { "Cathedral_Gothic", lp => Cathedral(lp, false) },
        { "Church_White", lp => Church(lp, WHITE, RED, false) },
        { "Church_Stone", lp => Church(lp, STONE, SLATE, false) },
        { "Church_Red", lp => Church(lp, TERRACOTTA, DARKGREEN, false) },
        { "Church_Broken", lp => Church(lp, CREAM, SLATE, true) },
        { "Spire_Fallen", SpireFallen },
        { "Cottage_A", lp => Cottage(lp, CREAM, RED) },
        { "Cottage_B", lp => Cottage(lp, MINT, BROWN) },
        { "Cottage_C", lp => Cottage(lp, BEIGE, NAVY) },
        { "Tree_Pine", TreePine },
        { "Tree_Round", TreeRound },
        { "Knight", lp => Knight(lp, BLUE) },
        { "Knight_Red", lp => Knight(lp, RED) },
        { "Wizard", Wizard },
        { "Slime_Green", lp => Slime(lp, LIME) },
        { "Slime_Blue", lp => Slime(lp, LIGHTBLUE) },
        { "Robot", Robot },
        { "Dragon_Green", lp => Dragon(lp, GREEN, CREAM) },
        { "Dragon_Purple", lp => Dragon(lp, PURPLE, PINK) },
        { "Wheel", lp => { lp.Col(BLACK); lp.CylZ(V(0, 0.023, 0), 0.023, 0.02, 10); lp.Col(CHROME); lp.CylZ(V(0, 0.023, 0), 0.011, 0.022, 8); } },
    };

    // ==================================================================
    // 메뉴
    // ==================================================================
    [MenuItem("Tools/Miniature/태신 (미니어처)/Build Miniature Models (진열장 미니어처 다시 만들기)")]
    public static void Menu()
    {
        if (!TaesinArea.Confirm("진열장 미니어처(P_DisplayMiniatures)를 처음부터 다시 만듭니다.")) return;
        BuildMeshes();
        var root = BuildDisplay();
        if (root)
        {
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
        }
    }

    public static void BuildMeshes()
    {
        EnsureFolder(MeshDir);
        EnsureMaterial();
        meshCache.Clear();
        foreach (var kv in Models)
        {
            var lp = new LP();
            kv.Value(lp);
            meshCache[kv.Key] = lp.Save($"{MeshDir}/LP_{kv.Key}.asset", "LP_" + kv.Key);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Models] 로우폴리 메쉬 {Models.Count}개 생성");
    }

    /// 다른 빌더용: 모델 하나 놓기 (콜라이더 없음)
    public static GameObject Place(Transform parent, string key, Vector3 localPos, float yaw, float scale = 1f, Vector3? euler = null)
    {
        var mesh = GetMesh(key);
        var go = new GameObject("Model_" + key);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(euler ?? new Vector3(0f, yaw, 0f));
        go.transform.localScale = Vector3.one * scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = EnsureMaterial();
        return go;
    }

    static Mesh GetMesh(string key)
    {
        if (meshCache.TryGetValue(key, out var m) && m) return m;
        m = AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshDir}/LP_{key}.asset");
        if (!m) { BuildMeshes(); m = meshCache.TryGetValue(key, out var mm) ? mm : null; }
        if (!m) Debug.LogError("[Models] 모델 없음: " + key);
        meshCache[key] = m;
        return m;
    }

    // ==================================================================
    // 진열장 채우기
    //  A (가게 안쪽 = 작업실 쪽): 손님이 수리를 맡긴 품목 (고장 난 디오라마·모델 + 수리 의뢰표 + 부품)
    //  B (손님 쪽) + 진열장 윗면: 완성된 테마 디오라마 10종 + 단일 모델 일부
    //  모든 품목은 고정 시드로 불규칙하게 (위치·방향·받침대·간격)
    // ==================================================================
    const string DioDir = TaesinArea.DisplayMeshDir; // 태신 영역
    const string PL = "Assets/Palmov Island/Low Poly Atmospheric Locations Pack/Prefabs/Location with environment/";
    const string SceneMatPath = "Assets/Palmov Island/Low Poly Atmospheric Locations Pack/Materials/mat main.mat";
    static System.Random rnd;

    /// 진열 품목 하나 (원점에서 만든 뒤 줄에 배치)
    class Piece
    {
        public Transform t;
        public float maxYaw = 12f;
        public bool onFront;   // 앞쪽에 붙여 놓기 (의뢰표 등)
    }

    struct Theme
    {
        public string prefab, label;
        public Theme(string prefab, string label) { this.prefab = prefab; this.label = label; }
    }

    static readonly Theme Desert = new Theme("desert pyramids with environment", "Desert Pyramids 1:1000");
    static readonly Theme Winter = new Theme("christmas village with environment", "Winter Village 1:500");
    static readonly Theme Japan = new Theme("japanes island", "Japanese Island 1:800");
    static readonly Theme West = new Theme("wild west railway station with environment", "Wild West Station 1:500");
    static readonly Theme Pirate = new Theme("treasure Island with environment", "Treasure Island 1:800");
    static readonly Theme Camp = new Theme("camping forest with environment", "Camping Forest 1:500");
    static readonly Theme Autumn = new Theme("autumn atmosphere forest with environment", "Autumn Forest 1:500");
    static readonly Theme Space = new Theme("space shuttle launch with environment", "Space Launch Site 1:1000");
    static readonly Theme City = new Theme("downtown with environment", "Downtown 1:1000");
    static readonly Theme Soccer = new Theme("soccer field with environment", "Soccer Stadium 1:800");

    public static GameObject BuildDisplay()
    {
        var ws = GameObject.Find("--WORKSHOP (수리점)--");
        if (!ws) { Debug.LogError("[Models] 공방이 없습니다"); return null; }
        var caseA = ws.transform.Find("DisplayCase_A (상품진열장 A)");
        var caseB = ws.transform.Find("DisplayCase_B (상품진열장 B)");
        if (!caseA || !caseB) { Debug.LogError("[Models] 진열장 A/B 가 없습니다"); return null; }

        var old = GameObject.Find(RootName);
        if (old) Undo.DestroyObjectImmediate(old);
        EnsureFolder(MeshDir);
        EnsureFolder(DioDir);
        EnsureMaterial();
        rnd = new System.Random(20261124);
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Miniature Models");

        var A = Case(caseA);
        var B = Case(caseB);

        // ---------------- 진열장 A: 수리 의뢰품 ----------------
        var gA = G("진열장 A — 수리 의뢰품 (작업실 쪽)", root.transform);
        Loose(gA, A, 0, new[]
        {
            Dio(gA, West, 0.42f, A.levelH[0], "westBroken", BreakWest, "김OO · 11.20\n기차 탈선"),
            Single(gA, "Sedan_Broken", 1.0f, "정OO · 11.22\n바퀴 빠짐", baseChance: 0f),
            Loose1(gA, "Wheel", 1.0f, new Vector3(90, 0, 0)),
            Bag(gA),
            Dio(gA, Winter, 0.4f, A.levelH[0], "winterBroken", BreakWinter, "이OO · 11.18\n트리 쓰러짐"),
            Tool(gA, "Pliers"),
        });
        Loose(gA, A, 1, new[]
        {
            Dio(gA, Camp, 0.38f, A.levelH[1], "campBroken", BreakCamp, "박OO · 11.21\n텐트 파손"),
            Single(gA, "Sailboat_Broken", 1.0f, "강OO · 11.17\n돛대 부러짐", baseChance: 0.5f),
            Single(gA, "PropPlane_Broken", 0.9f, "조OO · 11.23\n날개 파손", baseChance: 0f),
            Loose1(gA, "Wing_Fallen", 0.9f, Vector3.zero),
            Bag(gA),
            Tool(gA, "Screwdriver"),
            Loose1(gA, "Wheel", 0.8f, new Vector3(90, 0, 0)),
        });
        Loose(gA, A, 2, new[]
        {
            Dio(gA, Desert, 0.38f, A.levelH[2], "desertBroken", BreakDesert, "최OO · 11.19\n스핑크스 분실"),
            Single(gA, "Church_Broken", 1.0f, "윤OO · 11.20\n첨탑 떨어짐", baseChance: 0.6f),
            Loose1(gA, "Spire_Fallen", 0.9f, Vector3.zero),
            Lying(gA, "Knight_Red", 1.2f, "오OO · 11.21\n기사 넘어짐"),
            Tool(gA, "Tape"),
            Bag(gA),
            Single(gA, "Sedan_Green", 1.0f, "신OO · 11.22\n문 떨어짐", baseChance: 0f),
        });
        Loose(gA, A, 3, new[]
        {
            Box(gA, 0.24f, 0.16f, 0.2f, "한OO · 11.22\n부품 상자"),
            Single(gA, "Bus_Yellow", 1.0f, "장OO · 11.16\n도색 벗겨짐", baseChance: 0f),
            Single(gA, "FireTruck", 1.0f, "서OO · 11.23\n사다리 파손", baseChance: 0.3f),
            Box(gA, 0.2f, 0.12f, 0.18f, null),
            Single(gA, "Slime_Blue", 1.3f, "문OO · 11.19\n색 바램", baseChance: 0f),
            Bag(gA),
            Single(gA, "Cottage_B", 1.0f, "배OO · 11.21\n굴뚝 분실", baseChance: 0.5f),
            Tool(gA, "WireCutters"),
        });

        // ---------------- 진열장 B: 완성된 테마 디오라마 ----------------
        var gB = G("진열장 B — 테마 디오라마 (완성품)", root.transform);
        Loose(gB, B, 0, new[]
        {
            Dio(gB, Desert, 0.42f, B.levelH[0], "desert", null, null),
            Dio(gB, City, 0.4f, B.levelH[0], "city", null, null),
            Single(gB, "Biplane_Yellow", 1.0f, null, baseChance: 1f, stand: 0.07f),
            Dio(gB, West, 0.42f, B.levelH[0], "west", null, null),
        });
        Loose(gB, B, 1, new[]
        {
            Dio(gB, Winter, 0.38f, B.levelH[1], "winter", null, null),
            Single(gB, "Church_White", 1.0f, null, baseChance: 0.7f),
            Dio(gB, Camp, 0.38f, B.levelH[1], "camp", null, null),
            Single(gB, "Cottage_A", 1.0f, null, baseChance: 0.4f),
            Single(gB, "Tree_Round", 1.0f, null, baseChance: 0f),
        });
        Loose(gB, B, 2, new[]
        {
            Single(gB, "Knight", 1.3f, null, baseChance: 1f),
            Dio(gB, Autumn, 0.38f, B.levelH[2], "autumn", null, null),
            Single(gB, "Wizard", 1.3f, null, baseChance: 0.6f),
            Single(gB, "Slime_Green", 1.3f, null, baseChance: 0f),
            Dio(gB, Soccer, 0.38f, B.levelH[2], "soccer", null, null),
            Single(gB, "Dragon_Green", 1.3f, null, baseChance: 1f),
        });
        Loose(gB, B, 3, new[]
        {
            Single(gB, "Sailboat_White", 1.0f, null, baseChance: 0.5f),
            Dio(gB, Pirate, 0.38f, B.levelH[3], "pirate", null, null),
            Single(gB, "Steamship", 1.0f, null, baseChance: 1f),
            Single(gB, "FishingBoat_Blue", 1.0f, null, baseChance: 0f),
            Single(gB, "Tree_Pine", 1.1f, null, baseChance: 0f),
        });

        // ---------------- 윗면: 큰 디오라마 ----------------
        var gT = G("진열장 윗면 — 대표 디오라마", root.transform);
        LooseTop(gT, A, new[]
        {
            Dio(gT, Space, 0.5f, 0.8f, "space", null, null),
            Single(gT, "Steamship", 1.6f, null, baseChance: 1f),
        });
        LooseTop(gT, B, new[]
        {
            Single(gT, "Cathedral_Gothic", 1.5f, null, baseChance: 1f),
            Dio(gT, Japan, 0.5f, 0.8f, "japan", null, null),
        });

        SetStatic(root);
        AssetDatabase.SaveAssets();
        MiniatureStreetBuilder.ReinitGpuResidentDrawer();
        Debug.Log("[Models] 진열장 채우기 완료 (A: 수리 의뢰품, B·윗면: 테마 디오라마 10종)");
        return root;
    }

    // ---------------- 고장 연출 (장면을 합치기 전에 자식 오브젝트를 건드림) ----------------
    /// 물체 자신의 바닥 가운데를 기준으로 기울이기 (피벗이 멀리 있어도 제자리에서 넘어짐)
    static void Tilt(Transform t, Vector3 euler)
    {
        if (!t) return;
        var rs = t.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        var pivot = new Vector3(b.center.x, b.min.y, b.center.z);
        var q = Quaternion.Euler(euler);
        t.position = pivot + q * (t.position - pivot);
        t.rotation = q * t.rotation;
    }

    static void Fall(Transform t, float angle) => Tilt(t, new Vector3(0, 0, angle));

    static Transform FindChildContains(GameObject root, string part, int nth = 0)
    {
        int i = 0;
        foreach (Transform c in root.transform)
            if (c.name.StartsWith(part)) { if (i == nth) return c; i++; }
        return null;
    }

    static void BreakWest(GameObject s)
    {
        var train = FindChildContains(s, "train");
        Tilt(train, new Vector3(0, 18, 24));
        Fall(FindChildContains(s, "water tank"), 80f);
        var w = FindChildContains(s, "freight wagon");
        if (w) w.gameObject.SetActive(false);
    }

    static void BreakWinter(GameObject s)
    {
        for (int i = 0; i < 4; i++) Fall(FindChildContains(s, "christmas tree", i), 85f);
        var h = FindChildContains(s, "wooden winter house", 1);
        Tilt(h, new Vector3(0, 0, -12));
        var sm = FindChildContains(s, "snowman");
        if (sm) sm.gameObject.SetActive(false);
    }

    static void BreakCamp(GameObject s)
    {
        Fall(FindChildContains(s, "camping tent red"), 90f);
        var b = FindChildContains(s, "camping tent blue");
        if (b) b.gameObject.SetActive(false);
        for (int i = 0; i < 3; i++) Fall(FindChildContains(s, "tree", i + 2), 80f);
    }

    static void BreakDesert(GameObject s)
    {
        var sph = FindChildContains(s, "sphinx");
        if (sph) sph.gameObject.SetActive(false);
        Tilt(FindChildContains(s, "pyramid", 1), new Vector3(12, 0, 10));
    }

    // ---------------- 디오라마 (나무 틀 + 합친 장면) ----------------
    static Transform Dio(Transform parent, Theme th, float size, float availH, string key, Action<GameObject> damage, string ticket)
    {
        bool broken = damage != null;
        var mesh = DioramaMesh(th, size, availH - 0.05f, key, damage, out float landTop, out Vector3 sz);
        var g = new GameObject("Diorama_" + th.label + (broken ? " (수리 의뢰)" : "")).transform;
        g.SetParent(parent, false);
        g.position = new Vector3(0, 0, -60);

        const float rail = 0.014f, board = 0.012f;
        float w = sz.x + 0.006f + rail * 2, d = sz.z + 0.006f + rail * 2;
        float railH = landTop + 0.008f;
        var frame = new GameObject("Frame");
        frame.transform.SetParent(g, false);
        frame.AddComponent<MeshFilter>().sharedMesh = FrameMesh(w, d, board, railH, rail, broken);
        frame.AddComponent<MeshRenderer>().sharedMaterial = lpMat;

        var scene = new GameObject("Scene");
        scene.transform.SetParent(g, false);
        scene.transform.localPosition = new Vector3(0, board, 0);
        scene.AddComponent<MeshFilter>().sharedMesh = mesh;
        scene.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(SceneMatPath);

        // 앞 테두리 이름판
        var plate = new GameObject("NamePlate");
        plate.transform.SetParent(g, false);
        plate.transform.localPosition = new Vector3(0, board + railH * 0.5f, -d * 0.5f - 0.0012f);
        Text(plate.transform, th.label, Vector3.zero, 0.0024f, broken ? new Color(1f, 0.8f, 0.6f) : new Color(1f, 0.92f, 0.7f));

        if (broken)
        {
            // 떨어져 나간 틀 조각
            var chunk = new GameObject("BrokenFrameChunk");
            chunk.transform.SetParent(g, false);
            chunk.transform.localPosition = new Vector3(w * 0.5f + 0.02f, 0, -d * 0.5f + 0.02f);
            chunk.transform.localRotation = Quaternion.Euler(0, 35, 0);
            chunk.AddComponent<MeshFilter>().sharedMesh = GetMesh("FrameChunk");
            chunk.AddComponent<MeshRenderer>().sharedMaterial = lpMat;
            if (ticket != null) Ticket(g, ticket, new Vector3(-w * 0.25f, board + railH + 0.002f, -d * 0.3f), true);
        }
        return g;
    }

    static Mesh DioramaMesh(Theme th, float size, float maxH, string key, Action<GameObject> damage, out float landTop, out Vector3 footprint)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(PL + th.prefab + ".prefab");
        var inst = (GameObject)Object.Instantiate(pf);
        inst.transform.position = Vector3.zero;
        damage?.Invoke(inst);

        var filters = new List<MeshFilter>();
        foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
        {
            var mr = mf.GetComponent<MeshRenderer>();
            if (!mf.sharedMesh || !mr || !mr.enabled || !mf.gameObject.activeInHierarchy) continue;
            string n = mf.name.ToLower();
            if (n.Contains("smoke") || n.Contains("fire")) continue; // 연기·불 제외
            filters.Add(mf);
        }
        var b = new Bounds();
        bool first = true;
        Bounds land = new Bounds();
        bool hasLand = false;
        foreach (var mf in filters)
        {
            var rb = mf.GetComponent<MeshRenderer>().bounds;
            if (first) { b = rb; first = false; } else b.Encapsulate(rb);
            string n = mf.name.ToLower();
            if (n.StartsWith("land") || n.Contains("island")) { if (!hasLand) { land = rb; hasLand = true; } else land.Encapsulate(rb); }
        }
        float s = size / Mathf.Max(b.size.x, b.size.z);
        if (b.size.y * s > maxH) s = maxH / b.size.y;
        var m = Matrix4x4.Scale(Vector3.one * s) * Matrix4x4.Translate(new Vector3(-b.center.x, -b.min.y, -b.center.z));
        var cis = new List<CombineInstance>();
        foreach (var mf in filters)
            for (int i = 0; i < mf.sharedMesh.subMeshCount; i++)
                cis.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = i, transform = m * mf.transform.localToWorldMatrix });
        Object.DestroyImmediate(inst);

        string path = $"{DioDir}/DIO_{key}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = !mesh;
        if (isNew) mesh = new Mesh();
        mesh.Clear();
        mesh.name = "DIO_" + key;
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.CombineMeshes(cis.ToArray(), true, true);
        mesh.RecalculateBounds();
        if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);

        landTop = hasLand ? Mathf.Clamp((land.max.y - b.min.y) * s, 0.01f, 0.06f) : 0.025f;
        footprint = new Vector3(b.size.x * s, b.size.y * s, b.size.z * s);
        return mesh;
    }

    static Mesh FrameMesh(float w, float d, float board, float railH, float rail, bool broken)
    {
        string key = $"Frame_{Mathf.RoundToInt(w * 1000)}x{Mathf.RoundToInt(d * 1000)}_{Mathf.RoundToInt(railH * 1000)}{(broken ? "_broken" : "")}";
        if (baseCache.TryGetValue(key, out var cached) && cached) return cached;
        var lp = new LP();
        lp.Col(WOODDARK);
        lp.Box(V(0, board * 0.5, 0), V(w, board, d), 0.002);
        lp.Col(WOOD);
        float y = board + railH * 0.5f;
        lp.Box(V(0, y, d * 0.5 - rail * 0.5), V(w, railH, rail), 0.002);                       // 뒤
        lp.Box(V(-w * 0.5 + rail * 0.5, y, 0), V(rail, railH, d - rail * 2), 0.002);           // 왼쪽
        if (!broken)
        {
            lp.Box(V(0, y, -d * 0.5 + rail * 0.5), V(w, railH, rail), 0.002);                  // 앞
            lp.Box(V(w * 0.5 - rail * 0.5, y, 0), V(rail, railH, d - rail * 2), 0.002);        // 오른쪽
        }
        else
        {
            // 오른쪽 앞 모서리가 깨져 나감
            lp.Box(V(-w * 0.1, y, -d * 0.5 + rail * 0.5), V(w * 0.8, railH, rail), 0.002);
            lp.Box(V(w * 0.5 - rail * 0.5, y + 0.002, d * 0.1), V(rail, railH, d * 0.7), 0.002);
        }
        lp.Col(GOLD);
        lp.Box(V(0, board + railH * 0.5, -d * 0.5 - 0.0004), V(Mathf.Min(0.16f, w * 0.5f), railH * 0.7, 0.0008), 0);
        var mesh = lp.Save($"{DioDir}/{key}.asset", key);
        baseCache[key] = mesh;
        return mesh;
    }

    // ---------------- 단일 모델·소품 ----------------
    static Transform Single(Transform parent, string key, float scale, string ticket, float baseChance, float stand = 0f)
    {
        bool withBase = rnd.NextDouble() < baseChance || stand > 0f;
        var g = new GameObject("Model_" + key + (ticket != null ? " (수리 의뢰)" : "")).transform;
        g.SetParent(parent, false);
        g.position = new Vector3(0, 0, -60);
        var model = Place(g, key, Vector3.zero, 0f, scale);
        var b = WB(model);
        float baseH = withBase ? 0.012f + (float)rnd.NextDouble() * 0.012f : 0f;
        model.transform.position += new Vector3(g.position.x - b.center.x, g.position.y + baseH + stand - b.min.y, g.position.z - b.center.z);
        if (withBase)
        {
            float bw = stand > 0f ? 0.13f : b.size.x + 0.02f + (float)rnd.NextDouble() * 0.03f;
            float bd = stand > 0f ? 0.09f : b.size.z + 0.02f + (float)rnd.NextDouble() * 0.02f;
            int col = rnd.NextDouble() < 0.5 ? BLACK : WOODDARK;
            var baseGo = new GameObject("Base");
            baseGo.transform.SetParent(g, false);
            baseGo.AddComponent<MeshFilter>().sharedMesh = BaseMesh(bw, bd, baseH, col);
            baseGo.AddComponent<MeshRenderer>().sharedMaterial = lpMat;
            if (stand > 0f)
            {
                var rod = new GameObject("Stand");
                rod.transform.SetParent(g, false);
                rod.transform.localPosition = new Vector3(0, baseH, 0);
                rod.AddComponent<MeshFilter>().sharedMesh = StandMesh(stand);
                rod.AddComponent<MeshRenderer>().sharedMaterial = lpMat;
            }
        }
        if (ticket != null) Ticket(g, ticket, new Vector3(0, 0, -b.size.z * 0.5f - 0.045f), false);
        return g;
    }

    /// 넘어진 피규어 (옆으로 누움)
    static Transform Lying(Transform parent, string key, float scale, string ticket)
    {
        var g = new GameObject("Model_" + key + " (넘어짐)").transform;
        g.SetParent(parent, false);
        g.position = new Vector3(0, 0, -60);
        var model = Place(g, key, Vector3.zero, 0f, scale, new Vector3(0, 70, 90));
        var b = WB(model);
        model.transform.position += new Vector3(g.position.x - b.center.x, g.position.y - b.min.y, g.position.z - b.center.z);
        if (ticket != null) Ticket(g, ticket, new Vector3(0, 0, -b.size.z * 0.5f - 0.035f), false);
        return g;
    }

    /// 떨어진 부품 (바퀴·날개·첨탑 조각 등)
    static Transform Loose1(Transform parent, string key, float scale, Vector3 euler)
    {
        var g = new GameObject("Loose_" + key).transform;
        g.SetParent(parent, false);
        g.position = new Vector3(0, 0, -60);
        var model = Place(g, key, Vector3.zero, 0f, scale, euler + new Vector3(0, (float)rnd.NextDouble() * 360f, 0));
        var b = WB(model);
        model.transform.position += new Vector3(g.position.x - b.center.x, g.position.y - b.min.y, g.position.z - b.center.z);
        return g;
    }

    /// 작은 부품 봉투
    static Transform Bag(Transform parent)
    {
        var g = new GameObject("PartsBag (부품 봉투)").transform;
        g.SetParent(parent, false);
        g.position = new Vector3(0, 0, -60);
        var m = Place(g, "PartsBag", Vector3.zero, 0f, 1f, new Vector3(0, 0, 0));
        m.transform.position = g.position;
        return g;
    }

    /// Factory Tools 공구 하나 (눕혀서)
    static Transform Tool(Transform parent, string name)
    {
        var g = new GameObject("Tool_" + name).transform;
        g.SetParent(parent, false);
        g.position = new Vector3(0, 0, -60);
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Factory Tools/Prefabs/" + name + ".prefab");
        if (!pf) return g;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, g);
        go.transform.localRotation = name == "Tape" ? Quaternion.identity : Quaternion.Euler(90, 0, 0);
        go.transform.localScale *= name == "Tape" ? 0.6f : 0.4f;
        var b = WB(go);
        go.transform.position += new Vector3(g.position.x - b.center.x, g.position.y - b.min.y, g.position.z - b.center.z);
        return g;
    }

    /// 수리 맡긴 상자 (골판지)
    static Transform Box(Transform parent, float w, float h, float d, string ticket)
    {
        var g = new GameObject("RepairBox (맡긴 상자)").transform;
        g.SetParent(parent, false);
        g.position = new Vector3(0, 0, -60);
        string key = $"Carton_{Mathf.RoundToInt(w * 100)}x{Mathf.RoundToInt(h * 100)}x{Mathf.RoundToInt(d * 100)}";
        if (!baseCache.TryGetValue(key, out var mesh) || !mesh)
        {
            var lp = new LP();
            lp.Col(WOOD);
            lp.Box(V(0, h * 0.5, 0), V(w, h, d), 0.004);
            lp.Col(BEIGE);
            lp.Box(V(0, h + 0.0008, 0), V(w * 0.16, 0.0016, d + 0.002), 0);
            mesh = lp.Save($"{MeshDir}/{key}.asset", key);
            baseCache[key] = mesh;
        }
        var go = new GameObject("Carton");
        go.transform.SetParent(g, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = lpMat;
        if (ticket != null) Ticket(g, ticket, new Vector3(0, h + 0.002f, -d * 0.15f), true);
        return g;
    }

    /// 수리 의뢰표 (손님·접수일·증상). onTop = 품목 위에 눕혀 놓기, 아니면 앞에 비스듬히 기대 놓기
    static void Ticket(Transform parent, string text, Vector3 localPos, bool onTop)
    {
        var g = new GameObject("RepairTicket (수리 의뢰표)").transform;
        g.SetParent(parent, false);
        g.localPosition = localPos;
        float yaw = (float)(rnd.NextDouble() * 30 - 15);
        g.localRotation = onTop ? Quaternion.Euler(-80f, yaw, 0f) : Quaternion.Euler(-(20f + (float)rnd.NextDouble() * 20f), yaw, 0f);
        var card = new GameObject("Card");
        card.transform.SetParent(g, false);
        card.transform.localPosition = new Vector3(0, 0.031f, 0);
        card.AddComponent<MeshFilter>().sharedMesh = GetMesh("TicketCard");
        card.AddComponent<MeshRenderer>().sharedMaterial = lpMat;
        Text(g, text, new Vector3(0, 0.031f, -0.0016f), 0.0029f, new Color(0.25f, 0.18f, 0.12f));
    }

    static void Text(Transform parent, string text, Vector3 pos, float size, Color color)
    {
        var go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var tm = go.AddComponent<TextMesh>();
        var font = Miniature.KoreanFont.Get();
        tm.text = text;
        tm.font = font;
        tm.fontSize = 64;
        tm.characterSize = size;
        tm.lineSpacing = 1.0f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
        var tmat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Text3D.mat");
        go.GetComponent<MeshRenderer>().sharedMaterial = tmat ? tmat : font.material;
        if (tmat) go.AddComponent<Text3DFix>();
    }

    // ---------------- 진열장 칸 정보 ----------------
    struct CaseInfo { public float x0, x1, zf, zb, zm; public float[] levelY, levelH; public float topY; }

    static CaseInfo Case(Transform c)
    {
        var info = new CaseInfo();
        info.x0 = RB(c.Find("Side_L")).max.x + 0.04f;
        info.x1 = RB(c.Find("Side_R")).min.x - 0.04f;
        info.zf = RB(c.Find("Glass")).max.z + 0.015f;
        info.zb = RB(c.Find("Back")).min.z - 0.01f;
        info.zm = (info.zf + info.zb) * 0.5f;
        string[] lv = { "Base", "Shelf_1", "Shelf_2", "Shelf_3", "Top" };
        info.levelY = new float[4];
        info.levelH = new float[4];
        for (int i = 0; i < 4; i++)
        {
            info.levelY[i] = RB(c.Find(lv[i])).max.y;
            info.levelH[i] = RB(c.Find(lv[i + 1])).min.y - info.levelY[i] - 0.02f;
        }
        info.topY = RB(c.Find("Top")).max.y;
        return info;
    }

    static void Loose(Transform parent, CaseInfo c, int level, Transform[] pieces)
        => LooseRow(pieces, c.x0, c.x1, c.levelY[level], c.zf, c.zb, c.levelH[level]);

    static void LooseTop(Transform parent, CaseInfo c, Transform[] pieces)
        => LooseRow(pieces, c.x0 + 0.15f, c.x1 - 0.15f, c.topY, c.zf - 0.03f, c.zb + 0.04f, 0.85f);

    /// 불규칙 배치: 방향·간격·앞뒤 위치를 조금씩 다르게, 그래도 칸 밖으로 나가거나 겹치지 않게
    static void LooseRow(Transform[] pieces, float x0, float x1, float y, float zf, float zb, float availH)
    {
        var list = new List<Transform>();
        foreach (var p in pieces) if (p) list.Add(p);
        var widths = new float[list.Count];
        float total = 0f;
        for (int i = 0; i < list.Count; i++)
        {
            var p = list[i];
            bool dio = p.name.StartsWith("Diorama_");
            float maxYaw = dio ? 7f : 15f;
            p.rotation = Quaternion.Euler(0, (float)(rnd.NextDouble() * 2 - 1) * maxYaw, 0);
            var b = WB(p.gameObject);
            // 깊이가 칸보다 크면 방향을 줄임
            if (b.size.z > zb - zf) { p.rotation = Quaternion.identity; b = WB(p.gameObject); }
            if (b.size.y > availH) Debug.LogWarning($"[Models] 높이 초과: {p.name} {b.size.y:F2} > {availH:F2}");
            widths[i] = b.size.x;
            total += widths[i];
        }
        float span = x1 - x0;
        float free = span - total;
        if (free < 0f) Debug.LogWarning($"[Models] 한 줄이 넘칩니다 (y={y:F2}, {free:F2}m)");
        // 간격: 제각각 (일부는 붙고 일부는 넓게)
        var gaps = new float[list.Count + 1];
        float gsum = 0f;
        for (int i = 0; i < gaps.Length; i++) { gaps[i] = 0.3f + (float)rnd.NextDouble() * 1.4f; gsum += gaps[i]; }
        float x = x0;
        for (int i = 0; i < list.Count; i++)
        {
            x += Mathf.Max(0.012f, free * gaps[i] / gsum);
            var p = list[i];
            var b = WB(p.gameObject);
            float cx = x + widths[i] * 0.5f;
            // 앞뒤: 칸 안에서 무작위 (작은 것일수록 많이 흔들림)
            float halfD = b.size.z * 0.5f;
            float zmin = zf + halfD, zmax = zb - halfD;
            float cz = zmin < zmax ? Mathf.Lerp(zmin, zmax, 0.25f + (float)rnd.NextDouble() * 0.5f) : (zf + zb) * 0.5f;
            p.position += new Vector3(cx - b.center.x, y - b.min.y, cz - b.center.z);
            x += widths[i];
        }
    }

    static readonly Dictionary<string, Mesh> baseCache = new Dictionary<string, Mesh>();

    static Mesh BaseMesh(float w, float d, float h, int col)
    {
        string key = $"Base_{Mathf.RoundToInt(w * 100)}x{Mathf.RoundToInt(d * 100)}_{col}";
        if (baseCache.TryGetValue(key, out var m) && m) return m;
        var lp = new LP();
        lp.Col(col);
        lp.Box(V(0, h * 0.5, 0), V(w, h, d), 0.004);
        lp.Col(col == BLACK ? DARKGREY : WOOD);
        lp.Box(V(0, h + 0.0008, 0), V(w - 0.012, 0.0016, d - 0.012), 0);
        m = lp.Save($"{MeshDir}/{key}.asset", key);
        baseCache[key] = m;
        return m;
    }

    static Mesh StandMesh(float hgt)
    {
        string key = $"Stand_{Mathf.RoundToInt(hgt * 1000)}";
        if (baseCache.TryGetValue(key, out var m) && m) return m;
        var lp = new LP();
        lp.Col(BLACK);
        lp.Cyl(V(0, 0, 0), 0.004, hgt, 6);
        lp.Frustum(V(0, hgt - 0.006, 0), 0.004, 0.009, 0.006, 6);
        m = lp.Save($"{MeshDir}/{key}.asset", key);
        baseCache[key] = m;
        return m;
    }

    // ==================================================================
    // 모델: 자동차 (앞 = +X, 길이 약 0.24)
    // ==================================================================
    static void Wheels(LP lp, double x, double z, double r, double w, bool skipOne = false)
    {
        int i = 0;
        foreach (var sx in new[] { -x, x })
        foreach (var sz in new[] { -z, z })
        {
            if (skipOne && i++ == 3) continue;
            lp.Col(BLACK); lp.CylZ(V(sx, r, sz), r, w, 10);
            lp.Col(CHROME); lp.CylZ(V(sx, r, sz), r * 0.48, w + 0.002, 8);
        }
    }

    static void Sedan(LP lp, int body, bool broken)
    {
        lp.Col(body);
        lp.LoftX(new[]
        {
            RYZ(-0.12, 0.02, 0.052, 0.088, 0.012), RYZ(-0.112, 0.014, 0.062, 0.1, 0.014),
            RYZ(-0.04, 0.012, 0.064, 0.102, 0.014), RYZ(0.06, 0.012, 0.06, 0.102, 0.014),
            RYZ(0.112, 0.016, 0.052, 0.098, 0.014), RYZ(0.122, 0.024, 0.044, 0.088, 0.012),
        });
        lp.Col(GLASS);
        lp.Loft(new[] { RXZ(0.062, 0.13, 0.09, 0.01, -0.015), RXZ(0.098, 0.082, 0.078, 0.012, -0.022) });
        lp.Col(body);
        lp.Loft(new[] { RXZ(0.098, 0.088, 0.082, 0.012, -0.022), RXZ(0.104, 0.078, 0.074, 0.012, -0.022) });
        lp.Col(body); // 창틀 기둥
        lp.Box(V(0.012, 0.08, 0), V(0.006, 0.036, 0.092), 0);
        lp.Col(CHROME);
        lp.Box(V(0.123, 0.027, 0), V(0.008, 0.012, 0.094), 0.002);
        lp.Box(V(-0.121, 0.027, 0), V(0.008, 0.012, 0.094), 0.002);
        lp.Col(WARM);
        lp.Box(V(0.122, 0.045, 0.032), V(0.004, 0.01, 0.018), 0);
        lp.Box(V(0.122, 0.045, -0.032), V(0.004, 0.01, 0.018), 0);
        lp.Col(RED);
        lp.Box(V(-0.12, 0.046, 0.033), V(0.004, 0.008, 0.016), 0);
        lp.Box(V(-0.12, 0.046, -0.033), V(0.004, 0.008, 0.016), 0);
        Wheels(lp, 0.075, 0.047, 0.023, 0.02, broken);
    }

    static void Bus(LP lp, int col)
    {
        lp.Col(col);
        lp.Box(V(0, 0.062, 0), V(0.3, 0.082, 0.1), 0.01);
        lp.Col(GLASSDARK);
        lp.Box(V(0.004, 0.078, 0), V(0.272, 0.026, 0.103), 0.003);
        lp.Box(V(0.149, 0.07, 0), V(0.006, 0.04, 0.084), 0.002);
        lp.Col(WHITE);
        lp.Box(V(0, 0.105, 0), V(0.28, 0.008, 0.09), 0.003);
        lp.Box(V(0, 0.045, 0), V(0.302, 0.008, 0.102), 0);
        lp.Col(GLASSDARK);
        lp.Box(V(0.115, 0.058, -0.0505), V(0.026, 0.054, 0.003), 0);
        lp.Col(WARM);
        lp.Box(V(0.151, 0.035, 0.035), V(0.004, 0.01, 0.016), 0);
        lp.Box(V(0.151, 0.035, -0.035), V(0.004, 0.01, 0.016), 0);
        Wheels(lp, 0.095, 0.045, 0.021, 0.02);
    }

    static void FireTruck(LP lp)
    {
        lp.Col(RED);
        lp.Box(V(0.09, 0.055, 0), V(0.08, 0.08, 0.1), 0.01);
        lp.Box(V(-0.035, 0.05, 0), V(0.17, 0.068, 0.1), 0.006);
        lp.Col(GLASSDARK);
        lp.Box(V(0.131, 0.072, 0), V(0.004, 0.028, 0.086), 0);
        lp.Box(V(0.095, 0.074, 0), V(0.05, 0.024, 0.102), 0);
        lp.Col(YELLOW);
        lp.Box(V(0.02, 0.032, 0), V(0.25, 0.007, 0.103), 0);
        lp.Col(BLUE);
        lp.Box(V(0.09, 0.1, 0.018), V(0.018, 0.009, 0.025), 0.002);
        lp.Col(RED);
        lp.Box(V(0.09, 0.1, -0.018), V(0.018, 0.009, 0.025), 0.002);
        lp.Col(CHROME);
        lp.Box(V(-0.03, 0.094, 0.022), V(0.2, 0.006, 0.006), 0);
        lp.Box(V(-0.03, 0.094, -0.022), V(0.2, 0.006, 0.006), 0);
        for (int i = 0; i < 9; i++) lp.Box(V(-0.12 + i * 0.022, 0.094, 0), V(0.004, 0.004, 0.044), 0);
        lp.Col(DARKGREY);
        lp.CylZ(V(-0.06, 0.05, -0.051), 0.018, 0.006, 10);
        Wheels(lp, 0.08, 0.047, 0.022, 0.022);
    }

    static void RaceCar(LP lp, int col, int stripe)
    {
        lp.Col(col);
        lp.LoftX(new[]
        {
            RYZ(-0.12, 0.014, 0.045, 0.08, 0.01), RYZ(-0.06, 0.012, 0.05, 0.094, 0.012),
            RYZ(0.04, 0.012, 0.036, 0.086, 0.01), RYZ(0.12, 0.012, 0.02, 0.05, 0.006), RYZ(0.135, 0.014, 0.016, 0.03, 0.004),
        });
        lp.Col(stripe);
        lp.Box(V(0.0, 0.046, 0), V(0.22, 0.003, 0.014), 0);
        lp.Col(BLACK);
        lp.Box(V(-0.025, 0.054, 0), V(0.05, 0.016, 0.042), 0.004);
        lp.Col(YELLOW);
        lp.Sphere(V(-0.03, 0.066, 0), 0.015, 0.015, 0.015, 8, 5);
        lp.Col(BLACK);
        lp.Box(V(-0.115, 0.075, 0), V(0.03, 0.004, 0.11), 0.001);
        lp.Box(V(-0.112, 0.058, 0.03), V(0.006, 0.03, 0.004), 0);
        lp.Box(V(-0.112, 0.058, -0.03), V(0.006, 0.03, 0.004), 0);
        lp.Box(V(0.128, 0.012, 0), V(0.02, 0.004, 0.11), 0.001);
        lp.Col(WHITE);
        lp.CylZ(V(0.0, 0.03, -0.047), 0.014, 0.002, 10);
        Wheels(lp, 0.08, 0.056, 0.024, 0.03);
    }

    // ==================================================================
    // 모델: 비행기 (앞 = +X, 원점 = 동체 아래)
    // ==================================================================
    static void PropPlane(LP lp, int col, int trim, bool broken = false)
    {
        double cy = 0.03;
        lp.Col(col);
        lp.LoftX(new[]
        {
            ROct(0.13, cy, 0.014, 0.014), ROct(0.11, cy, 0.022, 0.02), ROct(0.02, cy + 0.002, 0.025, 0.022),
            ROct(-0.08, cy + 0.006, 0.016, 0.014), ROct(-0.13, cy + 0.012, 0.006, 0.005),
        });
        lp.Col(col);
        if (!broken)
            lp.LoftZ(new[] { RXY(-0.16, 0.035, cy - 0.01, 0.04, 0.005), RXY(0, 0.035, cy - 0.01, 0.062, 0.007), RXY(0.16, 0.035, cy - 0.01, 0.04, 0.005) });
        else
            lp.LoftZ(new[] { RXY(-0.16, 0.035, cy - 0.01, 0.04, 0.005), RXY(0, 0.035, cy - 0.01, 0.062, 0.007), RXY(0.03, 0.035, cy - 0.01, 0.058, 0.007) });
        lp.Col(trim);
        if (!broken) lp.Box(V(0.035, cy - 0.01, 0.155), V(0.042, 0.0055, 0.012), 0);
        lp.Box(V(0.035, cy - 0.01, -0.155), V(0.042, 0.0055, 0.012), 0);
        lp.Col(trim);
        lp.PolyZ(new[] { P2(-0.135, cy + 0.008), P2(-0.095, cy + 0.008), P2(-0.118, cy + 0.058), P2(-0.135, cy + 0.058) }, -0.0025, 0.0025);
        lp.Col(col);
        lp.PolyY(new[] { P2(-0.135, -0.055), P2(-0.105, -0.055), P2(-0.1, 0.055), P2(-0.135, 0.055) }, cy + 0.008, cy + 0.012);
        lp.Col(GLASS);
        lp.Sphere(V(0.035, cy + 0.02, 0), 0.032, 0.018, 0.02, 8, 4);
        lp.Col(CHROME);
        lp.ConeX(V(0.13, cy, 0), 0.012, 0.022, 8);
        lp.Col(DARKGREY);
        lp.Box(V(0.136, cy, 0), V(0.004, 0.1, 0.012), 0);
        lp.Box(V(0.136, cy, 0), V(0.004, 0.012, 0.1), 0);
        lp.Col(DARKGREY);
        lp.Box(V(0.06, cy - 0.03, 0.03), V(0.005, 0.03, 0.005), 0);
        lp.Box(V(0.06, cy - 0.03, -0.03), V(0.005, 0.03, 0.005), 0);
        lp.Col(BLACK);
        lp.CylZ(V(0.06, 0.0, 0.032), 0.009, 0.007, 8);
        lp.CylZ(V(0.06, 0.0, -0.032), 0.009, 0.007, 8);
    }

    static void WingFallen(LP lp)
    {
        lp.Col(ORANGE);
        lp.LoftZ(new[] { RXY(0.0, 0.0, 0.004, 0.058, 0.007), RXY(0.13, 0.0, 0.004, 0.04, 0.005) });
        lp.Col(WHITE);
        lp.Box(V(0.0, 0.004, 0.125), V(0.042, 0.0055, 0.012), 0);
    }

    static void PartsBag(LP lp)
    {
        lp.Col(LIGHTBLUE);
        lp.Box(V(0, 0.006, 0), V(0.07, 0.012, 0.05), 0.004);
        lp.Col(RED);
        lp.Box(V(0, 0.012, -0.018), V(0.068, 0.002, 0.004), 0);
        lp.Col(CHROME);
        lp.Cyl(V(-0.015, 0.012, 0.004), 0.004, 0.003, 6);
        lp.Cyl(V(0.008, 0.012, 0.01), 0.004, 0.003, 6);
        lp.Col(BLACK);
        lp.Cyl(V(0.02, 0.012, -0.004), 0.006, 0.003, 8);
    }

    static void Airliner(LP lp)
    {
        double cy = 0.03;
        lp.Col(WHITE);
        lp.LoftX(new[]
        {
            ROct(0.175, cy - 0.004, 0.004, 0.004), ROct(0.16, cy - 0.002, 0.016, 0.016), ROct(0.13, cy, 0.024, 0.023),
            ROct(-0.12, cy, 0.024, 0.023), ROct(-0.16, cy + 0.008, 0.013, 0.012), ROct(-0.178, cy + 0.014, 0.004, 0.004),
        });
        lp.Col(BLUE);
        lp.Box(V(0, cy - 0.006, 0), V(0.29, 0.007, 0.0475), 0);
        lp.Col(GLASSDARK);
        lp.Box(V(0, cy + 0.008, 0), V(0.24, 0.004, 0.0478), 0);
        lp.Box(V(0.158, cy + 0.006, 0), V(0.012, 0.006, 0.026), 0);
        lp.Col(GREY);
        lp.PolyY(new[] { P2(0.035, 0.0), P2(-0.035, 0.0), P2(-0.085, 0.19), P2(-0.06, 0.19) }, cy - 0.013, cy - 0.008);
        lp.PolyY(new[] { P2(0.035, 0.0), P2(-0.035, 0.0), P2(-0.085, -0.19), P2(-0.06, -0.19) }, cy - 0.013, cy - 0.008);
        lp.Col(DARKGREY);
        lp.CylX(V(-0.005, cy - 0.025, 0.075), 0.01, 0.045, 10);
        lp.CylX(V(-0.005, cy - 0.025, -0.075), 0.01, 0.045, 10);
        lp.Col(BLUE);
        lp.PolyZ(new[] { P2(-0.13, cy + 0.02), P2(-0.165, cy + 0.02), P2(-0.19, cy + 0.085), P2(-0.17, cy + 0.085) }, -0.0025, 0.0025);
        lp.Col(GREY);
        lp.PolyY(new[] { P2(-0.14, 0.0), P2(-0.17, 0.0), P2(-0.185, 0.065), P2(-0.17, 0.065) }, cy + 0.01, cy + 0.014);
        lp.PolyY(new[] { P2(-0.14, 0.0), P2(-0.17, 0.0), P2(-0.185, -0.065), P2(-0.17, -0.065) }, cy + 0.01, cy + 0.014);
    }

    static void Biplane(LP lp, int col, int trim)
    {
        double cy = 0.035;
        lp.Col(col);
        lp.LoftX(new[] { ROct(0.11, cy, 0.016, 0.016), ROct(0.08, cy, 0.022, 0.02), ROct(-0.04, cy + 0.004, 0.018, 0.016), ROct(-0.11, cy + 0.012, 0.005, 0.004) });
        lp.Col(trim);
        lp.Box(V(0.04, cy + 0.045, 0), V(0.05, 0.006, 0.3), 0.002);
        lp.Box(V(0.045, cy - 0.016, 0), V(0.05, 0.006, 0.28), 0.002);
        lp.Col(WOODDARK);
        foreach (var z in new[] { -0.1, 0.1 })
        {
            lp.Box(V(0.055, cy + 0.015, z), V(0.004, 0.06, 0.004), 0);
            lp.Box(V(0.03, cy + 0.015, z), V(0.004, 0.06, 0.004), 0);
        }
        lp.Col(trim);
        lp.PolyZ(new[] { P2(-0.115, cy + 0.008), P2(-0.085, cy + 0.008), P2(-0.1, cy + 0.05), P2(-0.115, cy + 0.05) }, -0.0025, 0.0025);
        lp.Col(col);
        lp.PolyY(new[] { P2(-0.115, -0.045), P2(-0.09, -0.045), P2(-0.085, 0.045), P2(-0.115, 0.045) }, cy + 0.008, cy + 0.012);
        lp.Col(BLACK);
        lp.Box(V(0.0, cy + 0.02, 0), V(0.03, 0.01, 0.026), 0.002);
        lp.Col(BROWN);
        lp.Sphere(V(0.0, cy + 0.03, 0), 0.01, 0.01, 0.01, 8, 4);
        lp.Col(CHROME);
        lp.ConeX(V(0.11, cy, 0), 0.012, 0.018, 8);
        lp.Col(WOODDARK);
        lp.Box(V(0.115, cy, 0), V(0.004, 0.09, 0.01), 0);
        lp.Col(DARKGREY);
        lp.Box(V(0.06, cy - 0.032, 0.028), V(0.004, 0.03, 0.004), 0);
        lp.Box(V(0.06, cy - 0.032, -0.028), V(0.004, 0.03, 0.004), 0);
        lp.Col(BLACK);
        lp.CylZ(V(0.06, 0.0, 0.03), 0.012, 0.006, 10);
        lp.CylZ(V(0.06, 0.0, -0.03), 0.012, 0.006, 10);
    }

    // ==================================================================
    // 모델: 배 (앞 = +X)
    // ==================================================================
    static Vector3[] HullRing(double x, double deck, double keel, double w)
    {
        return new[]
        {
            V(x, deck, -w), V(x, deck, w), V(x, (deck + keel) * 0.5 + 0.004, w * 0.82), V(x, keel, 0.0), V(x, (deck + keel) * 0.5 + 0.004, -w * 0.82),
        };
    }

    static void Hull(LP lp, double len, double w, double deck, double keel)
    {
        double h = len / 2;
        lp.Loft(new[]
        {
            HullRing(-h, deck, keel + 0.012, w * 0.75), HullRing(-h * 0.7, deck, keel, w),
            HullRing(h * 0.3, deck, keel, w), HullRing(h * 0.8, deck + 0.004, keel + 0.01, w * 0.5), HullRing(h, deck + 0.008, deck - 0.006, w * 0.04),
        });
    }

    static void Sailboat(LP lp, int hull, bool broken)
    {
        lp.Col(hull);
        Hull(lp, 0.24, 0.042, 0.04, 0.008);
        lp.Col(WOOD);
        lp.PolyY(new[] { P2(-0.115, -0.028), P2(0.06, -0.03), P2(0.1, -0.01), P2(0.1, 0.01), P2(0.06, 0.03), P2(-0.115, 0.028) }, 0.04, 0.043);
        lp.Col(WOODDARK);
        lp.PolyZ(new[] { P2(-0.03, 0.01), P2(0.03, 0.01), P2(0.01, -0.03), P2(-0.02, -0.03) }, -0.003, 0.003);
        lp.Col(WHITE);
        lp.Box(V(-0.06, 0.052, 0), V(0.04, 0.018, 0.036), 0.003);
        if (!broken)
        {
            lp.Col(WOODDARK);
            lp.Cyl(V(0.0, 0.043, 0), 0.0035, 0.21, 6);
            lp.Box(V(-0.04, 0.06, 0), V(0.085, 0.005, 0.005), 0);
            lp.Col(SAIL);
            lp.PolyZ(new[] { P2(-0.004, 0.064), P2(-0.004, 0.245), P2(-0.082, 0.064) }, -0.0012, 0.0012);
            lp.PolyZ(new[] { P2(0.006, 0.07), P2(0.006, 0.23), P2(0.1, 0.05) }, -0.0012, 0.0012);
            lp.Col(RED);
            lp.PolyZ(new[] { P2(0.0, 0.25), P2(0.0, 0.262), P2(-0.022, 0.256) }, -0.001, 0.001);
        }
        else
        {
            lp.Col(WOODDARK);
            lp.Cyl(V(0.0, 0.043, 0), 0.0035, 0.07, 6);
            lp.Push(V(0.0, 0.05, 0.012), V(78, 0, -12), Vector3.one);
            lp.Cyl(V(0, 0, 0), 0.0035, 0.13, 6);
            lp.Pop();
            lp.Col(SAIL);
            lp.PolyZ(new[] { P2(-0.004, 0.064), P2(-0.004, 0.108), P2(-0.05, 0.07), P2(-0.07, 0.064) }, -0.0012, 0.0012);
        }
    }

    static void Steamship(LP lp)
    {
        lp.Col(RED);
        Hull(lp, 0.3, 0.04, 0.022, 0.0);
        lp.Col(BLACK);
        lp.Loft(new[] { HullRing(-0.15, 0.045, 0.02, 0.031), HullRing(-0.105, 0.045, 0.018, 0.041), HullRing(0.045, 0.045, 0.018, 0.041), HullRing(0.12, 0.05, 0.024, 0.021), HullRing(0.15, 0.055, 0.04, 0.003) });
        lp.Col(WOOD);
        lp.PolyY(new[] { P2(-0.14, -0.027), P2(0.04, -0.038), P2(0.12, -0.016), P2(0.14, 0.0), P2(0.12, 0.016), P2(0.04, 0.038), P2(-0.14, 0.027) }, 0.045, 0.047);
        lp.Col(WHITE);
        lp.Box(V(-0.015, 0.057, 0), V(0.17, 0.022, 0.058), 0.003);
        lp.Box(V(-0.01, 0.077, 0), V(0.12, 0.018, 0.046), 0.003);
        lp.Box(V(0.045, 0.095, 0), V(0.04, 0.018, 0.04), 0.003);
        lp.Col(GLASSDARK);
        lp.Box(V(-0.015, 0.06, 0), V(0.16, 0.006, 0.0585), 0);
        lp.Box(V(-0.01, 0.079, 0), V(0.11, 0.005, 0.0465), 0);
        lp.Box(V(0.066, 0.098, 0), V(0.002, 0.006, 0.032), 0);
        foreach (var x in new[] { -0.015, -0.06 })
        {
            lp.Col(RED); lp.Cyl(V(x, 0.086, 0), 0.013, 0.05, 8);
            lp.Col(BLACK); lp.Cyl(V(x, 0.136, 0), 0.0135, 0.01, 8);
        }
        lp.Col(ORANGE);
        foreach (var x in new[] { -0.07, -0.035, 0.0 })
        {
            lp.Box(V(x, 0.07, 0.027), V(0.022, 0.007, 0.009), 0.002);
            lp.Box(V(x, 0.07, -0.027), V(0.022, 0.007, 0.009), 0.002);
        }
        lp.Col(WOODDARK);
        lp.Cyl(V(0.1, 0.047, 0), 0.002, 0.07, 6);
        lp.Cyl(V(-0.12, 0.047, 0), 0.002, 0.055, 6);
    }

    static void FishingBoat(LP lp, int hull)
    {
        lp.Col(hull);
        Hull(lp, 0.2, 0.042, 0.042, 0.006);
        lp.Col(WHITE);
        lp.Loft(new[] { HullRing(-0.1, 0.047, 0.04, 0.032), HullRing(-0.07, 0.047, 0.038, 0.043), HullRing(0.06, 0.047, 0.038, 0.043), HullRing(0.1, 0.052, 0.046, 0.003) });
        lp.Col(WOOD);
        lp.PolyY(new[] { P2(-0.095, -0.03), P2(0.05, -0.036), P2(0.085, 0.0), P2(0.05, 0.036), P2(-0.095, 0.03) }, 0.047, 0.049);
        lp.Col(WHITE);
        lp.Box(V(0.02, 0.07, 0), V(0.055, 0.045, 0.05), 0.004);
        lp.Col(RED);
        lp.Box(V(0.02, 0.096, 0), V(0.064, 0.007, 0.058), 0.002);
        lp.Col(GLASSDARK);
        lp.Box(V(0.048, 0.078, 0), V(0.002, 0.014, 0.04), 0);
        lp.Box(V(0.02, 0.078, -0.0255), V(0.04, 0.014, 0.002), 0);
        lp.Col(WOODDARK);
        lp.Cyl(V(-0.04, 0.049, 0), 0.003, 0.12, 6);
        lp.Push(V(-0.04, 0.12, 0), V(0, 0, 60), Vector3.one);
        lp.Cyl(V(0, 0, 0), 0.0022, 0.075, 6);
        lp.Pop();
        lp.Col(DARKGREEN);
        lp.Box(V(-0.07, 0.056, 0.0), V(0.035, 0.014, 0.04), 0.004);
        lp.Col(ORANGE);
        lp.Sphere(V(-0.06, 0.05, 0.045), 0.008, 0.008, 0.008, 8, 4);
        lp.Sphere(V(0.0, 0.05, 0.045), 0.008, 0.008, 0.008, 8, 4);
    }

    // ==================================================================
    // 모델: 성당·교회·집 (정면 = -Z)
    // ==================================================================
    static void Gable(LP lp, double x0, double x1, double y, double h, double z0, double z1)
    {
        // Z 방향으로 긴 박공 지붕 (x0~x1 폭)
        double xm = (x0 + x1) / 2;
        lp.Loft(new[]
        {
            new[] { V(x0, y, z0), V(x1, y, z0), V(xm, y + h, z0) },
            new[] { V(x0, y, z1), V(x1, y, z1), V(xm, y + h, z1) },
        });
    }

    static Vector2[] Arch(double w, double h, double peak)
    {
        double a = w / 2;
        return new[] { P2(-a, 0), P2(a, 0), P2(a, h), P2(a * 0.6, h + peak * 0.6), P2(0, h + peak), P2(-a * 0.6, h + peak * 0.6), P2(-a, h) };
    }

    static Vector2[] Shift(Vector2[] p, double dx, double dy)
    {
        var r = new Vector2[p.Length];
        for (int i = 0; i < p.Length; i++) r[i] = p[i] + new Vector2((float)dx, (float)dy);
        return r;
    }

    static void Cathedral(LP lp, bool broken)
    {
        // 신랑(가운데 긴 몸체)
        lp.Col(STONE);
        lp.Box(V(0, 0.08, 0.02), V(0.12, 0.16, 0.28), 0.002);
        lp.Col(SLATE);
        Gable(lp, -0.066, 0.066, 0.16, 0.07, -0.12, 0.16);
        // 측랑 + 외쪽 지붕
        foreach (var s in new[] { -1, 1 })
        {
            lp.Col(STONE);
            lp.Box(V(s * 0.082, 0.05, 0.03), V(0.044, 0.1, 0.24), 0.002);
            lp.Col(SLATE);
            lp.Loft(new[]
            {
                new[] { V(s * 0.06, 0.13, -0.092), V(s * 0.108, 0.098, -0.092), V(s * 0.06, 0.098, -0.092) },
                new[] { V(s * 0.06, 0.13, 0.152), V(s * 0.108, 0.098, 0.152), V(s * 0.06, 0.098, 0.152) },
            });
            // 버팀벽 + 플라잉 버트레스
            foreach (var z in new[] { -0.06, 0.0, 0.06, 0.12 })
            {
                lp.Col(STONEDARK);
                lp.Frustum4(V(s * 0.112, 0, z), 0.014, 0.02, 0.008, 0.012, 0.125);
                lp.Push(V(s * 0.09, 0.135, z), V(0, 0, s * 52), Vector3.one);
                lp.Box(V(0, 0, 0), V(0.006, 0.055, 0.008), 0);
                lp.Pop();
                lp.Col(SLATE);
                lp.Pyramid(V(s * 0.112, 0.125, z), 0.008, 0.012, 0.025);
            }
            // 측랑 창 (뾰족 아치)
            lp.Col(STAINBLUE);
            foreach (var z in new[] { -0.03, 0.03, 0.09 })
                lp.PolyXArch(s * 0.1045, s * 0.1055, z, 0.03, Arch(0.018, 0.035, 0.012));
            // 고측창
            foreach (var z in new[] { -0.06, 0.0, 0.06, 0.12 })
                lp.PolyXArch(s * 0.0605, s * 0.0615, z, 0.105, Arch(0.014, 0.028, 0.01));
        }
        // 후진(둥근 끝) + 원뿔 지붕
        lp.Col(STONE);
        lp.Frustum(V(0, 0, 0.16), 0.062, 0.062, 0.14, 8);
        lp.Col(SLATE);
        lp.Cone(V(0, 0.14, 0.16), 0.066, 0.07, 8);
        // 교차부 첨탑
        lp.Col(SLATE);
        lp.Frustum(V(0, 0.2, 0.08), 0.022, 0.022, 0.03, 8);
        lp.Cone(V(0, 0.23, 0.08), 0.024, 0.11, 8);
        // 정면 쌍탑
        foreach (var s in new[] { -1, 1 })
        {
            lp.Col(STONE);
            lp.Box(V(s * 0.07, 0.16, -0.135), V(0.056, 0.32, 0.056), 0.002);
            lp.Col(STONEDARK);
            lp.Box(V(s * 0.07, 0.205, -0.135), V(0.06, 0.008, 0.06), 0);
            lp.Box(V(s * 0.07, 0.315, -0.135), V(0.062, 0.01, 0.062), 0);
            lp.Col(GLASSDARK);
            lp.PolyZArch(-0.1641, -0.1631, s * 0.07, 0.23, Arch(0.02, 0.045, 0.014));
            lp.PolyZArch(-0.1641, -0.1631, s * 0.07, 0.13, Arch(0.014, 0.035, 0.01));
            bool skip = broken && s > 0;
            if (!skip)
            {
                lp.Col(SLATE);
                lp.Cone(V(s * 0.07, 0.32, -0.135), 0.032, 0.17, 8);
                lp.Col(GOLD);
                lp.Box(V(s * 0.07, 0.5, -0.135), V(0.003, 0.02, 0.003), 0);
                lp.Box(V(s * 0.07, 0.505, -0.135), V(0.012, 0.003, 0.003), 0);
            }
            foreach (var cx in new[] { -0.024, 0.024 })
            foreach (var cz in new[] { -0.024, 0.024 })
            {
                lp.Col(SLATE);
                lp.Cone(V(s * 0.07 + cx, 0.32, -0.135 + cz), 0.006, 0.035, 6);
            }
            lp.Col(WOODDARK);
            lp.PolyZArch(-0.1641, -0.1631, s * 0.07, 0.0, Arch(0.018, 0.035, 0.012));
        }
        // 정면 가운데 벽 + 박공
        lp.Col(STONE);
        lp.Box(V(0, 0.11, -0.135), V(0.09, 0.22, 0.05), 0.002);
        lp.Loft(new[]
        {
            new[] { V(-0.045, 0.22, -0.16), V(0.045, 0.22, -0.16), V(0, 0.28, -0.16) },
            new[] { V(-0.045, 0.22, -0.11), V(0.045, 0.22, -0.11), V(0, 0.28, -0.11) },
        });
        // 장미창
        lp.Col(STONEDARK);
        lp.CylZ(V(0, 0.165, -0.161), 0.033, 0.002, 12);
        lp.Col(STAINBLUE);
        lp.CylZ(V(0, 0.165, -0.1625), 0.028, 0.002, 12);
        lp.Col(STAINRED);
        lp.CylZ(V(0, 0.165, -0.1635), 0.012, 0.002, 8);
        lp.Col(GOLD);
        lp.CylZ(V(0, 0.165, -0.1642), 0.004, 0.002, 6);
        // 정문 (뾰족 아치)
        lp.Col(STONEDARK);
        lp.PolyZArch(-0.1612, -0.1602, 0, 0.0, Arch(0.05, 0.065, 0.03));
        lp.Col(WOODDARK);
        lp.PolyZArch(-0.1625, -0.1615, 0, 0.0, Arch(0.036, 0.058, 0.022));
        lp.Col(GOLD);
        lp.Box(V(0, 0.29, -0.135), V(0.003, 0.02, 0.003), 0);
    }

    static void SpireFallen(LP lp)
    {
        lp.Push(V(0, 0.02, 0), V(0, 0, 90), Vector3.one);
        lp.Col(SLATE);
        lp.Cone(V(0, 0, 0), 0.024, 0.13, 8);
        lp.Col(STONEDARK);
        lp.Frustum(V(0, -0.012, 0), 0.026, 0.024, 0.012, 8);
        lp.Pop();
        lp.Col(STONE);
        lp.Box(V(-0.04, 0.006, 0.02), V(0.014, 0.012, 0.01), 0.002);
        lp.Box(V(-0.025, 0.005, -0.022), V(0.01, 0.01, 0.012), 0.002);
    }

    static void Church(LP lp, int wall, int roof, bool broken)
    {
        lp.Col(wall);
        lp.Box(V(0, 0.04, 0.02), V(0.09, 0.08, 0.15), 0.003);
        lp.Col(roof);
        Gable(lp, -0.054, 0.054, 0.08, 0.05, -0.062, 0.102);
        lp.Col(wall);
        lp.Box(V(0, 0.07, -0.075), V(0.05, 0.14, 0.05), 0.003);
        lp.Col(roof);
        lp.Box(V(0, 0.142, -0.075), V(0.056, 0.006, 0.056), 0);
        if (!broken)
        {
            lp.Pyramid(V(0, 0.145, -0.075), 0.03, 0.03, 0.08);
            lp.Col(GOLD);
            lp.Box(V(0, 0.238, -0.075), V(0.003, 0.022, 0.003), 0);
            lp.Box(V(0, 0.242, -0.075), V(0.013, 0.003, 0.003), 0);
        }
        lp.Col(GLASSDARK);
        lp.PolyZArch(-0.1011, -0.1001, 0, 0.09, Arch(0.016, 0.022, 0.01));
        lp.Col(WOODDARK);
        lp.PolyZArch(-0.1011, -0.1001, 0, 0.0, Arch(0.022, 0.036, 0.012));
        lp.Col(STAINBLUE);
        foreach (var s in new[] { -1, 1 })
        foreach (var z in new[] { -0.02, 0.03, 0.075 })
            lp.PolyXArch(s * 0.0451, s * 0.0461, z, 0.025, Arch(0.016, 0.03, 0.01));
    }

    static void Cottage(LP lp, int wall, int roof)
    {
        lp.Col(wall);
        lp.Box(V(0, 0.045, 0), V(0.14, 0.09, 0.1), 0.004);
        lp.Col(roof);
        lp.Loft(new[]
        {
            new[] { V(-0.078, 0.086, -0.062), V(-0.078, 0.086, 0.062), V(-0.078, 0.145, 0) },
            new[] { V(0.078, 0.086, -0.062), V(0.078, 0.086, 0.062), V(0.078, 0.145, 0) },
        });
        lp.Col(TERRACOTTA);
        lp.Box(V(0.04, 0.13, 0.02), V(0.018, 0.05, 0.018), 0.002);
        lp.Col(WOODDARK);
        lp.Box(V(0.03, 0.026, -0.0505), V(0.024, 0.048, 0.003), 0.001);
        lp.Col(WARM);
        lp.Box(V(-0.03, 0.05, -0.0505), V(0.03, 0.025, 0.003), 0);
        lp.Box(V(0.0705, 0.05, 0.0), V(0.003, 0.025, 0.03), 0);
        lp.Col(WHITE);
        lp.Box(V(-0.03, 0.05, -0.0515), V(0.032, 0.003, 0.003), 0);
        lp.Col(WOOD);
        lp.Box(V(-0.03, 0.034, -0.056), V(0.034, 0.006, 0.01), 0.001);
        lp.Col(PINK);
        lp.Sphere(V(-0.04, 0.04, -0.056), 0.006, 0.006, 0.006, 6, 3);
        lp.Col(YELLOW);
        lp.Sphere(V(-0.022, 0.04, -0.056), 0.006, 0.006, 0.006, 6, 3);
    }

    static void TreePine(LP lp)
    {
        lp.Col(WOODDARK);
        lp.Cyl(V(0, 0, 0), 0.008, 0.03, 6);
        lp.Col(DARKGREEN);
        lp.Cone(V(0, 0.025, 0), 0.045, 0.06, 7);
        lp.Col(LEAF);
        lp.Cone(V(0, 0.055, 0), 0.036, 0.055, 7);
        lp.Col(DARKGREEN);
        lp.Cone(V(0, 0.085, 0), 0.026, 0.05, 7);
    }

    static void TreeRound(LP lp)
    {
        lp.Col(WOODDARK);
        lp.Cyl(V(0, 0, 0), 0.008, 0.045, 6);
        lp.Col(LEAF);
        lp.Sphere(V(0, 0.075, 0), 0.04, 0.038, 0.04, 7, 4);
        lp.Col(DARKGREEN);
        lp.Sphere(V(0.018, 0.06, 0.012), 0.024, 0.022, 0.024, 6, 3);
    }

    // ==================================================================
    // 모델: 오리지널 게임 캐릭터 (정면 = -Z, 키 약 0.12)
    // ==================================================================
    static void Knight(LP lp, int tabard)
    {
        lp.Col(GREY);
        lp.Box(V(-0.012, 0.02, 0), V(0.018, 0.04, 0.02), 0.003);
        lp.Box(V(0.012, 0.02, 0), V(0.018, 0.04, 0.02), 0.003);
        lp.Col(DARKGREY);
        lp.Box(V(-0.012, 0.004, -0.004), V(0.02, 0.008, 0.028), 0.002);
        lp.Box(V(0.012, 0.004, -0.004), V(0.02, 0.008, 0.028), 0.002);
        lp.Col(CHROME);
        lp.FrustumOct(V(0, 0.038, 0), 0.03, 0.022, 0.034, 0.025, 0.045);
        lp.Col(tabard);
        lp.Box(V(0, 0.058, -0.024), V(0.03, 0.042, 0.004), 0.001);
        lp.Col(GOLD);
        lp.Box(V(0, 0.062, -0.0265), V(0.01, 0.01, 0.002), 0);
        lp.Col(BROWN);
        lp.FrustumOct(V(0, 0.04, 0), 0.031, 0.023, 0.031, 0.023, 0.006);
        lp.Col(CHROME);
        lp.Loft(new[] { ROctY(0.082, 0.021, 0.02), ROctY(0.1, 0.024, 0.023), ROctY(0.118, 0.022, 0.021), ROctY(0.128, 0.012, 0.011), ROctY(0.131, 0.001, 0.001) });
        lp.Col(BLACK);
        lp.Box(V(0, 0.103, -0.023), V(0.03, 0.004, 0.004), 0);
        lp.Box(V(0, 0.096, -0.0225), V(0.004, 0.012, 0.004), 0);
        lp.Col(tabard);
        lp.Push(V(0, 0.128, 0.004), V(-25, 0, 0), Vector3.one);
        lp.Box(V(0, 0.012, 0), V(0.006, 0.026, 0.03), 0.002);
        lp.Pop();
        lp.Col(CHROME);
        lp.Sphere(V(-0.036, 0.073, 0), 0.012, 0.012, 0.012, 6, 4);
        lp.Sphere(V(0.036, 0.073, 0), 0.012, 0.012, 0.012, 6, 4);
        lp.Box(V(-0.038, 0.055, -0.004), V(0.012, 0.03, 0.012), 0.002);
        lp.Box(V(0.038, 0.055, -0.004), V(0.012, 0.03, 0.012), 0.002);
        // 방패
        lp.Col(tabard);
        lp.CylZ(V(-0.05, 0.055, -0.012), 0.026, 0.006, 6);
        lp.Col(GOLD);
        lp.CylZ(V(-0.05, 0.055, -0.0155), 0.01, 0.002, 6);
        // 칼
        lp.Push(V(0.042, 0.045, -0.014), V(0, 0, -8), Vector3.one);
        lp.Col(BROWN); lp.Box(V(0, 0, 0), V(0.006, 0.016, 0.006), 0);
        lp.Col(GOLD); lp.Box(V(0, 0.01, 0), V(0.022, 0.005, 0.006), 0);
        lp.Col(CHROME); lp.PolyZ(new[] { P2(-0.0035, 0.012), P2(0.0035, 0.012), P2(0.0035, 0.07), P2(0, 0.078), P2(-0.0035, 0.07) }, -0.0012, 0.0012);
        lp.Pop();
    }

    static void Wizard(LP lp)
    {
        lp.Col(PURPLE);
        lp.FrustumOct(V(0, 0, 0), 0.036, 0.034, 0.02, 0.019, 0.075);
        lp.Col(GOLD);
        lp.FrustumOct(V(0, 0.002, 0), 0.0365, 0.0345, 0.035, 0.033, 0.006);
        lp.Col(DARKPURPLE);
        lp.Box(V(-0.026, 0.05, -0.004), V(0.014, 0.034, 0.016), 0.003);
        lp.Box(V(0.026, 0.05, -0.004), V(0.014, 0.034, 0.016), 0.003);
        lp.Col(SKIN);
        lp.Sphere(V(0, 0.09, 0), 0.02, 0.02, 0.019, 8, 5);
        lp.Col(WHITE);
        lp.Push(V(0, 0.083, -0.012), V(180, 0, 0), Vector3.one);
        lp.Cone(V(0, 0, 0), 0.015, 0.04, 6);
        lp.Pop();
        lp.Col(BLACK);
        lp.Box(V(-0.007, 0.094, -0.019), V(0.004, 0.004, 0.002), 0);
        lp.Box(V(0.007, 0.094, -0.019), V(0.004, 0.004, 0.002), 0);
        lp.Col(PURPLE);
        lp.Cyl(V(0, 0.103, 0), 0.034, 0.004, 10);
        lp.Push(V(0, 0.107, 0), V(-12, 0, 8), Vector3.one);
        lp.Cone(V(0, 0, 0), 0.022, 0.065, 8);
        lp.Pop();
        lp.Col(GOLD);
        lp.Sphere(V(0.004, 0.135, -0.012), 0.005, 0.005, 0.003, 6, 3);
        lp.Col(BROWN);
        lp.Cyl(V(0.038, 0, -0.006), 0.003, 0.13, 6);
        lp.Col(LIGHTBLUE);
        lp.Sphere(V(0.038, 0.136, -0.006), 0.01, 0.01, 0.01, 8, 4);
    }

    static void Slime(LP lp, int col)
    {
        lp.Col(col);
        lp.Loft(new[] { ROctY10(0.0, 0.032), ROctY10(0.012, 0.046), ROctY10(0.026, 0.045), ROctY10(0.04, 0.037), ROctY10(0.052, 0.022), ROctY10(0.059, 0.006), ROctY10(0.062, 0.001) });
        lp.Col(WHITE);
        lp.Sphere(V(-0.016, 0.046, -0.028), 0.007, 0.006, 0.004, 6, 3);
        lp.Col(BLACK);
        lp.Sphere(V(-0.012, 0.032, -0.041), 0.005, 0.008, 0.003, 6, 3);
        lp.Sphere(V(0.012, 0.032, -0.041), 0.005, 0.008, 0.003, 6, 3);
        lp.Col(PINK);
        lp.Box(V(0, 0.021, -0.043), V(0.01, 0.003, 0.003), 0);
    }

    static void Robot(LP lp)
    {
        lp.Col(DARKGREY);
        lp.Box(V(-0.013, 0.018, 0), V(0.016, 0.036, 0.018), 0.003);
        lp.Box(V(0.013, 0.018, 0), V(0.016, 0.036, 0.018), 0.003);
        lp.Col(ORANGE);
        lp.Box(V(0, 0.058, 0), V(0.052, 0.046, 0.04), 0.006);
        lp.Col(LIGHTBLUE);
        lp.Box(V(0, 0.06, -0.021), V(0.026, 0.02, 0.003), 0.001);
        lp.Col(YELLOW);
        lp.CylZ(V(0, 0.06, -0.0235), 0.005, 0.002, 6);
        lp.Col(GREY);
        lp.CylX(V(-0.034, 0.068, 0), 0.007, 0.012, 6);
        lp.CylX(V(0.034, 0.068, 0), 0.007, 0.012, 6);
        lp.Box(V(-0.036, 0.048, 0), V(0.01, 0.03, 0.012), 0.002);
        lp.Box(V(0.036, 0.048, 0), V(0.01, 0.03, 0.012), 0.002);
        lp.Col(DARKGREY);
        lp.Box(V(-0.036, 0.03, -0.004), V(0.012, 0.008, 0.006), 0.001);
        lp.Box(V(0.036, 0.03, -0.004), V(0.012, 0.008, 0.006), 0.001);
        lp.Col(GREY);
        lp.Cyl(V(0, 0.081, 0), 0.008, 0.008, 6);
        lp.Col(WHITE);
        lp.Box(V(0, 0.103, 0), V(0.044, 0.034, 0.036), 0.006);
        lp.Col(TEAL);
        lp.Box(V(0, 0.105, -0.0185), V(0.032, 0.012, 0.002), 0.001);
        lp.Col(GREY);
        lp.Cyl(V(0.0, 0.12, 0), 0.0018, 0.018, 6);
        lp.Col(RED);
        lp.Sphere(V(0, 0.14, 0), 0.005, 0.005, 0.005, 6, 3);
        lp.Col(ORANGE);
        lp.CylX(V(-0.024, 0.104, 0), 0.008, 0.006, 8);
        lp.CylX(V(0.024, 0.104, 0), 0.008, 0.006, 8);
    }

    static void Dragon(LP lp, int body, int belly)
    {
        lp.Col(body);
        lp.Sphere(V(0, 0.038, 0.005), 0.034, 0.034, 0.036, 8, 5);
        lp.Col(belly);
        lp.Sphere(V(0, 0.036, -0.016), 0.024, 0.026, 0.018, 8, 4);
        lp.Col(body);
        lp.Sphere(V(0, 0.088, -0.008), 0.027, 0.024, 0.026, 8, 5);
        lp.Box(V(0, 0.081, -0.034), V(0.026, 0.016, 0.022), 0.006);
        lp.Col(BLACK);
        lp.Box(V(-0.006, 0.083, -0.0455), V(0.003, 0.003, 0.002), 0);
        lp.Box(V(0.006, 0.083, -0.0455), V(0.003, 0.003, 0.002), 0);
        lp.Sphere(V(-0.012, 0.096, -0.026), 0.0045, 0.006, 0.003, 6, 3);
        lp.Sphere(V(0.012, 0.096, -0.026), 0.0045, 0.006, 0.003, 6, 3);
        lp.Col(belly);
        foreach (var s in new[] { -1, 1 })
        {
            lp.Push(V(s * 0.012, 0.108, -0.002), V(-20, 0, -s * 20), Vector3.one);
            lp.Cone(V(0, 0, 0), 0.005, 0.02, 6);
            lp.Pop();
        }
        lp.Col(body);
        foreach (var s in new[] { -1, 1 })
        {
            lp.Sphere(V(s * 0.02, 0.008, -0.012), 0.01, 0.008, 0.013, 6, 3);
            lp.PolyZRaw(new[] { V(s * 0.015, 0.06, 0.02), V(s * 0.07, 0.1, 0.03), V(s * 0.06, 0.07, 0.03), V(s * 0.05, 0.055, 0.03), V(s * 0.03, 0.045, 0.028) }, 0.0016);
        }
        lp.Loft(new[] { ROctAt(V(0, 0.022, 0.03), 0.014), ROctAt(V(0, 0.016, 0.052), 0.01), ROctAt(V(0.008, 0.016, 0.072), 0.006), ROctAt(V(0.018, 0.022, 0.086), 0.001) });
        lp.Col(belly);
        lp.Cone(V(0.018, 0.022, 0.086), 0.006, 0.012, 4);
    }

    // ==================================================================
    // 로우폴리 메쉬 만들기
    // ==================================================================
    class LP
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();
        Matrix4x4 m = Matrix4x4.identity;
        readonly Stack<Matrix4x4> st = new Stack<Matrix4x4>();
        Vector2 c;

        public LP Col(int i)
        {
            c = new Vector2((i % 8 + 0.5f) / 8f, 1f - (i / 8 + 0.5f) / 8f);
            return this;
        }

        public void Push(Vector3 pos, Vector3 euler, Vector3 scale)
        {
            st.Push(m);
            m = m * Matrix4x4.TRS(pos, Quaternion.Euler(euler), scale);
        }

        public void Pop() { m = st.Pop(); }

        public void Tri(Vector3 a, Vector3 b, Vector3 d, Vector3 outward)
        {
            a = m.MultiplyPoint3x4(a); b = m.MultiplyPoint3x4(b); d = m.MultiplyPoint3x4(d);
            outward = m.MultiplyVector(outward);
            var n = Vector3.Cross(b - a, d - a);
            if (n.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(n, outward) < 0f) { var tmp = b; b = d; d = tmp; }
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(d);
            uv.Add(c); uv.Add(c); uv.Add(c);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        /// 단면(링)들을 이어 붙인 닫힌 몸체 + 양 끝 뚜껑
        public void Loft(IList<Vector3[]> rings, bool capStart = true, bool capEnd = true)
        {
            int n = rings[0].Length, k = rings.Count;
            var cen = new Vector3[k];
            for (int i = 0; i < k; i++) { var s = Vector3.zero; foreach (var p in rings[i]) s += p; cen[i] = s / n; }
            for (int i = 0; i < k - 1; i++)
            {
                var axis = (cen[i] + cen[i + 1]) * 0.5f;
                for (int j = 0; j < n; j++)
                {
                    int j1 = (j + 1) % n;
                    var a = rings[i][j]; var b = rings[i][j1]; var cc = rings[i + 1][j1]; var d = rings[i + 1][j];
                    var q = (a + b + cc + d) * 0.25f;
                    var o = q - axis;
                    Tri(a, b, cc, o);
                    Tri(a, cc, d, o);
                }
            }
            if (capStart && k > 1) Cap(rings[0], cen[0], cen[0] - cen[1]);
            if (capEnd && k > 1) Cap(rings[k - 1], cen[k - 1], cen[k - 1] - cen[k - 2]);
        }

        void Cap(Vector3[] r, Vector3 cen, Vector3 o)
        {
            if (o.sqrMagnitude < 1e-12f) return;
            for (int j = 0; j < r.Length; j++) Tri(cen, r[j], r[(j + 1) % r.Length], o);
        }

        // ---- 기본 형태 ----
        public void Box(Vector3 cen, Vector3 size, double bevel)
        {
            float b = (float)bevel;
            float hx = size.x / 2, hz = size.z / 2, y0 = cen.y - size.y / 2, y1 = cen.y + size.y / 2;
            if (b <= 0f)
            {
                Loft(new[] { RXZ(y0, size.x, size.z, 0, cen.x, cen.z, 4), RXZ(y1, size.x, size.z, 0, cen.x, cen.z, 4) });
                return;
            }
            b = Mathf.Min(b, Mathf.Min(hx, Mathf.Min(hz, size.y / 2)) * 0.9f);
            Loft(new[]
            {
                RXZ(y0, size.x - 2 * b, size.z - 2 * b, b * 0.5, cen.x, cen.z),
                RXZ(y0 + b, size.x, size.z, b, cen.x, cen.z),
                RXZ(y1 - b, size.x, size.z, b, cen.x, cen.z),
                RXZ(y1, size.x - 2 * b, size.z - 2 * b, b * 0.5, cen.x, cen.z),
            });
        }

        public void Cyl(Vector3 bottom, double r, double h, int n) => Frustum(bottom, r, r, h, n);

        public void Frustum(Vector3 bottom, double r0, double r1, double h, int n)
        {
            Loft(new[] { RN(n, r0, r0, bottom), RN(n, r1, r1, bottom + Vector3.up * (float)h) });
        }

        public void FrustumOct(Vector3 bottom, double rx0, double rz0, double rx1, double rz1, double h)
        {
            Loft(new[] { RN(8, rx0, rz0, bottom), RN(8, rx1, rz1, bottom + Vector3.up * (float)h) });
        }

        public void Frustum4(Vector3 bottom, double x0, double z0, double x1, double z1, double h)
        {
            Loft(new[] { RXZ(bottom.y, x0, z0, 0, bottom.x, bottom.z, 4), RXZ(bottom.y + (float)h, x1, z1, 0, bottom.x, bottom.z, 4) });
        }

        public void Cone(Vector3 bottom, double r, double h, int n) => Frustum(bottom, r, 0.0004, h, n);

        public void Pyramid(Vector3 bottom, double hx, double hz, double h)
        {
            Loft(new[] { RXZ(bottom.y, hx * 2, hz * 2, 0, bottom.x, bottom.z, 4), RXZ(bottom.y + (float)h, 0.0008, 0.0008, 0, bottom.x, bottom.z, 4) });
        }

        public void Sphere(Vector3 cen, double rx, double ry, double rz, int n, int lat)
        {
            var rings = new List<Vector3[]>();
            for (int i = 0; i <= lat; i++)
            {
                float a = Mathf.PI * i / lat - Mathf.PI / 2;
                float s = Mathf.Max(0.02f, Mathf.Cos(a));
                rings.Add(RN(n, rx * s, rz * s, cen + Vector3.up * (float)(ry * Mathf.Sin(a)), Mathf.PI / n * (i % 2)));
            }
            Loft(rings);
        }

        public void CylZ(Vector3 cen, double r, double w, int n)
        {
            Push(cen, new Vector3(90, 0, 0), Vector3.one);
            Frustum(new Vector3(0, -(float)w / 2, 0), r, r, w, n);
            Pop();
        }

        public void CylX(Vector3 cen, double r, double len, int n)
        {
            Push(cen, new Vector3(0, 0, 90), Vector3.one);
            Frustum(new Vector3(0, -(float)len / 2, 0), r, r, len, n);
            Pop();
        }

        public void ConeX(Vector3 bottom, double r, double h, int n)
        {
            Push(bottom, new Vector3(0, 0, -90), Vector3.one);
            Cone(Vector3.zero, r, h, n);
            Pop();
        }

        /// X 방향 로프트 (링은 YZ 평면)
        public void LoftX(IList<Vector3[]> rings) => Loft(rings);
        public void LoftZ(IList<Vector3[]> rings) => Loft(rings);

        /// XY 평면 다각형을 Z 로 두께
        public void PolyZ(Vector2[] p, double z0, double z1)
        {
            var a = new Vector3[p.Length]; var b = new Vector3[p.Length];
            for (int i = 0; i < p.Length; i++) { a[i] = new Vector3(p[i].x, p[i].y, (float)z0); b[i] = new Vector3(p[i].x, p[i].y, (float)z1); }
            Loft(new[] { a, b });
        }

        /// XZ 평면 다각형(x, z)을 Y 로 두께
        public void PolyY(Vector2[] p, double y0, double y1)
        {
            var a = new Vector3[p.Length]; var b = new Vector3[p.Length];
            for (int i = 0; i < p.Length; i++) { a[i] = new Vector3(p[i].x, (float)y0, p[i].y); b[i] = new Vector3(p[i].x, (float)y1, p[i].y); }
            Loft(new[] { a, b });
        }

        /// 정면(Z) 벽에 붙는 아치: (x 중심, y 바닥) 기준 다각형
        public void PolyZArch(double z0, double z1, double x, double y, Vector2[] arch) => PolyZ(Shift(arch, x, y), z0, z1);

        /// 옆면(X) 벽에 붙는 아치: (z 중심, y 바닥)
        public void PolyXArch(double x0, double x1, double z, double y, Vector2[] arch)
        {
            var a = new Vector3[arch.Length]; var b = new Vector3[arch.Length];
            for (int i = 0; i < arch.Length; i++)
            {
                a[i] = new Vector3((float)x0, arch[i].y + (float)y, arch[i].x + (float)z);
                b[i] = new Vector3((float)x1, arch[i].y + (float)y, arch[i].x + (float)z);
            }
            Loft(new[] { a, b });
        }

        /// 임의 3D 다각형을 Z 로 두께 (날개 등)
        public void PolyZRaw(Vector3[] p, double thick)
        {
            var a = new Vector3[p.Length]; var b = new Vector3[p.Length];
            for (int i = 0; i < p.Length; i++) { a[i] = p[i]; b[i] = p[i] + new Vector3(0, 0, (float)thick); }
            Loft(new[] { a, b });
        }

        public Mesh Save(string path, string name)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = !mesh;
            if (isNew) mesh = new Mesh();
            mesh.Clear();
            mesh.name = name;
            mesh.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }

    // ---- 링 만들기 ----
    static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
    static Vector2 P2(double x, double y) => new Vector2((float)x, (float)y);

    /// XZ 평면 n각형 (Y 높이)
    static Vector3[] RN(int n, double rx, double rz, Vector3 c, float rot = 0f)
    {
        var r = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float a = rot + Mathf.PI * 2 * i / n + Mathf.PI / n;
            r[i] = c + new Vector3((float)rx * Mathf.Cos(a), 0, (float)rz * Mathf.Sin(a));
        }
        return r;
    }

    /// XZ 평면 모서리 깎은 사각형 (8점, ch=0 이고 n=4 면 사각형)
    static Vector3[] RXZ(double y, double w, double d, double ch, double cx = 0, double cz = 0, int n = 8)
    {
        float hx = (float)w / 2, hz = (float)d / 2, c = (float)ch, X = (float)cx, Z = (float)cz, Y = (float)y;
        if (n == 4) return new[] { new Vector3(X - hx, Y, Z - hz), new Vector3(X + hx, Y, Z - hz), new Vector3(X + hx, Y, Z + hz), new Vector3(X - hx, Y, Z + hz) };
        c = Mathf.Min(c, Mathf.Min(hx, hz) * 0.95f);
        return new[]
        {
            new Vector3(X - hx + c, Y, Z - hz), new Vector3(X + hx - c, Y, Z - hz), new Vector3(X + hx, Y, Z - hz + c), new Vector3(X + hx, Y, Z + hz - c),
            new Vector3(X + hx - c, Y, Z + hz), new Vector3(X - hx + c, Y, Z + hz), new Vector3(X - hx, Y, Z + hz - c), new Vector3(X - hx, Y, Z - hz + c),
        };
    }

    /// YZ 평면 모서리 깎은 사각형 (x 위치, y0~y1, 폭 w)
    static Vector3[] RYZ(double x, double y0, double y1, double w, double ch)
    {
        float X = (float)x, a = (float)y0, b = (float)y1, hz = (float)w / 2, c = Mathf.Min((float)ch, Mathf.Min(hz, (b - a) / 2) * 0.95f);
        return new[]
        {
            new Vector3(X, a, -hz + c), new Vector3(X, a, hz - c), new Vector3(X, a + c, hz), new Vector3(X, b - c, hz),
            new Vector3(X, b, hz - c), new Vector3(X, b, -hz + c), new Vector3(X, b - c, -hz), new Vector3(X, a + c, -hz),
        };
    }

    /// XY 평면 모서리 깎은 사각형 (날개 단면: z 위치, x 중심, y 중심, 길이 chord, 두께)
    static Vector3[] RXY(double z, double cx, double cy, double chord, double thick)
    {
        float Z = (float)z, X = (float)cx, Y = (float)cy, h = (float)chord / 2, t = (float)thick / 2;
        return new[] { new Vector3(X - h, Y, Z), new Vector3(X - h * 0.7f, Y - t, Z), new Vector3(X + h * 0.8f, Y - t, Z), new Vector3(X + h, Y, Z), new Vector3(X + h * 0.6f, Y + t, Z), new Vector3(X - h * 0.6f, Y + t, Z) };
    }

    /// YZ 평면 8각형 (x 위치, 중심 높이, 반지름)
    static Vector3[] ROct(double x, double cy, double ry, double rz)
    {
        var r = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            float a = Mathf.PI * 2 * i / 8 + Mathf.PI / 8;
            r[i] = new Vector3((float)x, (float)cy + (float)ry * Mathf.Sin(a), (float)rz * Mathf.Cos(a));
        }
        return r;
    }

    static Vector3[] ROctY(double y, double rx, double rz) => RN(8, rx, rz, new Vector3(0, (float)y, 0));
    static Vector3[] ROctY10(double y, double r) => RN(10, r, r, new Vector3(0, (float)y, 0));

    /// 꼬리 등: 중심점에서 XY 평면 8각형 (Z 방향으로 이어짐)
    static Vector3[] ROctAt(Vector3 c, double r)
    {
        var p = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            float a = Mathf.PI * 2 * i / 8 + Mathf.PI / 8;
            p[i] = c + new Vector3((float)r * Mathf.Cos(a), (float)r * Mathf.Sin(a), 0);
        }
        return p;
    }

    // ==================================================================
    // 머티리얼·기타
    // ==================================================================
    static Material EnsureMaterial()
    {
        if (lpMat) return lpMat;
        EnsureFolder(TexDir);
        string tp = TexDir + "/T_LowPolyPalette.png";
        var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        for (int y = 0; y < 32; y++)
        for (int x = 0; x < 32; x++)
        {
            int i = (7 - y / 4) * 8 + x / 4;
            tex.SetPixel(x, y, i < Pal.Length ? (Color)Pal[i] : Color.magenta);
        }
        tex.Apply();
        File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), tp), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(tp, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(tp);
        imp.filterMode = FilterMode.Point;
        imp.mipmapEnabled = false;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.SaveAndReimport();

        string mp = MatDir + "/M_LowPolyModels.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (!m)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, mp);
        }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0.3f);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        lpMat = m;
        return m;
    }

    static Transform G(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static Bounds WB(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static Bounds RB(Transform t)
    {
        var r = t ? t.GetComponent<Renderer>() : null;
        return r ? r.bounds : (t ? WB(t.gameObject) : new Bounds());
    }

    static void SetStatic(GameObject root)
    {
        const StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (!t.GetComponent<TextMesh>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int i = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, i));
        AssetDatabase.CreateFolder(path.Substring(0, i), path.Substring(i + 1));
    }
}
