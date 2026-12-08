using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Miniature;

/// <summary>
/// 1204 스토리 v2 세팅: 가게 밖 시작 자리 · 팻말/카운터 표시 · S1 성당(가안) · S3 손님 3 + 중세마을 c·d(가안) · 수리 완료 선반 자리 4개 · StoryDirector 연결.
/// 슬롯 prefab 칸에 넣어 둔 태신 에셋은 그대로 둠. 다시 돌려도 같은 결과.
/// </summary>
public static class StoryV2Setup
{
    const string FlowRoot = "--SHOP FLOW (용성)--";
    const string MatDir = "Assets/_Miniature/Materials";
    const string CharDir = "Assets/_Miniature/Characters/Hodaart/CasualCharacterCollection3/Prefabs/Characters/";

    [MenuItem("Tools/Miniature/스토리 v2 (1204)/Setup 전체 흐름 (밖 오프닝 · S1 성당 · S2 비행선 · S3 중세마을 · 엔딩)")]
    public static void Setup()
    {
        var flowGo = GameObject.Find(FlowRoot);
        var flow = flowGo ? flowGo.GetComponent<ShopFlow>() : null;
        var tut = flow ? flow.tutorial : null;
        if (!flow || !tut || !flow.door || !flow.doorSign) { Debug.LogError("[StoryV2] ShopFlow · PlanTutorial · 문 · 팻말이 먼저 있어야 함"); return; }
        var root = tut.transform;
        Undo.RegisterFullObjectHierarchyUndo(flowGo, "Story v2");

        // ---------- S1: a 성당 (가안) ----------
        if (tut.slotA)
        {
            tut.slotA.slotId = "cathedral";
            tut.slotA.name = "Slot_Cathedral (미니어처 자리 · a 성당)";
            if (tut.slotA.placeholder && !tut.slotA.placeholder.name.StartsWith("Kit_Cathedral"))
            {
                Object.DestroyImmediate(tut.slotA.placeholder.gameObject);
                tut.slotA.placeholder = null;
            }
            if (!tut.slotA.placeholder)
            {
                var k = BuildCathedral(tut.spotA);
                k.transform.SetParent(tut.slotA.transform, true);
                k.kitId = "cathedral"; k.AutoBind();
                tut.slotA.placeholder = k;
            }
            EditorUtility.SetDirty(tut.slotA);
        }
        if (tut.parcelA) tut.parcelA.name = "ParcelBox_A (a 성당 상자)";
        if (tut.spotA) tut.spotA.name = "Spot_A (작업 부스 · 성당 자리)";
        if (tut.slotB) tut.slotB.name = "Slot_Airship (미니어처 자리 · b 비행선)";
        if (tut.parcelB) tut.parcelB.name = "ParcelBox_B (b 비행선 상자)";
        tut.linesA = new[] { "손님: 안녕하세요, 사장님.\n성당 모형이 떨어져서\n첨탑이랑 장미창이 빠졌어요.", "손님: 고쳐 주실 수 있을까요?\n이따 찾으러 올게요." };

        // ---------- 수리 완료 선반 (장식장 A 가운데 칸) 자리 4개 ----------
        tut.shelfSpotA = SpotAt(root, tut.shelfSpotA, "Shelf_A (수리 완료 선반 · 성당)", new Vector3(3.75f, 1.13f, -2.72f), 180f);
        tut.shelfSpotB = SpotAt(root, tut.shelfSpotB, "Shelf_B (수리 완료 선반 · 비행선)", new Vector3(2.95f, 1.13f, -2.72f), 205f);
        tut.shelfSpotC = SpotAt(root, tut.shelfSpotC, "Shelf_C (수리 완료 선반 · 중세마을 1)", new Vector3(2.12f, 1.13f, -2.72f), 180f);
        tut.shelfSpotD = SpotAt(root, tut.shelfSpotD, "Shelf_D (수리 완료 선반 · 중세마을 2)", new Vector3(1.38f, 1.13f, -2.72f), 180f);

        // ---------- S3: 손님 3 · 상자 · 중세마을 c·d ----------
        var oldC = flowGo.transform.Find("Customer_C (손님 3)"); if (oldC) Object.DestroyImmediate(oldC.gameObject);
        if (tut.customerB)
        {
            var cGo = Object.Instantiate(tut.customerB.gameObject, flowGo.transform);
            cGo.name = "Customer_C (손님 3)";
            foreach (Transform ch in cGo.transform) if (ch.name.StartsWith("Model (")) { Object.DestroyImmediate(ch.gameObject); break; }
            var npc = cGo.GetComponent<SimpleNPC>(); npc.faceAnimator = null;
            AttachModel(npc, "Character 07", "Model (Hodaart C07)");
            cGo.SetActive(true);
            tut.customerC = npc;
        }
        var oldP = root.Find("ParcelBox_C (c·d 중세마을 상자)"); if (oldP) Object.DestroyImmediate(oldP.gameObject);
        var pc = Object.Instantiate(flow.parcel.gameObject, root); pc.name = "ParcelBox_C (c·d 중세마을 상자)"; pc.SetActive(true);
        tut.parcelC = pc.GetComponent<ParcelBox>();

        tut.spotCD = SpotAt(root, tut.spotCD, "Spot_CD (작업 부스 · 중세마을 c·d 자리)", new Vector3(-1.75f, 0.95f, 0.75f), 0f);
        GameObject keepC = tut.slotC ? tut.slotC.prefab : null, keepD = tut.slotD ? tut.slotD.prefab : null;
        var oldPair = root.Find("Pair_CD (중세마을 c·d 묶음)"); if (oldPair) Object.DestroyImmediate(oldPair.gameObject);
        var pair = new GameObject("Pair_CD (중세마을 c·d 묶음)").transform;
        pair.SetParent(root, false); pair.SetPositionAndRotation(tut.spotCD.position, tut.spotCD.rotation);
        tut.pairRoot = pair;
        var anchor = tut.slotA ? tut.slotA.interiorAnchor : null;
        tut.slotC = MakeSlot(pair, "Slot_TownC (미니어처 자리 · c 중세마을 1)", "town_c", keepC, anchor, BuildTownHouses(pair, new Vector3(0f, 0f, -0.32f)));
        tut.slotD = MakeSlot(pair, "Slot_TownD (미니어처 자리 · d 중세마을 2)", "town_d", keepD, anchor, BuildTownGate(pair, new Vector3(0f, 0f, 0.32f)));
        tut.nameA = "성당"; tut.nameB = "비행선"; tut.nameC = "중세마을 1"; tut.nameD = "중세마을 2";
        tut.continueToTown = false;

        // ---------- 태신 완성 에셋: 작업대 기준 자리 · 장식장 A 윗면 큰 모형 자리 ----------
        var benchT = GameObject.Find("--WORKSHOP (수리점)--/Workbench (작업대)");
        tut.bench = benchT ? benchT.transform : null;
        tut.useTaesinAssets = true;
        tut.shelfTopA = SpotAt(root, tut.shelfTopA, "ShelfTop_A (장식장 윗면 · 태신 성당)", new Vector3(3.55f, 2.0f, -2.65f), 180f);
        tut.shelfTopB = SpotAt(root, tut.shelfTopB, "ShelfTop_B (장식장 윗면 · 태신 비행선)", new Vector3(1.65f, 2.0f, -2.65f), 90f);

        // ---------- 가게 밖 시작 자리 · 팻말 표시 · 카운터 표시 ----------
        var os = flowGo.transform.Find("OutsideStart (가게 문 앞 · 스토리 시작)");
        if (!os) { os = new GameObject("OutsideStart (가게 문 앞 · 스토리 시작)").transform; os.SetParent(flowGo.transform, false); }
        os.SetPositionAndRotation(new Vector3(6.75f, 0f, -1.9f), Quaternion.Euler(0f, 270f, 0f));

        var sign = flow.doorSign.transform;
        var oldSm = sign.Find("Marker_팻말"); if (oldSm) Object.DestroyImmediate(oldSm.gameObject);
        var sm = new GameObject("Marker_팻말"); sm.transform.SetParent(sign, false);
        var rs = sign.GetComponentsInChildren<Renderer>(); var sb = rs.Length > 0 ? rs[0].bounds : new Bounds(sign.position, Vector3.one * 0.5f);
        foreach (var r in rs) sb.Encapsulate(r.bounds);
        sm.transform.position = sb.center;
        var ls = sign.lossyScale; sm.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
        var smg = sm.AddComponent<MarkerGlow>(); smg.size = sb.size + new Vector3(0.08f, 0.08f, 0.08f); smg.color = MarkerGlow.Yellow;
        sm.SetActive(false);

        var oldCm = flowGo.transform.Find("Marker_카운터 (사장 자리)"); if (oldCm) Object.DestroyImmediate(oldCm.gameObject);
        var cm = new GameObject("Marker_카운터 (사장 자리)"); cm.transform.SetParent(flowGo.transform, false);
        cm.transform.position = new Vector3(-0.5f, 0.04f, -1.2f);
        var cmg = cm.AddComponent<MarkerGlow>(); cmg.size = new Vector3(0.7f, 0.06f, 0.7f); cmg.color = MarkerGlow.Orange;
        cm.SetActive(false);

        // ---------- StoryDirector ----------
        var dGo = flowGo.transform.Find("StoryDirector (스토리 v2 · 1204)");
        if (!dGo) { dGo = new GameObject("StoryDirector (스토리 v2 · 1204)").transform; dGo.SetParent(flowGo.transform, false); }
        var dir = dGo.GetComponent<StoryDirector>(); if (!dir) dir = dGo.gameObject.AddComponent<StoryDirector>();
        dir.flow = flow; dir.tutorial = tut; dir.opening = flow.opening; dir.panel = flow.messagePanel;
        dir.outsideStart = os; dir.signMarker = sm; dir.counterMarker = cm;
        flow.story = dir;

        EditorUtility.SetDirty(flow); EditorUtility.SetDirty(tut); EditorUtility.SetDirty(dir);
        EditorSceneManager.MarkSceneDirty(flowGo.scene);
        Debug.Log("[StoryV2] 완료 — 밖 오프닝 → 불·라디오·공구가방 → 카운터 → S1 성당 · S2 비행선 · S3 중세마을 c·d → 엔딩");
    }

