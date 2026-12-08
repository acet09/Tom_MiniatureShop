using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using Miniature;

/// <summary>
/// 기획안(1201) S2~S5: 손님 2명 · 상자 2개 · 미니어처 슬롯 2개(가안 등대·비행선 + 가안 엔진실) · 진열 자리.
/// 미니어처는 MiniatureSlot/MiniatureKit 규격(1204) — 슬롯의 prefab 칸에 태신 에셋을 넣으면 가안 대신 쓰임. 다시 돌려도 같은 결과.
/// </summary>
public static class PlanS23Setup
{
    const string FlowRoot = "--SHOP FLOW (용성)--";
    const string RootName = "PlanTutorial (S2~S5)";
    const string MatDir = "Assets/_Miniature/Materials";
    const string CharDir = "Assets/_Miniature/Characters/Hodaart/CasualCharacterCollection3/Prefabs/Characters/";

    [MenuItem("Tools/Miniature/기획안 1201/Setup S2~S5 (손님 2명 · 슬롯 · 가안 미니어처 · 진열)")]
    public static void Setup()
    {
        var flowGo = GameObject.Find(FlowRoot);
        if (!flowGo) { Debug.LogError("[PlanS23] " + FlowRoot + " 없음"); return; }
        var flow = flowGo.GetComponent<ShopFlow>();
        if (!flow.customer || !flow.parcel || !flow.customerOutside) { Debug.LogError("[PlanS23] 손님·소포·동선이 먼저 있어야 함 (Setup 손님 메뉴 먼저)"); return; }

        // 슬롯에 넣어 둔 태신 에셋은 다시 만들어도 유지
        GameObject keepA = null, keepB = null;
        foreach (var s in flowGo.GetComponentsInChildren<MiniatureSlot>(true)) { if (s.slotId == "lighthouse") keepA = s.prefab; if (s.slotId == "airship") keepB = s.prefab; }

        foreach (var n in new[] { RootName, "PlanTutorial (S2·S3)", "Model1 (큰 등대 · 임시)", "Model2 (작은 비행선 · 임시)", "Customer_B (손님 2)" })
        { var t = flowGo.transform.Find(n); if (t) Object.DestroyImmediate(t.gameObject); }
        flow.model1Marker = null;

        var root = new GameObject(RootName).transform;
        root.SetParent(flowGo.transform, false);
        var tut = root.gameObject.AddComponent<PlanTutorial>();
        tut.flow = flow; tut.panel = flow.messagePanel;
        tut.outside = flow.customerOutside; tut.door = flow.customerDoor; tut.counter = flow.customerCounter; tut.approach = flow.customerApproach;
        tut.carryOffset = flow.parcelCarryOffset;
        tut.standPoint = flow.startPoint;

        // ---- 손님 1 = 기존 손님(C03), 손님 2 = 복제 + C10
        tut.customerA = flow.customer;
        var bGo = Object.Instantiate(flow.customer.gameObject, flowGo.transform);
        bGo.name = "Customer_B (손님 2)";
        var oldModel = bGo.transform.Find("Model (Hodaart C03)"); if (oldModel) Object.DestroyImmediate(oldModel.gameObject);
        var npcB = bGo.GetComponent<SimpleNPC>();
        npcB.faceAnimator = null;
        AttachModel(npcB, "Character 10", "Model (Hodaart C10)");
        tut.customerB = npcB;

        // ---- 상자 2개 = 기존 소포 상자 복제
        tut.parcelA = CloneParcel(flow.parcel, root, "ParcelBox_A (등대 상자)");
        tut.parcelB = CloneParcel(flow.parcel, root, "ParcelBox_B (비행선 상자)");

        // ---- 작업 부스 위 자리 · 장식장 가운데 칸 자리
        tut.spotA = Spot(root, "Spot_Model1 (등대 자리)", new Vector3(-1.75f, 0.95f, 0.6f), 0f);
        tut.spotB = Spot(root, "Spot_Model2 (비행선 자리)", new Vector3(-1.75f, 0.95f, 1.8f), 25f);
        tut.shelfSpotA = Spot(root, "Shelf_Model1 (장식장 가운데 칸 · 등대)", new Vector3(2.2f, 1.13f, -2.72f), 180f);
        tut.shelfSpotB = Spot(root, "Shelf_Model2 (장식장 가운데 칸 · 비행선)", new Vector3(3.2f, 1.13f, -2.72f), 205f);
        var sm = new GameObject("ShelfMarker (주황)");
        sm.transform.SetParent(root, false); sm.transform.position = new Vector3(2.7f, 1.34f, -2.72f);
        var smg = sm.AddComponent<MarkerGlow>(); smg.size = new Vector3(2.4f, 0.42f, 0.42f); smg.color = MarkerGlow.Orange;
        sm.SetActive(false);
        tut.shelfMarker = sm;

        // ---- 슬롯 + 가안 미니어처
        var anchor = new GameObject("InteriorAnchor (내부 공간 두는 곳)").transform;
        anchor.SetParent(root, false); anchor.position = new Vector3(1300f, 0f, 200f);
        tut.slotA = MakeSlot(root, "Slot_Lighthouse (미니어처 자리 · 큰 등대)", "lighthouse", keepA, anchor, BuildLighthouse(tut.spotA));
        tut.slotB = MakeSlot(root, "Slot_Airship (미니어처 자리 · 작은 비행선)", "airship", keepB, anchor, BuildAirship(tut.spotB, flow));

        // ---- 작업 부스 위 포탈 (비행선 옆)
        if (flow.benchPortal) tut.portal = ClonePortal(flow.benchPortal, root, "AirshipPortal (비행선 옆 포탈)", new Vector3(-1.5f, 1.17f, 1.42f), flow.benchPortal.transform.rotation, 0.28f);

        flow.tutorial = tut;
        flow.planStart = true;
        EditorUtility.SetDirty(flow); EditorUtility.SetDirty(tut);
        EditorSceneManager.MarkSceneDirty(flowGo.scene);
        Debug.Log("[PlanS23] 완료 — 슬롯 prefab: 등대 " + (keepA ? keepA.name : "가안") + " · 비행선 " + (keepB ? keepB.name : "가안"));
    }

