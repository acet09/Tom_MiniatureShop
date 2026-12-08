using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using VRPark;

/// <summary>
/// Tools > Miniature > Build Street (주변 번화가)
/// 수리점 주변 번화가를 "--STREET (주변 번화가)--" 루트 아래에 만든다. 이미 있으면 지우고 다시 만든다.
/// 수리점 씬의 다른 부분은 건드리지 않는다 (Undo 한 번으로 되돌릴 수 있음).
///
/// 배치 (1 unit = 1m, 수리점 정면 = 동쪽 +x)
///  - 서쪽 인도 x 5.15 ~ 8.5 / 차도 x 8.5 ~ 15.5 (남북) / 동쪽 인도 x 15.5 ~ 18.5
///  - 골목(동서 방향 차도) z 24 ~ 31
///  - 서쪽 상점 정면은 x = 5.15 (동쪽을 봄), 동쪽 상점 정면은 x = 18.5 (서쪽을 봄)
/// 상점은 Palmov 에셋(피자집, 우체국, 주택, 시청) + 직접 만든 상점(Shop 함수)으로 구성
/// </summary>
public static class MiniatureStreetBuilder
{
    const string RootName = "--STREET (주변 번화가)--";
    const string MatDir = "Assets/_Miniature/Materials/Street";
    const string PK = "Assets/Palmov Island/Low Poly Houses Free Pack/Prefabs/";
    const string SA = "Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets";

    const float WestFront = 5.15f, WestCurb = 8.5f, EastCurb = 15.5f, EastFront = 18.5f;
    const float RoadTop = -0.12f;
    const float SideZ0 = 24f, SideZ1 = 31f;
    const float StreetZ0 = -50f, StreetZ1 = 50f;

    static Font font;
    static Material textMat;
    static Mesh prism;
    static InteractionLayerMask teleportMask;
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    [MenuItem("Tools/Miniature/Build Street (주변 번화가)")]
    public static void BuildMenu()
    {
        var root = Build();
        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
    }

    public static GameObject Build()
    {
        var old = GameObject.Find(RootName);
        if (old) Undo.DestroyObjectImmediate(old);

        EnsureFolder(MatDir);
        mats.Clear();
        font = Miniature.KoreanFont.Get();
        textMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Miniature/Materials/M_Text3D.mat");
        prism = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Miniature/Meshes/Prism.asset");
        var areaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SA + "/DemoSceneAssets/Prefabs/Teleport/Teleport Area.prefab");
        var areaComp = areaPrefab ? areaPrefab.GetComponentInChildren<TeleportationArea>(true) : null;
        teleportMask = areaComp ? areaComp.interactionLayers : InteractionLayerMask.GetMask("Teleport");

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Street");
        var t = root.transform;

        BuildGround(Group("Ground (도로·인도)", t));
        BuildShops(Group("Shops (상점)", t));
        BuildProps(Group("Props (가로등·나무·벤치)", t));
        BuildCars(Group("Cars (주차된 차)", t));