    static Transform SpotAt(Transform root, Transform existing, string name, Vector3 pos, float yaw)
    {
        var t = existing;
        if (!t) { t = new GameObject(name).transform; t.SetParent(root, false); }
        t.name = name;
        t.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        return t;
    }

    static MiniatureSlot MakeSlot(Transform parent, string name, string id, GameObject prefab, Transform anchor, MiniatureKit placeholder)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var slot = go.AddComponent<MiniatureSlot>();
        slot.slotId = id; slot.prefab = prefab; slot.interiorAnchor = anchor;
        placeholder.transform.SetParent(go.transform, true);
        placeholder.kitId = id;
        placeholder.AutoBind();
        slot.placeholder = placeholder;
        return slot;
    }

    static void AttachModel(SimpleNPC npc, string prefabName, string childName)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(CharDir + prefabName + ".prefab");
        if (!pf) { Debug.LogError("[StoryV2] 프리팹 없음: " + prefabName); return; }
        var model = (GameObject)PrefabUtility.InstantiatePrefab(pf, npc.transform);
        model.name = childName;
        model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity;
        var ls = npc.transform.lossyScale;
        model.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
        foreach (var c in model.GetComponentsInChildren<Collider>()) c.enabled = false;
        Animator body = null;
        foreach (var a in model.GetComponentsInChildren<Animator>(true))
            if (a.runtimeAnimatorController && a.runtimeAnimatorController.name == "AC_Character_Animator_Controller") body = a;
        if (body) { body.applyRootMotion = false; body.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
        npc.animator = body; npc.walkParam = "Walk 1";
        EditorUtility.SetDirty(npc);
    }

    // ------------------------------------------------------------------ 가안: a 성당 (첨탑 · 장미창을 손으로 끼우기)
    static MiniatureKit BuildCathedral(Transform spot)
    {
        var g = new GameObject("Kit_Cathedral (a 성당 · 가안)").transform;
        g.SetPositionAndRotation(spot.position, spot.rotation);
        g.localScale = Vector3.one * 0.75f;   // 높이 약 0.36m → 수리 완료 선반 칸(0.4m)에 들어감
        var stone = Mat("M_SV2_Stone", new Color(0.86f, 0.82f, 0.72f));
        var stoneD = Mat("M_SV2_StoneDark", new Color(0.62f, 0.58f, 0.52f));
        var slate = Mat("M_SV2_Slate", new Color(0.30f, 0.34f, 0.42f));
        var ground = Mat("M_SV2_Ground", new Color(0.45f, 0.58f, 0.35f));
        var glass = Mat("M_SV2_RoseGlass", new Color(0.35f, 0.45f, 0.95f), true);
        var gold = Mat("M_SV2_Gold", new Color(0.9f, 0.72f, 0.3f));
        var door = Mat("M_SV2_Door", new Color(0.38f, 0.22f, 0.12f));

        Prim(PrimitiveType.Cube, g, "Base", new Vector3(0f, 0.015f, 0f), new Vector3(0.56f, 0.03f, 0.36f), ground);
        Prim(PrimitiveType.Cube, g, "Nave", new Vector3(0.04f, 0.13f, 0f), new Vector3(0.34f, 0.2f, 0.2f), stone);
        var roof = Prim(PrimitiveType.Cube, g, "Nave_Roof", new Vector3(0.04f, 0.23f, 0f), new Vector3(0.35f, 0.13f, 0.13f), slate);
        roof.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
        var apse = Prim(PrimitiveType.Cylinder, g, "Apse", new Vector3(0.21f, 0.1f, 0f), new Vector3(0.16f, 0.07f, 0.16f), stone);
        Prim(PrimitiveType.Cylinder, g, "Apse_Roof", new Vector3(0.21f, 0.185f, 0f), new Vector3(0.12f, 0.02f, 0.12f), slate);
        for (int i = 0; i < 3; i++)
            Prim(PrimitiveType.Cube, g, "Window_" + i, new Vector3(-0.06f + i * 0.09f, 0.15f, -0.101f), new Vector3(0.025f, 0.07f, 0.005f), glass);
        // 앞면 (-x): 두 탑 + 문 + 장미창 자리
        foreach (var z in new[] { -0.075f, 0.075f })
        {
            Prim(PrimitiveType.Cube, g, z < 0 ? "Tower_L" : "Tower_R", new Vector3(-0.15f, 0.18f, z), new Vector3(0.075f, 0.3f, 0.075f), stone);
            Prim(PrimitiveType.Cube, g, "Tower_Band", new Vector3(-0.15f, 0.3f, z), new Vector3(0.085f, 0.015f, 0.085f), stoneD);
        }
        Prim(PrimitiveType.Cube, g, "Door", new Vector3(-0.1505f, 0.07f, 0f), new Vector3(0.005f, 0.08f, 0.05f), door);
        Prim(PrimitiveType.Cube, g, "Facade", new Vector3(-0.14f, 0.14f, 0f), new Vector3(0.02f, 0.22f, 0.08f), stoneD);
        // 왼쪽 탑 첨탑 (멀쩡함)
        Spire(g, "Spire_L", new Vector3(-0.15f, 0.33f, -0.075f), slate, gold);
        // 빈자리 2개
        var rose = new Vector3(-0.152f, 0.17f, 0f);
        Socket(g, "Slot_Rose (장미창 빈자리)", rose, Quaternion.Euler(0f, 0f, 90f), 0.06f, "cat_rose", new Vector3(0.09f, 0.06f, 0.09f), Vector3.zero);
        Socket(g, "Slot_Spire (오른쪽 첨탑 빈자리)", new Vector3(-0.15f, 0.33f, 0.075f), Quaternion.identity, 0.07f, "cat_spire", new Vector3(0.1f, 0.18f, 0.1f), new Vector3(0f, 0.08f, 0f));
        // 떨어진 조각 2개 (성당 옆 바닥)
        var pr = new GameObject("Piece_Rose (떨어진 장미창)"); pr.transform.SetParent(g, false);
        pr.transform.localPosition = new Vector3(-0.05f, 0.012f, -0.27f);
        pr.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
        Prim(PrimitiveType.Cylinder, pr.transform, "Frame", Vector3.zero, new Vector3(0.075f, 0.006f, 0.075f), stoneD);
        Prim(PrimitiveType.Cylinder, pr.transform, "Glass", new Vector3(0f, 0.004f, 0f), new Vector3(0.058f, 0.004f, 0.058f), glass);
        var bcr = pr.AddComponent<BoxCollider>(); bcr.size = new Vector3(0.08f, 0.03f, 0.08f);
        MakePart(pr, "cat_rose");
        var ps = new GameObject("Piece_Spire (떨어진 첨탑)"); ps.transform.SetParent(g, false);
        ps.transform.localPosition = new Vector3(0.16f, 0.02f, -0.26f);
        ps.transform.localRotation = Quaternion.Euler(0f, 30f, 80f);
        Spire(ps.transform, "Spire", Vector3.zero, slate, gold);
        var bcs = ps.AddComponent<BoxCollider>(); bcs.center = new Vector3(0f, 0.07f, 0f); bcs.size = new Vector3(0.08f, 0.16f, 0.08f);
        MakePart(ps, "cat_spire");
        return g.gameObject.AddComponent<MiniatureKit>();
    }

    static void Spire(Transform p, string name, Vector3 lp, Material slate, Material gold)
    {
        var s = new GameObject(name).transform; s.SetParent(p, false); s.localPosition = lp;
        float[] w = { 0.07f, 0.05f, 0.032f, 0.016f };
        for (int i = 0; i < w.Length; i++) Prim(PrimitiveType.Cylinder, s, "Cone_" + i, new Vector3(0f, 0.02f + i * 0.032f, 0f), new Vector3(w[i], 0.017f, w[i]), slate);
        Prim(PrimitiveType.Cube, s, "Cross_V", new Vector3(0f, 0.155f, 0f), new Vector3(0.006f, 0.035f, 0.006f), gold);
        Prim(PrimitiveType.Cube, s, "Cross_H", new Vector3(0f, 0.162f, 0f), new Vector3(0.02f, 0.006f, 0.006f), gold);
    }

    // ------------------------------------------------------------------ 가안: c 중세마을 1 (집 세 채 · 지붕과 굴뚝 떨어짐)
    static MiniatureKit BuildTownHouses(Transform pair, Vector3 local)
    {
        var g = new GameObject("Kit_TownC (c 중세마을 1 · 가안)").transform;
        g.SetParent(pair, false); g.localPosition = local; g.localRotation = Quaternion.identity;
        var grass = Mat("M_SV2_Grass", new Color(0.48f, 0.64f, 0.34f));
        var path = Mat("M_SV2_Path", new Color(0.72f, 0.63f, 0.48f));
        var wall = Mat("M_SV2_Plaster", new Color(0.93f, 0.88f, 0.76f));
        var timber = Mat("M_SV2_Timber", new Color(0.36f, 0.22f, 0.12f));
        var roofR = Mat("M_SV2_RoofRed", new Color(0.72f, 0.3f, 0.2f));
        var roofB = Mat("M_SV2_RoofBrown", new Color(0.5f, 0.32f, 0.2f));
        var brick = Mat("M_SV2_Brick", new Color(0.6f, 0.32f, 0.25f));
        var leaf = Mat("M_SV2_Leaf", new Color(0.3f, 0.52f, 0.25f));

        Prim(PrimitiveType.Cube, g, "Base", new Vector3(0f, 0.012f, 0f), new Vector3(0.4f, 0.024f, 0.28f), grass);
        Prim(PrimitiveType.Cube, g, "Path", new Vector3(0f, 0.025f, 0f), new Vector3(0.4f, 0.003f, 0.06f), path);
        Vector3[] pos = { new Vector3(-0.12f, 0f, -0.08f), new Vector3(0.02f, 0f, -0.08f), new Vector3(0.12f, 0f, 0.09f) };
        Vector3[] sz = { new Vector3(0.1f, 0.09f, 0.08f), new Vector3(0.11f, 0.11f, 0.09f), new Vector3(0.12f, 0.08f, 0.09f) };
        for (int i = 0; i < 3; i++)
        {
            var h = sz[i]; var c = pos[i] + new Vector3(0f, 0.024f + h.y * 0.5f, 0f);
            Prim(PrimitiveType.Cube, g, "House_" + i, c, h, wall);
            Prim(PrimitiveType.Cube, g, "Beam_" + i, c + new Vector3(0f, 0f, -h.z * 0.5f - 0.002f), new Vector3(h.x, 0.008f, 0.004f), timber);
            Prim(PrimitiveType.Cube, g, "Door_" + i, c + new Vector3(0f, -h.y * 0.3f, -h.z * 0.5f - 0.002f), new Vector3(0.022f, 0.035f, 0.004f), timber);
            var top = c + new Vector3(0f, h.y * 0.5f, 0f);
            if (i == 1)
            {
                Socket(g, "Slot_Roof (지붕 빈자리)", top + new Vector3(0f, 0.03f, 0f), Quaternion.identity, 0.06f, "town_roof", new Vector3(h.x + 0.03f, 0.08f, h.z + 0.03f), Vector3.zero);
                Socket(g, "Slot_Chimney (굴뚝 빈자리)", top + new Vector3(0.03f, 0.06f, 0.02f), Quaternion.identity, 0.035f, "town_chimney", new Vector3(0.04f, 0.06f, 0.04f), Vector3.zero);
            }
            else
            {
                var r = Prim(PrimitiveType.Cube, g, "Roof_" + i, top + new Vector3(0f, 0.02f, 0f), new Vector3(h.x + 0.02f, h.z * 0.62f, h.z * 0.62f), i == 0 ? roofR : roofB);
                r.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
            }
        }
        Prim(PrimitiveType.Cylinder, g, "Tree_Trunk", new Vector3(-0.15f, 0.05f, 0.09f), new Vector3(0.015f, 0.03f, 0.015f), timber);
        Prim(PrimitiveType.Sphere, g, "Tree_Leaf", new Vector3(-0.15f, 0.1f, 0.09f), new Vector3(0.07f, 0.07f, 0.07f), leaf);
        // 떨어진 지붕 · 굴뚝
        var pr = new GameObject("Piece_Roof (떨어진 지붕)"); pr.transform.SetParent(g, false);
        pr.transform.localPosition = new Vector3(0.27f, 0.03f, -0.1f); pr.transform.localRotation = Quaternion.Euler(0f, 25f, 0f);
        var rr = Prim(PrimitiveType.Cube, pr.transform, "Roof", Vector3.zero, new Vector3(0.13f, 0.056f, 0.056f), roofR);
        rr.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
        var bc = pr.AddComponent<BoxCollider>(); bc.size = new Vector3(0.13f, 0.08f, 0.09f);
        MakePart(pr, "town_roof");
        var pch = new GameObject("Piece_Chimney (떨어진 굴뚝)"); pch.transform.SetParent(g, false);
        pch.transform.localPosition = new Vector3(0.24f, 0.015f, 0.1f); pch.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Prim(PrimitiveType.Cube, pch.transform, "Chimney", Vector3.zero, new Vector3(0.025f, 0.05f, 0.025f), brick);
        var bc2 = pch.AddComponent<BoxCollider>(); bc2.size = new Vector3(0.04f, 0.07f, 0.04f);
        MakePart(pch, "town_chimney");
        return g.gameObject.AddComponent<MiniatureKit>();
    }

    // ------------------------------------------------------------------ 가안: d 중세마을 2 (성문 · 깃발 떨어짐)
    static MiniatureKit BuildTownGate(Transform pair, Vector3 local)
    {
        var g = new GameObject("Kit_TownD (d 중세마을 2 · 가안)").transform;
        g.SetParent(pair, false); g.localPosition = local; g.localRotation = Quaternion.identity;
        var grass = Mat("M_SV2_Grass", new Color(0.48f, 0.64f, 0.34f));
        var stone = Mat("M_SV2_Stone", new Color(0.86f, 0.82f, 0.72f));
        var stoneD = Mat("M_SV2_StoneDark", new Color(0.62f, 0.58f, 0.52f));
        var slate = Mat("M_SV2_Slate", new Color(0.30f, 0.34f, 0.42f));
        var timber = Mat("M_SV2_Timber", new Color(0.36f, 0.22f, 0.12f));
        var flag = Mat("M_SV2_Flag", new Color(0.8f, 0.2f, 0.22f));

        Prim(PrimitiveType.Cube, g, "Base", new Vector3(0f, 0.012f, 0f), new Vector3(0.4f, 0.024f, 0.28f), grass);
        Prim(PrimitiveType.Cube, g, "Wall_L", new Vector3(-0.12f, 0.07f, 0f), new Vector3(0.14f, 0.09f, 0.04f), stone);
        Prim(PrimitiveType.Cube, g, "Wall_R", new Vector3(0.12f, 0.07f, 0f), new Vector3(0.14f, 0.09f, 0.04f), stone);
        for (int i = 0; i < 6; i++)
        {
            float x = -0.18f + i * 0.072f; if (Mathf.Abs(x) < 0.06f) continue;
            Prim(PrimitiveType.Cube, g, "Merlon_" + i, new Vector3(x, 0.125f, 0f), new Vector3(0.02f, 0.02f, 0.04f), stoneD);
        }
        foreach (var x in new[] { -0.045f, 0.045f })
        {
            Prim(PrimitiveType.Cylinder, g, x < 0 ? "Tower_L" : "Tower_R", new Vector3(x, 0.1f, 0f), new Vector3(0.06f, 0.08f, 0.06f), stone);
            Prim(PrimitiveType.Cylinder, g, "TowerRoof", new Vector3(x, 0.195f, 0f), new Vector3(0.07f, 0.016f, 0.07f), slate);
            Prim(PrimitiveType.Cylinder, g, "TowerRoof2", new Vector3(x, 0.22f, 0f), new Vector3(0.04f, 0.012f, 0.04f), slate);
        }
        Prim(PrimitiveType.Cube, g, "Arch", new Vector3(0f, 0.1f, 0f), new Vector3(0.05f, 0.03f, 0.045f), stoneD);
        Prim(PrimitiveType.Cylinder, g, "Pole_L", new Vector3(-0.045f, 0.27f, 0f), new Vector3(0.006f, 0.035f, 0.006f), timber);
        // 빈자리: 성문 · 오른쪽 깃발
        Socket(g, "Slot_Gate (성문 빈자리)", new Vector3(0f, 0.055f, -0.02f), Quaternion.identity, 0.05f, "town_gate", new Vector3(0.06f, 0.07f, 0.03f), Vector3.zero);
        Socket(g, "Slot_Flag (깃발 빈자리)", new Vector3(0.045f, 0.27f, 0f), Quaternion.identity, 0.05f, "town_flag", new Vector3(0.06f, 0.08f, 0.04f), Vector3.zero);
        var pgt = new GameObject("Piece_Gate (떨어진 성문)"); pgt.transform.SetParent(g, false);
        pgt.transform.localPosition = new Vector3(-0.1f, 0.03f, -0.1f); pgt.transform.localRotation = Quaternion.Euler(80f, 15f, 0f);
        Prim(PrimitiveType.Cube, pgt.transform, "Gate", Vector3.zero, new Vector3(0.045f, 0.06f, 0.008f), timber);
        Prim(PrimitiveType.Cube, pgt.transform, "Band", new Vector3(0f, 0.01f, -0.005f), new Vector3(0.046f, 0.006f, 0.003f), slate);
        var bc = pgt.AddComponent<BoxCollider>(); bc.size = new Vector3(0.06f, 0.07f, 0.03f);
        MakePart(pgt, "town_gate");
        var pf = new GameObject("Piece_Flag (떨어진 깃발)"); pf.transform.SetParent(g, false);
        pf.transform.localPosition = new Vector3(0.12f, 0.03f, -0.1f); pf.transform.localRotation = Quaternion.Euler(0f, 0f, 85f);
        Prim(PrimitiveType.Cylinder, pf.transform, "Pole", Vector3.zero, new Vector3(0.006f, 0.035f, 0.006f), timber);
        Prim(PrimitiveType.Cube, pf.transform, "Cloth", new Vector3(0.018f, 0.022f, 0f), new Vector3(0.03f, 0.02f, 0.002f), flag);
        var bc2 = pf.AddComponent<BoxCollider>(); bc2.size = new Vector3(0.06f, 0.08f, 0.04f);
        MakePart(pf, "town_flag");
        return g.gameObject.AddComponent<MiniatureKit>();
    }

    // ------------------------------------------------------------------ 공통 (PlanS23Setup 과 같은 규칙)
    static RepairSocket Socket(Transform parent, string name, Vector3 lp, Quaternion lr, float radius, string id, Vector3 markerSize, Vector3 markerOffset)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false); go.transform.localPosition = lp; go.transform.localRotation = lr;
        var sc = go.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = radius;
        var rs = go.AddComponent<RepairSocket>();
        rs.acceptId = id; rs.lockPart = true; rs.attachTransform = go.transform; rs.showInteractableHoverMeshes = false;
        if (rs.onPlaced == null) rs.onPlaced = new UnityEngine.Events.UnityEvent();
        var marker = new GameObject("Marker (주황)");
        marker.transform.SetParent(go.transform, false); marker.transform.localPosition = markerOffset;
        var mg = marker.AddComponent<MarkerGlow>(); mg.size = markerSize; mg.color = MarkerGlow.Orange;
        marker.SetActive(false);
        return rs;
    }

    static RepairPart MakePart(GameObject go, string id)
    {
        var rb = go.GetComponent<Rigidbody>(); if (!rb) rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true; rb.useGravity = false;
        var g = go.AddComponent<XRGrabInteractable>();
        g.movementType = XRBaseInteractable.MovementType.Kinematic; g.throwOnDetach = false; g.useDynamicAttach = false;
        var p = go.AddComponent<RepairPart>(); p.partId = id;
        go.AddComponent<HoverGlow>().attention = true;
        return p;
    }

    static GameObject Prim(PrimitiveType type, Transform p, string name, Vector3 lp, Vector3 scale, Material m)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(p, false);
        g.transform.localPosition = lp;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    static Material Mat(string name, Color c, bool emissive = false)
    {
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", 0.25f);
        if (emissive)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * 0.6f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
