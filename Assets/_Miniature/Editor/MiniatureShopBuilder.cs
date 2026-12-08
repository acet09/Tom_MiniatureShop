using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using VRPark;

/// <summary>
/// Tools > Miniature > Build Graybox
/// 「미니어처 수리점」 회색 박스 씬을 Assets/Scenes/MiniatureShop.unity 로 새로 만든다.
/// 다시 실행하면 씬과 마을 프리팹을 처음부터 다시 만든다 (씬에서 직접 고친 내용은 사라짐).
///
/// 좌표 기준: 1 unit = 1m
///  - 작업실(수리점): 원점 중심 10m(x) x 6m(z), 북쪽(+z) 벽에 진열장 A·B, 서쪽 벽에 출입문, 동쪽 벽에 쇼윈도우(+어닝)와 손님 출입문, 박공 지붕과 간판
///  - 주변 번화가: MiniatureStreetBuilder (Tools > Miniature > Build Street)
///  - 마을 A(실제 크기): x = 1000 위치, 52m x 40m. 같은 프리팹을 1/40 크기로 작업대 위에 디오라마로 배치
/// </summary>
public static class MiniatureShopBuilder
{
    const string Root = "Assets/_Miniature";
    const string ScenePath = "Assets/Scenes/MiniatureShop.unity";
    const string MatDir = Root + "/Materials";
    const string MeshDir = Root + "/Meshes";
    const string PrefabDir = Root + "/Prefabs";
    const string TownPrefabPath = TaesinArea.TownPrefab; // 태신 영역
    const string SA = "Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets";
    const string SIM = "Assets/Samples/XR Interaction Toolkit/3.3.2/XR Device Simulator/XR Device Simulator.prefab";

    public const float MiniScale = 1f / 40f;
    static readonly Vector3 TownWorldPos = new Vector3(1000f, 0f, 0f);

    static Font font;
    static Material textMat;
    static Mesh prism;
    static InteractionLayerMask teleportMask;

    // materials
    static Material mCeiling, mLampShade, mBulb, mAwningA, mAwningB, mFloor, mWall, mWood, mWoodDark, mGlass, mMetal, mDoor, mDark, mDamage, mRef;
    static Material mGrass, mGrass2, mStone, mRoad, mRiverBed, mWater, mHouse, mRoof, mRoof2, mFrame;

    [MenuItem("Tools/Miniature/Build Graybox")]
    public static void Build()
    {
        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
        {
            var s = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
            if (s.isDirty && !string.IsNullOrEmpty(s.path)) EditorSceneManager.SaveScene(s);
        }
        EnsureFolder("Assets/Scenes");
        EnsureFolder(Root);
        EnsureFolder(MatDir);
        EnsureFolder(MeshDir);
        EnsureFolder(PrefabDir);

        font = Miniature.KoreanFont.Get();
        textMat = TextMaterial();
        prism = PrismMesh();

        var areaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SA + "/DemoSceneAssets/Prefabs/Teleport/Teleport Area.prefab");
        var areaComp = areaPrefab ? areaPrefab.GetComponentInChildren<TeleportationArea>(true) : null;
        teleportMask = areaComp ? areaComp.interactionLayers : InteractionLayerMask.GetMask("Teleport");

        CreateMaterials();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var gXR = Group("--XR--");
        var gLight = Group("--LIGHTING--");
        var gShop = Group("--WORKSHOP (수리점)--");
        var gTown = Group("--TOWN A (실제 크기)--");

        BuildLighting(gLight);
        BuildXR(gXR);

        // ---------- 마을 A (실제 크기) → 프리팹 ----------
        var town = BuildTownA();
        town.transform.SetParent(gTown, false);
        town.transform.position = TownWorldPos;
        var townPrefab = PrefabUtility.SaveAsPrefabAssetAndConnect(town, TownPrefabPath, InteractionMode.AutomatedAction);
        // 실제 크기 마을에만 텔레포트 영역 추가 (디오라마 쪽은 추가하지 않음)
        foreach (var n in new[] { "Land_West", "Land_East", "Bridge_West", "Bridge_East", "CastlePlaza", "Path_CastleToBridge", "Road_West", "Road_East", "Road_North", "Road_South" })
        {
            var t = FindDeep(town.transform, n);
            if (t) AddArea(t.gameObject);
        }

        // ---------- 작업실 ----------
        var diorama = BuildWorkshop(gShop);

        // ---------- 작업대 위 디오라마 (같은 프리팹 1/40) ----------
        var mini = (GameObject)PrefabUtility.InstantiatePrefab(townPrefab, diorama);
        mini.name = "Miniature_A (P_TownA x1/40)";
        mini.transform.localPosition = new Vector3(0f, 1f * MiniScale, 0f); // 지면 두께(1m) 만큼 올림
        mini.transform.localRotation = Quaternion.identity;
        mini.transform.localScale = Vector3.one * MiniScale;

        // ---------- 주변 번화가 ----------
        MiniatureStreetBuilder.Build();

