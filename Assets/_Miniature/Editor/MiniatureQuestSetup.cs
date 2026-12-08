using Miniature;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using VRPark;

/// <summary>
/// Tools > Miniature > Setup 1123 추가사항
/// (먼저 Setup Travel 이 되어 있어야 함. 다시 실행해도 같은 결과가 되도록 만들어져 있음)
///  0. 컨트롤러 모델 → 손 모델 (ControllerHand)
///  1. 진입 핀 1·2·3 잠금 단계 (1 = 처음부터, 2 = 다리 수리 후, 3 = 다음 미션)
///  2~3. 다리 수리 시연 구역 (다리 동쪽 끝 볼트를 드라이버로 클릭 → 판자 조립 → 벨소리 + 핀 2 열림)
///  5. "작업실로 돌아가기" 문 → 바닥의 빛 원에 도달하면 귀환
///  +  공구세트: 드라이버를 집어야 미니어처에 들어갈 수 있음 (안내 문구, 손에 드라이버)
/// </summary>
public static class MiniatureQuestSetup
{
    const string TravelRoot = "--TRAVEL (미니어처 진입·귀환)--";
    const string MatDir = "Assets/_Miniature/Materials";
    static readonly Vector3 ReturnLocal = new Vector3(21.5f, 0f, 7.5f); // 사거리 남동쪽, 집 A 앞 (마을 로컬)

    // 배치도(1123): 1 = 사거리(처음부터), 2 = 다리 서쪽(다리 수리 후), 3 = 성 앞(다음 미션)
    static readonly (string key, string name, Vector3 local, float yaw, int stage)[] Pins =
    {
        ("사거리", "EntryPoint_1 사거리 (파손 A)", new Vector3(15.0f, 0f, 1.5f), -90f, 0),
        ("다리 서쪽", "EntryPoint_2 다리 서쪽 (파손 B)", new Vector3(-9.0f, 0f, 0f), 90f, 1),
        ("성 앞", "EntryPoint_3 성 앞 (파손 C)", new Vector3(-16.5f, 0f, -2.0f), 0f, 2),
    };