    static MiniatureSlot MakeSlot(Transform parent, string name, string id, GameObject prefab, Transform anchor, MiniatureKit placeholder)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var slot = go.AddComponent<MiniatureSlot>();
        slot.slotId = id; slot.prefab = prefab; slot.interiorAnchor = anchor;
        placeholder.transform.SetParent(go.transform, true);
        placeholder.kitId = id;
        placeholder.AutoBind();   // 가안도 태신 에셋과 같은 이름 규칙으로 연결
        slot.placeholder = placeholder;
        EditorUtility.SetDirty(slot); EditorUtility.SetDirty(placeholder);
        return slot;
    }

    static void AttachModel(SimpleNPC npc, string prefabName, string childName)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(CharDir + prefabName + ".prefab");
        if (!pf) { Debug.LogError("[PlanS23] 프리팹 없음: " + prefabName); return; }
        var model = (GameObject)PrefabUtility.InstantiatePrefab(pf, npc.transform);
        model.name = childName;
        model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity;
        var ls = npc.transform.lossyScale;
        model.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
        foreach (var c in model.GetComponentsInChildren<Collider>()) c.enabled = false;
        Animator body = null;
        foreach (var a in model.GetComponentsInChildren<Animator>(true))
            if (a.runtimeAnimatorController && a.runtimeAnimatorController.name == "AC_Character_Animator_Controller") body = a;
        if (body) body.applyRootMotion = false;
        npc.animator = body; npc.walkParam = "Walk 1";
        EditorUtility.SetDirty(npc);
    }

    static ParcelBox CloneParcel(ParcelBox src, Transform parent, string name)
    {
        var go = Object.Instantiate(src.gameObject, parent);
        go.name = name;
        go.SetActive(true);
        return go.GetComponent<ParcelBox>();
    }

    static PortalGate ClonePortal(PortalGate src, Transform parent, string name, Vector3 pos, Quaternion rot, float scale)
    {
        // PortalGate 가 자기 크기를 1로 되돌리므로 크기는 부모에서 정함
        var holder = new GameObject(name).transform;
        holder.SetParent(parent, false);
        holder.SetPositionAndRotation(pos, rot);
        holder.localScale = Vector3.one * scale;
        var pg = Object.Instantiate(src.gameObject, holder);
        pg.name = "ExitPortal";
        pg.transform.localPosition = Vector3.zero; pg.transform.localRotation = Quaternion.identity; pg.transform.localScale = Vector3.one;
        var gate = pg.GetComponent<PortalGate>();
        gate.mode = PortalGate.Mode.Custom;
        gate.onTouched = new UnityEngine.Events.UnityEvent();
        pg.SetActive(false);
        return gate;
    }

    static Transform Spot(Transform parent, string name, Vector3 pos, float yaw)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        return t;
    }

    // ------------------------------------------------------------------ 가안: 큰 등대 (손으로 끼우기)
    static MiniatureKit BuildLighthouse(Transform spot)
    {
        var g = new GameObject("Kit_Lighthouse (큰 등대 · 가안)").transform;
        g.SetPositionAndRotation(spot.position, spot.rotation);
        g.localScale = Vector3.one * 0.65f;   // 장식장 가운데 칸(높이 0.5m)에 들어가는 크기
        var white = Mat("M_Plan_LH_White", new Color(0.93f, 0.92f, 0.88f));
        var red = Mat("M_Plan_LH_Red", new Color(0.75f, 0.2f, 0.17f));
        var stone = Mat("M_Plan_LH_Stone", new Color(0.5f, 0.5f, 0.52f));
        var dark = Mat("M_Plan_LH_Dark", new Color(0.18f, 0.2f, 0.24f));
        var glassOff = Mat("M_Plan_LH_GlassOff", new Color(0.42f, 0.44f, 0.4f));
        var glassOn = Mat("M_Plan_LH_Glass", new Color(1f, 0.88f, 0.45f), true);

        Prim(PrimitiveType.Cylinder, g, "Base", new Vector3(0f, 0.025f, 0f), new Vector3(0.3f, 0.025f, 0.3f), stone);
        float y = 0.05f, h = 0.11f; float[] w = { 0.2f, 0.18f, 0.16f, 0.145f };
        float slotY = 0f;
        for (int i = 0; i < 4; i++)
        {
            if (i == 2) { Prim(PrimitiveType.Cylinder, g, "Core", new Vector3(0f, y + h * 0.5f, 0f), new Vector3(0.04f, h * 0.5f, 0.04f), dark); slotY = y + h * 0.5f; }
            else Prim(PrimitiveType.Cylinder, g, "Body_" + (i + 1), new Vector3(0f, y + h * 0.5f, 0f), new Vector3(w[i], h * 0.5f, w[i]), i % 2 == 0 ? white : red);
            y += h;
        }
        Prim(PrimitiveType.Cylinder, g, "Gallery", new Vector3(0f, y + 0.01f, 0f), new Vector3(0.22f, 0.01f, 0.22f), dark);
        Prim(PrimitiveType.Cylinder, g, "OffFixed_LampRoom", new Vector3(0f, y + 0.065f, 0f), new Vector3(0.11f, 0.045f, 0.11f), glassOff);
        Prim(PrimitiveType.Cylinder, g, "OnFixed_LampRoom", new Vector3(0f, y + 0.065f, 0f), new Vector3(0.11f, 0.045f, 0.11f), glassOn);
        var lightGo = new GameObject("OnFixed_LampLight"); lightGo.transform.SetParent(g, false); lightGo.transform.localPosition = new Vector3(0f, y + 0.065f, 0f);
        var li = lightGo.AddComponent<Light>(); li.type = LightType.Point; li.color = new Color(1f, 0.85f, 0.5f); li.range = 1.6f; li.intensity = 2.2f;

        Socket(g, "Slot_Body (몸통 빈자리)", new Vector3(0f, slotY, 0f), Quaternion.identity, 0.09f, "lh_body", new Vector3(0.2f, 0.13f, 0.2f), Vector3.zero);
        Socket(g, "Slot_Roof (지붕 빈자리)", new Vector3(0f, y + 0.11f, 0f), Quaternion.identity, 0.08f, "lh_roof", new Vector3(0.18f, 0.12f, 0.18f), new Vector3(0f, 0.045f, 0f));

        var block = Prim(PrimitiveType.Cylinder, g, "Piece_Body (떨어진 몸통 블록)", new Vector3(0.36f, 0.08f, -0.24f), new Vector3(w[2], h * 0.5f, w[2]), white);
        block.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        block.AddComponent<BoxCollider>();
        MakePart(block, "lh_body");

        var roof = new GameObject("Piece_Roof (떨어진 등실 지붕)");
        roof.transform.SetParent(g, false);
        roof.transform.localPosition = new Vector3(0.4f, 0f, 0.24f); roof.transform.localRotation = Quaternion.Euler(0f, 30f, 0f);
        Prim(PrimitiveType.Cylinder, roof.transform, "Brim", new Vector3(0f, 0.01f, 0f), new Vector3(0.15f, 0.01f, 0.15f), red);
        Prim(PrimitiveType.Cylinder, roof.transform, "Cone_1", new Vector3(0f, 0.035f, 0f), new Vector3(0.11f, 0.015f, 0.11f), red);
        Prim(PrimitiveType.Cylinder, roof.transform, "Cone_2", new Vector3(0f, 0.06f, 0f), new Vector3(0.065f, 0.012f, 0.065f), red);
        Prim(PrimitiveType.Sphere, roof.transform, "Knob", new Vector3(0f, 0.085f, 0f), new Vector3(0.03f, 0.03f, 0.03f), dark);
        var bc = roof.AddComponent<BoxCollider>(); bc.center = new Vector3(0f, 0.05f, 0f); bc.size = new Vector3(0.15f, 0.1f, 0.15f);
        MakePart(roof, "lh_roof");
        return g.gameObject.AddComponent<MiniatureKit>();
    }

    // ------------------------------------------------------------------ 가안: 작은 비행선 (노랑 → 포탈 → 엔진실)
    static MiniatureKit BuildAirship(Transform spot, ShopFlow flow)
    {
        var g = new GameObject("Kit_Airship (작은 비행선 · 가안)").transform;
        g.SetPositionAndRotation(spot.position, spot.rotation);
        var bal = Mat("M_Plan_AS_Balloon", new Color(0.8f, 0.63f, 0.36f));
        var wood = Mat("M_Plan_AS_Wood", new Color(0.42f, 0.28f, 0.17f));
        var brass = Mat("M_Plan_AS_Brass", new Color(0.72f, 0.56f, 0.2f));
        var dark = Mat("M_Plan_LH_Dark", new Color(0.18f, 0.2f, 0.24f));
        Prim(PrimitiveType.Cylinder, g, "Stand_Base", new Vector3(0f, 0.006f, 0f), new Vector3(0.09f, 0.006f, 0.09f), wood);
        Prim(PrimitiveType.Cylinder, g, "Stand_Pole", new Vector3(0f, 0.035f, 0f), new Vector3(0.008f, 0.03f, 0.008f), brass);
        Prim(PrimitiveType.Sphere, g, "Balloon", new Vector3(0f, 0.125f, 0f), new Vector3(0.1f, 0.075f, 0.2f), bal);
        for (int i = -1; i <= 1; i++) Prim(PrimitiveType.Cylinder, g, "Band", new Vector3(0f, 0.125f, i * 0.055f), new Vector3(0.1f - Mathf.Abs(i) * 0.012f, 0.002f, 0.076f - Mathf.Abs(i) * 0.009f), brass).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Prim(PrimitiveType.Cube, g, "Fin_V", new Vector3(0f, 0.14f, -0.095f), new Vector3(0.003f, 0.05f, 0.04f), wood);
        Prim(PrimitiveType.Cube, g, "Fin_H", new Vector3(0f, 0.125f, -0.095f), new Vector3(0.07f, 0.003f, 0.04f), wood);
        Prim(PrimitiveType.Cube, g, "Gondola", new Vector3(0f, 0.072f, 0.005f), new Vector3(0.036f, 0.024f, 0.085f), wood);
        for (int i = -1; i <= 1; i += 2) Prim(PrimitiveType.Cylinder, g, "Strut", new Vector3(0f, 0.088f, i * 0.03f), new Vector3(0.003f, 0.008f, 0.003f), brass);
        Prim(PrimitiveType.Cube, g, "OffInside_Propeller", new Vector3(0f, 0.072f, -0.05f), new Vector3(0.05f, 0.006f, 0.002f), dark);
        var spin = Prim(PrimitiveType.Cube, g, "OnInside_Propeller", new Vector3(0f, 0.072f, -0.05f), new Vector3(0.05f, 0.006f, 0.002f), brass);
        var sp = spin.AddComponent<Spinner>(); sp.axis = Vector3.forward; sp.speed = 720f;

        var st = new GameObject("ShrinkTarget").transform;   // 곤돌라(엔진실) = 노란 표시
        st.SetParent(g, false); st.localPosition = new Vector3(0f, 0.072f, 0.005f);
        var mk = new GameObject("Marker (노랑)");
        mk.transform.SetParent(st, false);
        var mg = mk.AddComponent<MarkerGlow>(); mg.size = new Vector3(0.06f, 0.045f, 0.11f); mg.color = MarkerGlow.Yellow;
        mk.SetActive(false);

        BuildEngineRoom(g, flow);
        return g.gameObject.AddComponent<MiniatureKit>();
    }

    /// 가안 엔진실: 미니어처 안으로 들어갔을 때의 실제 크기 공간. 실행하면 슬롯이 먼 곳(InteriorAnchor)으로 옮김
    static void BuildEngineRoom(Transform kit, ShopFlow flow)
    {
        var r = new GameObject("Interior").transform;
        r.SetParent(kit, false);
        var wood = Mat("M_Plan_AS_Wood", new Color(0.42f, 0.28f, 0.17f));
        var plank = Mat("M_Plan_ER_Plank", new Color(0.55f, 0.4f, 0.26f));
        var metal = Mat("M_Plan_ER_Metal", new Color(0.33f, 0.36f, 0.4f));
        var brass = Mat("M_Plan_AS_Brass", new Color(0.72f, 0.56f, 0.2f));
        var dark = Mat("M_Plan_LH_Dark", new Color(0.18f, 0.2f, 0.24f));

        var floor = Prim(PrimitiveType.Cube, r, "Floor (Teleport Area)", new Vector3(0f, -0.05f, 0f), new Vector3(5f, 0.1f, 5f), plank);
        floor.AddComponent<BoxCollider>();
        floor.AddComponent<TeleportationArea>();
        Prim(PrimitiveType.Cube, r, "Wall_N", new Vector3(0f, 1.4f, 2.5f), new Vector3(5f, 2.8f, 0.1f), wood);
        Prim(PrimitiveType.Cube, r, "Wall_S", new Vector3(0f, 1.4f, -2.5f), new Vector3(5f, 2.8f, 0.1f), wood);
        Prim(PrimitiveType.Cube, r, "Wall_E", new Vector3(2.5f, 1.4f, 0f), new Vector3(0.1f, 2.8f, 5f), wood);
        Prim(PrimitiveType.Cube, r, "Wall_W", new Vector3(-2.5f, 1.4f, 0f), new Vector3(0.1f, 2.8f, 5f), wood);
        for (int i = -1; i <= 1; i += 2) Prim(PrimitiveType.Cylinder, r, "Porthole", new Vector3(i * 2.44f, 1.5f, 0f), new Vector3(0.7f, 0.02f, 0.7f), brass).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        var lg = new GameObject("RoomLight"); lg.transform.SetParent(r, false); lg.transform.localPosition = new Vector3(0f, 2.4f, 0f);
        var li = lg.AddComponent<Light>(); li.type = LightType.Point; li.range = 7f; li.intensity = 3f; li.color = new Color(1f, 0.9f, 0.75f);

        var entry = new GameObject("Entry").transform; entry.SetParent(r, false); entry.localPosition = new Vector3(0f, 0f, -1.2f);

        // 엔진: 몸통 + 굴뚝 + 톱니 축
        Prim(PrimitiveType.Cube, r, "Engine_Body", new Vector3(0f, 0.7f, 1.7f), new Vector3(1.8f, 1.4f, 0.9f), metal);
        Prim(PrimitiveType.Cylinder, r, "Engine_Pipe", new Vector3(0.6f, 1.9f, 1.8f), new Vector3(0.22f, 0.5f, 0.22f), dark);
        Prim(PrimitiveType.Cylinder, r, "Engine_Axle", new Vector3(0f, 1.1f, 1.2f), new Vector3(0.07f, 0.06f, 0.07f), brass).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        // 고쳐지면 도는 바퀴 + 불빛
        var fly = Prim(PrimitiveType.Cylinder, r, "OnInside_Flywheel", new Vector3(-0.65f, 1.0f, 1.2f), new Vector3(0.5f, 0.03f, 0.5f), brass);
        fly.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Prim(PrimitiveType.Cube, fly.transform, "Spoke", Vector3.zero, new Vector3(0.9f, 1.2f, 0.12f), dark);
        var fs = fly.AddComponent<Spinner>(); fs.axis = Vector3.up; fs.speed = 200f;
        var glow = new GameObject("OnInside_EngineGlow"); glow.transform.SetParent(r, false); glow.transform.localPosition = new Vector3(0f, 1.1f, 0.9f);
        var gl = glow.AddComponent<Light>(); gl.type = LightType.Point; gl.range = 3f; gl.intensity = 2.5f; gl.color = new Color(1f, 0.6f, 0.25f);

        // 빈자리 2곳: 톱니(뒤) · 나사(앞)
        Socket(r, "Slot_Gear (톱니 빈자리)", new Vector3(0f, 1.1f, 1.17f), Quaternion.Euler(90f, 0f, 0f), 0.22f, "as_gear", new Vector3(0.56f, 0.1f, 0.56f), Vector3.zero);
        Socket(r, "Slot_Screw (나사 자리)", new Vector3(0f, 1.1f, 1.02f), Quaternion.Euler(90f, 0f, 0f), 0.1f, "as_screw", new Vector3(0.16f, 0.24f, 0.16f), Vector3.zero);

        // 조각 2개: 상자 위에 놓임
        Prim(PrimitiveType.Cube, r, "Crate_L", new Vector3(-1.3f, 0.35f, -0.2f), new Vector3(0.6f, 0.7f, 0.6f), wood);
        Prim(PrimitiveType.Cube, r, "Crate_R", new Vector3(1.3f, 0.35f, -0.2f), new Vector3(0.6f, 0.7f, 0.6f), wood);
        var gear = Prim(PrimitiveType.Cylinder, r, "Piece_Gear (톱니)", new Vector3(-1.3f, 0.74f, -0.2f), new Vector3(0.5f, 0.035f, 0.5f), brass);
        for (int i = 0; i < 4; i++) Prim(PrimitiveType.Cube, gear.transform, "Tooth", Vector3.zero, new Vector3(1.22f, 0.9f, 0.16f), brass).transform.localRotation = Quaternion.Euler(0f, i * 45f, 0f);
        gear.AddComponent<BoxCollider>();
        MakePart(gear, "as_gear");
        var screw = Prim(PrimitiveType.Cylinder, r, "Piece_Screw (나사)", new Vector3(1.3f, 0.78f, -0.2f), new Vector3(0.1f, 0.08f, 0.1f), dark);
        Prim(PrimitiveType.Cylinder, screw.transform, "Head", new Vector3(0f, 1.05f, 0f), new Vector3(1.9f, 0.2f, 1.9f), brass);
        screw.AddComponent<BoxCollider>();
        MakePart(screw, "as_screw");

        // 귀환 포탈 (수리 후 켜짐)
        if (flow.benchPortal) ClonePortal(flow.benchPortal, r, "ExitPortalHolder", Vector3.zero, Quaternion.identity, 1.3f).transform.parent.localPosition = new Vector3(1.6f, 1.1f, -1.7f);
        var eh = r.Find("ExitPortalHolder"); if (eh) eh.localRotation = Quaternion.Euler(0f, 135f, 0f);
        r.gameObject.SetActive(false);
    }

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