        // ---------- 미니어처 진입·귀환 (작아지며 들어가기 / 커지며 나오기) ----------
        MiniatureTravelSetup.Setup();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[Miniature] Graybox built → " + ScenePath + " / " + TownPrefabPath);
    }

    // =====================================================================
    // 작업실 (수리점) : 10m x 6m, 벽 높이 3m
    // =====================================================================
    static Transform BuildWorkshop(Transform parent)
    {
        const float W = 10f, D = 6f, H = 3f, T = 0.15f;
        float hx = W / 2f, hz = D / 2f;

        var gRoom = Group("Room", parent);
        var floor = Box("Floor (Teleport Area)", gRoom, new Vector3(0f, -0.05f, 0f), new Vector3(W, 0.1f, D), mFloor);
        AddArea(floor);

        // 벽: 출입문은 서쪽 벽 (z = doorZ), 남동쪽 모서리는 직각
        const float doorZ = 1.2f, doorW = 1.0f, doorH = 2.1f;
        float wx = -hx - T / 2f, dz0 = doorZ - doorW / 2f, dz1 = doorZ + doorW / 2f;
        Box("Wall_North", gRoom, new Vector3(0f, H / 2f, hz + T / 2f), new Vector3(W + T * 2f, H, T), mWall);
        Box("Wall_South", gRoom, new Vector3(0f, H / 2f, -hz - T / 2f), new Vector3(W + T * 2f, H, T), mWall);
        Box("Wall_West_S", gRoom, new Vector3(wx, H / 2f, (-hz + dz0) / 2f), new Vector3(T, H, dz0 + hz), mWall);
        Box("Wall_West_N", gRoom, new Vector3(wx, H / 2f, (dz1 + hz) / 2f), new Vector3(T, H, hz - dz1), mWall);

        var gDoor = Group("Entrance (출입문)", gRoom);
        gDoor.localPosition = new Vector3(wx, 0f, doorZ);
        gDoor.localRotation = Quaternion.Euler(0f, 90f, 0f); // 로컬 +z = 방 안쪽(동쪽)
        Box("Lintel", gDoor, new Vector3(0f, (H + doorH) / 2f, 0f), new Vector3(doorW, H - doorH, T), mWall);
        Box("Door", gDoor, new Vector3(0f, doorH / 2f, 0.02f), new Vector3(doorW - 0.04f, doorH, 0.06f), mDoor);
        Box("Door_Knob", gDoor, new Vector3(0.38f, 1.0f, 0.1f), new Vector3(0.06f, 0.06f, 0.06f), mMetal, false, PrimitiveType.Sphere);
        Label("출입문", gDoor, new Vector3(0f, 2.4f, 0.12f), 180f, 0.035f, Color.white); // 실내 쪽에서 읽힘

        // 동쪽 벽: 쇼윈도우 개구부 (z = winZ0 ~ winZ1, 높이 sill ~ top)
        const float winZ0 = -0.85f, winZ1 = 1.75f, sill = 0.55f, winTop = 2.45f;
        float ex = hx + T / 2f;
        // 손님 출입문: 동쪽 벽, 쇼윈도우 남쪽 옆 (z = cDoorZ)
        const float cDoorZ = -1.9f;
        float cz0 = cDoorZ - doorW / 2f, cz1 = cDoorZ + doorW / 2f;
        Box("Wall_East_S", gRoom, new Vector3(ex, H / 2f, (-hz - T + cz0) / 2f), new Vector3(T, H, cz0 + hz + T), mWall);
        Box("Wall_East_Mid", gRoom, new Vector3(ex, H / 2f, (cz1 + winZ0) / 2f), new Vector3(T, H, winZ0 - cz1), mWall);
        var gCDoor = Group("Entrance_Customer (손님 출입문)", gRoom);
        gCDoor.localPosition = new Vector3(ex, 0f, cDoorZ);
        gCDoor.localRotation = Quaternion.Euler(0f, -90f, 0f); // 로컬 +z = 방 안쪽(서쪽)
        Box("Lintel", gCDoor, new Vector3(0f, (H + doorH) / 2f, 0f), new Vector3(doorW, H - doorH, T), mWall);
        Box("Door", gCDoor, new Vector3(0f, doorH / 2f, 0.02f), new Vector3(doorW - 0.04f, doorH, 0.06f), mDoor);
        Box("Door_Glass", gCDoor, new Vector3(0f, 1.5f, -0.015f), new Vector3(0.5f, 0.7f, 0.01f), mGlass, false);
        Box("Door_Knob", gCDoor, new Vector3(0.38f, 1.0f, 0.1f), new Vector3(0.06f, 0.06f, 0.06f), mMetal, false, PrimitiveType.Sphere);
        Box("Door_Knob_Out", gCDoor, new Vector3(0.38f, 1.0f, -0.06f), new Vector3(0.06f, 0.06f, 0.06f), mMetal, false, PrimitiveType.Sphere);
        Label("손님 출입문", gCDoor, new Vector3(0f, 2.4f, 0.12f), 180f, 0.035f, Color.white);
        Label("OPEN", gCDoor, new Vector3(0f, 2.4f, -0.12f), 0f, 0.035f, Color.white); // 바깥 간판

        // 지붕 (박공, 용마루 x 방향) + 굴뚝
        var gRoof = Group("Roof (지붕)", gRoom);
        var roofGo = new GameObject("Roof_Gable");
        roofGo.transform.SetParent(gRoof, false);
        roofGo.transform.localPosition = new Vector3(0f, H + 0.1f, 0f);
        roofGo.transform.localScale = new Vector3(W + 2f * T + 0.6f, 1.8f, D + 2f * T + 0.9f);
        roofGo.AddComponent<MeshFilter>().sharedMesh = prism;
        roofGo.AddComponent<MeshRenderer>().sharedMaterial = mRoof;
        Box("Roof_Fascia", gRoof, new Vector3(0f, H + 0.05f, 0f), new Vector3(W + 2f * T + 0.6f, 0.12f, D + 2f * T + 0.9f), mWoodDark, false);

        // 가게 간판: 동쪽 박공 면 (정면)
        var gSign = Group("ShopSign (가게 간판)", gRoom);
        float gableX = (W + 2f * T + 0.6f) / 2f;
        gSign.localPosition = new Vector3(gableX + 0.03f, H + 0.65f, 0f);
        Box("Board", gSign, Vector3.zero, new Vector3(0.06f, 0.7f, 3.0f), mWoodDark, false);
        Box("Board_Trim", gSign, new Vector3(-0.01f, 0f, 0f), new Vector3(0.05f, 0.8f, 3.1f), mDoor, false);
        Label("미니어처 수리점", gSign, new Vector3(0.05f, 0f, 0f), -90f, 0.06f, new Color(1f, 0.86f, 0.5f));

        // 쇼윈도우 어닝 (바깥, 녹색/크림 줄무늬, 바깥쪽이 낮게 기울어짐)
        var gAw = Group("Awning (어닝)", gRoom);
        float awW = (winZ1 - winZ0) + 0.4f, awD = 1.1f, awDrop = 0.4f;
        float tilt = Mathf.Atan2(awDrop, awD) * Mathf.Rad2Deg, slant = Mathf.Sqrt(awD * awD + awDrop * awDrop);
        gAw.localPosition = new Vector3(hx + T, winTop + 0.35f, (winZ0 + winZ1) / 2f);
        const int stripes = 8;
        float stripeW = awW / stripes;
        var canopy = Group("Canopy", gAw);
        canopy.localRotation = Quaternion.Euler(0f, 0f, -tilt);
        var valance = Group("Valance", gAw);
        valance.localPosition = new Vector3(awD, -awDrop, 0f);
        for (int i = 0; i < stripes; i++)
        {
            float z = -awW / 2f + stripeW * (i + 0.5f);
            var m = i % 2 == 0 ? mAwningA : mAwningB;
            Box($"Stripe_{i + 1}", canopy, new Vector3(slant / 2f, 0f, z), new Vector3(slant, 0.03f, stripeW), m, false);
            Box($"Flap_{i + 1}", valance, new Vector3(0f, -0.11f, z), new Vector3(0.02f, 0.22f, stripeW), m, false);
        }
        foreach (var sz in new[] { -1f, 1f })
            Box("Bracket", gAw, new Vector3(awD / 2f, -awDrop / 2f - 0.02f, sz * (awW / 2f - 0.03f)), new Vector3(slant, 0.03f, 0.03f), mMetal, false).transform.localRotation = Quaternion.Euler(0f, 0f, -tilt);
        Box("Wall_East_N", gRoom, new Vector3(ex, H / 2f, (winZ1 + hz) / 2f), new Vector3(T, H, hz - winZ1), mWall);
        Box("Wall_East_Sill", gRoom, new Vector3(ex, sill / 2f, (winZ0 + winZ1) / 2f), new Vector3(T, sill, winZ1 - winZ0), mWall);
        Box("Wall_East_Header", gRoom, new Vector3(ex, (winTop + H) / 2f, (winZ0 + winZ1) / 2f), new Vector3(T, H - winTop, winZ1 - winZ0), mWall);

        // 천장 (막힌 구조)
        Box("Ceiling", gRoom, new Vector3(0f, H + 0.05f, 0f), new Vector3(W + T * 2f, 0.1f, D + T * 2f), mCeiling);
        foreach (var bxz in new[] { -2.5f, 0f, 2.5f })
            Box("Ceiling_Beam", gRoom, new Vector3(bxz, H - 0.08f, 0f), new Vector3(0.18f, 0.16f, D), mWoodDark, false);

        // ---------- 상품 진열장 A, B (북쪽 벽) ----------
        DisplayCase("DisplayCase_A (상품진열장 A)", "상품진열장 A", parent, new Vector3(-2.45f, 0f, hz - 0.35f), 4.5f);
        DisplayCase("DisplayCase_B (상품진열장 B)", "상품진열장 B", parent, new Vector3(2.45f, 0f, hz - 0.35f), 4.5f);

        // ---------- 작업대 (+ 미니어처 A, 공구세트) ----------
        var gBench = Group("Workbench (작업대)", parent);
        gBench.localPosition = new Vector3(-2.6f, 0f, -1.1f);
        const float bw = 2.0f, bd = 2.6f, bh = 0.9f;
        Box("Top", gBench, new Vector3(0f, bh - 0.03f, 0f), new Vector3(bw, 0.06f, bd), mWood);
        foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
                Box("Leg", gBench, new Vector3(sx * (bw / 2f - 0.08f), (bh - 0.06f) / 2f, sz * (bd / 2f - 0.08f)), new Vector3(0.08f, bh - 0.06f, 0.08f), mWoodDark);
        Box("Shelf_Low", gBench, new Vector3(0f, 0.18f, 0f), new Vector3(bw - 0.2f, 0.03f, bd - 0.2f), mWoodDark);
        Label("작업대", gBench, new Vector3(0f, 1.75f, -bd / 2f), 0f, 0.03f, Color.white);

        // 디오라마 받침 (52m x 40m 의 1/40 = 1.3m x 1.0m)
        var plinth = Box("Diorama_Plinth", gBench, new Vector3(0f, bh + 0.02f, 0.45f), new Vector3(1.38f, 0.04f, 1.08f), mWoodDark);
        var diorama = Group("Diorama_Root", gBench);
        diorama.localPosition = new Vector3(0f, bh + 0.04f, 0.45f);
        Label("미니어처 A", gBench, new Vector3(0f, bh + 0.05f, 0.45f - 0.56f), 0f, 0.006f, new Color(1f, 0.9f, 0.5f)); // 받침 앞면 명패

        // 공구세트
        var gTools = Group("ToolSet (공구세트)", gBench);
        gTools.localPosition = new Vector3(0f, bh, -0.75f);
        Box("ToolBox", gTools, new Vector3(0f, 0.08f, 0f), new Vector3(0.55f, 0.16f, 0.3f), mDamage);
        Box("ToolBox_Handle", gTools, new Vector3(0f, 0.19f, 0f), new Vector3(0.3f, 0.03f, 0.03f), mMetal);
        Box("Screwdriver", gTools, new Vector3(0.45f, 0.015f, 0.05f), new Vector3(0.025f, 0.11f, 0.025f), mMetal, true, PrimitiveType.Cylinder).transform.localRotation = Quaternion.Euler(0f, 20f, 90f);
        Box("Wrench", gTools, new Vector3(0.45f, 0.01f, -0.1f), new Vector3(0.2f, 0.02f, 0.04f), mMetal).transform.localRotation = Quaternion.Euler(0f, -15f, 0f);
        Box("Hammer_Head", gTools, new Vector3(-0.45f, 0.025f, 0.05f), new Vector3(0.12f, 0.05f, 0.05f), mMetal);
        Box("Hammer_Handle", gTools, new Vector3(-0.45f, 0.02f, -0.07f), new Vector3(0.03f, 0.03f, 0.22f), mWoodDark);
        Label("공구세트", gTools, new Vector3(0f, 0.35f, -0.2f), 0f, 0.015f, Color.white);

        // ---------- 계산대 (방 중앙, 남북 방향) ----------
        var gCounter = Group("Counter (계산대)", parent);
        gCounter.localPosition = new Vector3(0.75f, 0f, -0.9f);
        Box("Body", gCounter, new Vector3(0f, 0.5f, 0f), new Vector3(0.7f, 1.0f, 3.3f), mWood);
        Box("Top", gCounter, new Vector3(0f, 1.02f, 0f), new Vector3(0.85f, 0.04f, 3.4f), mWoodDark);
        Box("Register", gCounter, new Vector3(0f, 1.14f, -0.9f), new Vector3(0.35f, 0.2f, 0.3f), mMetal);
        Box("Bell", gCounter, new Vector3(0f, 1.07f, 0.6f), new Vector3(0.1f, 0.06f, 0.1f), mMetal, false, PrimitiveType.Sphere);
        Label("계산대", gCounter, new Vector3(0f, 1.6f, -1.75f), 0f, 0.03f, Color.white);

        // ---------- 쇼윈도우 (동쪽 벽 유리창 + 안쪽 진열대) ----------
        var gShow = Group("ShowWindow (쇼윈도우)", parent);
        gShow.localPosition = new Vector3(hx, 0f, (winZ0 + winZ1) / 2f);
        float sw = winZ1 - winZ0;
        Box("Glass", gShow, new Vector3(T / 2f, (sill + winTop) / 2f, 0f), new Vector3(0.02f, winTop - sill, sw), mGlass, false);
        Box("Frame_Top", gShow, new Vector3(T / 2f, winTop - 0.03f, 0f), new Vector3(T + 0.04f, 0.06f, sw), mWoodDark, false);
        Box("Frame_Bottom", gShow, new Vector3(T / 2f, sill + 0.03f, 0f), new Vector3(T + 0.04f, 0.06f, sw), mWoodDark, false);
        Box("Mullion", gShow, new Vector3(T / 2f, (sill + winTop) / 2f, 0f), new Vector3(T + 0.04f, winTop - sill, 0.06f), mWoodDark, false);
        Box("Transom", gShow, new Vector3(T / 2f, winTop - 0.45f, 0f), new Vector3(T + 0.04f, 0.05f, sw), mWoodDark, false);
        // 안쪽 진열대 (창턱 높이에 맞춤)
        Box("Display_Stage", gShow, new Vector3(-0.35f, sill / 2f, 0f), new Vector3(0.7f, sill, sw - 0.1f), mWood);
        Box("Display_Riser", gShow, new Vector3(-0.2f, sill + 0.12f, 0.5f), new Vector3(0.35f, 0.24f, 0.6f), mWoodDark);
        Box("Display_Item_1", gShow, new Vector3(-0.2f, sill + 0.24f + 0.12f, 0.5f), new Vector3(0.22f, 0.24f, 0.22f), mFrame);
        Box("Display_Item_2", gShow, new Vector3(-0.35f, sill + 0.15f, -0.45f), new Vector3(0.3f, 0.3f, 0.3f), mFrame);
        Box("Display_Item_3", gShow, new Vector3(-0.45f, sill + 0.09f, 0.05f), new Vector3(0.18f, 0.18f, 0.18f), mFrame, true, PrimitiveType.Sphere);
        Label("쇼윈도우", gShow, new Vector3(-0.15f, winTop + 0.2f, 0f), 90f, 0.03f, Color.white);

        // 크기 참고용 사람 (1.8m)
        Box("RefHuman_1.8m", parent, new Vector3(2.4f, 0.9f, -2.2f), new Vector3(0.5f, 1.8f, 0.5f), mRef, false, PrimitiveType.Capsule);

        return diorama;
    }

    static void DisplayCase(string name, string label, Transform parent, Vector3 pos, float width)
    {
        const float h = 2.0f, d = 0.6f;
        var g = Group(name, parent);
        g.localPosition = pos;
        Box("Back", g, new Vector3(0f, h / 2f, d / 2f - 0.03f), new Vector3(width, h, 0.06f), mWoodDark);
        Box("Side_L", g, new Vector3(-width / 2f + 0.03f, h / 2f, 0f), new Vector3(0.06f, h, d), mWoodDark);
        Box("Side_R", g, new Vector3(width / 2f - 0.03f, h / 2f, 0f), new Vector3(0.06f, h, d), mWoodDark);
        Box("Top", g, new Vector3(0f, h - 0.03f, 0f), new Vector3(width, 0.06f, d), mWoodDark);
        Box("Base", g, new Vector3(0f, 0.15f, 0f), new Vector3(width, 0.3f, d), mWoodDark);
        for (int i = 1; i <= 3; i++)
            Box($"Shelf_{i}", g, new Vector3(0f, 0.3f + i * 0.42f, 0f), new Vector3(width - 0.12f, 0.03f, d - 0.08f), mWood);
        // 진열 상품 자리 표시 (작은 박스)
        for (int i = 0; i < 4; i++)
        {
            float x = -width / 2f + 0.6f + i * (width - 1.2f) / 3f;
            Box($"Item_{i + 1}", g, new Vector3(x, 0.3f + 0.42f + 0.1f, 0f), new Vector3(0.25f, 0.18f, 0.25f), mFrame);
        }
        Box("Glass", g, new Vector3(0f, h / 2f + 0.15f, -d / 2f + 0.02f), new Vector3(width - 0.12f, h - 0.36f, 0.02f), mGlass, false);
        Label(label, g, new Vector3(0f, h + 0.25f, -d / 2f), 0f, 0.035f, Color.white);
    }

    // =====================================================================
    // 마을 A (실제 크기, 52m x 40m). 지면 윗면 = y 0
    //   서쪽: 성(파손 C) / 가운데: 강 + 끊어진 다리(파손 B) / 동쪽: 집 A(파손 A), 사거리, 집 2
    // =====================================================================
    static GameObject BuildTownA()
    {
        const float W = 52f, D = 40f;
        float hx = W / 2f, hz = D / 2f;
        const float riverW0 = -5.7f, riverE0 = 4.8f; // 강 양쪽 둑 x

        var root = new GameObject("TownA");
        var t = root.transform;

        // ---------- 지형 ----------
        var gGround = Group("Ground", t);
        float westW = riverW0 + hx, eastW = hx - riverE0;
        Box("Land_West", gGround, new Vector3(-hx + westW / 2f, -0.5f, 0f), new Vector3(westW, 1f, D), mGrass);
        Box("Land_East", gGround, new Vector3(riverE0 + eastW / 2f, -0.5f, 0f), new Vector3(eastW, 1f, D), mGrass2);
        float rw = riverE0 - riverW0, rcx = (riverE0 + riverW0) / 2f;
        Box("RiverBed", gGround, new Vector3(rcx, -1.75f, 0f), new Vector3(rw, 0.5f, D), mRiverBed);
        Box("Water", gGround, new Vector3(rcx, -0.6f, 0f), new Vector3(rw, 0.05f, D), mWater, false);

        // 디오라마 테두리 (북쪽은 강 부분이 트여 있음)
        var gFrame = Group("Frame", t);
        const float fh = 0.8f, ft = 0.6f;
        Box("Frame_South", gFrame, new Vector3(0f, fh / 2f - 0.5f, -hz - ft / 2f), new Vector3(W + ft * 2f, fh + 1f, ft), mFrame);
        Box("Frame_West", gFrame, new Vector3(-hx - ft / 2f, fh / 2f - 0.5f, 0f), new Vector3(ft, fh + 1f, D), mFrame);
        Box("Frame_East", gFrame, new Vector3(hx + ft / 2f, fh / 2f - 0.5f, 0f), new Vector3(ft, fh + 1f, D), mFrame);
        Box("Frame_North_W", gFrame, new Vector3((-hx - ft + riverW0) / 2f, fh / 2f - 0.5f, hz + ft / 2f), new Vector3(riverW0 + hx + ft, fh + 1f, ft), mFrame);
        Box("Frame_North_E", gFrame, new Vector3((riverE0 + hx + ft) / 2f, fh / 2f - 0.5f, hz + ft / 2f), new Vector3(hx + ft - riverE0, fh + 1f, ft), mFrame);

        // ---------- 서쪽: 성 (파손 C) ----------
        var gCastle = Group("Castle (파손 C)", t);
        gCastle.localPosition = new Vector3(-16.5f, 0f, 6f);
        const float cw = 14f, cd = 8f, ch = 9f;
        Box("Keep", gCastle, new Vector3(0f, ch / 2f, 0f), new Vector3(cw, ch, cd), mStone);
        // 성가퀴: 앞/뒤 4개씩. 앞줄 오른쪽 하나는 무너짐
        for (int i = 0; i < 4; i++)
        {
            float x = -cw / 2f + 1.25f + i * (cw - 2.5f) / 3f;
            Box($"Merlon_Back_{i + 1}", gCastle, new Vector3(x, ch + 1f, cd / 2f - 0.6f), new Vector3(2.5f, 2f, 1.2f), mStone);
            if (i == 3) continue;
            Box($"Merlon_Front_{i + 1}", gCastle, new Vector3(x, ch + 1f, -cd / 2f + 0.6f), new Vector3(2.5f, 2f, 1.2f), mStone);
        }
        // 창문 3개 (원형)
        for (int i = 0; i < 3; i++)
        {
            var w = Box($"Window_{i + 1}", gCastle, new Vector3(-3.5f + i * 3.5f, 6.3f, -cd / 2f - 0.02f), new Vector3(1.6f, 0.1f, 1.6f), mDark, false, PrimitiveType.Cylinder);
            w.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
        // 아치형 성문 (파손: 문짝이 부서져 있음)
        Box("Gate_Opening", gCastle, new Vector3(0f, 1.75f, -cd / 2f - 0.02f), new Vector3(4f, 3.5f, 0.1f), mDark, false);
        var arch = Box("Gate_Arch", gCastle, new Vector3(0f, 3.5f, -cd / 2f - 0.02f), new Vector3(4f, 0.1f, 4f), mDark, false, PrimitiveType.Cylinder);
        arch.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var gC = Group("Damage_C (부서진 성문·성가퀴)", gCastle);
        Box("BrokenGate_Plank_1", gC, new Vector3(-1.1f, 1.4f, -cd / 2f - 0.3f), new Vector3(1.6f, 2.8f, 0.25f), mDamage).transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
        Box("BrokenGate_Plank_2", gC, new Vector3(1.4f, 0.2f, -cd / 2f - 1.6f), new Vector3(1.6f, 0.25f, 2.6f), mDamage).transform.localRotation = Quaternion.Euler(0f, 25f, 0f);
        Box("Fallen_Merlon", gC, new Vector3(5.8f, 0.9f, -cd / 2f - 2.2f), new Vector3(2.5f, 1.8f, 1.2f), mDamage).transform.localRotation = Quaternion.Euler(18f, 35f, 10f);
        Box("Rubble_1", gC, new Vector3(4.3f, 0.35f, -cd / 2f - 1.2f), new Vector3(0.8f, 0.7f, 0.8f), mStone).transform.localRotation = Quaternion.Euler(10f, 20f, 5f);
        Box("Rubble_2", gC, new Vector3(6.6f, 0.3f, -cd / 2f - 0.8f), new Vector3(0.6f, 0.6f, 0.7f), mStone).transform.localRotation = Quaternion.Euler(-8f, 50f, 0f);
        Label("파손 C", gCastle, new Vector3(0f, ch + 4.5f, -cd / 2f), 0f, 0.35f, new Color(1f, 0.55f, 0.3f));

        // 성 앞마당 + 다리로 이어지는 길
        var plaza = Box("CastlePlaza", t, new Vector3(-16.5f, 0.02f, -0.5f), new Vector3(12f, 0.04f, 5f), mRoad);
        Box("Path_CastleToBridge", t, new Vector3((-10.5f + riverW0) / 2f, 0.02f, 0f), new Vector3(riverW0 + 10.5f, 0.04f, 3.5f), mRoad);

        // ---------- 가운데: 끊어진 다리 (파손 B) ----------
        var gBridge = Group("Bridge (파손 B)", t);
        const float bz = 0f, bwid = 3.5f, deckY = 0.0f;
        float gapW = -1.8f, gapE = 1.0f; // 끊어진 구간 x
        Box("Bridge_West", gBridge, new Vector3((riverW0 - 0.5f + gapW) / 2f, deckY - 0.2f, bz), new Vector3(gapW - riverW0 + 0.5f, 0.4f, bwid), mWood);
        Box("Bridge_East", gBridge, new Vector3((gapE + riverE0 + 0.5f) / 2f, deckY - 0.2f, bz), new Vector3(riverE0 + 0.5f - gapE, 0.4f, bwid), mWood);
        foreach (var x in new[] { riverW0 + 1.2f, riverE0 - 1.2f })
            Box("Pier", gBridge, new Vector3(x, -1.2f, bz), new Vector3(0.6f, 1.6f, 0.6f), mWoodDark);
        // 난간
        foreach (var sz in new[] { -1f, 1f })
        {
            Box("Rail_W", gBridge, new Vector3((riverW0 + gapW) / 2f, 0.6f, bz + sz * (bwid / 2f - 0.1f)), new Vector3(gapW - riverW0, 0.1f, 0.12f), mWoodDark, false);
            Box("Rail_E", gBridge, new Vector3((gapE + riverE0) / 2f, 0.6f, bz + sz * (bwid / 2f - 0.1f)), new Vector3(riverE0 - gapE, 0.1f, 0.12f), mWoodDark, false);
        }
        var gB = Group("Damage_B (끊어진 구간)", gBridge);
        Box("Splinter_W", gB, new Vector3(gapW + 0.25f, -0.25f, bz + 0.6f), new Vector3(0.8f, 0.3f, 1.2f), mDamage).transform.localRotation = Quaternion.Euler(0f, 0f, -20f);
        Box("Splinter_E", gB, new Vector3(gapE - 0.25f, -0.25f, bz - 0.7f), new Vector3(0.8f, 0.3f, 1.4f), mDamage).transform.localRotation = Quaternion.Euler(0f, 0f, 22f);
        Box("Floating_Plank", gB, new Vector3(-0.5f, -0.55f, bz - 4f), new Vector3(2.4f, 0.15f, 0.8f), mDamage).transform.localRotation = Quaternion.Euler(0f, 30f, 0f);
        var sock = new GameObject("BridgePart_SocketPoint (미션: 다리 부품 자리)");
        sock.transform.SetParent(gBridge, false);
        sock.transform.localPosition = new Vector3((gapW + gapE) / 2f, deckY - 0.2f, bz);
        Label("파손 B", gBridge, new Vector3((gapW + gapE) / 2f, 4.5f, bz), 0f, 0.35f, new Color(1f, 0.55f, 0.3f));

        // ---------- 동쪽: 사거리 + 집 A (파손 A) + 집 2 ----------
        var gRoads = Group("Roads (사거리)", t);
        Vector3 cross = new Vector3(15f, 0.02f, 0f);
        const float roadW = 3.5f;
        Box("Road_West", gRoads, new Vector3((riverE0 + cross.x) / 2f, 0.02f, 0f), new Vector3(cross.x - riverE0, 0.04f, roadW), mRoad);
        Box("Road_East", gRoads, new Vector3((cross.x + hx) / 2f, 0.02f, 0f), new Vector3(hx - cross.x, 0.04f, roadW), mRoad);
        Box("Road_North", gRoads, new Vector3(cross.x, 0.02f, (roadW / 2f + 7.8f) / 2f), new Vector3(roadW, 0.04f, 7.8f - roadW / 2f), mRoad);
        Box("Road_South", gRoads, new Vector3(cross.x, 0.02f, -(roadW / 2f + 6f) / 2f), new Vector3(roadW, 0.04f, 6f - roadW / 2f), mRoad);

        var houseA = House("House_A (파손 A)", t, new Vector3(15f, 0f, 10.8f), 0f, 8f, 6f, 4f, mRoof);
        var gA = Group("Damage_A (지붕 구멍)", houseA);
        // 지붕 남쪽 경사면에 구멍 + 떨어진 지붕 조각
        float pitchDeg = Mathf.Atan2(2.6f, 3.4f) * Mathf.Rad2Deg;
        var hole = Box("Roof_Hole", gA, new Vector3(1.2f, 4f + 2.6f * (1f - 1.6f / 3.4f) + 0.05f, -1.6f), new Vector3(2.2f, 0.12f, 1.8f), mDark, false);
        hole.transform.localRotation = Quaternion.Euler(-pitchDeg, 0f, 0f);
        Box("Fallen_RoofPiece_1", gA, new Vector3(2.4f, 0.25f, -4.4f), new Vector3(2f, 0.2f, 1.4f), mDamage).transform.localRotation = Quaternion.Euler(8f, 25f, 12f);
        Box("Fallen_RoofPiece_2", gA, new Vector3(0.6f, 0.15f, -4.9f), new Vector3(1.2f, 0.15f, 0.9f), mDamage).transform.localRotation = Quaternion.Euler(-5f, -30f, 0f);
        Label("파손 A", houseA, new Vector3(0f, 9f, -3f), 0f, 0.35f, new Color(1f, 0.55f, 0.3f));

        House("House_2", t, new Vector3(15f, 0f, -9f), 180f, 9f, 6f, 3.6f, mRoof2); // 문이 사거리(북쪽)를 향함

        // 크기 참고용 사람 (1.8m) → 디오라마에서는 4.5cm
        Box("RefHuman_1.8m", t, new Vector3(9f, 0.9f, -1f), new Vector3(0.5f, 1.8f, 0.5f), mRef, false, PrimitiveType.Capsule);

        return root;
    }

    /// 집: 로컬 남쪽(-z) 면에 문과 십자 창문
    static Transform House(string name, Transform parent, Vector3 pos, float yaw, float w, float d, float h, Material roof)
    {
        var g = Group(name, parent);
        g.localPosition = pos;
        g.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Box("Walls", g, new Vector3(0f, h / 2f, 0f), new Vector3(w, h, d), mHouse);
        var r = new GameObject("Roof");
        r.transform.SetParent(g, false);
        r.transform.localPosition = new Vector3(0f, h, 0f);
        r.transform.localScale = new Vector3(w + 0.6f, 2.6f, d + 0.8f);
        r.AddComponent<MeshFilter>().sharedMesh = prism;
        r.AddComponent<MeshRenderer>().sharedMaterial = roof;
        Box("Door", g, new Vector3(-w / 4f, 1.1f, -d / 2f - 0.03f), new Vector3(1.2f, 2.2f, 0.1f), mDoor, false);
        var win = Box("Window", g, new Vector3(w / 4f, 2.2f, -d / 2f - 0.03f), new Vector3(1.8f, 1.4f, 0.08f), mDark, false);
        Box("Window_Cross_V", g, new Vector3(w / 4f, 2.2f, -d / 2f - 0.08f), new Vector3(0.12f, 1.4f, 0.06f), mWood, false);
        Box("Window_Cross_H", g, new Vector3(w / 4f, 2.2f, -d / 2f - 0.08f), new Vector3(1.8f, 0.12f, 0.06f), mWood, false);
        return g;
    }

    // =====================================================================
    static void BuildLighting(Transform parent)
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.3f, 0.27f, 0.24f); // 웜톤 약한 환경광
        var sun = new GameObject("Directional Light");
        sun.transform.SetParent(parent, false);
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        var l = sun.AddComponent<Light>();
        l.type = LightType.Directional;
        l.intensity = 0.9f;
        l.color = new Color(1f, 0.96f, 0.9f);
        l.shadows = LightShadows.Soft;
        RenderSettings.sun = l;

        // 실내: 천장 펜던트 4개 (은은한 웜톤, 그림자 없음)
        var gPend = Group("Pendants (실내 조명)", parent);
        Pendant("Pendant_Workbench", gPend, new Vector3(-2.6f, 0f, -0.65f), 1.1f, 4.5f);
        Pendant("Pendant_Counter", gPend, new Vector3(0.75f, 0f, -0.9f), 0.8f, 4.5f);
        Pendant("Pendant_Display", gPend, new Vector3(0f, 0f, 1.7f), 0.8f, 5f);
        Pendant("Pendant_ShowWindow", gPend, new Vector3(4.0f, 0f, 0.45f), 0.7f, 4f);
    }

    /// 천장(3m)에서 내려오는 펜던트 조명: 줄 + 갓 + 전구 + Point Light
    static void Pendant(string name, Transform parent, Vector3 floorPos, float intensity, float range)
    {
        const float ceil = 3f, drop = 0.7f;
        var g = Group(name, parent);
        g.localPosition = new Vector3(floorPos.x, ceil, floorPos.z);
        Box("Cord", g, new Vector3(0f, -drop / 2f, 0f), new Vector3(0.015f, drop, 0.015f), mLampShade, false, PrimitiveType.Cylinder);
        Box("Shade", g, new Vector3(0f, -drop - 0.06f, 0f), new Vector3(0.36f, 0.12f, 0.36f), mLampShade, false, PrimitiveType.Cylinder);
        Box("Bulb", g, new Vector3(0f, -drop - 0.15f, 0f), new Vector3(0.1f, 0.1f, 0.1f), mBulb, false, PrimitiveType.Sphere);
        var lo = new GameObject("Light");
        lo.transform.SetParent(g, false);
        lo.transform.localPosition = new Vector3(0f, -drop - 0.25f, 0f);
        var l = lo.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = range;
        l.intensity = intensity;
        l.color = new Color(1f, 0.8f, 0.58f);
        l.shadows = LightShadows.None;
    }

    static void BuildXR(Transform parent)
    {
        var im = new GameObject("XR Interaction Manager");
        im.transform.SetParent(parent, false);
        im.AddComponent<XRInteractionManager>();
        var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SA + "/Prefabs/XR Origin (XR Rig).prefab");
        if (rigPrefab)
        {
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, parent);
            rig.transform.SetPositionAndRotation(new Vector3(-4.2f, 0f, 1.2f), Quaternion.Euler(0f, 90f, 0f)); // 서쪽 출입문 안쪽, 방 안을 바라봄
        }
        else Debug.LogWarning("[Miniature] Starter Assets XR Origin (XR Rig) prefab not found");
        var simPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SIM);
        if (simPrefab) PrefabUtility.InstantiatePrefab(simPrefab, parent);
    }

    // =====================================================================
    static void CreateMaterials()
    {
        mFloor = Mat("Floor", new Color(0.5f, 0.42f, 0.34f));
        mWall = Mat("Wall", new Color(0.78f, 0.74f, 0.66f));
        mWood = Mat("Wood", new Color(0.62f, 0.45f, 0.3f));
        mWoodDark = Mat("WoodDark", new Color(0.36f, 0.25f, 0.17f));
        mGlass = Mat("Glass", new Color(0.75f, 0.9f, 1f, 0.18f), null, true);
        mMetal = Mat("Metal", new Color(0.55f, 0.57f, 0.6f));
        mDoor = Mat("Door", new Color(0.42f, 0.24f, 0.14f));
        mDark = Mat("Dark", new Color(0.08f, 0.08f, 0.1f));
        mDamage = Mat("Damage", new Color(0.9f, 0.35f, 0.15f), new Color(0.35f, 0.1f, 0.02f));
        mRef = Mat("RefHuman", new Color(0.2f, 0.6f, 1f));
        mGrass = Mat("Grass", new Color(0.45f, 0.62f, 0.35f));
        mGrass2 = Mat("Grass2", new Color(0.5f, 0.66f, 0.38f));
        mStone = Mat("Stone", new Color(0.66f, 0.64f, 0.6f));
        mRoad = Mat("Road", new Color(0.78f, 0.72f, 0.6f));
        mRiverBed = Mat("RiverBed", new Color(0.3f, 0.28f, 0.24f));
        mWater = Mat("Water", new Color(0.25f, 0.55f, 0.85f, 0.7f), null, true);
        mHouse = Mat("House", new Color(0.92f, 0.88f, 0.8f));
        mRoof = Mat("Roof", new Color(0.65f, 0.25f, 0.2f));
        mRoof2 = Mat("Roof2", new Color(0.3f, 0.4f, 0.6f));
        mFrame = Mat("Frame", new Color(0.3f, 0.22f, 0.16f));
        mCeiling = Mat("Ceiling", new Color(0.72f, 0.66f, 0.58f));
        mAwningA = Mat("AwningA", new Color(0.18f, 0.45f, 0.32f));
        mAwningB = Mat("AwningB", new Color(0.93f, 0.9f, 0.82f));
        mLampShade = Mat("LampShade", new Color(0.2f, 0.18f, 0.16f));
        mBulb = Mat("Bulb", new Color(1f, 0.9f, 0.7f), new Color(1f, 0.78f, 0.5f) * 1.5f);
    }

    static Material Mat(string name, Color c, Color? emission = null, bool transparent = false)
    {
        string p = $"{MatDir}/M_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, p);
        }
        m.SetColor("_BaseColor", c);
        m.color = c;
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
        }
        if (transparent)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material TextMaterial()
    {
        var sh = Shader.Find("VRPark/Text3D");
        if (!sh) return null;
        string p = MatDir + "/M_Text3D.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        m.mainTexture = font.material.mainTexture;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// 삼각 기둥(박공 지붕). 바닥 폭 1(z), 높이 1(y), 길이 1(x). 바닥면 중심이 원점
    static Mesh PrismMesh()
    {
        string p = MeshDir + "/Prism.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(p);
        Vector3 a0 = new Vector3(-0.5f, 0f, -0.5f), b0 = new Vector3(-0.5f, 0f, 0.5f), c0 = new Vector3(-0.5f, 1f, 0f);
        Vector3 a1 = new Vector3(0.5f, 0f, -0.5f), b1 = new Vector3(0.5f, 0f, 0.5f), c1 = new Vector3(0.5f, 1f, 0f);
        var v = new System.Collections.Generic.List<Vector3>();
        var tr = new System.Collections.Generic.List<int>();
        void Tri(Vector3 x, Vector3 y, Vector3 z) { int i = v.Count; v.Add(x); v.Add(y); v.Add(z); tr.Add(i); tr.Add(i + 1); tr.Add(i + 2); }
        void Quad(Vector3 x, Vector3 y, Vector3 z, Vector3 w) { Tri(x, y, z); Tri(x, z, w); }
        Tri(a0, b0, c0);            // 서쪽 박공 (-x)
        Tri(a1, c1, b1);            // 동쪽 박공 (+x)
        Quad(a0, c0, c1, a1);       // 남쪽 경사면
        Quad(b0, b1, c1, c0);       // 북쪽 경사면
        Quad(a0, a1, b1, b0);       // 바닥
        var mesh = existing ? existing : new Mesh { name = "Prism" };
        mesh.Clear();
        mesh.SetVertices(v);
        mesh.SetTriangles(tr, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (!existing) AssetDatabase.CreateAsset(mesh, p); else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int i = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, i));
        AssetDatabase.CreateFolder(path.Substring(0, i), path.Substring(i + 1));
    }

    static Transform Group(string name, Transform parent = null)
    {
        var go = new GameObject(name);
        if (parent) go.transform.SetParent(parent, false);
        return go.transform;
    }

    static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Material m, bool collider = true, PrimitiveType type = PrimitiveType.Cube)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = type == PrimitiveType.Cylinder ? new Vector3(size.x, size.y * 0.5f, size.z) : size;
        if (m) go.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    /// 이름표. yaw 0 = 남쪽(-z)에서 북쪽을 볼 때 읽힘
    static void Label(string text, Transform parent, Vector3 pos, float yaw, float charSize, Color color)
    {
        var go = new GameObject("Label_" + text);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.font = font;
        tm.fontSize = 64;
        tm.characterSize = charSize;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
        go.GetComponent<MeshRenderer>().sharedMaterial = textMat ? textMat : font.material;
        if (textMat) go.AddComponent<Text3DFix>();
    }

    static void AddArea(GameObject go)
    {
        var area = go.AddComponent<TeleportationArea>();
        area.interactionLayers = teleportMask;
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            var r = FindDeep(c, name);
            if (r) return r;
        }
        return null;
    }
}