        AssetDatabase.SaveAssets();
        ReinitGpuResidentDrawer();
        Debug.Log("[Miniature] Street built");
        return root;
    }

    // =====================================================================
    // 도로 · 인도 · 블록 바닥
    // =====================================================================
    static void BuildGround(Transform g)
    {
        var mBlock = M("Paving", new Color(0.66f, 0.64f, 0.6f));
        var mWalk = M("Sidewalk", new Color(0.8f, 0.76f, 0.7f));
        var mCurb = M("Curb", new Color(0.88f, 0.88f, 0.86f));
        var mRoad = M("Asphalt", new Color(0.22f, 0.22f, 0.24f));
        var mLine = M("RoadLine", new Color(0.95f, 0.95f, 0.9f));
        var mYellow = M("RoadLineYellow", new Color(0.95f, 0.78f, 0.2f));

        // 블록 바닥 (건물이 서는 곳). 수리점 바닥(윗면 0)과 겹치지 않게 살짝 낮춤
        float bTop = -0.005f;
        Area(Slab("Block_West_S", g, -60f, WestFront, StreetZ0 - 10f, SideZ0, bTop, mBlock));
        Area(Slab("Block_West_N", g, -60f, WestFront, SideZ1, StreetZ1 + 10f, bTop, mBlock));
        Area(Slab("Block_East_S", g, EastFront, 80f, StreetZ0 - 10f, SideZ0, bTop, mBlock));
        Area(Slab("Block_East_N", g, EastFront, 80f, SideZ1, StreetZ1 + 10f, bTop, mBlock));

        // 인도 (골목에서 끊김) + 연석
        foreach (var seg in new[] { new Vector2(StreetZ0 - 10f, SideZ0), new Vector2(SideZ1, StreetZ1 + 10f) })
        {
            Area(Slab("Sidewalk_West", g, WestFront, WestCurb - 0.25f, seg.x, seg.y, 0f, mWalk));
            Slab("Curb_West", g, WestCurb - 0.25f, WestCurb, seg.x, seg.y, 0.02f, mCurb);
            Area(Slab("Sidewalk_East", g, EastCurb + 0.25f, EastFront, seg.x, seg.y, 0f, mWalk));
            Slab("Curb_East", g, EastCurb, EastCurb + 0.25f, seg.x, seg.y, 0.02f, mCurb);
        }

        // 차도
        Area(Slab("Road_Main", g, WestCurb, EastCurb, StreetZ0 - 10f, StreetZ1 + 10f, RoadTop, mRoad));
        Area(Slab("Road_Side_W", g, -60f, WestCurb, SideZ0, SideZ1, RoadTop, mRoad));
        Area(Slab("Road_Side_E", g, EastCurb, 80f, SideZ0, SideZ1, RoadTop, mRoad));

        // 중앙선(노란 실선 2줄) + 횡단보도
        float cx = (WestCurb + EastCurb) / 2f;
        foreach (var seg in new[] { new Vector2(StreetZ0 - 10f, SideZ0 - 4f), new Vector2(SideZ1 + 4f, StreetZ1 + 10f) })
            foreach (var off in new[] { -0.12f, 0.12f })
                Mark("CenterLine", g, cx + off, (seg.x + seg.y) / 2f, 0.1f, seg.y - seg.x, mYellow);
        Crosswalk("Crosswalk_Shop", g, -6.2f, mLine);          // 수리점 손님 문 앞
        Crosswalk("Crosswalk_SideS", g, SideZ0 - 2.2f, mLine);
        Crosswalk("Crosswalk_SideN", g, SideZ1 + 2.2f, mLine);
        // 골목 중앙선 (흰 점선)
        for (float x = -55f; x < 78f; x += 4f)
            if (x + 2f < WestCurb || x > EastCurb)
                Mark("SideDash", g, x + 1f, (SideZ0 + SideZ1) / 2f, 2f, 0.12f, mLine);
    }

    static void Crosswalk(string name, Transform g, float zc, Material m)
    {
        var c = Group(name, g);
        for (float x = WestCurb + 0.5f; x < EastCurb - 0.3f; x += 0.9f)
            Mark("Stripe", c, x + 0.25f, zc, 0.5f, 2.6f, m);
    }

    // =====================================================================
    // 상점
    // =====================================================================
    static void BuildShops(Transform g)
    {
        // ---- 서쪽 (수리점과 같은 줄, 동쪽을 봄) ----
        Shop(g, "카페 모모", true, 7.7f, 7.0f, 8f, 2, C(0.88f, 0.8f, 0.66f), C(0.5f, 0.3f, 0.2f), C(0.95f, 0.9f, 0.8f), Roof.Flat, C(0.35f, 0.22f, 0.15f));
        Asset(g, "피자집 (Palmov)", "Houses/pizzeria house", true, 16.4f, 6.79f);
        Shop(g, "서점", true, 35.5f, 7.0f, 9f, 3, C(0.25f, 0.42f, 0.36f), null, null, Roof.Gable, C(0.15f, 0.25f, 0.2f));
        Shop(g, "백화점", true, 44.2f, 9.0f, 10f, 4, C(0.78f, 0.76f, 0.82f), null, null, Roof.Parapet, C(0.55f, 0.15f, 0.3f), bigGlass: true);
        Shop(g, "꽃집", true, -7.2f, 5.8f, 7f, 2, C(0.94f, 0.74f, 0.78f), C(0.25f, 0.55f, 0.35f), C(0.97f, 0.97f, 0.95f), Roof.Gable, C(0.3f, 0.5f, 0.32f));
        Shop(g, "빵집", true, -14.4f, 7.4f, 8f, 2, C(0.96f, 0.86f, 0.56f), C(0.8f, 0.2f, 0.18f), C(0.97f, 0.95f, 0.9f), Roof.Flat, C(0.6f, 0.35f, 0.15f));
        Asset(g, "우체국 (Palmov)", "Houses/post office", true, -24.6f, 8.19f);
        Shop(g, "편의점", true, -34.4f, 8.0f, 9f, 1, C(0.94f, 0.94f, 0.94f), null, null, Roof.Parapet, C(0.15f, 0.35f, 0.75f), bigGlass: true);

        // ---- 동쪽 (맞은편, 서쪽을 봄) ----
        Shop(g, "약국", false, -34.4f, 8.0f, 8f, 2, C(0.86f, 0.9f, 0.92f), null, null, Roof.Flat, C(0.15f, 0.55f, 0.35f));
        Asset(g, "레스토랑 (Palmov 주택)", "Houses/cute house", false, -23.6f, 8.3f);
        Shop(g, "장난감 가게", false, -12.6f, 8.0f, 9f, 3, C(0.42f, 0.62f, 0.86f), C(0.98f, 0.8f, 0.2f), C(0.9f, 0.25f, 0.2f), Roof.Flat, C(0.9f, 0.3f, 0.2f));
        Shop(g, "시계방", false, -4.0f, 7.0f, 8f, 2, C(0.6f, 0.32f, 0.25f), C(0.45f, 0.1f, 0.12f), C(0.95f, 0.9f, 0.8f), Roof.Gable, C(0.2f, 0.15f, 0.12f));
        Shop(g, "옷가게", false, 4.2f, 7.4f, 9f, 3, C(0.95f, 0.95f, 0.92f), C(0.12f, 0.12f, 0.12f), C(0.97f, 0.97f, 0.97f), Roof.Parapet, C(0.12f, 0.12f, 0.12f), bigGlass: true);
        Shop(g, "문구점", false, 11.9f, 6.2f, 8f, 2, C(0.62f, 0.82f, 0.66f), C(0.95f, 0.55f, 0.2f), C(0.97f, 0.97f, 0.95f), Roof.Gable, C(0.85f, 0.45f, 0.15f));
        Shop(g, "분식집", false, 18.7f, 5.6f, 7f, 2, C(0.96f, 0.62f, 0.36f), C(0.85f, 0.15f, 0.15f), C(0.98f, 0.85f, 0.25f), Roof.Flat, C(0.8f, 0.1f, 0.1f));
        Asset(g, "시청 (Palmov)", "Houses/city hall", false, 40.5f, 12.26f);
    }

    enum Roof { Flat, Parapet, Gable }

    static Color C(float r, float g, float b) => new Color(r, g, b);

    /// 에셋 건물. 에셋 정면 = 로컬 +z → west 면 yaw 90(+x), east 면 yaw -90(-x)
    static void Asset(Transform parent, string name, string path, bool west, float zc, float depth)
    {
        var p = AssetDatabase.LoadAssetAtPath<GameObject>(PK + path + ".prefab");
        if (!p) { Debug.LogWarning("[Miniature] asset not found: " + path); return; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(p, parent);
        go.name = name;
        float x = west ? WestFront - depth / 2f : EastFront + depth / 2f;
        go.transform.localPosition = new Vector3(x, 0f, zc);
        go.transform.localRotation = Quaternion.Euler(0f, west ? 90f : -90f, 0f);
    }

    /// 직접 만드는 상점. 로컬 정면 = +z (폭 w = x, 깊이 d = z), 1층 3.6m + 위층 3m
    static void Shop(Transform parent, string name, bool west, float zc, float w, float d, int floors,
        Color facade, Color? awningA, Color? awningB, Roof roof, Color signColor, bool bigGlass = false)
    {
        var g = Group("Shop_" + name, parent);
        float x = west ? WestFront - d / 2f : EastFront + d / 2f;
        g.localPosition = new Vector3(x, 0f, zc);
        g.localRotation = Quaternion.Euler(0f, west ? 90f : -90f, 0f);

        var mFacade = M("Facade_" + name, facade);
        var mTrim = M("Trim", new Color(0.93f, 0.92f, 0.88f));
        var mGlass = MGlass();
        var mDarkGlass = M("WindowDark", new Color(0.18f, 0.24f, 0.3f));
        var mDoor = M("ShopDoor", new Color(0.3f, 0.2f, 0.14f));
        var mSign = M("Sign_" + name, signColor);

        const float g1 = 3.6f, fh = 3.0f;
        float h = g1 + fh * (floors - 1);
        float fz = d / 2f; // 정면 z

        Box("Body", g, new Vector3(0f, (h - 0.15f) / 2f, 0f), new Vector3(w, h + 0.15f, d), mFacade, true);

        // 1층 정면: 진열창 + 문 + 하단 걸레받이
        float doorW = 1.1f, doorX = w / 2f - 0.5f - doorW / 2f;
        float glassL = -w / 2f + 0.35f, glassR = doorX - doorW / 2f - 0.25f;
        float glassBottom = bigGlass ? 0.15f : 0.6f, glassTop = 2.7f;
        Box("ShopGlass", g, new Vector3((glassL + glassR) / 2f, (glassBottom + glassTop) / 2f, fz + 0.01f), new Vector3(glassR - glassL, glassTop - glassBottom, 0.04f), mGlass, false);
        Box("ShopGlass_Back", g, new Vector3((glassL + glassR) / 2f, (glassBottom + glassTop) / 2f, fz - 0.02f), new Vector3(glassR - glassL, glassTop - glassBottom, 0.02f), M("ShopInterior", new Color(0.95f, 0.88f, 0.7f), new Color(0.6f, 0.5f, 0.35f)), false);
        Box("ShopGlass_Frame", g, new Vector3((glassL + glassR) / 2f, glassTop + 0.05f, fz + 0.04f), new Vector3(glassR - glassL + 0.1f, 0.1f, 0.06f), mTrim, false);
        if (!bigGlass) Box("Kickplate", g, new Vector3((glassL + glassR) / 2f, glassBottom / 2f, fz + 0.03f), new Vector3(glassR - glassL + 0.1f, glassBottom, 0.06f), mTrim, false);
        Box("Door", g, new Vector3(doorX, 1.15f, fz + 0.02f), new Vector3(doorW, 2.3f, 0.05f), bigGlass ? mGlass : mDoor, false);
        Box("Door_Frame", g, new Vector3(doorX, 2.35f, fz + 0.04f), new Vector3(doorW + 0.12f, 0.1f, 0.06f), mTrim, false);

        // 간판 띠 (1층 위)
        float signY = g1 - 0.42f;
        Box("SignBoard", g, new Vector3(0f, signY, fz + 0.08f), new Vector3(w - 0.3f, 0.6f, 0.12f), mSign, false);
        Text(name, g, new Vector3(0f, signY, fz + 0.15f), 0.055f, Color.white);

        // 어닝 (선택)
        if (awningA.HasValue)
        {
            var mA = M("Awning_" + name + "_A", awningA.Value);
            var mB = M("Awning_" + name + "_B", awningB ?? Color.white);
            float aw = glassR - glassL + 0.4f, ad = 1.0f, drop = 0.35f;
            float tilt = Mathf.Atan2(drop, ad) * Mathf.Rad2Deg, slant = Mathf.Sqrt(ad * ad + drop * drop);
            var a = Group("Awning", g);
            a.localPosition = new Vector3((glassL + glassR) / 2f, glassTop + 0.4f, fz);
            var can = Group("Canopy", a);
            can.localRotation = Quaternion.Euler(tilt, 0f, 0f); // 로컬 +z(바깥)으로 갈수록 낮아짐
            int n = Mathf.Max(4, Mathf.RoundToInt(aw / 0.4f));
            float sw = aw / n;
            for (int i = 0; i < n; i++)
            {
                float sx = -aw / 2f + sw * (i + 0.5f);
                Box("Stripe", can, new Vector3(sx, 0f, slant / 2f), new Vector3(sw, 0.03f, slant), i % 2 == 0 ? mA : mB, false);
                Box("Flap", a, new Vector3(sx, -drop - 0.1f, ad), new Vector3(sw, 0.2f, 0.02f), i % 2 == 0 ? mA : mB, false);
            }
        }

        // 위층 창문
        int nWin = Mathf.Max(1, Mathf.FloorToInt((w - 0.6f) / 1.7f));
        float span = w - 1.2f;
        for (int f = 1; f < floors; f++)
        {
            float wy = g1 + fh * (f - 1) + 1.55f;
            for (int i = 0; i < nWin; i++)
            {
                float wx = nWin == 1 ? 0f : -span / 2f + span * i / (nWin - 1);
                Box("Window", g, new Vector3(wx, wy, fz + 0.01f), new Vector3(1.0f, 1.4f, 0.04f), mDarkGlass, false);
                Box("Window_Sill", g, new Vector3(wx, wy - 0.75f, fz + 0.06f), new Vector3(1.2f, 0.08f, 0.12f), mTrim, false);
            }
            Box("FloorBand", g, new Vector3(0f, g1 + fh * (f - 1) + 0.05f, fz + 0.03f), new Vector3(w, 0.1f, 0.06f), mTrim, false);
        }

        // 지붕
        switch (roof)
        {
            case Roof.Flat:
                Box("Cornice", g, new Vector3(0f, h + 0.1f, 0f), new Vector3(w + 0.3f, 0.2f, d + 0.3f), mTrim, false);
                break;
            case Roof.Parapet:
                Box("Parapet_F", g, new Vector3(0f, h + 0.4f, fz - 0.1f), new Vector3(w, 0.8f, 0.2f), mFacade, false);
                Box("Parapet_B", g, new Vector3(0f, h + 0.4f, -fz + 0.1f), new Vector3(w, 0.8f, 0.2f), mFacade, false);
                Box("Parapet_L", g, new Vector3(-w / 2f + 0.1f, h + 0.4f, 0f), new Vector3(0.2f, 0.8f, d), mFacade, false);
                Box("Parapet_R", g, new Vector3(w / 2f - 0.1f, h + 0.4f, 0f), new Vector3(0.2f, 0.8f, d), mFacade, false);
                Box("Parapet_Cap", g, new Vector3(0f, h + 0.83f, fz - 0.1f), new Vector3(w + 0.1f, 0.08f, 0.3f), mTrim, false);
                break;
            case Roof.Gable:
                if (prism)
                {
                    var r = new GameObject("Roof_Gable");
                    r.transform.SetParent(g, false);
                    r.transform.localPosition = new Vector3(0f, h, 0f);
                    r.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // 용마루를 앞뒤(z) 방향으로 → 정면에 박공
                    r.transform.localScale = new Vector3(d + 0.5f, 2.2f, w + 0.4f);
                    r.AddComponent<MeshFilter>().sharedMesh = prism;
                    r.AddComponent<MeshRenderer>().sharedMaterial = M("ShopRoof_" + name, Color.Lerp(signColor, new Color(0.4f, 0.25f, 0.2f), 0.4f));
                }
                break;
        }
    }

    // =====================================================================
    // 소품: 가로등, 가로수, 벤치, 휴지통, 화분, 카페 테라스
    // =====================================================================
    static void BuildProps(Transform g)
    {
        for (float z = -45f; z <= 45f; z += 10f)
        {
            if (z > SideZ0 - 2f && z < SideZ1 + 2f) continue;
            Prop(g, "Environment/lamppost", "Lamppost_W", new Vector3(WestCurb - 0.6f, 0f, z), 0f, 1.4f);
            Prop(g, "Environment/lamppost", "Lamppost_E", new Vector3(EastCurb + 0.6f, 0f, z + 5f), 0f, 1.4f);
        }
        foreach (var z in new[] { -42f, -19.5f, 13.5f, 40f })
            Prop(g, "Trees/round tree", "Tree_W", new Vector3(WestCurb - 0.9f, 0f, z), z * 7f, 0.5f);
        foreach (var z in new[] { -38.5f, -17.5f, 8.5f, 45f })
            Prop(g, "Trees/round tree", "Tree_E", new Vector3(EastCurb + 0.9f, 0f, z), z * 5f, 0.5f);

        // 벤치 (길 방향으로 길게)
        Prop(g, "Environment/bench", "Bench_W", new Vector3(WestCurb - 1.0f, 0f, 21.5f), 90f, 1f);
        Prop(g, "Environment/bench", "Bench_E", new Vector3(EastCurb + 1.0f, 0f, -33f), -90f, 1f);
        Prop(g, "Environment/bench", "Bench_E2", new Vector3(EastCurb + 1.0f, 0f, 33.5f), -90f, 1f);

        // 휴지통, 화분 (수리점 손님 문 양옆 포함)
        Prop(g, "Environment/trash can", "TrashCan", new Vector3(WestCurb - 0.6f, 0f, -3.2f), 0f, 1f);
        Prop(g, "Environment/trash can", "TrashCan", new Vector3(EastCurb + 0.6f, 0f, 1.5f), 0f, 1f);
        Prop(g, "Environment/trash can", "TrashCan", new Vector3(WestCurb - 0.6f, 0f, 27.5f + 6f), 0f, 1f);
        Prop(g, "Trees/potted tree", "Pot_ShopDoor", new Vector3(WestFront + 0.5f, 0f, -2.85f), 0f, 0.8f);
        Prop(g, "Trees/potted tree", "Pot_Cafe", new Vector3(WestFront + 0.5f, 0f, 4.6f), 0f, 0.8f);
        Prop(g, "Trees/potted tree", "Pot_Book", new Vector3(WestFront + 0.5f, 0f, 32.4f), 0f, 0.8f);

        // 카페 테라스
        var terrace = Group("Cafe_Terrace", g);
        foreach (var z in new[] { 6.6f, 9.4f })
        {
            Prop(terrace, "Environment/table", "Table", new Vector3(6.9f, 0f, z), 0f, 0.9f);
            Prop(terrace, "Environment/chair", "Chair", new Vector3(6.9f, 0f, z - 0.8f), 0f, 0.9f);
            Prop(terrace, "Environment/chair", "Chair", new Vector3(6.9f, 0f, z + 0.8f), 180f, 0.9f);
        }

        // 화단 (편의점 앞 / 시청 앞)
        Prop(g, "Plants/bush 1", "Bush_CityHall", new Vector3(EastFront - 0.5f, 0f, 40.5f), 90f, 0.9f);
    }

    static void Prop(Transform parent, string path, string name, Vector3 pos, float yaw, float scale)
    {
        var p = AssetDatabase.LoadAssetAtPath<GameObject>(PK + path + ".prefab");
        if (!p) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(p, parent);
        go.name = name;
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * scale;
    }

    // =====================================================================
    // 주차된 차 (직접 제작: 차체 + 캐빈 + 바퀴 4개)
    // =====================================================================
    static void BuildCars(Transform g)
    {
        Car(g, "Car_Red", new Vector3(WestCurb + 1.3f, 0f, -17f), 180f, C(0.8f, 0.15f, 0.15f));
        Car(g, "Car_Blue", new Vector3(WestCurb + 1.3f, 0f, 11.5f), 180f, C(0.2f, 0.35f, 0.75f));
        Car(g, "Car_Taxi", new Vector3(EastCurb - 1.3f, 0f, -27f), 0f, C(0.95f, 0.75f, 0.15f));
        Car(g, "Car_White", new Vector3(EastCurb - 1.3f, 0f, 14.5f), 0f, C(0.92f, 0.92f, 0.9f));
        Car(g, "Car_Green", new Vector3(EastCurb - 1.3f, 0f, 36.5f), 0f, C(0.25f, 0.5f, 0.35f));
    }

    static void Car(Transform parent, string name, Vector3 pos, float yaw, Color color)
    {
        var c = Group(name, parent);
        c.localPosition = new Vector3(pos.x, RoadTop, pos.z);
        c.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var mBody = M(name + "_Paint", color);
        var mGlass = M("CarGlass", new Color(0.2f, 0.28f, 0.35f));
        var mTire = M("Tire", new Color(0.08f, 0.08f, 0.08f));
        var mLight = M("HeadLight", new Color(1f, 0.95f, 0.8f), new Color(0.4f, 0.38f, 0.3f));
        Box("Body", c, new Vector3(0f, 0.65f, 0f), new Vector3(1.8f, 0.7f, 4.2f), mBody, true);
        Box("Cabin", c, new Vector3(0f, 1.25f, -0.2f), new Vector3(1.6f, 0.55f, 2.2f), mBody, false);
        Box("Glass_F", c, new Vector3(0f, 1.25f, 0.92f), new Vector3(1.5f, 0.45f, 0.02f), mGlass, false);
        Box("Glass_B", c, new Vector3(0f, 1.25f, -1.32f), new Vector3(1.5f, 0.45f, 0.02f), mGlass, false);
        Box("Glass_L", c, new Vector3(-0.81f, 1.25f, -0.2f), new Vector3(0.02f, 0.42f, 2.0f), mGlass, false);
        Box("Glass_R", c, new Vector3(0.81f, 1.25f, -0.2f), new Vector3(0.02f, 0.42f, 2.0f), mGlass, false);
        foreach (var sx in new[] { -0.7f, 0.7f })
        {
            Box("HeadLight", c, new Vector3(sx, 0.75f, 2.11f), new Vector3(0.3f, 0.15f, 0.02f), mLight, false);
            foreach (var sz in new[] { -1.35f, 1.35f })
            {
                var w = Box("Wheel", c, new Vector3(sx * 1.2f, 0.33f, sz), new Vector3(0.66f, 0.25f, 0.66f), mTire, false, PrimitiveType.Cylinder);
                w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
        }
    }

    // =====================================================================
    // helpers
    // =====================================================================
    static Material M(string name, Color c, Color? emission = null)
    {
        string key = name;
        if (mats.TryGetValue(key, out var cached)) return cached;
        string safe = name.Replace(" ", "_").Replace("(", "").Replace(")", "");
        string p = $"{MatDir}/M_{safe}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            AssetDatabase.CreateAsset(m, p);
        }
        m.SetColor("_BaseColor", c);
        m.color = c;
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
        }
        EditorUtility.SetDirty(m);
        mats[key] = m;
        return m;
    }

    static Material MGlass()
    {
        var g = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Miniature/Materials/M_Glass.mat");
        return g ? g : M("GlassFallback", new Color(0.6f, 0.75f, 0.85f));
    }

    static GameObject Slab(string name, Transform parent, float x0, float x1, float z0, float z1, float top, Material m)
    {
        const float th = 0.5f;
        return Box(name, parent, new Vector3((x0 + x1) / 2f, top - th / 2f, (z0 + z1) / 2f), new Vector3(x1 - x0, th, z1 - z0), m, true);
    }

    static void Mark(string name, Transform parent, float x, float z, float sx, float sz, Material m)
    {
        Box(name, parent, new Vector3(x, RoadTop + 0.005f, z), new Vector3(sx, 0.01f, sz), m, false);
    }

    static void Area(GameObject go)
    {
        var a = go.AddComponent<TeleportationArea>();
        a.interactionLayers = teleportMask;
    }

    static void Text(string text, Transform parent, Vector3 pos, float charSize, Color color)
    {
        var go = new GameObject("Sign_" + text);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // 로컬 +z(정면 밖)에서 읽힘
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

    static Transform Group(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Material m, bool collider, PrimitiveType type = PrimitiveType.Cube)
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

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int i = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, i));
        AssetDatabase.CreateFolder(path.Substring(0, i), path.Substring(i + 1));
    }

    /// 에디터에서 GPU Resident Drawer 가 지운 오브젝트를 계속 그리는 문제를 피하기 위해 다시 초기화
    public static void ReinitGpuResidentDrawer()
    {
        foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = asm.GetType("UnityEngine.Rendering.GPUResidentDrawer");
            if (t == null) continue;
            var m = t.GetMethod("Reinitialize", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (m != null && m.GetParameters().Length == 0) m.Invoke(null, null);
            return;
        }
    }
}