    [MenuItem("Tools/Miniature/Setup 1123 추가사항 (손·잠금·다리 수리·귀환 지점)")]
    public static void SetupMenu()
    {
        if (Setup()) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    public static bool Setup()
    {
        var travelRoot = FindByName(TravelRoot);
        var xr = Object.FindFirstObjectByType<XROrigin>();
        var mini = FindByName("Miniature_A (P_TownA x1/40)");
        var big = FindTownBig();
        if (!travelRoot || !xr || !mini || !big)
        {
            Debug.LogError($"[Quest] 설정 실패: travel={travelRoot} xr={xr} mini={mini} big={big} (먼저 Setup Travel 을 실행하세요)");
            return false;
        }

        SetupHands(xr);
        SetupProgress(travelRoot);
        SetupEntryLocks(mini);
        SetupBridge(big, mini);
        SetupReturnPoint(travelRoot, big, mini);
        SetupTools(travelRoot);

        AssetDatabase.SaveAssets();
        Debug.Log("[Quest] 1123 추가사항 설정 완료");
        return true;
    }

    // ------------------------------------------------------------------
    // 0. 손 모델
    // ------------------------------------------------------------------
    static void SetupHands(XROrigin xr)
    {
        var skin = Mat("HandSkin", new Color(0.96f, 0.8f, 0.68f), Color.black, 0.25f);
        var cuff = Mat("HandCuff", new Color(0.22f, 0.36f, 0.62f), Color.black, 0.2f);
        var toolHandle = Mat("ToolHandle", new Color(0.9f, 0.25f, 0.15f), Color.black, 0.5f);
        var toolMetal = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Metal.mat");
        foreach (var side in new[] { "Left", "Right" })
        {
            var ctrl = FindChild(xr.transform, side + " Controller");
            if (!ctrl) { Debug.LogWarning($"[Quest] {side} Controller 없음"); continue; }
            var oldVis = ctrl.Find(side + " Controller Visual");
            if (oldVis)
            {
                Undo.RecordObject(oldVis.gameObject, "hide controller");
                oldVis.gameObject.SetActive(false);
            }
            var handT = ctrl.Find(side + " Hand Visual");
            if (!handT)
            {
                var go = new GameObject(side + " Hand Visual");
                Undo.RegisterCreatedObjectUndo(go, "hand");
                handT = go.transform;
                handT.SetParent(ctrl, false);
            }
            var hand = handT.GetComponent<ControllerHand>();
            if (!hand) hand = Undo.AddComponent<ControllerHand>(handT.gameObject);
            hand.isLeft = side == "Left";
            hand.skinMaterial = skin;
            hand.cuffMaterial = cuff;
            hand.toolHandleMaterial = toolHandle;
            hand.toolMetalMaterial = toolMetal;
            hand.Build();
            EditorUtility.SetDirty(hand);
        }
    }

    // ------------------------------------------------------------------
    // 1. 진행 단계 + 진입 핀 잠금
    // ------------------------------------------------------------------
    static void SetupProgress(Transform travelRoot)
    {
        if (!travelRoot.GetComponent<QuestProgress>()) Undo.AddComponent<QuestProgress>(travelRoot.gameObject);
    }

    static void SetupEntryLocks(Transform mini)
    {
        var locked = Mat("TravelPinLocked", new Color(0.35f, 0.35f, 0.38f), Color.black, 0.3f);
        foreach (var ep in Object.FindObjectsByType<MiniatureEntryPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.RecordObject(ep.gameObject, "pin");
            Undo.RecordObject(ep.transform, "pin");
            Undo.RecordObject(ep, "pin");
            foreach (var (key, name, local, yaw, stage) in Pins)
            {
                if (!ep.name.Contains(key)) continue;
                ep.name = name;
                ep.transform.position = mini.TransformPoint(local);
                ep.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                ep.unlockStage = stage;
                break;
            }
            ep.lockedMaterial = locked;
            EditorUtility.SetDirty(ep);
        }
    }

    // ------------------------------------------------------------------
    // 2~3. 다리 수리 — 수리 시연 구역 (다리 동쪽 끝의 볼트를 드라이버로 클릭)
    // ------------------------------------------------------------------
    const int PlankCount = 6;

    static void SetupBridge(Transform big, Transform mini)
    {
        var bigBridge = big.Find("Bridge (파손 B)");
        var miniBridge = mini.Find("Bridge (파손 B)");
        var socket = bigBridge ? bigBridge.Find("BridgePart_SocketPoint (미션: 다리 부품 자리)") : null;
        if (!bigBridge || !miniBridge || !socket) { Debug.LogError("[Quest] 다리/부품 자리를 찾지 못함"); return; }

        // 이전 설치물 정리 (부품 놓기 방식 포함)
        foreach (var n in new[] { "Bridge_Repaired (수리된 상판)", "RepairGhost (부품 자리 안내)", "RepairZone (수리 구역)", "RepairSpot (수리 지점)" })
        {
            Kill(bigBridge.Find(n));
            Kill(miniBridge.Find(n));
        }
        Kill(socket.Find("Msg_수리 완료"));
        Kill(big.Find("BridgePart_Plank (다리 부품)"));
        Kill(big.Find("Hint_다리 부품"));
        var oldTrigger = socket.GetComponent<BoxCollider>();
        if (oldTrigger) Undo.DestroyObjectImmediate(oldTrigger);

        var mWood = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Wood.mat");
        var mWoodDark = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_WoodDark.mat");
        var mMetal = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Metal.mat");
        var mDark = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Dark.mat");
        var mPlank = Mat("PlankNew", new Color(0.92f, 0.7f, 0.42f), new Color(1f, 0.6f, 0.2f) * 0.15f, 0.3f);
        var mGhost = TransparentMat("RepairGhost", new Color(0.4f, 0.9f, 1f, 0.35f));
        var mZone = Mat("RepairZone", new Color(1f, 0.8f, 0.2f), new Color(1f, 0.7f, 0.1f) * 1.2f, 0.2f);
        var mBolt = Mat("RepairBolt", new Color(0.85f, 0.72f, 0.35f), Color.black, 0.8f);
        var mGlow = Mat("RepairGlow", new Color(1f, 0.85f, 0.3f), new Color(1f, 0.75f, 0.2f) * 1.5f, 0.2f);

        Vector3 gapLocal = bigBridge.InverseTransformPoint(socket.position); // (-0.4, -0.2, 0)
        var deckSize = new Vector3(2.95f, 0.4f, 3.5f);

        // 수리된 상판 (판자 6장 + 난간 + 걷는 바닥)
        var deck = BuildDeck(bigBridge, gapLocal, deckSize, mWood, mPlank, mWoodDark, true, out var planks, out var rails, out var walk);
        var miniDeck = BuildDeck(miniBridge, gapLocal, deckSize, mWood, mPlank, mWoodDark, false, out _, out _, out _);

        // 끊어진 자리 안내판 (반투명, 깜박임)
        var ghost = Prim(PrimitiveType.Cube, "RepairGhost (부품 자리 안내)", bigBridge, gapLocal, deckSize - new Vector3(0.1f, 0f, 0.1f), mGhost);
        ghost.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        // 수리 구역 표시: 다리 동쪽 끝(끊어진 곳) 바닥의 노란 테두리
        float edgeX = gapLocal.x + deckSize.x * 0.5f;          // 동쪽 끊어진 끝 (다리 로컬)
        var zone = new GameObject("RepairZone (수리 구역)");
        Undo.RegisterCreatedObjectUndo(zone, "zone");
        zone.transform.SetParent(bigBridge, false);
        zone.transform.localPosition = new Vector3(edgeX + 1.0f, 0.012f, 0f);
        const float zx = 1.9f, zz = 3.1f, bar = 0.07f;
        Prim(PrimitiveType.Cube, "Bar_N", zone.transform, new Vector3(0f, 0f, zz * 0.5f), new Vector3(zx, 0.02f, bar), mZone);
        Prim(PrimitiveType.Cube, "Bar_S", zone.transform, new Vector3(0f, 0f, -zz * 0.5f), new Vector3(zx, 0.02f, bar), mZone);
        Prim(PrimitiveType.Cube, "Bar_E", zone.transform, new Vector3(zx * 0.5f, 0f, 0f), new Vector3(bar, 0.02f, zz), mZone);
        Prim(PrimitiveType.Cube, "Bar_W", zone.transform, new Vector3(-zx * 0.5f, 0f, 0f), new Vector3(bar, 0.02f, zz), mZone);
        var zoneLabel = new GameObject("Label_수리 구역");
        zoneLabel.transform.SetParent(zone.transform, false);
        zoneLabel.transform.localPosition = new Vector3(0f, 1.75f, 0f);
        zoneLabel.AddComponent<FaceCamera>();
        Label("수리 구역", zoneLabel.transform, new Vector3(0f, 0.22f, 0f), 0f, 0.05f);
        Label("볼트를 드라이버로 클릭하세요", zoneLabel.transform, Vector3.zero, 0f, 0.03f);

        // 수리 지점: 끊어진 끝에 박힌 큰 볼트 (클릭 대상)
        var spot = new GameObject("RepairSpot (수리 지점)");
        Undo.RegisterCreatedObjectUndo(spot, "spot");
        spot.transform.SetParent(bigBridge, false);
        spot.transform.localPosition = new Vector3(edgeX + 0.4f, 0f, 0f);
        Prim(PrimitiveType.Cube, "Plate", spot.transform, new Vector3(0f, 0.02f, 0f), new Vector3(0.6f, 0.04f, 0.6f), mMetal);
        var glow = Prim(PrimitiveType.Cylinder, "Glow", spot.transform, new Vector3(0f, 0.043f, 0f), new Vector3(0.5f, 0.004f, 0.5f), mGlow);
        var screw = new GameObject("Screw").transform;
        screw.SetParent(spot.transform, false);
        screw.localPosition = new Vector3(0f, 0.08f, 0f);
        Prim(PrimitiveType.Cylinder, "Head", screw, Vector3.zero, new Vector3(0.24f, 0.035f, 0.24f), mBolt);
        Prim(PrimitiveType.Cube, "Slot_A", screw, new Vector3(0f, 0.033f, 0f), new Vector3(0.18f, 0.012f, 0.03f), mDark);
        Prim(PrimitiveType.Cube, "Slot_B", screw, new Vector3(0f, 0.033f, 0f), new Vector3(0.03f, 0.012f, 0.18f), mDark);
        var sc = spot.AddComponent<SphereCollider>();
        sc.radius = 0.35f;
        sc.center = new Vector3(0f, 0.1f, 0f);
        var spotI = spot.AddComponent<XRSimpleInteractable>();

        // 완료 메시지
        var msg = new GameObject("Msg_수리 완료");
        msg.transform.SetParent(socket, false);
        msg.transform.localPosition = new Vector3(0f, 3.2f, 0f);
        Label("다리 수리 완료!", msg.transform, new Vector3(0f, 0.35f, 0f), 0f, 0.07f);
        Label("2번 진입로(다리 서쪽)가 열렸습니다", msg.transform, Vector3.zero, 0f, 0.04f);
        msg.SetActive(false);

        // 미션 스크립트
        var repair = socket.GetComponent<BridgeRepair>();
        if (!repair) repair = Undo.AddComponent<BridgeRepair>(socket.gameObject);
        repair.repairSpot = spotI;
        repair.spotScrew = screw;
        repair.spotGlow = glow.GetComponent<Renderer>();
        repair.requireScrewdriver = true;
        repair.repairedDeck = deck;
        repair.deckPlanks = planks;
        repair.deckRails = rails;
        repair.deckWalk = walk;
        repair.miniRepairedDeck = miniDeck;
        repair.ghost = ghost.GetComponent<Renderer>();
        repair.completeMessage = msg;
        repair.unlockStage = 1;
        repair.damageObjects = new[]
        {
            Go(bigBridge.Find("Damage_B (끊어진 구간)")),
            Go(miniBridge.Find("Damage_B (끊어진 구간)")),
            Go(bigBridge.Find("Label_파손 B")),
            Go(miniBridge.Find("Label_파손 B")),
            zone,
        };
        EditorUtility.SetDirty(repair);
    }

    static GameObject BuildDeck(Transform bridge, Vector3 local, Vector3 size, Material woodA, Material woodB, Material dark, bool walkable,
        out Transform[] planks, out GameObject rails, out GameObject walk)
    {
        var root = new GameObject("Bridge_Repaired (수리된 상판)");
        Undo.RegisterCreatedObjectUndo(root, "deck");
        root.transform.SetParent(bridge, false);
        root.transform.localPosition = local;

        // 판자: 동쪽(사거리 쪽) → 서쪽 순서로 내려앉음
        planks = new Transform[PlankCount];
        float w = size.x / PlankCount;
        const float thick = 0.25f;
        for (int i = 0; i < PlankCount; i++)
        {
            float x = size.x * 0.5f - w * (i + 0.5f);
            var p = Prim(PrimitiveType.Cube, $"Plank_{i + 1}", root.transform,
                new Vector3(x, size.y * 0.5f - thick * 0.5f, 0f), new Vector3(w - 0.035f, thick, size.z), i % 2 == 0 ? woodA : woodB);
            planks[i] = p.transform;
        }

        var r = new GameObject("Rails");
        r.transform.SetParent(root.transform, false);
        Prim(PrimitiveType.Cube, "Beam_N", r.transform, new Vector3(0f, -0.05f, 1.2f), new Vector3(size.x + 0.4f, 0.18f, 0.18f), dark);
        Prim(PrimitiveType.Cube, "Beam_S", r.transform, new Vector3(0f, -0.05f, -1.2f), new Vector3(size.x + 0.4f, 0.18f, 0.18f), dark);
        Prim(PrimitiveType.Cube, "Rail_N", r.transform, new Vector3(0f, 0.8f, 1.65f), new Vector3(size.x, 0.1f, 0.12f), dark);
        Prim(PrimitiveType.Cube, "Rail_S", r.transform, new Vector3(0f, 0.8f, -1.65f), new Vector3(size.x, 0.1f, 0.12f), dark);
        for (int i = -1; i <= 1; i += 2)
        for (int j = -1; j <= 1; j += 2)
            Prim(PrimitiveType.Cube, "Post", r.transform, new Vector3(i * size.x * 0.45f, 0.5f, j * 1.65f), new Vector3(0.12f, 0.7f, 0.12f), dark);
        rails = r;

        walk = null;
        if (walkable)
        {
            walk = new GameObject("Walk (바닥)");
            walk.transform.SetParent(root.transform, false);
            var bc = walk.AddComponent<BoxCollider>();
            bc.size = size;
            walk.AddComponent<TeleportationArea>();
        }
        root.SetActive(false);
        return root;
    }

    // ------------------------------------------------------------------
    // 5. 귀환 지점 (문 대신 바닥의 빛 원)
    // ------------------------------------------------------------------
    static void SetupReturnPoint(Transform travelRoot, Transform big, Transform mini)
    {
        foreach (var e in Object.FindObjectsByType<MiniatureExitPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(e.gameObject);
        Kill(travelRoot.Find("ReturnPoint (작업실로 돌아가기)"));

        var mRing = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_ExitPortal.mat");
        var mFill = Mat("ReturnFill", new Color(1f, 0.95f, 0.75f), new Color(1f, 0.85f, 0.5f) * 2.5f, 0.2f);
        var mBeam = TransparentMat("ReturnBeam", new Color(1f, 0.85f, 0.5f, 0.18f));

        var go = new GameObject("ReturnPoint (작업실로 돌아가기)");
        Undo.RegisterCreatedObjectUndo(go, "return");
        go.transform.SetParent(travelRoot, false);
        go.transform.position = big.TransformPoint(ReturnLocal);
        go.transform.rotation = Quaternion.Euler(0f, -90f, 0f);

        var rp = go.AddComponent<MiniatureReturnPoint>();
        rp.radius = 1.2f;
        var ring = Prim(PrimitiveType.Cylinder, "Ring", go.transform, new Vector3(0f, 0.02f, 0f), new Vector3(2.4f, 0.01f, 2.4f), mRing);
        var fill = Prim(PrimitiveType.Cylinder, "Fill", go.transform, new Vector3(0f, 0.03f, 0f), new Vector3(0f, 0.012f, 0f), mFill);
        var beam = Prim(PrimitiveType.Cylinder, "Beam", go.transform, new Vector3(0f, 3f, 0f), new Vector3(2.2f, 3f, 2.2f), mBeam);
        beam.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        rp.ring = ring.transform;
        rp.fill = fill.transform;
        rp.beam = beam.transform;
        var lab = new GameObject("Labels");
        lab.transform.SetParent(go.transform, false);
        lab.AddComponent<FaceCamera>();
        Label("작업실로 돌아가기", lab.transform, new Vector3(0f, 2.9f, 0f), 0f, 0.05f);
        Label("빛 안으로 들어가세요", lab.transform, new Vector3(0f, 2.55f, 0f), 0f, 0.03f);

        // 디오라마에도 같은 자리에 작은 표시 (작업실에서 귀환 지점을 미리 볼 수 있게)
        var dioramaRoot = mini.parent;
        Kill(dioramaRoot.Find("ReturnMarker (귀환 지점 표시)"));
        var mk = new GameObject("ReturnMarker (귀환 지점 표시)");
        Undo.RegisterCreatedObjectUndo(mk, "marker");
        mk.transform.SetParent(dioramaRoot, false);
        mk.transform.position = mini.TransformPoint(ReturnLocal);
        float s = mini.lossyScale.x;
        Prim(PrimitiveType.Cylinder, "Ring", mk.transform, new Vector3(0f, 0.0006f, 0f), new Vector3(2.4f * s, 0.0004f, 2.4f * s), mRing);
        var mb = Prim(PrimitiveType.Cylinder, "Beam", mk.transform, new Vector3(0f, 1.5f * s, 0f), new Vector3(2.2f * s, 1.5f * s, 2.2f * s), mBeam);
        mb.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    // ------------------------------------------------------------------
    // 공구세트 → 드라이버 (미니어처 진입 조건)
    // ------------------------------------------------------------------
    static void SetupTools(Transform travelRoot)
    {
        var guide = travelRoot.GetComponent<GuideMessage>();
        if (!guide) guide = Undo.AddComponent<GuideMessage>(travelRoot.gameObject);
        guide.textMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Text3D.mat");
        guide.overlayShader = Shader.Find("VRPark/HudOverlay");
        EditorUtility.SetDirty(guide);

        var travel = travelRoot.GetComponent<MiniatureTravel>();
        if (travel) { Undo.RecordObject(travel, "tool"); travel.requireTool = true; EditorUtility.SetDirty(travel); }

        var toolSet = FindByName("ToolSet (공구세트)");
        if (!toolSet) { Debug.LogError("[Quest] ToolSet (공구세트) 없음"); return; }
        if (!toolSet.GetComponent<XRSimpleInteractable>()) Undo.AddComponent<XRSimpleInteractable>(toolSet.gameObject);
        var pick = toolSet.GetComponent<ToolBoxPickup>();
        if (!pick) pick = Undo.AddComponent<ToolBoxPickup>(toolSet.gameObject);
        // 공구 가방(ToolRollBuilder) 이 있으면 그쪽, 없으면 예전 상자
        var roll = toolSet.Find("ToolRoll (공구 가방)");
        var sd = roll ? roll.Find("Screwdriver (정밀 드라이버)") : toolSet.Find("Screwdriver");
        var hl = roll ? roll.Find("Roll_Leather") : toolSet.Find("ToolBox");
        pick.tableScrewdriver = Go(sd);
        pick.highlight = hl ? hl.GetComponent<Renderer>() : null;
        pick.toolHighlight = sd ? sd.GetComponent<Renderer>() : null;
        EditorUtility.SetDirty(pick);
    }

    // ------------------------------------------------------------------
    // helpers
    // ------------------------------------------------------------------
    static GameObject Go(Transform t) => t ? t.gameObject : null;

    static void Kill(Transform t)
    {
        if (t) Undo.DestroyObjectImmediate(t.gameObject);
    }

    static Transform FindByName(string name)
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == name) return t;
        return null;
    }

    static Transform FindChild(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    static Transform FindTownBig()
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == "TownA" && t.parent && t.parent.name.StartsWith("--TOWN A")) return t;
        return null;
    }

    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material m, bool keepCollider = false)
    {
        var go = GameObject.CreatePrimitive(type);
        Undo.RegisterCreatedObjectUndo(go, name);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        if (m) go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    static void Label(string text, Transform parent, Vector3 pos, float yaw, float size)
    {
        var go = new GameObject("Label_" + text);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var tm = go.AddComponent<TextMesh>();
        var font = Miniature.KoreanFont.Get();
        tm.text = text;
        tm.font = font;
        tm.fontSize = 64;
        tm.characterSize = size;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(1f, 0.9f, 0.6f);
        var tmat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Text3D.mat");
        go.GetComponent<MeshRenderer>().sharedMaterial = tmat ? tmat : font.material;
        if (tmat) go.AddComponent<Text3DFix>();
    }

    static Material Mat(string name, Color c, Color emission, float smooth)
    {
        string p = $"{MatDir}/M_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, p);
        }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        if (emission.maxColorComponent > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material TransparentMat(string name, Color c)
    {
        string p = $"{MatDir}/M_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(m, p);
        }
        MiniatureTravel.ConfigureFadeMaterial(m);
        m.renderQueue = 3000;
        m.SetColor("_BaseColor", c);
        EditorUtility.SetDirty(m);
        return m;
    }
}
