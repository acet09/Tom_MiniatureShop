using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using VRPark;
using Object = UnityEngine.Object;
using Random = System.Random;

/// <summary>
/// Tools > Miniature > Build Workshop Props (공방 꾸미기)
/// "미니어처 수리점" 분위기로 공방 내부를 꾸민다 (Factory Tools 에셋 + 기본 도형 + 로우폴리 미니어처 모델).
/// 진열장 안의 미니어처는 MiniatureModelsBuilder 가 채운다 (여기서는 LED 만).
/// 다시 실행하면 "--WORKSHOP 소품 (Props)--" 를 지우고 새로 만든다.
/// 건드리지 않는 것: 작업대 위 디오라마·진입 핀, 공구세트(ToolSet), --TRAVEL--, --XR--
/// 개발용 표시(물건 이름 글자, 1.8m 기준 인형, 진열장 회색 상자)는 HideDevMarkers 로 숨김/표시.
/// </summary>
public static class WorkshopPropsBuilder
{
    const string RootName = "--WORKSHOP 소품 (Props)--";
    const string MatDir = "Assets/_Miniature/Materials/Props";
    const string TexDir = "Assets/_Miniature/Textures";
    const string BaseMatDir = "Assets/_Miniature/Materials";
    const string FT = "Assets/Factory Tools/Prefabs/";

    /// 개발용 표시 숨기기 (false 로 바꾸고 다시 실행하면 다시 보임)
    public static bool HideDevMarkers = true;

    static Mesh prism;
    static Random rnd;
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    static int count;

    [MenuItem("Tools/Miniature/Build Workshop Props (공방 꾸미기)")]
    public static void Menu()
    {
        var root = Build();
        if (root)
        {
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
        }
    }

    public static GameObject Build()
    {
        var ws = GameObject.Find("--WORKSHOP (수리점)--");
        if (!ws) { Debug.LogError("[Props] --WORKSHOP (수리점)-- 가 없습니다"); return null; }

        var old = GameObject.Find(RootName);
        if (old) Undo.DestroyObjectImmediate(old);
        foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == "Hammer" && PrefabUtility.IsPartOfPrefabInstance(go)) Undo.DestroyObjectImmediate(go); // 테스트로 꺼내 둔 망치

        EnsureFolder(MatDir);
        EnsureFolder(TexDir);
        prism = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Miniature/Meshes/Prism.asset");
        rnd = new Random(1124);
        count = 0;
        InitMats();

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Workshop Props");
        var t = root.transform;

        WorkZone(G("1_수리 작업 구역 (서쪽 벽)", t));
        StorageZone(G("2_보관 구역 (남쪽 벽)", t));
        CustomerZone(G("3_손님 구역 (계산대·수리 테이블·수리 완료 선반)", t));
        SafetyZone(G("4_안전 구역 (소화기)", t));
        DisplayCases(G("5_진열장 LED", t), ws.transform);
        WallDecor(G("6_벽 장식 (포스터·도면)", t));
        Lights(G("7_조명", t));

        DevMarkers(ws.transform, HideDevMarkers);
        var toolLabel = FindIn(ws.transform, "Label_공구세트");
        if (toolLabel && !toolLabel.GetComponent<Miniature.FaceCamera>()) Undo.AddComponent<Miniature.FaceCamera>(toolLabel.gameObject);
        SetStatic(root);

        AssetDatabase.SaveAssets();
        MiniatureStreetBuilder.ReinitGpuResidentDrawer();
        Debug.Log($"[Props] 공방 꾸미기 완료: 오브젝트 {count}개");
        return root;
    }

    // ==================================================================
    // 1. 수리 작업 구역 — 서쪽 벽: 타공판·공구걸이·걸린 공구·뒤 작업대·부품 서랍·스탠드·공구 수납장
    // ==================================================================
    static void WorkZone(Transform t)
    {
        // 타공판
        var pb = G("Pegboard (타공판)", t, V(-4.985, 1.65, -1.15));
        Box("Board", pb, V(0, 0, 0), V(0.025, 1.2, 2.6), M("pegboard"));
        Box("Frame_T", pb, V(0.006, 0.62, 0), V(0.04, 0.04, 2.66), M("woodDark"));
        Box("Frame_B", pb, V(0.006, -0.62, 0), V(0.04, 0.04, 2.66), M("woodDark"));
        Box("Frame_S", pb, V(0.006, 0, 1.31), V(0.04, 1.28, 0.04), M("woodDark"));
        Box("Frame_N", pb, V(0.006, 0, -1.31), V(0.04, 1.28, 0.04), M("woodDark"));
        // 타공판 위 선반 (미니 집·화분)
        Box("TopShelf", pb, V(0.13, 0.75, 0), V(0.26, 0.03, 2.6), M("woodMid"));
        foreach (var z in new[] { -1.1, 0.0, 1.1 })
            Box("Bracket", pb, V(0.09, 0.69, z), V(0.17, 0.1, 0.025), M("woodDark"));
        float shelfY = 1.65f + 0.75f + 0.015f;
        LPM(t, "Church_Stone", V(-4.86, shelfY, -2.2), -90, 0.8);
        Plant(t, V(-4.86, shelfY, -1.75), 0.9, M("potWhite"));
        LPM(t, "Cottage_B", V(-4.86, shelfY, -1.3), -90, 0.9);
        LPM(t, "Sailboat_Red", V(-4.86, shelfY, -0.8), 0, 0.75);
        LPM(t, "Sedan_Green", V(-4.86, shelfY, -0.35), 90, 0.8);
        Plant(t, V(-4.86, shelfY, 0.0), 1.0, M("terracotta"));
        Ivy(t, V(-4.74, shelfY, 0.0), 6);
        Ivy(t, V(-4.74, shelfY, -1.7), 4);

        // 공구걸이 (에셋, 공구 포함)
        var rack = Prefab("HookToolRack", t, V(-4.9, 1.3, -0.55), 90);
        if (rack) Snap(rack, minX: -4.97f, minY: 1.22f, cz: -0.6f);

        // 타공판에 걸린 공구들
        string[] hang = { "Pliers", "WireCutters", "Scissors", "Screwdriver", "Screwdriver", "Wrench", "WrenchsOO", "WrenchsUO", "WrenchsUU", "Hammer" };
        for (int i = 0; i < hang.Length; i++)
        {
            float z = -2.3f + i * 0.105f;
            var go = Prefab(hang[i], t, V(-4.9, 1.6, z), 0);
            if (!go) continue;
            var b = WB(go);
            float yaw = b.size.x > b.size.z ? 90f : 0f; // 넓은 면이 방 쪽을 보게
            go.transform.rotation = Quaternion.Euler((float)(rnd.NextDouble() * 10 - 5), yaw, 0f);
            Snap(go, minX: -4.968f, cy: i % 3 == 0 ? 1.55f : 1.62f, cz: z);
            var tb = WB(go);
            Cyl("Peg", t, V(-4.94, tb.max.y + 0.015, z), 0.008, 0.06, M("metal"), V(0, 0, 90));
        }

        // 뒤쪽 작업대 (에셋)
        var bench = Prefab("WoodenWorkbench", t, V(-4.48, 0, -1.15), 90);
        float topY = 0.9f;
        if (bench)
        {
            Snap(bench, maxX: -4.98f + 1.0f, minY: 0f, cz: -1.15f);
            Snap(bench, minX: -4.98f);
            AddBoxCollider(bench);
            topY = WB(bench).max.y;
        }
        // 부품 서랍장 2개
        DrawerUnit(t, V(-4.8, topY, -1.9), -90, 4, 4, 0.55, 0.5, 0.3, M("white"), new[] { M("white"), M("grey"), M("navy"), M("lightBlue") });
        DrawerUnit(t, V(-4.8, topY, -0.36), -90, 3, 3, 0.42, 0.38, 0.3, M("woodLight"), new[] { M("offwhite"), M("cardboard") });
        // 탁상 공구 받침 (에셋)
        var stand = Prefab("DesktopToolStand", t, V(-4.8, topY, -1.1), 90);
        if (stand) Snap(stand, minX: -4.95f, minY: topY, cz: -1.1f);
        // 작업 중인 장난감 + 소품
        Box("MiniCutMat", t, V(-4.3, topY + 0.003, -1.35), V(0.32, 0.006, 0.42), M("cutmat"));
        LPM(t, "Sedan_Broken", V(-4.3, topY + 0.006, -1.4), 30, 1.0);
        LPM(t, "Wheel", V(-4.2, topY + 0.006, -1.22), 0, 1.0, V(90, 20, 0));
        var sd = Prefab("Screwdriver", t, V(-4.2, topY + 0.03, -1.55), 0, V(0, 25, 90));
        if (sd) Snap(sd, minY: topY + 0.006f);
        var tape = Prefab("Tape", t, V(-4.15, topY, -1.85), 0);
        if (tape) Snap(tape, minY: topY);
        PencilCup(t, V(-4.38, topY, -0.85), M("blue"));
        Jar(t, V(-4.2, topY, -0.95));
        Jar(t, V(-4.12, topY, -0.83));
        DeskLamp(t, V(-4.4, topY, -0.55), -90);

        // 빨간 공구 수납장 (바닥, 남서쪽 구석)
        var chest = G("ToolChest (공구 수납장)", t, V(-4.3, 0, -2.7));
        Box("Body", chest, V(0, 0.47, 0), V(0.7, 0.82, 0.45), M("toolRed"));
        Box("Top", chest, V(0, 0.89, 0), V(0.72, 0.02, 0.47), M("black"));
        for (int i = 0; i < 4; i++)
        {
            float y = 0.2f + i * 0.19f;
            Box("Drawer", chest, V(0, y, 0.227), V(0.64, 0.16, 0.008), M("toolRedDark"));
            Box("Handle", chest, V(0, y + 0.05, 0.236), V(0.3, 0.015, 0.012), M("metal"));
        }
        foreach (var sx in new[] { -0.28, 0.28 })
        foreach (var sz in new[] { -0.17, 0.17 })
            Cyl("Caster", chest, V(sx, 0.03, sz), 0.06, 0.03, M("black"), V(0, 0, 90));
        AddBoxCollider(chest.gameObject);
        LPM(t, "RaceCar_Blue", V(-4.45, 0.9, -2.7), 15, 0.9);
        PaintCan(t, V(-4.12, 0.9, -2.72), M("yellow"), 0.8);

        // 작업대 앞 바닥 매트 (귀환 지점 발밑, 콜라이더 없음)
        Box("FloorMat (작업 매트)", t, V(-1.0, 0.004, -1.05), V(1.1, 0.008, 2.0), M("rubber"));
    }

    // ==================================================================
    // 2. 보관 구역 — 남쪽 벽 서쪽: 수납 선반 2개, 판재·페인트통
    // ==================================================================
    static void StorageZone(Transform t)
    {
        float[] levels = { 0.06f, 0.52f, 0.98f, 1.44f, 1.9f };
        var u1 = Shelving(t, "ShelvingUnit_1 (수납 선반)", V(-0.98, 0, -2.79), 0.8, 2.0, 0.4, levels);
        var u2 = Shelving(t, "ShelvingUnit_2 (수납 선반)", V(-0.12, 0, -2.79), 0.8, 2.0, 0.4, levels);

        // 선반 1
        Cardboard(t, V(-1.17, levels[0], -2.78), 0, 0.34, 0.3, 0.32);
        Cardboard(t, V(-0.78, levels[0], -2.78), 8, 0.3, 0.34, 0.3);
        for (int i = 0; i < 3; i++) Bin(t, V(-1.24 + i * 0.26, levels[1], -2.79), 0.23, 0.2, 0.32, M("white"));
        for (int i = 0; i < 3; i++) Bin(t, V(-1.24 + i * 0.26, levels[2], -2.79), 0.23, 0.2, 0.32, M("navy"));
        PaintCan(t, V(-1.22, levels[3], -2.78), M("red"), 0.9);
        PaintCan(t, V(-0.98, levels[3], -2.78), M("blue"), 0.9);
        PaintCan(t, V(-0.74, levels[3], -2.78), M("green"), 0.9);
        Cardboard(t, V(-1.12, levels[4], -2.8), -5, 0.3, 0.22, 0.3);
        Plant(t, V(-0.78, levels[4], -2.78), 1.1, M("potWhite"));
        Ivy(t, V(-0.78, levels[4], -2.62), 5);

        // 선반 2
        for (int i = 0; i < 4; i++)
            Box("Plank", t, V(-0.12 + (i % 2) * 0.03, levels[0] + 0.015 + i * 0.03, -2.78), V(0.72, 0.028, 0.14), i % 2 == 0 ? M("woodLight") : M("woodMid"));
        for (int i = 0; i < 3; i++) Bin(t, V(-0.38 + i * 0.26, levels[1], -2.79), 0.23, 0.2, 0.32, M("grey"));
        ToyBox(t, V(-0.34, levels[2], -2.79), 0.22, 0.16, 0.26, M("red"));
        ToyBox(t, V(-0.11, levels[2], -2.79), 0.2, 0.2, 0.26, M("yellow"));
        ToyBox(t, V(0.12, levels[2], -2.79), 0.22, 0.14, 0.26, M("blue"));
        Jar(t, V(-0.38, levels[3], -2.78));
        Jar(t, V(-0.28, levels[3], -2.75));
        Bin(t, V(0.02, levels[3], -2.79), 0.3, 0.18, 0.32, M("lightBlue"));
        Cardboard(t, V(-0.3, levels[4], -2.8), 4, 0.28, 0.2, 0.3);
        Cardboard(t, V(0.04, levels[4], -2.8), -6, 0.24, 0.26, 0.28);

        // 작업대 뒤: 판재 더미, 기대어 둔 판재, 페인트통
        for (int i = 0; i < 4; i++)
            Box("Plank", t, V(-2.75 + (i % 2) * 0.05, 0.015 + i * 0.03, -2.78), V(1.3, 0.028, 0.16), i % 2 == 0 ? M("woodLight") : M("woodMid"));
        Box("LeanPlank", t, V(-3.35, 0.7, -2.9), V(0.18, 1.4, 0.025), M("woodLight"), V(-8, 0, 0));
        Box("LeanPlank", t, V(-3.12, 0.65, -2.89), V(0.15, 1.3, 0.025), M("woodMid"), V(-10, 0, 3));
        PaintCan(t, V(-1.85, 0, -2.8), M("orange"), 1.0);
        PaintCan(t, V(-1.75, 0, -2.6), M("offwhite"), 0.9);
    }

    // ==================================================================
    // 3. 손님 구역 — 계산대 위 간판·피규어·수리 대기 물건, 매다는 간판, 체험 테이블, 장난감 선반
    // ==================================================================
    static void CustomerZone(Transform t)
    {
        const float counterTop = 1.04f;

        // 칠판 간판 (손님 쪽 +X 를 봄)
        var sign = G("ChalkSign (미니어처 수리점)", t, V(0.86, counterTop, 0.36), -90);
        var board = G("Board", sign, V(0, 0.19, 0), 0);
        board.localRotation = Quaternion.Euler(-12f, 0f, 0f);
        Box("Frame", board, V(0, 0, 0), V(0.44, 0.36, 0.02), M("woodMid"));
        Box("Chalk", board, V(0, 0, -0.006), V(0.4, 0.32, 0.012), M("chalk"));
        Text(board, "미니어처\n수리점", V(0, 0.04, -0.018), 0.018, Col(0.95, 0.95, 0.9));
        Text(board, ":)", V(0, -0.1, -0.018), 0.016, Col(0.95, 0.9, 0.6), rotZ: -90);
        Box("Leg", sign, V(0, 0.17, 0.09), V(0.03, 0.34, 0.015), M("woodMid"), V(15, 0, 0));

        // 로봇 피규어 (받침 위), 화분
        Box("FigureBase", t, V(0.78, counterTop + 0.01, -0.02), V(0.14, 0.02, 0.14), M("grey"));
        LPM(t, "Knight", V(0.78, counterTop + 0.02, -0.02), -90, 1.0);
        Plant(t, V(0.72, counterTop, 0.66), 1.2, M("potWhite"));

        // 수리 대기 물건
        var wait = G("RepairWaiting (수리 대기)", t, V(0.82, counterTop, -1.15), -90);
        Box("Tray", wait, V(0, 0.015, 0), V(0.4, 0.03, 0.3), M("woodLight"));
        LPM(wait, "Sedan_Broken", V(-0.06, 0.03, -0.03), 10, 0.85);
        LPM(wait, "Wheel", V(0.12, 0.03, -0.07), 0, 0.85, V(90, 30, 0));
        LPM(wait, "Sailboat_Broken", V(0.02, 0.03, 0.07), 0, 0.75);
        var tag = G("Tag", wait, V(0, 0.07, -0.15), 0);
        tag.localRotation = Quaternion.Euler(-20f, 0f, 0f);
        Box("Card", tag, V(0, 0, 0), V(0.18, 0.06, 0.004), M("posterCream"));
        Text(tag, "수리 대기", V(0, 0, -0.004), 0.0062, Col(0.25, 0.2, 0.15));

        // 계산대 위 매다는 간판 (양면)
        var hs = G("HangingSign (미니어처 수리점)", t, V(0.75, 2.42, 0.25), -90);
        Box("Board", hs, V(0, 0, 0), V(1.2, 0.34, 0.05), M("posterDark"));
        Box("Trim", hs, V(0, 0, 0), V(1.24, 0.38, 0.04), M("woodMid"));
        Text(hs, "MINIATURE REPAIR\n미니어처 수리점", V(0, 0, -0.03), 0.0115, Col(1, 0.95, 0.85));
        Text(hs, "MINIATURE REPAIR\n미니어처 수리점", V(0, 0, 0.03), 0.0115, Col(1, 0.95, 0.85), yaw: 180);
        Cyl("Cord", hs, V(-0.5, 0.4, 0), 0.008, 0.6, M("black"));
        Cyl("Cord", hs, V(0.5, 0.4, 0), 0.008, 0.6, M("black"));

        // 체험 테이블 (가운데)
        var table = Prefab("WoodenWorkbench", t, V(2.8, 0, 0.55), 0);
        float top = 0.9f;
        if (table)
        {
            Snap(table, minY: 0f, cx: 2.8f, cz: 0.55f);
            AddBoxCollider(table);
            top = WB(table).max.y;
        }
        Box("CuttingMat", t, V(2.75, top + 0.003, 0.55), V(1.1, 0.006, 0.62), M("cutmat"));
        var dio = G("HouseModel (수리 중인 집 모형)", t, V(2.75, top + 0.006, 0.6));
        Box("Base", dio, V(0, 0.015, 0), V(0.44, 0.03, 0.34), M("woodLight"));
        Box("Grass", dio, V(0, 0.035, 0), V(0.42, 0.01, 0.32), M("grass"));
        LPM(dio, "Cottage_A", V(-0.04, 0.04, 0), 0, 1.4);
        LPM(dio, "Tree_Round", V(0.15, 0.04, 0.06), 0, 1.1);
        LPM(dio, "Tree_Pine", V(-0.17, 0.04, 0.09), 0, 0.9);
        PencilCup(t, V(2.12, top, 0.85), M("yellow"));
        PencilCup(t, V(3.5, top, 0.9), M("blue"));
        Glue(t, V(2.28, top, 0.28));
        Glue(t, V(2.36, top, 0.33));
        string[] pots = { "red", "yellow", "blue", "green" };
        for (int i = 0; i < pots.Length; i++)
        {
            Cyl("PaintPot", t, V(3.3 + i * 0.07, top + 0.02, 0.25), 0.05, 0.04, M("white"));
            Cyl("Paint", t, V(3.3 + i * 0.07, top + 0.041, 0.25), 0.044, 0.002, M(pots[i]));
        }
        var sd = Prefab("Screwdriver", t, V(3.15, top + 0.03, 0.85), 0, V(0, 30, 90));
        if (sd) Snap(sd, minY: top + 0.006f);
        var pl = Prefab("Pliers", t, V(3.35, top + 0.03, 0.55), 0, V(90, 20, 0));
        if (pl) Snap(pl, minY: top + 0.006f);
        // 첨탑이 떨어진 교회 (수리 중) + 떨어진 첨탑 + 표
        LPM(t, "Church_Broken", V(3.3, top + 0.006, 0.72), 0, 1.0);
        LPM(t, "Spire_Fallen", V(3.15, top + 0.006, 0.5), 30, 0.8);
        TagCard(t, V(3.5, top + 0.006, 0.42), 0, "수리 중");
        LPM(t, "Biplane_Yellow", V(2.1, top + 0.006, 0.45), 160, 0.8);
        TagCard(t, V(2.1, top + 0.006, 0.24), 0, "날개 교체");
        for (int i = 0; i < 3; i++) Bin(t, V(2.2 + i * 0.6, 0, 0.55), 0.4, 0.28, 0.4, i == 1 ? M("navy") : M("white"), yaw: 0);
        Stool(t, V(2.3, 0, -0.25));
        Stool(t, V(3.3, 0, -0.25));
        Stool(t, V(2.8, 0, 1.4));

        // 큰 화분
        Plant(t, V(4.55, 0, -2.72), 3.4, M("potWhite"));
        Plant(t, V(4.58, 0, 2.02), 3.0, M("terracotta"));

        // 남쪽 벽 장난감 선반 (손님 쪽)
        float[] ys = { 1.1f, 1.55f };
        foreach (var y in ys)
        {
            Box("ToyShelf", t, V(2.7, y, -2.86), V(2.4, 0.035, 0.28), M("woodMid"));
            foreach (var x in new[] { 1.7, 2.7, 3.7 }) Box("Bracket", t, V(x, y - 0.07, -2.9), V(0.025, 0.12, 0.2), M("woodDark"));
            Box("LED", t, V(2.7, y - 0.022, -2.735), V(2.36, 0.008, 0.015), M("led"));
        }
        float s1 = 1.1f + 0.0175f, s2 = 1.55f + 0.0175f;
        // 수리 완료된 미니어처 (찾아가실 물건) — 정면이 방(+Z) 쪽
        LPM(t, "Sedan_Red", V(1.75, s1, -2.86), 180, 0.85);
        LPM(t, "Bus_Yellow", V(2.12, s1, -2.86), 180, 0.8);
        LPM(t, "FireTruck", V(2.5, s1, -2.86), 180, 0.8);
        LPM(t, "Steamship", V(2.95, s1, -2.86), 180, 0.75);
        LPM(t, "FishingBoat_Blue", V(3.4, s1, -2.86), 180, 0.8);
        LPM(t, "Slime_Green", V(3.75, s1, -2.86), 180, 1.0);
        LPM(t, "Cottage_C", V(1.75, s2, -2.86), 180, 0.9);
        LPM(t, "Church_White", V(2.05, s2, -2.86), 180, 0.8);
        LPM(t, "Tree_Pine", V(2.27, s2, -2.86), 0, 0.9);
        LPM(t, "Wizard", V(2.48, s2, -2.86), 180, 1.0);
        LPM(t, "PropPlane_Blue", V(2.85, s2 + 0.03, -2.86), 180, 0.65);
        LPM(t, "Robot", V(3.2, s2, -2.86), 180, 1.0);
        LPM(t, "Dragon_Purple", V(3.45, s2, -2.86), 180, 1.0);
        LPM(t, "Tree_Round", V(3.72, s2, -2.86), 0, 1.0);
        var pick = Poster(t, "Sign_수리 완료", V(2.7, 1.86, -2.985), 180, 0.7, 0.13, M("posterDark"), M("woodLight"));
        Text(pick, "수리 완료 · 찾아가실 물건", V(0, 0, -0.02), 0.011, Col(1, 0.93, 0.75));
        var ws = Prefab("WallShelf", t, V(2.7, 2.1, -3.0), 0);
        if (ws)
        {
            Snap(ws, minZ: -3.0f, cx: 2.7f, cy: 2.1f);
            float wy = WB(ws).max.y;
            Cardboard(t, V(1.85, wy, -2.78), 3, 0.32, 0.24, 0.3);
            ToyBox(t, V(2.25, wy, -2.78), 0.3, 0.2, 0.28, M("navy"));
            Plant(t, V(2.75, wy, -2.78), 1.1, M("potWhite"));
            Ivy(t, V(2.75, wy, -2.58), 5);
            Cardboard(t, V(3.2, wy, -2.78), -4, 0.3, 0.28, 0.3);
            ToyBox(t, V(3.58, wy, -2.78), 0.24, 0.18, 0.26, M("grey"));
        }
        // 부품 상자 + 바퀴·부품 바구니 (바닥)
        var tc = G("PartsCrate (부품 상자)", t, V(2.0, 0, -2.75));
        Box("Body", tc, V(0, 0.22, 0), V(0.7, 0.44, 0.4), M("woodLight"));
        Box("Lid", tc, V(0, 0.455, 0), V(0.72, 0.03, 0.42), M("woodMid"));
        Box("Slat", tc, V(0, 0.12, 0.201), V(0.7, 0.04, 0.004), M("woodMid"));
        Box("Slat", tc, V(0, 0.32, 0.201), V(0.7, 0.04, 0.004), M("woodMid"));
        var plate = G("Plate", tc, V(0, 0.22, 0.206), 180);
        Box("Board", plate, V(0, 0, 0), V(0.22, 0.08, 0.006), M("posterDark"));
        Text(plate, "PARTS", V(0, 0, -0.005), 0.012, Col(1, 0.9, 0.6));
        AddBoxCollider(tc.gameObject);
        Cardboard(t, V(1.9, 0.47, -2.78), 5, 0.3, 0.18, 0.26);
        LPM(t, "Spire_Fallen", V(2.2, 0.47, -2.75), 10, 0.8);
        var basket = G("WheelBasket (바퀴 바구니)", t, V(3.4, 0, -2.75));
        Cyl("Basket", basket, V(0, 0.14, 0), 0.42, 0.28, M("woodLight"));
        Cyl("Rim", basket, V(0, 0.285, 0), 0.44, 0.02, M("woodMid"));
        for (int i = 0; i < 6; i++)
        {
            float a = i * 60f;
            LPM(basket, "Wheel", V(Mathf.Cos(a * Mathf.Deg2Rad) * 0.1, 0.26 + (i % 2) * 0.02, Mathf.Sin(a * Mathf.Deg2Rad) * 0.1), 0, 1.6, V(70, a, 0));
        }
    }

    // ==================================================================
    // 4. 안전 구역 — 서쪽 출입문 옆 소화기
    // ==================================================================
    static void SafetyZone(Transform t)
    {
        var holder = Prefab("FireHoldeWall", t, V(-5.0, 1.0, 2.05), 90);
        if (holder) Snap(holder, minX: -4.99f, cy: 1.0f, cz: 2.05f);
        var ext = Prefab("FireExtinguisher", t, V(-4.85, 0.72, 2.05), 90);
        if (ext && holder)
        {
            var hb = WB(holder);
            Snap(ext, minX: -4.97f, minY: hb.min.y + 0.02f, cz: 2.05f);
        }
        var sign = G("Sign_소화기", t, V(-4.99, 1.62, 2.05), -90);
        Box("Plate", sign, V(0, 0, 0), V(0.24, 0.1, 0.01), M("red"));
        Text(sign, "소화기", V(0, 0, -0.006), 0.013, Color.white);
    }

    // ==================================================================
    // 5. 상품진열장 — 선반 아래 LED (미니어처는 MiniatureModelsBuilder)
    // ==================================================================
    static void DisplayCases(Transform t, Transform ws)
    {
        int ci = 0;
        foreach (Transform c in ws)
        {
            if (!c.name.StartsWith("DisplayCase")) continue;
            var back = c.Find("Back"); var glass = c.Find("Glass");
            var sl = c.Find("Side_L"); var sr = c.Find("Side_R");
            if (!back || !glass || !sl || !sr) continue;
            float x0 = RB(sl).max.x + 0.08f, x1 = RB(sr).min.x - 0.08f;
            float zf = RB(glass).max.z, zb = RB(back).min.z;
            float zm = (zf + zb) * 0.5f + 0.02f;
            var g = G(c.name + " 장난감", t);

            // 선반 아래 LED 줄 (Shelf_1~3, Top 아래)
            foreach (var n in new[] { "Shelf_1", "Shelf_2", "Shelf_3", "Top" })
            {
                var s = c.Find(n);
                if (!s) continue;
                Box("LED", g, V((x0 + x1) * 0.5, RB(s).min.y - 0.006, zf + 0.04), V(x1 - x0 + 0.1, 0.008, 0.015), M("led"));
            }
            ci++;
        }
    }

    // ==================================================================
    // 6. 벽 장식 — 포스터 2장, 도면 액자, 동쪽 벽 작은 액자
    // ==================================================================
    static void WallDecor(Transform t)
    {
        // 남쪽 벽 (방 쪽 = +Z): yaw 180
        var p1 = Poster(t, "Poster_MiniatureRepairShop", V(-2.6, 1.92, -2.985), 180, 0.6, 0.8, M("posterDark"), M("woodLight"));
        Text(p1, "MINIATURE\nREPAIR SHOP", V(0, 0.2, -0.02), 0.0155, Col(0.98, 0.93, 0.8));
        Box("Icon_House", p1, V(0, -0.14, -0.017), V(0.16, 0.12, 0.004), M("posterCream"));
        Box("Icon_Roof_L", p1, V(-0.05, -0.05, -0.017), V(0.14, 0.025, 0.004), M("posterCream"), V(0, 0, 32));
        Box("Icon_Roof_R", p1, V(0.05, -0.05, -0.017), V(0.14, 0.025, 0.004), M("posterCream"), V(0, 0, -32));
        Box("Icon_Door", p1, V(0.03, -0.17, -0.02), V(0.035, 0.06, 0.004), M("posterDark"));

        var p2 = Poster(t, "Poster_RepairRestoreRebuild", V(-4.05, 1.95, -2.985), 180, 0.48, 0.66, M("posterCream"), M("woodMid"));
        Text(p2, "REPAIR\nRESTORE\nREBUILD", V(0, 0.06, -0.02), 0.016, Col(0.3, 0.25, 0.2));
        Text(p2, "since 2026", V(0, -0.24, -0.02), 0.01, Col(0.45, 0.35, 0.25));

        var bp = Poster(t, "Blueprint (도면 액자)", V(-0.55, 2.45, -2.985), 180, 1.1, 0.5, M("navy"), M("woodDark"));
        // 큐브 앞면은 UV 가 뒤집혀 있어서 그림은 Quad 에 (위 = 지붕, 아래 = 치수선)
        Prim(PrimitiveType.Quad, "Drawing", bp, V(0, 0, -0.0146), V(1.08, 0.48, 1), M("blueprint"), null);
        Text(bp, "MINI HOUSE  No.07", V(0.3, -0.2, -0.02), 0.008, Col(0.9, 0.95, 1));

        // 동쪽 벽 (방 쪽 = -X): yaw 90
        var p3 = Poster(t, "Frame_MiniatureRepair", V(4.985, 1.6, 2.05), 90, 0.4, 0.5, M("posterCream"), M("woodLight"));
        Text(p3, "부서진 미니어처\n고쳐 드립니다", V(0, 0.08, -0.02), 0.011, Col(0.35, 0.25, 0.2));
        Text(p3, "자동차 · 비행기 · 배\n건축 · 피규어", V(0, -0.12, -0.02), 0.008, Col(0.5, 0.35, 0.25));
    }

    // ==================================================================
    // 7. 조명 — 체험 테이블 위 전구 펜던트, 진열장·선반·스탠드 조명 (그림자 없음)
    // ==================================================================
    static void Lights(Transform t)
    {
        PendantBulb(t, V(2.3, 2.2, 0.55));
        PendantBulb(t, V(3.3, 2.2, 0.55));
        PendantBulb(t, V(-1.0, 2.35, 0.9));
        PointLight(t, "Light_Table", V(2.8, 2.05, 0.55), 1.3f, 3.8f);
        foreach (var cx in new[] { -2.45, 2.45 })
        foreach (var dx in new[] { -1.4, 0.0, 1.4 })
            PointLight(t, "Light_Case", V(cx + dx, 1.8, 2.45), 0.32f, 2.4f);
        PointLight(t, "Light_ToyShelf", V(2.7, 1.4, -2.55), 0.6f, 2.0f);
        PointLight(t, "Light_Pegboard", V(-4.6, 2.2, -1.15), 0.6f, 2.2f);
        PointLight(t, "Light_Center", V(-1.0, 2.25, 0.9), 0.8f, 3.5f);
    }

    // ==================================================================
    // 소품 만들기
    // ==================================================================
    static Transform Car(Transform p, Vector3 pos, float yaw, Material body, double s, bool wheels = true, bool missingWheel = false, bool flatOnWall = false)
    {
        var g = G("ToyCar", p, pos, yaw, s);
        if (flatOnWall) g.localRotation = Quaternion.Euler(-90f, 0f, 0f) * Quaternion.Euler(0f, 0f, 0f);
        Box("Body", g, V(0, 0.035, 0), V(0.2, 0.045, 0.1), body);
        Box("Cabin", g, V(-0.015, 0.075, 0), V(0.1, 0.04, 0.088), body);
        Box("Window", g, V(-0.015, 0.077, 0), V(0.104, 0.024, 0.09), M("glassDark"));
        Box("Light_L", g, V(0.1, 0.04, 0.03), V(0.006, 0.012, 0.02), M("bulb"));
        Box("Light_R", g, V(0.1, 0.04, -0.03), V(0.006, 0.012, 0.02), M("bulb"));
        if (wheels)
        {
            int i = 0;
            foreach (var sx in new[] { -0.06, 0.06 })
            foreach (var sz in new[] { -0.05, 0.05 })
            {
                if (missingWheel && i++ == 3) continue;
                Cyl("Wheel", g, V(sx, 0.022, sz), 0.044, 0.02, M("black"), V(90, 0, 0));
            }
        }
        return g;
    }

    static Transform House(Transform p, Vector3 pos, float yaw, Material wall, Material roof, double s)
    {
        var g = G("ToyHouse", p, pos, yaw, s);
        const float w = 0.16f, d = 0.13f, h = 0.11f;
        Box("Walls", g, V(0, h / 2, 0), V(w, h, d), wall);
        Roof(g, V(0, h, 0), V(w + 0.025, 0.08, d + 0.03), roof);
        Box("Door", g, V(0.03, 0.03, -d / 2 - 0.002), V(0.028, 0.055, 0.004), M("woodDark"));
        Box("Window", g, V(-0.035, 0.065, -d / 2 - 0.002), V(0.032, 0.028, 0.004), M("windowWarm"));
        Box("Window_Side", g, V(w / 2 + 0.002, 0.065, 0), V(0.004, 0.028, 0.032), M("windowWarm"));
        Box("Chimney", g, V(0.045, h + 0.055, 0.02), V(0.02, 0.05, 0.02), M("woodDark"));
        return g;
    }

    static Transform Tree(Transform p, Vector3 pos, double s)
    {
        var g = G("ToyTree", p, pos, 0, s);
        Cyl("Trunk", g, V(0, 0.035, 0), 0.025, 0.07, M("woodDark"));
        Sph("Crown", g, V(0, 0.1, 0), V(0.11, 0.1, 0.11), M("leaf"));
        Sph("Crown_Top", g, V(0, 0.165, 0), V(0.08, 0.08, 0.08), M("leafDark"));
        return g;
    }

    static Transform Bunny(Transform p, Vector3 pos, float yaw, double s)
    {
        var g = G("Plush_Bunny", p, pos, yaw, s);
        Sph("Body", g, V(0, 0.055, 0), V(0.1, 0.11, 0.09), M("plush"));
        Sph("Head", g, V(0, 0.145, 0), V(0.09, 0.085, 0.085), M("plush"));
        Sph("Ear_L", g, V(-0.022, 0.215, 0), V(0.028, 0.08, 0.02), M("plush"), V(0, 0, 10));
        Sph("Ear_R", g, V(0.022, 0.215, 0), V(0.028, 0.08, 0.02), M("plush"), V(0, 0, -10));
        Sph("EarIn_L", g, V(-0.022, 0.215, -0.008), V(0.014, 0.055, 0.008), M("pink"), V(0, 0, 10));
        Sph("EarIn_R", g, V(0.022, 0.215, -0.008), V(0.014, 0.055, 0.008), M("pink"), V(0, 0, -10));
        Sph("Eye_L", g, V(-0.02, 0.155, -0.04), V(0.012, 0.012, 0.012), M("black"));
        Sph("Eye_R", g, V(0.02, 0.155, -0.04), V(0.012, 0.012, 0.012), M("black"));
        Sph("Nose", g, V(0, 0.138, -0.043), V(0.012, 0.009, 0.008), M("pink"));
        Sph("Foot_L", g, V(-0.03, 0.012, -0.03), V(0.04, 0.025, 0.05), M("plush"));
        Sph("Foot_R", g, V(0.03, 0.012, -0.03), V(0.04, 0.025, 0.05), M("plush"));
        return g;
    }

    static Transform Bear(Transform p, Vector3 pos, float yaw, double s)
    {
        var g = G("Plush_Bear", p, pos, yaw, s);
        Sph("Body", g, V(0, 0.06, 0), V(0.11, 0.12, 0.1), M("bear"));
        Sph("Head", g, V(0, 0.155, 0), V(0.1, 0.09, 0.09), M("bear"));
        Sph("Ear_L", g, V(-0.038, 0.2, 0), V(0.035, 0.035, 0.02), M("bear"));
        Sph("Ear_R", g, V(0.038, 0.2, 0), V(0.035, 0.035, 0.02), M("bear"));
        Sph("Muzzle", g, V(0, 0.145, -0.042), V(0.045, 0.033, 0.025), M("bearLight"));
        Sph("Nose", g, V(0, 0.152, -0.054), V(0.012, 0.009, 0.008), M("black"));
        Sph("Eye_L", g, V(-0.022, 0.168, -0.04), V(0.011, 0.011, 0.011), M("black"));
        Sph("Eye_R", g, V(0.022, 0.168, -0.04), V(0.011, 0.011, 0.011), M("black"));
        Sph("Belly", g, V(0, 0.055, -0.042), V(0.06, 0.06, 0.02), M("bearLight"));
        Sph("Arm_L", g, V(-0.055, 0.075, -0.01), V(0.035, 0.06, 0.035), M("bear"), V(0, 0, -25));
        Sph("Arm_R", g, V(0.055, 0.075, -0.01), V(0.035, 0.06, 0.035), M("bear"), V(0, 0, 25));
        return g;
    }

    static Transform Robot(Transform p, Vector3 pos, float yaw, Material accent, double s, bool missingArm = false)
    {
        var g = G("Toy_Robot", p, pos, yaw, s);
        var w = M("robotWhite");
        Box("Leg_L", g, V(-0.022, 0.04, 0), V(0.032, 0.07, 0.036), w);
        Box("Leg_R", g, V(0.022, 0.04, 0), V(0.032, 0.07, 0.036), w);
        Box("Foot_L", g, V(-0.022, 0.009, -0.006), V(0.038, 0.018, 0.052), accent);
        Box("Foot_R", g, V(0.022, 0.009, -0.006), V(0.038, 0.018, 0.052), accent);
        Box("Torso", g, V(0, 0.115, 0), V(0.085, 0.075, 0.055), w);
        Box("Chest", g, V(0, 0.12, -0.029), V(0.05, 0.035, 0.005), accent);
        Box("Belt", g, V(0, 0.08, 0), V(0.088, 0.012, 0.058), accent);
        Box("Shoulder_L", g, V(-0.058, 0.145, 0), V(0.034, 0.03, 0.04), accent);
        Box("Arm_L", g, V(-0.058, 0.105, 0), V(0.024, 0.065, 0.028), w);
        if (!missingArm)
        {
            Box("Shoulder_R", g, V(0.058, 0.145, 0), V(0.034, 0.03, 0.04), accent);
            Box("Arm_R", g, V(0.058, 0.105, 0), V(0.024, 0.065, 0.028), w);
        }
        Box("Head", g, V(0, 0.185, 0), V(0.062, 0.052, 0.052), w);
        Box("Visor", g, V(0, 0.188, -0.027), V(0.048, 0.018, 0.004), M("visor"));
        Cyl("Antenna", g, V(0, 0.222, 0), 0.006, 0.025, M("metal"));
        Sph("AntennaTip", g, V(0, 0.237, 0), V(0.014, 0.014, 0.014), accent);
        return g;
    }

    static Transform Plant(Transform p, Vector3 pos, double s, Material pot)
    {
        var g = G("PottedPlant", p, pos, (float)(rnd.NextDouble() * 360), s);
        Cyl("Pot", g, V(0, 0.05, 0), 0.11, 0.1, pot);
        Cyl("Rim", g, V(0, 0.1, 0), 0.122, 0.02, pot);
        Cyl("Soil", g, V(0, 0.108, 0), 0.1, 0.006, M("soil"));
        for (int i = 0; i < 7; i++)
        {
            float a = i * 51f * Mathf.Deg2Rad;
            float r = i == 6 ? 0f : 0.04f;
            float y = i == 6 ? 0.21f : 0.15f + (i % 3) * 0.02f;
            float sz = 0.07f + (i % 2) * 0.015f;
            Sph("Leaf", g, V(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), V(sz, sz * 0.8, sz), i % 2 == 0 ? M("leaf") : M("leafDark"));
        }
        return g;
    }

    /// 선반 끝에서 아래로 늘어진 덩굴
    static void Ivy(Transform p, Vector3 top, int n)
    {
        var g = G("Ivy", p, top);
        for (int i = 0; i < n; i++)
        {
            float off = (i % 2 == 0 ? 0.012f : -0.012f);
            Sph("Leaf", g, V(off, -0.03 - i * 0.045, off), V(0.045, 0.04, 0.03), i % 2 == 0 ? M("leaf") : M("leafDark"));
        }
    }

    static void Bin(Transform p, Vector3 pos, double w, double h, double d, Material m, float yaw = 0)
    {
        var g = G("StorageBin", p, pos + V(rnd.NextDouble() * 0.016 - 0.008, 0, rnd.NextDouble() * 0.02 - 0.01), yaw + (float)(rnd.NextDouble() * 10 - 5));
        Box("Body", g, V(0, h / 2, 0), V(w, h, d), m);
        Box("Label", g, V(0, h * 0.62, d / 2 + 0.002), V(w * 0.42, h * 0.2, 0.004), M("posterCream"));
        Box("Handle", g, V(0, h * 0.85, d / 2 + 0.002), V(w * 0.3, h * 0.07, 0.004), M("black"));
    }

    static void Cardboard(Transform p, Vector3 pos, float yaw, double w, double h, double d)
    {
        var g = G("CardboardBox", p, pos + V(rnd.NextDouble() * 0.02 - 0.01, 0, rnd.NextDouble() * 0.02 - 0.01), yaw + (float)(rnd.NextDouble() * 12 - 6));
        Box("Body", g, V(0, h / 2, 0), V(w, h, d), M("cardboard"));
        Box("Tape", g, V(0, h + 0.001, 0), V(w * 0.16, 0.003, d + 0.004), M("tape"));
        Box("Tape_Front", g, V(0, h - 0.04, d / 2 + 0.001), V(w * 0.16, 0.08, 0.003), M("tape"));
    }

    /// 모형 키트 상자 (투명 창이 있는 조립 키트 박스)
    static void ToyBox(Transform p, Vector3 pos, double w, double h, double d, Material m)
    {
        var g = G("ModelKitBox (모형 키트)", p, pos, (float)(rnd.NextDouble() * 10 - 5));
        Box("Body", g, V(0, h / 2, 0), V(w, h, d), m);
        Box("Window", g, V(0, h * 0.55, d / 2 + 0.002), V(w * 0.6, h * 0.5, 0.004), M("glassDark"));
        Box("Band", g, V(0, h * 0.12, d / 2 + 0.002), V(w, h * 0.12, 0.004), M("white"));
    }

    static void PaintCan(Transform p, Vector3 pos, Material color, double s)
    {
        var g = G("PaintCan", p, pos, (float)(rnd.NextDouble() * 360), s);
        Cyl("Can", g, V(0, 0.09, 0), 0.16, 0.18, M("metal"));
        Cyl("Label", g, V(0, 0.085, 0), 0.163, 0.1, color);
        Cyl("Lid", g, V(0, 0.182, 0), 0.155, 0.006, color);
        Cyl("Drip", g, V(0.075, 0.15, 0), 0.02, 0.05, color);
    }

    static Transform Shelving(Transform p, string name, Vector3 pos, double w, double h, double d, float[] levels)
    {
        var g = G(name, p, pos);
        foreach (var sx in new[] { -1, 1 })
        foreach (var sz in new[] { -1, 1 })
            Box("Post", g, V(sx * (w / 2 - 0.018), h / 2, sz * (d / 2 - 0.018)), V(0.035, h, 0.035), M("woodMid"));
        foreach (var y in levels)
            Box("Board", g, V(0, y - 0.0125, 0), V(w, 0.025, d), M("woodLight"));
        Box("Back", g, V(0, h / 2, -d / 2 + 0.005), V(w - 0.04, h, 0.01), M("offwhite"));
        var bc = g.gameObject.AddComponent<BoxCollider>();
        bc.center = V(0, h / 2, 0);
        bc.size = V(w, h, d);
        return g;
    }

    static void DrawerUnit(Transform p, Vector3 pos, float yaw, int cols, int rows, double w, double h, double d, Material frame, Material[] fronts)
    {
        var g = G("PartsDrawer (부품 서랍)", p, pos, yaw);
        Box("Frame", g, V(0, h / 2, 0), V(w, h, d), frame);
        double cw = (w - 0.02) / cols, ch = (h - 0.02) / rows;
        for (int r = 0; r < rows; r++)
        for (int c = 0; c < cols; c++)
        {
            double x = -w / 2 + 0.01 + cw * (c + 0.5);
            double y = 0.01 + ch * (r + 0.5);
            Box("Drawer", g, V(x, y, -d / 2 - 0.004), V(cw - 0.008, ch - 0.008, 0.01), fronts[(r + c) % fronts.Length]);
            Box("Handle", g, V(x, y + ch * 0.1, -d / 2 - 0.011), V(cw * 0.35, 0.006, 0.008), M("black"));
        }
    }

    static void Stool(Transform p, Vector3 pos)
    {
        var g = G("Stool", p, pos, (float)(rnd.NextDouble() * 90));
        Cyl("Seat", g, V(0, 0.63, 0), 0.36, 0.05, M("seat"));
        foreach (var sx in new[] { -1, 1 })
        foreach (var sz in new[] { -1, 1 })
            Box("Leg", g, V(sx * 0.12, 0.305, sz * 0.12), V(0.03, 0.62, 0.03), M("woodMid"), V(-sz * 4, 0, sx * 4));
        Box("Ring_X", g, V(0, 0.22, 0), V(0.27, 0.02, 0.02), M("woodMid"));
        Box("Ring_Z", g, V(0, 0.22, 0), V(0.02, 0.02, 0.27), M("woodMid"));
    }

    static void PencilCup(Transform p, Vector3 pos, Material m)
    {
        var g = G("PencilCup", p, pos);
        Cyl("Cup", g, V(0, 0.045, 0), 0.065, 0.09, m);
        string[] c = { "red", "yellow", "green" };
        for (int i = 0; i < 3; i++)
            Cyl("Pencil", g, V(-0.012 + i * 0.012, 0.1, (i - 1) * 0.008), 0.008, 0.14, M(c[i]), V((i - 1) * 8, 0, (1 - i) * 8));
    }

    static void Glue(Transform p, Vector3 pos)
    {
        var g = G("Glue", p, pos);
        Cyl("Bottle", g, V(0, 0.04, 0), 0.035, 0.08, M("white"));
        Cyl("Tip", g, V(0, 0.092, 0), 0.012, 0.025, M("orange"));
    }

    static void Jar(Transform p, Vector3 pos)
    {
        var g = G("ScrewJar", p, pos);
        Cyl("Screws", g, V(0, 0.03, 0), 0.058, 0.05, M("metal"));
        Cyl("Glass", g, V(0, 0.045, 0), 0.07, 0.09, M("glass"));
        Cyl("Lid", g, V(0, 0.095, 0), 0.074, 0.012, M("red"));
    }

    static void DeskLamp(Transform p, Vector3 pos, float yaw)
    {
        var g = G("DeskLamp (작업 조명)", p, pos, yaw);
        Cyl("Base", g, V(0, 0.012, 0), 0.14, 0.024, M("black"));
        Box("Arm_1", g, V(0, 0.17, 0.03), V(0.02, 0.32, 0.02), M("black"), V(-12, 0, 0));
        Box("Arm_2", g, V(0, 0.34, -0.06), V(0.02, 0.26, 0.02), M("black"), V(65, 0, 0));
        var head = G("Head", g, V(0, 0.36, -0.2));
        head.localRotation = Quaternion.Euler(-55f, 0f, 0f);
        Cyl("Shade", head, V(0, 0, 0), 0.13, 0.09, M("toolRed"));
        Sph("Bulb", head, V(0, -0.045, 0), V(0.06, 0.04, 0.06), M("bulb"));
        var l = new GameObject("Light").AddComponent<Light>();
        l.transform.SetParent(head, false);
        l.transform.localPosition = V(0, -0.08, 0);
        l.type = LightType.Point;
        l.color = Col(1f, 0.82f, 0.6f);
        l.intensity = 0.7f;
        l.range = 1.4f;
        l.shadows = LightShadows.None;
    }

    static void PendantBulb(Transform p, Vector3 bulbPos)
    {
        var g = G("PendantBulb (전구)", p, bulbPos);
        float cord = 3.0f - bulbPos.y - 0.08f;
        Cyl("Cord", g, V(0, 0.08 + cord / 2, 0), 0.01, cord, M("black"));
        Cyl("Socket", g, V(0, 0.065, 0), 0.045, 0.05, M("black"));
        Cyl("Cap", g, V(0, 2.99 - bulbPos.y, 0), 0.08, 0.02, M("black"));
        Sph("Bulb", g, V(0, 0, 0), V(0.1, 0.12, 0.1), M("bulb"));
    }

    static void PointLight(Transform p, string name, Vector3 pos, float intensity, float range)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(p, false);
        l.transform.position = pos;
        l.type = LightType.Point;
        l.color = Col(1f, 0.8f, 0.58f);
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        count++;
    }

    /// 로우폴리 미니어처 모델 놓기 (MiniatureModelsBuilder)
    static GameObject LPM(Transform p, string key, Vector3 pos, float yaw, double s = 1, Vector3? euler = null)
    {
        count++;
        if (!euler.HasValue)
        {
            pos += V(rnd.NextDouble() * 0.024 - 0.012, 0, rnd.NextDouble() * 0.02 - 0.01);
            yaw += (float)(rnd.NextDouble() * 24 - 12);
        }
        return MiniatureModelsBuilder.Place(p, key, pos, yaw, (float)s, euler);
    }

    /// 작은 세움 표 ("수리 중" 등). 글자는 +Z 반대쪽(-Z)에서 읽힘 → yaw 로 방향 조절
    static void TagCard(Transform p, Vector3 pos, float yaw, string text)
    {
        var g = G("Tag_" + text, p, pos, yaw);
        var card = G("Card", g, V(0, 0.035, 0), 0);
        card.localRotation = Quaternion.Euler(-15f, 0f, 0f);
        Box("Paper", card, V(0, 0, 0), V(0.13, 0.05, 0.004), M("posterCream"));
        Text(card, text, V(0, 0, -0.004), 0.0055, Col(0.3, 0.2, 0.15));
        Box("Foot", g, V(0, 0.004, 0.012), V(0.06, 0.008, 0.03), M("woodMid"));
    }

    static Transform Poster(Transform p, string name, Vector3 pos, float yaw, double w, double h, Material board, Material frame)
    {
        var g = G(name, p, pos, yaw);
        Box("Frame", g, V(0, 0, 0), V(w + 0.05, h + 0.05, 0.02), frame);
        Box("Board", g, V(0, 0, -0.004), V(w, h, 0.02), board);
        return g;
    }

    // ==================================================================
    // 기본 도구
    // ==================================================================
    static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
    static Color Col(double r, double g, double b, double a = 1.0) => new Color((float)r, (float)g, (float)b, (float)a);

    static Material M(string key)
    {
        if (mats.TryGetValue(key, out var m)) return m;
        Debug.LogWarning("[Props] 머티리얼 없음: " + key);
        return mats["white"];
    }

    static Transform G(string name, Transform parent, Vector3 pos = default, float yaw = 0f, double scale = 1.0)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * (float)scale;
        count++;
        return go.transform;
    }

    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material m, Vector3? euler)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
        go.transform.localScale = scale;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        if (go.transform.lossyScale.magnitude < 0.06f) r.shadowCastingMode = ShadowCastingMode.Off; // 아주 작은 조각은 그림자 생략
        count++;
        return go;
    }

    static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material m, Vector3? euler = null)
        => Prim(PrimitiveType.Cube, name, parent, pos, size, m, euler);

    /// 원기둥: 지름 d, 높이 h (Y 축)
    static GameObject Cyl(string name, Transform parent, Vector3 pos, double d, double h, Material m, Vector3? euler = null)
        => Prim(PrimitiveType.Cylinder, name, parent, pos, V(d, h / 2, d), m, euler);

    static GameObject Sph(string name, Transform parent, Vector3 pos, Vector3 size, Material m, Vector3? euler = null)
        => Prim(PrimitiveType.Sphere, name, parent, pos, size, m, euler);

    /// 박공 지붕 (삼각 기둥): x = 길이, y = 높이, z = 폭
    static GameObject Roof(Transform parent, Vector3 pos, Vector3 size, Material m)
    {
        var go = new GameObject("Roof");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.AddComponent<MeshFilter>().sharedMesh = prism;
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
        count++;
        return go;
    }

    static void Text(Transform parent, string text, Vector3 pos, double size, Color color, float yaw = 0f, float rotZ = 0f)
    {
        var go = new GameObject("Text_" + text.Replace("\n", " "));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, rotZ);
        var tm = go.AddComponent<TextMesh>();
        var font = Miniature.KoreanFont.Get();
        tm.text = text;
        tm.font = font;
        tm.fontSize = 64;
        tm.characterSize = (float)size;
        tm.lineSpacing = 1.05f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
        var tmat = AssetDatabase.LoadAssetAtPath<Material>(BaseMatDir + "/M_Text3D.mat");
        go.GetComponent<MeshRenderer>().sharedMaterial = tmat ? tmat : font.material;
        if (tmat) go.AddComponent<Text3DFix>();
        count++;
    }

    static GameObject Prefab(string name, Transform parent, Vector3 pos, float yaw, Vector3? euler = null)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(FT + name + ".prefab");
        if (!pf) { Debug.LogWarning("[Props] 프리팹 없음: " + name); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(euler ?? V(0, yaw, 0));
        count++;
        return go;
    }

    static Transform FindIn(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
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
        var r = t.GetComponent<Renderer>();
        return r ? r.bounds : WB(t.gameObject);
    }

    /// 렌더러 경계 기준으로 위치 맞추기
    static void Snap(GameObject go, float? minX = null, float? maxX = null, float? cx = null, float? minY = null, float? cy = null,
        float? minZ = null, float? maxZ = null, float? cz = null)
    {
        var b = WB(go);
        var d = Vector3.zero;
        if (minX.HasValue) d.x = minX.Value - b.min.x; else if (maxX.HasValue) d.x = maxX.Value - b.max.x; else if (cx.HasValue) d.x = cx.Value - b.center.x;
        if (minY.HasValue) d.y = minY.Value - b.min.y; else if (cy.HasValue) d.y = cy.Value - b.center.y;
        if (minZ.HasValue) d.z = minZ.Value - b.min.z; else if (maxZ.HasValue) d.z = maxZ.Value - b.max.z; else if (cz.HasValue) d.z = cz.Value - b.center.z;
        go.transform.position += d;
    }

    static void AddBoxCollider(GameObject go)
    {
        var b = WB(go);
        var bc = go.GetComponent<BoxCollider>();
        if (!bc) bc = go.AddComponent<BoxCollider>();
        bc.center = go.transform.InverseTransformPoint(b.center);
        var s = go.transform.InverseTransformVector(b.size);
        bc.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
    }

    static void SetStatic(GameObject root)
    {
        const StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.GetComponent<Light>() || t.GetComponent<TextMesh>()) continue; // 조명·글자는 제외
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
        }
    }

    /// 개발용 표시: 물건 이름 글자, 1.8m 기준 인형, 진열장 회색 상자
    static void DevMarkers(Transform ws, bool hide)
    {
        var keep = new HashSet<string> { "Label_공구세트", "Label_미니어처 수리점", "Label_미니어처 A" };
        foreach (var t in ws.GetComponentsInChildren<Transform>(true))
        {
            bool dev = (t.name.StartsWith("Label_") && !keep.Contains(t.name))
                       || t.name == "RefHuman_1.8m"
                       || (t.name.StartsWith("Item_") && t.parent && t.parent.name.StartsWith("DisplayCase"));
            if (!dev) continue;
            if (t.name.StartsWith("Label_") && t.parent && t.parent.name.StartsWith("ShopSign")) continue; // 바깥 간판은 유지
            Undo.RecordObject(t.gameObject, "dev markers");
            t.gameObject.SetActive(!hide);
        }
    }

    // ==================================================================
    // 머티리얼·텍스처
    // ==================================================================
    static void InitMats()
    {
        mats.Clear();
        void C(string k, double r, double g, double b, double smooth = 0.25) => mats[k] = Mat(k, Col((float)r, (float)g, (float)b), (float)smooth);
        void E(string k, Color baseC, Color em) => mats[k] = Mat(k, baseC, 0.3f, em);
        Material Load(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{BaseMatDir}/{n}.mat");

        C("woodLight", 0.8, 0.6, 0.4, 0.2);
        C("woodMid", 0.62, 0.43, 0.27, 0.2);
        mats["woodDark"] = Load("M_WoodDark") ?? Mat("woodDark", Col(0.35f, 0.22f, 0.14f), 0.2f);
        mats["metal"] = Load("M_Metal") ?? Mat("metal", Col(0.7f, 0.72f, 0.75f), 0.7f);
        mats["glass"] = Load("M_Glass") ?? Mat("glass", Col(0.8f, 0.9f, 1f), 0.9f);
        C("white", 0.93, 0.92, 0.9, 0.3);
        C("offwhite", 0.88, 0.85, 0.8);
        C("grey", 0.62, 0.64, 0.67);
        C("navy", 0.22, 0.29, 0.42);
        C("lightBlue", 0.55, 0.68, 0.82);
        C("cardboard", 0.74, 0.57, 0.38, 0.1);
        C("tape", 0.86, 0.76, 0.56, 0.4);
        C("red", 0.85, 0.18, 0.15, 0.5);
        C("yellow", 0.98, 0.78, 0.18, 0.5);
        C("blue", 0.2, 0.42, 0.85, 0.5);
        C("green", 0.3, 0.65, 0.3, 0.5);
        C("orange", 0.95, 0.5, 0.15, 0.5);
        C("pink", 0.95, 0.62, 0.7, 0.2);
        C("black", 0.08, 0.08, 0.09, 0.4);
        C("leaf", 0.3, 0.58, 0.26, 0.3);
        C("leafDark", 0.18, 0.44, 0.2, 0.3);
        C("grass", 0.4, 0.65, 0.3, 0.1);
        C("soil", 0.25, 0.17, 0.11, 0.05);
        C("potWhite", 0.95, 0.94, 0.9, 0.4);
        C("terracotta", 0.76, 0.42, 0.3, 0.2);
        C("glassDark", 0.15, 0.2, 0.25, 0.9);
        C("plush", 0.97, 0.96, 0.94, 0.05);
        C("bear", 0.86, 0.66, 0.42, 0.05);
        C("bearLight", 0.96, 0.86, 0.7, 0.05);
        C("robotWhite", 0.93, 0.94, 0.96, 0.5);
        C("chalk", 0.13, 0.16, 0.15, 0.1);
        C("posterDark", 0.33, 0.35, 0.38, 0.1);
        C("posterCream", 0.93, 0.88, 0.76, 0.1);
        C("rubber", 0.2, 0.24, 0.22, 0.15);
        C("seat", 0.22, 0.2, 0.2, 0.3);
        C("cream", 0.96, 0.92, 0.82);
        C("beige", 0.88, 0.78, 0.62);
        C("mint", 0.75, 0.88, 0.8);
        C("roofBrown", 0.5, 0.3, 0.2);
        C("roofGreen", 0.3, 0.5, 0.4);
        C("toolRed", 0.75, 0.12, 0.1, 0.55);
        C("toolRedDark", 0.6, 0.08, 0.07, 0.55);
        E("visor", Col(0.1f, 0.3f, 0.4f), Col(0.2f, 0.8f, 1f) * 1.5f);
        E("windowWarm", Col(1f, 0.85f, 0.5f), Col(1f, 0.75f, 0.4f) * 1.2f);
        E("bulb", Col(1f, 0.95f, 0.85f), Col(1f, 0.8f, 0.55f) * 4f);
        E("led", Col(1f, 0.9f, 0.7f), Col(1f, 0.75f, 0.45f) * 2.5f);

        mats["pegboard"] = Mat("pegboard", Color.white, 0.15f, null, PegboardTex(), new Vector2(52, 24));
        mats["cutmat"] = Mat("cutmat", Color.white, 0.2f, null, CutMatTex(), Vector2.one);
        mats["blueprint"] = Mat("blueprint", Color.white, 0.1f, null, BlueprintTex(), Vector2.one);
    }

    static Material Mat(string name, Color c, float smooth, Color? emission = null, Texture tex = null, Vector2? tiling = null)
    {
        string p = $"{MatDir}/M_P_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, p);
        }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.SetTexture("_BaseMap", tex);
        m.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
        }
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D Tex(string name, int w, int h, Func<int, int, Color> f)
    {
        string p = $"{TexDir}/T_{name}.png";
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            px[y * w + x] = f(x, y);
        t.SetPixels(px);
        t.Apply();
        File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), p), t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(p);
        imp.wrapMode = TextureWrapMode.Repeat;
        imp.mipmapEnabled = true;
        imp.anisoLevel = 4;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }

    /// 타공판: 나무색 판에 구멍 하나 (반복)
    static Texture2D PegboardTex() => Tex("Pegboard", 32, 32, (x, y) =>
    {
        float dx = x - 15.5f, dy = y - 15.5f;
        float r = Mathf.Sqrt(dx * dx + dy * dy);
        var wood = Col(0.84f, 0.67f, 0.47f);
        var hole = Col(0.22f, 0.15f, 0.1f);
        return Color.Lerp(hole, wood, Mathf.Clamp01(r - 4.5f));
    });

    /// 커팅 매트: 초록 바탕 + 격자
    static Texture2D CutMatTex() => Tex("CuttingMat", 256, 256, (x, y) =>
    {
        var bg = Col(0.12f, 0.4f, 0.3f);
        bool major = x % 64 < 2 || y % 64 < 2;
        bool minor = x % 16 == 0 || y % 16 == 0;
        bool edge = x < 6 || y < 6 || x > 249 || y > 249;
        if (edge) return Col(0.1f, 0.3f, 0.24f);
        if (major) return Col(0.75f, 0.9f, 0.8f);
        if (minor) return Color.Lerp(bg, Col(0.75f, 0.9f, 0.8f), 0.45f);
        return bg;
    });

    /// 도면: 파란 바탕 + 격자 + 흰 집 윤곽선
    static Texture2D BlueprintTex()
    {
        var segs = new List<Vector4>
        {
            new Vector4(60, 20, 200, 20), new Vector4(200, 20, 200, 80), new Vector4(60, 20, 60, 80), new Vector4(60, 80, 200, 80),
            new Vector4(50, 80, 130, 112), new Vector4(130, 112, 210, 80),
            new Vector4(115, 20, 115, 55), new Vector4(115, 55, 140, 55), new Vector4(140, 55, 140, 20),
            new Vector4(75, 45, 100, 45), new Vector4(100, 45, 100, 65), new Vector4(100, 65, 75, 65), new Vector4(75, 65, 75, 45),
            new Vector4(160, 45, 185, 45), new Vector4(185, 45, 185, 65), new Vector4(185, 65, 160, 65), new Vector4(160, 65, 160, 45),
            new Vector4(20, 10, 236, 10), new Vector4(20, 6, 20, 14), new Vector4(236, 6, 236, 14),
        };
        return Tex("Blueprint", 256, 128, (x, y) =>
        {
            var bg = Col(0.12f, 0.3f, 0.6f);
            if (x % 16 == 0 || y % 16 == 0) bg = Color.Lerp(bg, Color.white, 0.12f);
            var p = new Vector2(x, y);
            foreach (var s in segs)
            {
                var a = new Vector2(s.x, s.y);
                var b = new Vector2(s.z, s.w);
                var ab = b - a;
                float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                if ((a + ab * k - p).magnitude < 1.3f) return Col(0.92f, 0.96f, 1f);
            }
            return bg;
        });
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int i = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, i));
        AssetDatabase.CreateFolder(path.Substring(0, i), path.Substring(i + 1));
    }
}
