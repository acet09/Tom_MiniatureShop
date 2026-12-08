using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using VRPark;

namespace Miniature.EditorTools
{
    /// <summary>
    /// 용성 담당: 수리점의 하루 흐름을 씬에 배치한다 (여러 번 실행해도 같은 결과).
    /// 실행 순서: Setup Travel → Setup 1123 → Build Medieval Town → Build Tool Roll → Setup Shop Flow (용성)
    /// </summary>
    public static class ShopFlowSetup
    {
        const string RootName = "--SHOP FLOW (용성)--";
        const string MatDir = "Assets/_Miniature/Materials/Shop";
        const string PrefabDir = TaesinArea.WorldDir;      // 태신 영역: 세계 모형
        const string MissionDir = TaesinArea.MissionDir;   // 태신 영역: 미션 묶음
        const string OldPrefabDir = "Assets/_Miniature/Prefabs/Worlds";
        const string GreyProfilePath = "Assets/_Miniature/Settings/GreyWorld_Profile.asset";

        static bool forcePlaceholders;

        [MenuItem("Tools/Miniature/태신 (미니어처)/Rebuild Missions (미션 묶음 처음부터 다시 만들기)")]
        public static void SetupRebuildPlaceholders()
        {
            if (!EditorUtility.DisplayDialog("임시 세계 다시 만들기", "태신 영역(Taesin/Worlds, Taesin/Missions)의 프리팹을 덮어씁니다.\n태신이 고친 내용이 있으면 사라집니다!", "덮어쓰기", "취소")) return;
            forcePlaceholders = true;
            try { Setup(); } finally { forcePlaceholders = false; }
        }

        [MenuItem("Tools/Miniature/Setup Shop Flow (용성)")]
        public static void Setup()
        {
            var travel = Object.FindFirstObjectByType<MiniatureTravel>(FindObjectsInactive.Include);
            if (!travel || !travel.miniRoot || !travel.bigRoot || !travel.workshopStandPoint)
            {
                EditorUtility.DisplayDialog("Setup Shop Flow", "MiniatureTravel 설정이 비어 있습니다.\nSetup Travel → Setup 1123 을 먼저 실행하세요.", "확인");
                return;
            }
            EnsureFolder(MatDir); EnsureFolder(PrefabDir); EnsureFolder(MissionDir); EnsureFolder("Assets/_Miniature/Settings");
            global::MiniatureModelsBuilder.BeginStoryBuild();

            // ---------- 정리 ----------
            var old = GameObject.Find(RootName);
            if (old) Object.DestroyImmediate(old);
            foreach (var n in new[] { "World2_Steam (실제 크기)", "World3_Future (실제 크기)", "ReturnPoint_W2", "ReturnPoint_W3", "Crank (도르래 손잡이)", "Task_Statue (동상)", "Task_ClockTower (시계탑)", "Diorama_W2 (증기 도시)", "Diorama_W3 (미래 도시)", "StandAnchor (작업대 앞)", "ShopTools (손 수리용)", "Start_W1 (시작 지점)", "Missions_W1 (태신)", "Missions_W2 (태신)", "Missions_W3 (태신)", "MerlonSocket (성벽 빈자리)", "Marker_Bridge (노랑)", "BigMerlon (고친 성벽)", "DoorSign (문 팻말)", "DoorLock (문 빗장)" })
                foreach (var g in FindAll(n)) Object.DestroyImmediate(g);

            var root = new GameObject(RootName).transform;
            var town = travel.bigRoot;            // TownA
            var townMini = travel.miniRoot;       // Miniature_A
            var workbench = GameObject.Find("--WORKSHOP (수리점)--/Workbench (작업대)").transform;
            var travelRoot = travel.transform;

            // ---------- 이전 방식 끄기 ----------
            travel.requireTool = false;
            foreach (var ep in Object.FindObjectsByType<MiniatureEntryPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None)) ep.gameObject.SetActive(false);
            foreach (var tb in Object.FindObjectsByType<ToolBoxPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                tb.enabled = false;
                var si = tb.GetComponent<XRSimpleInteractable>(); if (si) si.enabled = false;
                var lab = tb.transform.Find("Label_공구세트"); if (lab) lab.gameObject.SetActive(false);
            }
            var oldPad = travelRoot.Find("ReturnPoint (작업실로 돌아가기)"); if (oldPad) oldPad.gameObject.SetActive(false);
            foreach (var g in FindAll("ReturnMarker (귀환 지점 표시)")) g.SetActive(false);
            var waiting = GameObject.Find("--WORKSHOP 소품 (Props)--/3_손님 구역 (계산대·수리 테이블·수리 완료 선반)/RepairWaiting (수리 대기)");
            if (waiting) waiting.SetActive(false);
            var oldLabel = workbench.Find("Label_미니어처 A"); if (oldLabel) oldLabel.gameObject.SetActive(false);

            // ---------- 카메라 ----------
            var cam = travel.xrOrigin ? travel.xrOrigin.Camera : Camera.main;
            if (cam)
            {
                cam.farClipPlane = 1500f;
                var ucd = GetOrAdd<UniversalAdditionalCameraData>(cam);
                ucd.renderPostProcessing = true;
                EditorUtility.SetDirty(cam);
            }

            // ---------- 미니어처 운반대 (받침째 들고 옮김) ----------
            var carrierT = workbench.Find("DioramaCarrier (미니어처 운반)");
            if (!carrierT)
            {
                carrierT = new GameObject("DioramaCarrier (미니어처 운반)").transform;
                carrierT.SetParent(workbench, false);
                carrierT.SetPositionAndRotation(new Vector3(-2.2f, 0.9f, 1.05f), Quaternion.identity);
                foreach (var n in new[] { "Diorama_Root", "Diorama_Plinth", "Diorama_PlinthBase" })
                {
                    var c = workbench.Find(n);
                    if (c) c.SetParent(carrierT, true);
                }
            }
            var spots = new GameObject("CarrySpots (미니어처 놓는 자리)").transform;
            spots.SetParent(root, false);
            var benchSpot = Marker(spots, "Bench", new Vector3(-2.2f, 0.9f, 1.05f), 180f);   // 성 쪽이 플레이어를 향함
            var counterSpot = Marker(spots, "Counter", new Vector3(0.45f, 1.04f, -1.45f), 270f);
            carrierT.SetPositionAndRotation(benchSpot.position, benchSpot.rotation);
            var cbox = GetOrAdd<BoxCollider>(carrierT.gameObject);
            cbox.center = new Vector3(0f, 0.04f, 0f); cbox.size = new Vector3(1.46f, 0.1f, 1.16f);
            var cg = GetOrAdd<XRGrabInteractable>(carrierT.gameObject);
            cg.movementType = XRBaseInteractable.MovementType.Kinematic;
            cg.throwOnDetach = false;
            cg.useDynamicAttach = true;
            cg.colliders.Clear(); cg.colliders.Add(cbox);
            var crb = carrierT.GetComponent<Rigidbody>(); if (crb) { crb.isKinematic = true; crb.useGravity = false; }
            var carry = GetOrAdd<DioramaCarry>(carrierT.gameObject);
            carry.spots = new[] { benchSpot, counterSpot };
            EditorUtility.SetDirty(carrierT.gameObject);

            // ==========================================================
            // 미니어처: 중세 마을 (1개)
            // ==========================================================
            var w1 = NewWorld(root, "World1 중세 마을", "중세 마을", "저녁", townMini, town);
            var bridge = town.GetComponentInChildren<BridgeRepair>(true);
            var oldTask = bridge ? bridge.GetComponent<RepairTask>() : null;
            if (oldTask) Object.DestroyImmediate(oldTask);
            var m1 = MissionsInstance(1, town, BuildMissionsW1, 4);
            w1.missions = m1;
            w1.startPoint = m1.StartPoint;
            w1.tasks = m1.Tasks;
            w1.arrivalHint = m1.arrivalHint;
            var portalT = m1.transform.Find("ReturnPortal (귀환 포탈)");
            w1.returnPad = portalT ? portalT.gameObject : null;
            w1.autoShowReturn = false;
            w1.miniGrey = null;
            w1.greyVolume = null; // 흑백 효과 삭제
            foreach (var gs in Object.FindObjectsByType<GreySwap>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(gs);
            w1.activeWhileInside = new[] { SkyShopFor(w1.transform, townMini, town, carrierT) };

            // ==========================================================
            // 가게
            // ==========================================================
            var flow = root.gameObject.AddComponent<ShopFlow>();
            root.gameObject.AddComponent<GoalHud>();
            root.gameObject.AddComponent<AutoDemo>().flow = flow;
            root.gameObject.AddComponent<Hotkeys>();
            var tod = root.gameObject.AddComponent<TimeOfDay>();
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.transform.position.x < 500f) { tod.sun = l; break; }
            flow.timeOfDay = tod;
            flow.worlds = new[] { w1 };
            flow.startPoint = Marker(root, "ShopStart (가게 입구)", new Vector3(5.95f, 0f, -1.9f), 270f); // 1130: 가게 밖 문 앞
            flow.carrier = carry;

            BuildDoor(root, flow);
            BuildCustomer(root, flow);
            BuildHandFix(root, flow, town, townMini, benchSpot);
            BuildChecklistBoard(root, flow);
            BuildToolBag(root);
            SetupBell(flow);
            StandAnchor(travel.workshopStandPoint);
            flow.benchSpotMarker = SpotMarker(root, "BenchSpotMarker", benchSpot, new Vector3(1.46f, 0.05f, 1.16f));
            flow.counterSpotMarker = SpotMarker(root, "CounterSpotMarker", counterSpot, new Vector3(1.46f, 0.05f, 1.16f));
            flow.cloth = global::MiniatureModelsBuilder.StoryProp("Cloth", root, counterSpot.position, counterSpot.eulerAngles, 1f, "Cloth (덮개 천)");

            var lights = new List<Light>();
            foreach (var path in new[] { "--LIGHTING--", "--WORKSHOP 소품 (Props)--", "--WORKSHOP (수리점)--" })
            {
                var g = GameObject.Find(path);
                if (g) lights.AddRange(g.GetComponentsInChildren<Light>(true).Where(l => l.type != LightType.Directional));
            }
            flow.shopLights = lights.ToArray();

            EditorUtility.SetDirty(flow);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            EditorSceneManager.SaveScene(root.gameObject.scene);
            Debug.Log($"[ShopFlowSetup] 완료 — 기획안 v3 흐름 (미니어처 1개·수리 3곳). 조명 {lights.Count}개. F9 자동 시연 · F1 다음 단계 · V 시점");
        }

        // ------------------------------------------------------------------
        // 가게 소품
        // ------------------------------------------------------------------
        static GameObject SpotMarker(Transform root, string name, Transform spot, Vector3 size)
        {
            var g = new GameObject(name);
            g.transform.SetParent(root, false);
            g.transform.SetPositionAndRotation(spot.position + Vector3.up * 0.03f, spot.rotation);
            var mg = g.AddComponent<MarkerGlow>();
            mg.size = size;
            mg.color = MarkerGlow.Orange;
            return g;
        }

        static void BuildDoor(Transform root, ShopFlow flow)
        {
            // 1130: 가게 밖(동쪽 손님 출입문 앞)에서 시작 → 문 바깥면에 팻말·빗장, 문은 경첩으로 안쪽으로 열림 (ShopDoor)
            var ent = GameObject.Find("--WORKSHOP (수리점)--/Room/Entrance_Customer (손님 출입문)")?.transform;
            var text3d = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Miniature/Materials/M_Text3D.mat");
            System.Action<GameObject> depthText = g => { if (text3d) g.GetComponent<MeshRenderer>().sharedMaterial = text3d; };

            // 팻말: 바깥에서 처음엔 CLOSED, 뒤집으면 OPEN
            var sign = new GameObject("DoorSign (문 팻말)");
            sign.transform.SetParent(root, false);
            sign.transform.SetPositionAndRotation(new Vector3(5.125f, 1.42f, -1.9f), Quaternion.Euler(0f, 270f, 0f));
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(sign.transform, false);
            var board = global::MiniatureModelsBuilder.StoryProp("SignBoard", pivot, Vector3.zero, Vector3.zero);
            var closed = Text(pivot, "CLOSED", "CLOSED", new Vector3(0f, 0f, -0.024f), 0.0045f, new Color(0.85f, 0.18f, 0.12f));
            var open = Text(pivot, "OPEN", "OPEN", new Vector3(0f, 0f, 0.024f), 0.0055f, new Color(0.2f, 0.65f, 0.25f));
            open.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            depthText(closed); depthText(open);
            for (int i = 0; i < 2; i++) // 매단 끈
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                c.name = i == 0 ? "Cord_L" : "Cord_R";
                Object.DestroyImmediate(c.GetComponent<Collider>());
                c.transform.SetParent(pivot, false);
                c.transform.localPosition = new Vector3(i == 0 ? -0.075f : 0.075f, 0.37f, 0f);
                c.transform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? -40f : 40f);
                c.transform.localScale = new Vector3(0.006f, 0.1f, 0.006f);
                c.GetComponent<Renderer>().sharedMaterial = board.GetComponent<Renderer>().sharedMaterial;
            }
            var col = sign.AddComponent<BoxCollider>(); col.center = new Vector3(0f, 0.08f, 0f); col.size = new Vector3(0.48f, 0.4f, 0.08f);
            sign.AddComponent<XRSimpleInteractable>();
            var ds = sign.AddComponent<DoorSign>();
            ds.pivot = pivot;
            ds.isOpen = false;
            if (ds.onFlipped == null) ds.onFlipped = new UnityEvent<bool>();
            var hg = sign.AddComponent<HoverGlow>(); hg.renderers = new[] { board.GetComponent<Renderer>() };
            flow.doorSign = ds; flow.signGlow = hg;

            // 1130: 빗장 없음 — 팻말이 OPEN 이어야 문이 열림 (ShopDoor.sign)
            flow.doorLock = null; flow.lockGlow = null;

            if (ent)
            {
                var old = ent.Find("LockKeeper (빗장 고리)");
                if (old) Object.DestroyImmediate(old.gameObject);
                foreach (var n in new[] { "Door", "Door_Glass", "Door_Knob", "Door_Knob_Out" })
                {
                    var part = ent.Find(n);
                    if (part) GameObjectUtility.SetStaticEditorFlags(part.gameObject, 0); // 정적 배칭되면 문이 안 움직임
                }
                var so = ent.Find("Sign_Outside");
                if (so && so.GetComponent<TextMesh>()) so.GetComponent<TextMesh>().text = "톰의 미니어처 가게";
                var sd = ent.GetComponent<ShopDoor>();
                if (!sd) sd = ent.gameObject.AddComponent<ShopDoor>();
                sd.attach = new[] { sign.transform };
                sd.doorLock = null;
                sd.sign = ds;
                sd.openAngle = -80f;
                flow.door = sd;
            }
            flow.introFade = 3f;
        }

        static void BuildCustomer(Transform root, ShopFlow flow)
        {
            var prefab = global::MiniatureModelsBuilder.NpcPrefab("Customer");
            var npc = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            npc.name = "Customer (손님)";
            var path = new GameObject("CustomerPath (손님 동선)").transform;
            path.SetParent(root, false);
            flow.customerOutside = Marker(path, "Outside", new Vector3(9.5f, 0f, -1.9f), 270f); // 1130: 시작 위치(문 앞)와 안 겹치게
            flow.customerDoor = Marker(path, "Door", new Vector3(4.3f, 0f, -1.9f), 270f);
            flow.customerCounter = Marker(path, "Counter", new Vector3(1.45f, 0f, -1.45f), 270f);
            npc.transform.SetPositionAndRotation(flow.customerOutside.position, flow.customerOutside.rotation);
            flow.customer = npc.GetComponent<SimpleNPC>();
            flow.carryOffset = new Vector3(0f, 0.95f, 0.85f);

            // 의뢰 수락 버튼 (카운터 위, 플레이어 쪽을 봄)
            var panel = new GameObject("AcceptPanel (의뢰 수락)");
            panel.transform.SetParent(root, false);
            panel.transform.SetPositionAndRotation(new Vector3(0.0f, 1.42f, -0.65f), Quaternion.Euler(0f, 90f, 0f));
            var btn = Box(panel.transform, "AcceptButton (수락)", Vector3.zero, new Vector3(0.24f, 0.08f, 0.04f), Mat("M_AcceptButton", new Color(0.25f, 0.6f, 0.3f), true), true);
            btn.AddComponent<XRSimpleInteractable>();
            var pb = btn.AddComponent<PressButton>();
            pb.pressOffset = new Vector3(0f, 0f, 0.01f);
            btn.AddComponent<HoverGlow>().attention = true;
            var t = Text(panel.transform, "Label", "의뢰 수락", new Vector3(0f, 0f, -0.025f), 0.0032f, Color.white);
            flow.acceptPanel = panel;
            flow.acceptButton = pb;
        }

        static void BuildHandFix(Transform root, ShopFlow flow, Transform town, Transform townMini, Transform benchSpot)
        {
            var merlonLocal = new Vector3(-10.8f, 10.0f, 2.6f);
            // 작업대 미니어처: 성벽 빈자리 소켓 (주황)
            var sock = new GameObject("MerlonSocket (성벽 빈자리)");
            sock.transform.SetParent(townMini, false);
            sock.transform.localPosition = merlonLocal;
            var sc = sock.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 1.8f;
            var rs = sock.AddComponent<RepairSocket>();
            rs.acceptId = "merlon";
            rs.lockPart = true;
            rs.attachTransform = sock.transform;
            if (rs.onPlaced == null) rs.onPlaced = new UnityEvent();
            var mk = new GameObject("Marker (주황)");
            mk.transform.SetParent(sock.transform, false);
            var mg = mk.AddComponent<MarkerGlow>(); mg.size = new Vector3(3.2f, 2.8f, 1.9f); mg.color = MarkerGlow.Orange;
            flow.merlonSocket = rs; flow.merlonMarker = mk;

            // 다리: 노랑 (안에 들어가야 고칠 수 있음)
            var bm = new GameObject("Marker_Bridge (노랑)");
            bm.transform.SetParent(townMini, false);
            bm.transform.localPosition = new Vector3(-0.4f, 0.4f, 0f);
            var bmg = bm.AddComponent<MarkerGlow>(); bmg.size = new Vector3(3.4f, 1.6f, 3.8f); bmg.color = MarkerGlow.Yellow;
            flow.bridgeMarker = bm;

            // 떨어진 성벽 조각 (작업대 위에서 집음) — 1/40 모형보다 1.6배 크게 놓여 있다가 끼우면 제 크기
            float ms = townMini.lossyScale.x;
            var piece = global::MiniatureModelsBuilder.StoryProp("Merlon", root, new Vector3(-1.36f, 0.94f, 0.4f), new Vector3(0f, 20f, 0f), ms * 1.6f, "MerlonPiece (성벽 조각)");
            var pc = piece.AddComponent<BoxCollider>(); pc.size = new Vector3(2.5f, 2.2f, 1.3f);
            var pg = piece.AddComponent<XRGrabInteractable>();
            pg.movementType = XRBaseInteractable.MovementType.Kinematic; pg.throwOnDetach = false; pg.useDynamicAttach = false;
            var prb = piece.GetComponent<Rigidbody>(); if (prb) { prb.isKinematic = true; prb.useGravity = false; }
            piece.AddComponent<RepairPart>().partId = "merlon";
            piece.AddComponent<HoverGlow>();
            flow.merlonPiece = piece.GetComponent<RepairPart>();

            // 실제 크기 마을: 떨어진 성벽 → 고친 성벽 (손 수리 결과가 안에서도 보임)
            var big = global::MiniatureModelsBuilder.StoryProp("Merlon", town, merlonLocal, Vector3.zero, 1f, "BigMerlon (고친 성벽)");
            flow.bigMerlon = big;
            var bf = town.Find("Castle (파손 C)/Damage_C (부서진 성문·성가퀴)/Fallen_Merlon");
            flow.bigFallenMerlon = bf ? bf.gameObject : null;
            var mf = townMini.Find("Castle (파손 C)/Damage_C (부서진 성문·성가퀴)/Fallen_Merlon");
            flow.miniFallenMerlon = mf ? mf.gameObject : null;

            // 작업대 위 포탈
            var portal = MakePortal(root, "BenchPortal (작업대 포탈)", new Vector3(-1.44f, 1.2f, 1.05f), new Vector3(0f, 90f, 0f), 0.7f, PortalGate.Mode.Custom);
            flow.benchPortal = portal;
        }

        public static PortalGate MakePortal(Transform parent, string name, Vector3 localPos, Vector3 localEuler, float scale, PortalGate.Mode mode)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = Vector3.one * scale;
            var ring = global::MiniatureModelsBuilder.StoryProp("PortalRing", go.transform, Vector3.zero, Vector3.zero);
            var disc = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.name = "Swirl";
            disc.transform.SetParent(go.transform, false);
            disc.transform.localScale = Vector3.one * 0.72f;
            disc.GetComponent<Renderer>().sharedMaterial = PortalMat();
            var back = Object.Instantiate(disc, go.transform);
            back.name = "SwirlBack";
            back.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var ps = new GameObject("Sparks").AddComponent<ParticleSystem>();
            ps.transform.SetParent(go.transform, false);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.startLifetime = 1.2f; main.startSpeed = 0.15f; main.startSize = 0.05f; main.startColor = new Color(1f, 0.75f, 0.4f); main.simulationSpace = ParticleSystemSimulationSpace.Local; main.scalingMode = ParticleSystemScalingMode.Hierarchy; main.maxParticles = 60;
            var em = ps.emission; em.rateOverTime = 30f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.34f; sh.radiusThickness = 0.1f;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = PortalMat();
            var col = go.AddComponent<SphereCollider>(); col.radius = 0.4f; col.isTrigger = true;
            go.AddComponent<XRSimpleInteractable>();
            var pg = go.AddComponent<PortalGate>();
            pg.mode = mode; pg.ring = ring.transform; pg.radius = 0.5f;
            if (pg.onTouched == null) pg.onTouched = new UnityEvent();
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.type = LightType.Point; l.color = new Color(1f, 0.6f, 0.9f); l.range = 2.5f; l.intensity = 1.5f; l.shadows = LightShadows.None;
            return pg;
        }

        static Material PortalMat()
        {
            string mp = MatDir + "/M_PortalSwirl.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Miniature/Textures/T_SoftParticle.png"));
            m.SetColor("_BaseColor", new Color(1f, 0.55f, 0.85f, 0.9f));
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_BLENDMODE_ADD");
            m.renderQueue = 3050;
            AssetDatabase.CreateAsset(m, mp);
            return m;
        }

        static void BuildToolBag(Transform root)
        {
            var bag = new GameObject("ToolBag (공구 가방 · 왼손 Y)");
            bag.transform.SetParent(root, false);
            var vis = global::MiniatureModelsBuilder.StoryProp("Bag", bag.transform, Vector3.zero, Vector3.zero, 1f, "BagVisual");
            var s1 = Marker(bag.transform, "Slot_Hammer", new Vector3(-0.1f, 0.09f, 0f), 0f);
            s1.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var s2 = Marker(bag.transform, "Slot_Tweezers", new Vector3(0.14f, 0.08f, 0f), 0f);
            var tb = bag.AddComponent<ToolBag>();
            tb.bagVisual = vis.transform;
            tb.slots = new[] { s1, s2 };

            var hammer = global::MiniatureModelsBuilder.StoryProp("HammerTool", root, Vector3.zero, Vector3.zero, 1f, "Hammer (망치)");
            var hc = hammer.AddComponent<BoxCollider>(); hc.center = new Vector3(0f, 0f, 0.05f); hc.size = new Vector3(0.14f, 0.06f, 0.34f);
            Grab(hammer);
            hammer.GetComponent<XRGrabInteractable>().useDynamicAttach = true;
            var head = new GameObject("Head").transform; head.SetParent(hammer.transform, false); head.localPosition = new Vector3(0.075f, 0f, 0.17f);
            hammer.AddComponent<Hammer>().head = head;
            hammer.AddComponent<HoverGlow>();

            var tw = global::MiniatureModelsBuilder.StoryProp("Tweezers", root, Vector3.zero, Vector3.zero, 1f, "Tweezers (핀셋)");
            var tc = tw.AddComponent<BoxCollider>(); tc.size = new Vector3(0.04f, 0.02f, 0.14f);
            Grab(tw);
            tw.AddComponent<HoverGlow>();
            tb.tools = new[] { hammer.GetComponent<XRGrabInteractable>(), tw.GetComponent<XRGrabInteractable>() };
        }

        // ------------------------------------------------------------------
        static RepairWorld NewWorld(Transform root, string goName, string worldName, string timeAfter, Transform mini, Transform big)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(root, false);
            var w = go.AddComponent<RepairWorld>();
            w.worldName = worldName;
            w.timeAfter = timeAfter;
            w.miniRoot = mini;
            w.bigRoot = big;
            return w;
        }

        static RepairWorld PlaceholderWorld(Transform root, Transform workbench, Transform travelRoot, Transform padTemplate, VolumeProfile profile,
            int index, string worldName, string timeAfter, string prefabName, Vector3 bigPos, Vector3 miniPos, (string, Vector3)[] tasks)
        {
            var prefab = WorldPrefab(prefabName, index == 2);
            var big = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            big.name = prefabName + " (실제 크기)";
            big.transform.SetPositionAndRotation(bigPos, Quaternion.identity);
            var ground = big.transform.Find("Ground");
            if (ground && !ground.GetComponent<TeleportationArea>()) ground.gameObject.AddComponent<TeleportationArea>();

            var holder = new GameObject(index == 2 ? "Diorama_W2 (증기 도시)" : "Diorama_W3 (미래 도시)").transform;
            holder.SetParent(workbench, true);
            holder.SetPositionAndRotation(miniPos, Quaternion.Euler(0f, 90f, 0f));
            var plinth = Box(holder, "Plinth", new Vector3(0f, -0.007f, 0f), new Vector3(40f / 64f + 0.04f, 0.014f, 30f / 64f + 0.04f), Mat("M_Plinth", new Color(0.32f, 0.2f, 0.12f)), true);
            var mini = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
            mini.name = prefabName + " (x1/64)";
            mini.transform.localPosition = Vector3.zero;
            mini.transform.localRotation = Quaternion.identity;
            mini.transform.localScale = Vector3.one / 64f;
            var label = Text(holder, "Label", index == 2 ? "② 증기 시대 도시" : "③ 미래 도시", new Vector3(0f, 0.004f, -30f / 128f - 0.035f), 0.0016f, new Color(0.95f, 0.88f, 0.7f));
            label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var w = NewWorld(root, index == 2 ? "World2 ② 증기 시대 도시" : "World3 ③ 미래 도시", worldName, timeAfter, mini.transform, big.transform);
            var ms = MissionsInstance(index, big.transform, () => BuildMissionsPlaceholder(index, tasks));
            w.missions = ms;
            w.startPoint = ms.StartPoint;
            w.tasks = ms.Tasks;
            w.arrivalHint = ms.arrivalHint;
            if (padTemplate)
            {
                var pad = Object.Instantiate(padTemplate.gameObject, travelRoot);
                pad.name = "ReturnPoint_W" + index;
                pad.transform.position = ms.ReturnPadPoint ? ms.ReturnPadPoint.position : big.transform.TransformPoint(new Vector3(15f, 0f, 0f));
                w.returnPad = pad;
            }
            w.miniGrey = GreySwapOn(mini.transform);
            w.greyVolume = GreyVolume(w.transform, big.transform, profile);
            w.activeWhileInside = new[] { SkyShopFor(w.transform, mini.transform, big.transform, holder) };
            return w;
        }

        // ------------------------------------------------------------------
        // 태신 영역: 미션 묶음 프리팹 (있으면 그대로 사용 — 덮어쓰지 않음)
        // ------------------------------------------------------------------
        static MissionSet MissionsInstance(int index, Transform world, System.Func<GameObject> build, int version = 0)
        {
            string path = $"{MissionDir}/P_W{index}_Missions.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var ms0 = prefab ? prefab.GetComponent<MissionSet>() : null;
            if (prefab && !forcePlaceholders && ms0 && ms0.version < version)
                Debug.LogWarning($"[ShopFlowSetup] {path} 구조 버전({ms0.version})이 낮습니다(필요 {version}). 태신 영역이라 자동으로 덮어쓰지 않습니다 — 태신과 합의 후 'Rebuild Missions' 메뉴 사용");
            if (!prefab || forcePlaceholders)
            {
                var tmp = build();
                prefab = PrefabUtility.SaveAsPrefabAsset(tmp, path);
                Object.DestroyImmediate(tmp);
            }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, world);
            inst.name = $"Missions_W{index} (태신)";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            return inst.GetComponent<MissionSet>();
        }

        /// 미션 묶음 ① 중세 마을 (기획안 v3: #1 다리 → #2 촌장·골목 → #3 조각상 → #4 시계탑)
        static GameObject BuildMissionsW1()
        {
            var root = new GameObject("P_W1_Missions");
            var set = root.AddComponent<MissionSet>();
            set.version = 4;
            set.arrivalHint = "강가에 도착했어요! 하늘을 보면 거대한 수리점이 보여요.\n판자 3장을 다리 빈자리에 끼우고 망치로 고정하세요 (왼손 Y 버튼 = 공구 가방)";
            var R = root.transform;
            Marker(R, "StartPoint", new Vector3(6.2f, 0f, -0.4f), 270f);
            Marker(R, "ReturnPadPoint", new Vector3(-18.6f, 0f, -8.3f), 0f);

            // ---------------- #1 다리 ----------------
            var tb = new GameObject("Task_Bridge (다리)");
            tb.transform.SetParent(R, false);
            var tBridge = tb.AddComponent<RepairTask>(); tBridge.title = "다리";
            var bmis = tb.AddComponent<Miniature.Missions.BridgeMission>();
            bmis.task = tBridge;
            var lockp = tb.AddComponent<PathUnlock>();
            lockp.task = tBridge;
            lockp.teleportPaths = new[] { "Ground/Land_West", "CastlePlaza", "Path_CastleToBridge", "Bridge (파손 B)/Bridge_West" };
            float[] xs = { 0.55f, -0.4f, -1.35f };
            var slots = new List<RepairSocket>(); var nails = new List<Hammerable>(); var markers = new List<GameObject>();
            for (int i = 0; i < 3; i++)
            {
                var sl = new GameObject($"Slot_{i + 1} (판자 자리)");
                sl.transform.SetParent(tb.transform, false);
                sl.transform.localPosition = new Vector3(xs[i], -0.06f, 0f);
                var bc = sl.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(0.75f, 0.7f, 3.4f);
                var rs = sl.AddComponent<RepairSocket>(); rs.acceptId = "plank"; rs.lockPart = true; rs.attachTransform = sl.transform;
                if (rs.onPlaced == null) rs.onPlaced = new UnityEvent();
                var nail = new GameObject("Nail (망치 자리)");
                nail.transform.SetParent(sl.transform, false);
                nail.transform.localPosition = new Vector3(0f, 0.08f, 0.9f);
                var hm = nail.AddComponent<Hammerable>(); hm.hitsNeeded = 3;
                if (hm.onFixed == null) hm.onFixed = new UnityEvent();
                var mk = new GameObject("Marker (주황)"); mk.transform.SetParent(sl.transform, false);
                var mg = mk.AddComponent<MarkerGlow>(); mg.size = new Vector3(0.92f, 0.22f, 3.3f); mg.color = MarkerGlow.Orange;
                slots.Add(rs); nails.Add(hm); markers.Add(mk);

                var pl = global::MiniatureModelsBuilder.StoryProp("Plank", tb.transform, new Vector3(6.4f, 0.06f + 0.11f * i, -3.0f), new Vector3(0f, 90f, 0f), 1f, $"Plank_{i + 1} (판자)");
                pl.AddComponent<BoxCollider>().size = new Vector3(0.9f, 0.1f, 3.2f);
                var pgi = pl.AddComponent<XRGrabInteractable>();
                pgi.movementType = XRBaseInteractable.MovementType.Kinematic; pgi.throwOnDetach = false; pgi.useDynamicAttach = false;
                var prb = pl.GetComponent<Rigidbody>(); if (prb) { prb.isKinematic = true; prb.useGravity = false; }
                pl.AddComponent<RepairPart>().partId = "plank";
                pl.AddComponent<HoverGlow>();
            }
            bmis.slots = slots.ToArray(); bmis.nails = nails.ToArray(); bmis.slotMarkers = markers.ToArray();
            // 밧줄 난간
            var anchor = Marker(tb.transform, "RopeAnchor", new Vector3(1.0f, 0.62f, -1.65f), 0f);
            var ropeEnd = global::MiniatureModelsBuilder.StoryProp("RopeCoil", tb.transform, new Vector3(1.6f, 0.06f, -1.25f), Vector3.zero, 1f, "RopeEnd (밧줄 끝)");
            ropeEnd.AddComponent<SphereCollider>().radius = 0.2f;
            var rg = ropeEnd.AddComponent<XRGrabInteractable>();
            rg.movementType = XRBaseInteractable.MovementType.Kinematic; rg.throwOnDetach = false; rg.useDynamicAttach = false;
            var rrb = ropeEnd.GetComponent<Rigidbody>(); if (rrb) { rrb.isKinematic = true; rrb.useGravity = false; }
            ropeEnd.AddComponent<RepairPart>().partId = "rope";
            ropeEnd.AddComponent<HoverGlow>();
            var rsock = new GameObject("RopeSocket (건너편 기둥)");
            rsock.transform.SetParent(tb.transform, false);
            rsock.transform.localPosition = new Vector3(-1.8f, 0.62f, -1.65f);
            var rsc = rsock.AddComponent<SphereCollider>(); rsc.isTrigger = true; rsc.radius = 0.4f;
            var rso = rsock.AddComponent<RepairSocket>(); rso.acceptId = "rope"; rso.lockPart = true; rso.attachTransform = rsock.transform;
            if (rso.onPlaced == null) rso.onPlaced = new UnityEvent();
            var rmk = new GameObject("Marker (주황)"); rmk.transform.SetParent(rsock.transform, false);
            var rmg = rmk.AddComponent<MarkerGlow>(); rmg.size = new Vector3(0.35f, 0.5f, 0.35f); rmg.color = MarkerGlow.Orange;
            Box(rsock.transform, "Post", new Vector3(0f, -0.35f, 0f), new Vector3(0.14f, 0.85f, 0.14f), Mat("M_CrankWood", new Color(0.45f, 0.3f, 0.18f)), false);
            var line = tb.AddComponent<LineRenderer>();
            line.widthMultiplier = 0.045f;
            line.sharedMaterial = Mat("M_Rope", new Color(0.8f, 0.68f, 0.48f));
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bmis.ropeAnchor = anchor; bmis.ropeEnd = ropeEnd.transform; bmis.ropeSocket = rso; bmis.ropeMarker = rmk; bmis.rope = line;

            // ---------------- #3 조각상 (분수) ----------------
            var ts = new GameObject("Task_Statue (조각상)");
            ts.transform.SetParent(R, false);
            ts.transform.localPosition = new Vector3(-17.0f, 0f, -1.3f);
            var tStatue = ts.AddComponent<RepairTask>(); tStatue.title = "조각상";
            var smis = ts.AddComponent<Miniature.Missions.StatueMission>();
            smis.task = tStatue;
            global::MiniatureModelsBuilder.StoryProp("FountainBasin", ts.transform, Vector3.zero, Vector3.zero);
            var water = global::MiniatureModelsBuilder.StoryProp("FountainWater", ts.transform, new Vector3(0f, 0.38f, 0f), Vector3.zero, 1f, "Water (물)");
            global::MiniatureModelsBuilder.StoryProp("Pedestal", ts.transform, Vector3.zero, Vector3.zero);
            global::MiniatureModelsBuilder.StoryProp("StatueBody", ts.transform, new Vector3(0f, 0.4f, 0f), Vector3.zero, 1f, "Statue (기사 조각상)");
            var jets = new GameObject("Jets (분수 물줄기)").AddComponent<ParticleSystem>();
            jets.transform.SetParent(ts.transform, false);
            jets.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            jets.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            jets.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            { var m = jets.main; m.playOnAwake = false; m.startLifetime = 1.1f; m.startSpeed = 3.2f; m.startSize = 0.12f; m.gravityModifier = 0.6f; m.startColor = new Color(0.7f, 0.85f, 1f, 0.8f); m.maxParticles = 300;
              var e = jets.emission; e.rateOverTime = 120f; var sh = jets.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 22f; sh.radius = 0.5f;
              jets.GetComponent<ParticleSystemRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatDir.Replace("/Shop", "") + "/M_Smoke.mat"); }
            var statueMarker = new GameObject("Marker (멀리 노랑 · 가까이 주황)");
            statueMarker.transform.SetParent(ts.transform, false);
            statueMarker.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            var smg = statueMarker.AddComponent<MarkerGlow>(); smg.size = new Vector3(1.4f, 2.2f, 1.4f); smg.nearDistance = 7f;
            var sockDefs = new (string id, string kind, Vector3 pos, Vector3 loosePos, Vector3 looseEuler)[]
            {
                ("arm", "StatueArm", new Vector3(0.25f, 1.55f, 0f), new Vector3(2.1f, 0.12f, -1.6f), new Vector3(0f, 30f, 80f)),
                ("shield", "StatueShield", new Vector3(-0.3f, 1.25f, 0.24f), new Vector3(-2.2f, 0.06f, -1.0f), new Vector3(85f, 40f, 0f)),
                ("crest", "StatueCrest", new Vector3(0f, 1.9f, 0f), new Vector3(1.4f, 0.04f, 2.0f), new Vector3(0f, 70f, 0f)),
            };
            var ssocks = new List<RepairSocket>(); var seams = new List<Hammerable>();
            foreach (var d in sockDefs)
            {
                var so = new GameObject($"Socket_{d.id}");
                so.transform.SetParent(ts.transform, false);
                so.transform.localPosition = d.pos;
                var sc = so.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 0.3f;
                var rs = so.AddComponent<RepairSocket>(); rs.acceptId = d.id; rs.lockPart = true; rs.attachTransform = so.transform;
                if (rs.onPlaced == null) rs.onPlaced = new UnityEvent();
                ssocks.Add(rs);
                var piece = global::MiniatureModelsBuilder.StoryProp(d.kind, ts.transform, d.loosePos, d.looseEuler, 1f, $"Piece_{d.id}");
                var r = piece.GetComponent<MeshRenderer>();
                var bc = piece.AddComponent<BoxCollider>();
                var mb = piece.GetComponent<MeshFilter>().sharedMesh.bounds; bc.center = mb.center; bc.size = mb.size + Vector3.one * 0.04f;
                var gi = piece.AddComponent<XRGrabInteractable>();
                gi.movementType = XRBaseInteractable.MovementType.Kinematic; gi.throwOnDetach = false; gi.useDynamicAttach = false;
                var prb = piece.GetComponent<Rigidbody>(); if (prb) { prb.isKinematic = true; prb.useGravity = false; }
                piece.AddComponent<RepairPart>().partId = d.id;
                piece.AddComponent<HoverGlow>();
                var seam = new GameObject($"Seam_{d.id} (이음매)");
                seam.transform.SetParent(ts.transform, false);
                seam.transform.localPosition = d.pos + new Vector3(0f, -0.05f, 0.08f);
                var hm = seam.AddComponent<Hammerable>(); hm.hitsNeeded = 2;
                if (hm.onFixed == null) hm.onFixed = new UnityEvent();
                var smk = new GameObject("Marker"); smk.transform.SetParent(seam.transform, false);
                var smg2 = smk.AddComponent<MarkerGlow>(); smg2.size = Vector3.one * 0.2f; smg2.color = MarkerGlow.Orange;
                seams.Add(hm);
            }
            smis.sockets = ssocks.ToArray(); smis.seams = seams.ToArray(); smis.marker = statueMarker; smis.water = water; smis.jets = jets;

            // ---------------- #4 시계탑 ----------------
            var tc = new GameObject("Task_ClockTower (시계탑)");
            tc.transform.SetParent(R, false);
            tc.transform.localPosition = new Vector3(-18.6f, 0f, -11.8f);
            var tClock = tc.AddComponent<RepairTask>(); tClock.title = "시계탑";
            var cmis = tc.AddComponent<Miniature.Missions.ClockTowerMission>();
            cmis.task = tClock;
            var tower = global::MiniatureModelsBuilder.StoryProp("ClockTower", tc.transform, Vector3.zero, Vector3.zero, 1f, "Tower (시계탑)");
            var tcol = tower.AddComponent<BoxCollider>(); tcol.center = new Vector3(0f, 4.5f, -0.2f); tcol.size = new Vector3(3.4f, 9f, 3.0f);
            var hp = new GameObject("HourHand").transform; hp.SetParent(tc.transform, false); hp.localPosition = new Vector3(0f, 6.4f, 1.77f); hp.localRotation = Quaternion.Euler(0f, 0f, -110f);
            global::MiniatureModelsBuilder.StoryProp("ClockHandH", hp, Vector3.zero, Vector3.zero);
            var mp = new GameObject("MinuteHand").transform; mp.SetParent(tc.transform, false); mp.localPosition = new Vector3(0f, 6.4f, 1.8f); mp.localRotation = Quaternion.Euler(0f, 0f, 160f);
            global::MiniatureModelsBuilder.StoryProp("ClockHandM", mp, Vector3.zero, Vector3.zero);
            global::MiniatureModelsBuilder.StoryProp("GearSlot", tc.transform, new Vector3(0f, 1.3f, 1.72f), Vector3.zero);
            var gs = new GameObject("GearSocket (톱니 자리)");
            gs.transform.SetParent(tc.transform, false);
            gs.transform.localPosition = new Vector3(0f, 1.3f, 1.84f);
            var gsc = gs.AddComponent<SphereCollider>(); gsc.isTrigger = true; gsc.radius = 0.35f;
            var gso = gs.AddComponent<RepairSocket>(); gso.acceptId = "gear"; gso.lockPart = true; gso.attachTransform = gs.transform;
            if (gso.onPlaced == null) gso.onPlaced = new UnityEvent();
            var crank = BuildCrank(tc.transform, new Vector3(1.25f, 0f, 2.3f), "태엽 손잡이\n잡고 돌리기");
            crank.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var crh = crank.GetComponent<RotaryHandle>();
            if (crh.onCompleted == null) crh.onCompleted = new UnityEvent();
            var cmk = new GameObject("Marker (멀리 노랑 · 가까이 주황)");
            cmk.transform.SetParent(tc.transform, false);
            cmk.transform.localPosition = new Vector3(0.5f, 1.2f, 2.1f);
            var cmg = cmk.AddComponent<MarkerGlow>(); cmg.size = new Vector3(2.6f, 2.4f, 1.0f); cmg.nearDistance = 8f;
            cmis.gearSocket = gso; cmis.crank = crh; cmis.hourHand = hp; cmis.minuteHand = mp; cmis.marker = cmk;
            // 주민들 (종이 울리면 광장으로)
            var vill = new List<SimpleNPC>(); var gather = new List<Transform>();
            var vdefs = new (string kind, Vector3 from, Vector3 to)[]
            {
                ("VillagerA", new Vector3(-22.5f, 0f, -9.5f), new Vector3(-17.4f, 0f, -7.9f)),
                ("VillagerB", new Vector3(-9.0f, 0f, -8.5f), new Vector3(-15.6f, 0f, -8.6f)),
                ("Kid", new Vector3(-20.5f, 0f, 1.5f), new Vector3(-19.9f, 0f, -8.7f)),
            };
            foreach (var v in vdefs)
            {
                var vp = global::MiniatureModelsBuilder.NpcPrefab(v.kind);
                var vi = (GameObject)PrefabUtility.InstantiatePrefab(vp, R);
                vi.transform.localPosition = v.from;
                vill.Add(vi.GetComponent<SimpleNPC>());
                gather.Add(Marker(R, "Gather_" + v.kind, v.to, 180f));
            }
            cmis.villagers = vill.ToArray(); cmis.gatherPoints = gather.ToArray();

            // 톱니 (촌장이 건넴)
            var gear = global::MiniatureModelsBuilder.StoryProp("Gear", R, new Vector3(-13f, 1.2f, -3f), Vector3.zero, 1f, "Gear (톱니)");
            gear.AddComponent<SphereCollider>().radius = 0.28f;
            var gg = gear.AddComponent<XRGrabInteractable>();
            gg.movementType = XRBaseInteractable.MovementType.Kinematic; gg.throwOnDetach = false; gg.useDynamicAttach = false;
            var grb = gear.GetComponent<Rigidbody>(); if (grb) { grb.isKinematic = true; grb.useGravity = false; }
            gear.AddComponent<RepairPart>().partId = "gear";
            gear.AddComponent<HoverGlow>().attention = true;

            // ---------------- #2 촌장 · 골목 · 고양이 ----------------
            var chief = (GameObject)PrefabUtility.InstantiatePrefab(global::MiniatureModelsBuilder.NpcPrefab("Chief"), R);
            chief.name = "Chief (촌장)";
            chief.transform.localPosition = new Vector3(-10.5f, 0f, 0.4f);
            chief.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var arrows = new GameObject("PathArrows (골목 바닥 표지)");
            arrows.transform.SetParent(R, false);
            var pts = new[] { new Vector3(-6.4f, 0.03f, 0.2f), new Vector3(-8.2f, 0.03f, -0.2f), new Vector3(-10.0f, 0.03f, -0.6f), new Vector3(-11.8f, 0.03f, -0.9f), new Vector3(-13.6f, 0.03f, -1.1f) };
            for (int i = 0; i < pts.Length; i++)
            {
                var nxt = i < pts.Length - 1 ? pts[i + 1] : pts[i] + (pts[i] - pts[i - 1]);
                var d = nxt - pts[i];
                global::MiniatureModelsBuilder.StoryProp("Arrow", arrows.transform, pts[i], new Vector3(0f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0f), 1.6f, "Arrow");
            }
            var cat = global::MiniatureModelsBuilder.StoryProp("Cat", R, new Vector3(-12.7f, 0f, -11.2f), new Vector3(0f, 30f, 0f), 1.5f, "Cat (이스터에그)");
            var catc = cat.AddComponent<BoxCollider>(); catc.center = new Vector3(0f, 0.2f, 0.03f); catc.size = new Vector3(0.22f, 0.42f, 0.5f);
            cat.AddComponent<XRSimpleInteractable>();
            cat.AddComponent<Miniature.Missions.CatEasterEgg>();

            var portal = MakePortal(R, "ReturnPortal (귀환 포탈)", new Vector3(-18.6f, 1.3f, -8.3f), Vector3.zero, 2.4f, PortalGate.Mode.ExitToShop);

            var story = root.AddComponent<Miniature.Missions.VillageStory>();
            story.chief = chief.GetComponent<SimpleNPC>();
            story.bridgeTask = tBridge; story.statueTask = tStatue; story.clockTask = tClock;
            story.chiefMeet = Marker(R, "ChiefMeet", new Vector3(-7.2f, 0f, 0.6f), 90f);
            story.chiefPlaza = Marker(R, "ChiefPlaza", new Vector3(-14.6f, 0f, -0.2f), 260f);
            story.chiefTower = Marker(R, "ChiefTower", new Vector3(-16.4f, 0f, -8.8f), 240f);
            story.arrows = arrows; story.gear = gear; story.portal = portal.gameObject;
            return root;
        }

        static GameObject BuildMissionsPlaceholder(int index, (string, Vector3)[] tasks)
        {
            var root = new GameObject($"P_W{index}_Missions");
            var set = root.AddComponent<MissionSet>();
            set.arrivalHint = "빨갛게 빛나는 고장 난 곳 3곳을 찾아 고치세요\n(임시 미션 — 선택하면 수리 완료)";
            Marker(root.transform, "StartPoint", new Vector3(-15f, 0f, 0f), 90f);
            Marker(root.transform, "ReturnPadPoint", new Vector3(15f, 0f, 0f), 0f);
            foreach (var t in tasks) Placeholder(root.transform, "Task_" + t.Item1, t.Item1, t.Item2);
            return root;
        }

        static GameObject WorldPrefab(string name, bool steam)
        {
            string path = $"{PrefabDir}/P_{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing && !forcePlaceholders) return existing; // 태신이 고친 프리팹은 덮어쓰지 않음

            var r = new GameObject("P_" + name).transform;
            var ground = Box(r, "Ground", new Vector3(0f, -0.25f, 0f), new Vector3(40f, 0.5f, 30f), Mat(steam ? "M_SteamGround" : "M_FutureGround", steam ? new Color(0.42f, 0.38f, 0.33f) : new Color(0.22f, 0.25f, 0.3f)), true);
            var deco = new GameObject("Deco (임시 모형)").transform; deco.SetParent(r, false);
            if (steam)
            {
                var rail = Mat("M_SteamRail", new Color(0.25f, 0.25f, 0.27f));
                var wood = Mat("M_SteamWood", new Color(0.4f, 0.27f, 0.16f));
                var brick = Mat("M_SteamBrick", new Color(0.55f, 0.27f, 0.2f));
                var brass = Mat("M_SteamBrass", new Color(0.75f, 0.58f, 0.25f));
                Box(deco, "Rail_N", new Vector3(0f, 0.08f, -5.4f), new Vector3(38f, 0.15f, 0.15f), rail, false);
                Box(deco, "Rail_S", new Vector3(0f, 0.08f, -6.6f), new Vector3(38f, 0.15f, 0.15f), rail, false);
                for (int i = -9; i <= 9; i++) Box(deco, "Sleeper", new Vector3(i * 2f, 0.03f, -6f), new Vector3(0.3f, 0.06f, 1.8f), wood, false);
                Building(deco, new Vector3(-12f, 0f, 9f), new Vector3(6f, 7f, 5f), brick, brass, true);
                Building(deco, new Vector3(-4f, 0f, 10f), new Vector3(5f, 9f, 4f), brick, brass, true);
                Building(deco, new Vector3(8f, 0f, 10.5f), new Vector3(7f, 6f, 4f), brick, brass, true);
                Building(deco, new Vector3(-10f, 0f, -11.5f), new Vector3(8f, 5f, 4f), brick, brass, true);
                var boiler = Cyl(deco, "Boiler", new Vector3(13f, 1.6f, -9.5f), new Vector3(3.2f, 1.6f, 3.2f), brass, true);
                foreach (var x in new[] { -2f, 10f, 16f }) { Cyl(deco, "GasLampPost", new Vector3(x, 1.5f, 5f), new Vector3(0.15f, 1.5f, 0.15f), rail, false); Box(deco, "GasLamp", new Vector3(x, 3.1f, 5f), new Vector3(0.4f, 0.4f, 0.4f), brass, false); }
            }
            else
            {
                var white = Mat("M_FutureWhite", new Color(0.85f, 0.88f, 0.92f));
                var glass = Mat("M_FutureGlass", new Color(0.35f, 0.6f, 0.75f));
                var neon = Mat("M_FutureNeon", new Color(0.2f, 0.9f, 1f), true);
                Building(deco, new Vector3(-12f, 0f, -9f), new Vector3(4f, 9f, 4f), white, neon, false);
                Building(deco, new Vector3(-6f, 0f, 10f), new Vector3(4f, 11f, 4f), glass, neon, false);
                Building(deco, new Vector3(10f, 0f, -10f), new Vector3(5f, 7f, 5f), white, neon, false);
                Building(deco, new Vector3(-14f, 0f, 9f), new Vector3(5f, 8f, 5f), glass, neon, false);
                Box(deco, "SkyBridge", new Vector3(-9f, 6f, 10f), new Vector3(6f, 0.8f, 1.6f), white, false);
                Cyl(deco, "EnergyTower", new Vector3(13f, 4f, 8f), new Vector3(2f, 4f, 2f), white, true);
                Cyl(deco, "EnergyRing", new Vector3(13f, 7f, 8f), new Vector3(3.4f, 0.15f, 3.4f), neon, false);
                for (int i = -4; i <= 4; i++) Box(deco, "LightStrip", new Vector3(i * 4f, 0.01f, 0f), new Vector3(0.15f, 0.02f, 26f), neon, false);
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(r.gameObject, path);
            Object.DestroyImmediate(r.gameObject);
            return prefab;
        }

        static void Building(Transform p, Vector3 basePos, Vector3 size, Material body, Material trim, bool chimney)
        {
            Box(p, "Building", basePos + Vector3.up * size.y * 0.5f, size, body, true);
            Box(p, "Roof", basePos + Vector3.up * (size.y + 0.15f), new Vector3(size.x + 0.3f, 0.3f, size.z + 0.3f), trim, false);
            if (chimney) Cyl(p, "Chimney", basePos + new Vector3(size.x * 0.25f, size.y + 1.2f, 0f), new Vector3(0.6f, 1.2f, 0.6f), trim, false);
        }

        // ------------------------------------------------------------------
        static RepairTask Placeholder(Transform world, string goName, string title, Vector3 local)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(world, false);
            go.transform.localPosition = local;
            var stone = Mat("M_PlaceholderBase", new Color(0.5f, 0.5f, 0.52f));
            var red = Mat("M_PlaceholderBroken", new Color(0.9f, 0.2f, 0.15f), true);
            Box(go.transform, "Base", new Vector3(0f, 0.4f, 0f), new Vector3(1.2f, 0.8f, 1.2f), stone, false);
            var spin = Box(go.transform, "Broken (고장)", new Vector3(0f, 1.25f, 0f), new Vector3(0.7f, 0.7f, 0.7f), red, false);
            spin.transform.localRotation = Quaternion.Euler(20f, 30f, 15f);
            var label = Text(go.transform, "Label", title + " (임시)\n선택하면 수리", new Vector3(0f, 2.2f, 0f), 0.02f, Color.white);
            label.AddComponent<FaceCamera>();
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.9f, 0f); col.size = new Vector3(1.6f, 1.8f, 1.6f);
            go.AddComponent<XRSimpleInteractable>();
            var t = go.AddComponent<RepairTask>();
            t.title = title;
            var ph = go.AddComponent<PlaceholderRepair>();
            ph.task = t;
            ph.spin = spin.transform;
            go.AddComponent<HoverGlow>().renderers = new[] { spin.GetComponent<Renderer>() };
            return t;
        }

        static GameObject BuildCrank(Transform town, Vector3 local, string labelText = "잡고 돌려서\n다리 고치기")
        {
            var go = new GameObject("Crank (도르래 손잡이)");
            go.transform.SetParent(town, false);
            go.transform.localPosition = local;
            var wood = Mat("M_CrankWood", new Color(0.45f, 0.3f, 0.18f));
            var iron = Mat("M_CrankIron", new Color(0.3f, 0.3f, 0.33f));
            var grip = Mat("M_CrankGrip", new Color(0.85f, 0.6f, 0.2f), true);
            Box(go.transform, "Post", new Vector3(-0.15f, 0.55f, 0f), new Vector3(0.25f, 1.1f, 0.35f), wood, true);
            Cyl(go.transform, "Rope", new Vector3(-1.5f, 0.9f, -1.3f), new Vector3(0.05f, 2f, 0.05f), wood, false).transform.localRotation = Quaternion.Euler(0f, 40f, 70f);
            var wheel = new GameObject("Wheel").transform;
            wheel.SetParent(go.transform, false);
            wheel.localPosition = new Vector3(0.05f, 1.0f, 0f);
            var disc = Cyl(wheel, "Disc", Vector3.zero, new Vector3(0.6f, 0.03f, 0.6f), iron, false);
            disc.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            for (int i = 0; i < 4; i++)
            {
                var s = Box(wheel, "Spoke", new Vector3(0.035f, 0f, 0f), new Vector3(0.03f, 0.55f, 0.04f), wood, false);
                s.transform.localRotation = Quaternion.Euler(i * 45f, 0f, 0f);
            }
            var knob = Cyl(wheel, "Grip (손잡이)", new Vector3(0.12f, 0.24f, 0f), new Vector3(0.06f, 0.08f, 0.06f), grip, false);
            knob.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var label = Text(go.transform, "Label", labelText, new Vector3(0f, 1.75f, 0f), 0.012f, new Color(1f, 0.9f, 0.6f));
            label.AddComponent<FaceCamera>();
            var col = go.AddComponent<SphereCollider>();
            col.center = wheel.localPosition; col.radius = 0.45f;
            go.AddComponent<XRSimpleInteractable>();
            var rh = go.AddComponent<RotaryHandle>();
            rh.pivot = wheel;
            rh.requiredDegrees = 720f;
            var hg = go.AddComponent<HoverGlow>();
            hg.renderers = new[] { knob.GetComponent<Renderer>(), disc.GetComponent<Renderer>() };
            hg.attention = true;
            return go;
        }

        // ------------------------------------------------------------------
        static void BuildChecklistBoard(Transform root, ShopFlow flow)
        {
            var go = new GameObject("ChecklistBoard (체크리스트 판)");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(-1.72f, 0.905f, -0.32f);
            go.transform.rotation = Quaternion.Euler(15f, 270f, 0f);
            Box(go.transform, "Board", new Vector3(0f, 0.12f, 0.006f), new Vector3(0.3f, 0.24f, 0.01f), Mat("M_BoardCork", new Color(0.62f, 0.45f, 0.28f)), false);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "Paper"; q.transform.SetParent(go.transform, false);
            q.transform.localPosition = new Vector3(0f, 0.12f, -0.001f);
            q.transform.localScale = new Vector3(0.28f, 0.22f, 1f);
            q.GetComponent<Renderer>().sharedMaterial = Mat("M_LetterPanel", new Color(0.97f, 0.93f, 0.82f), false, true);
            var t = Text(go.transform, "Text", "오늘의 의뢰", new Vector3(-0.13f, 0.225f, -0.003f), 0.0024f, new Color(0.2f, 0.14f, 0.08f));
            var tm = t.GetComponent<TextMesh>(); tm.anchor = TextAnchor.UpperLeft; tm.alignment = TextAlignment.Left;
            flow.checklistBoard = tm;
            flow.checklistBoardRoot = go;
        }

        static void SetupBell(ShopFlow flow)
        {
            var bell = GameObject.Find("--WORKSHOP (수리점)--/Counter (계산대)/Bell");
            if (!bell) { Debug.LogWarning("[ShopFlowSetup] 카운터 벨을 찾지 못했습니다"); return; }
            var col = GetOrAdd<SphereCollider>(bell);
            col.radius = 0.9f;
            flow.bell = GetOrAdd<XRSimpleInteractable>(bell);
            flow.bellGlow = GetOrAdd<HoverGlow>(bell);
        }

        static void StandAnchor(Transform stand)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "StandAnchor (작업대 앞)";
            go.transform.SetParent(stand.parent, false);
            go.transform.position = stand.position + Vector3.up * 0.005f;
            go.transform.localScale = new Vector3(0.6f, 0.005f, 0.6f);
            go.GetComponent<Renderer>().sharedMaterial = Mat("M_AnchorPad", new Color(0.9f, 0.7f, 0.3f), true);
            // 1204: 원통 기본 충돌체는 납작해지지 않는 공 모양(반지름 0.3m)이라 NPC 가 밟고 올라감 → 얇은 상자로
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(1f, 2f, 1f);
            var a = go.AddComponent<TeleportationAnchor>();
            a.teleportAnchorTransform = stand;
            a.colliders.Clear(); a.colliders.Add(bc);
        }

        // ------------------------------------------------------------------
        static GreySwap GreySwapOn(Transform mini) => GetOrAdd<GreySwap>(mini);

        static Volume GreyVolume(Transform host, Transform big, VolumeProfile profile)
        {
            var b = new Bounds(big.position, Vector3.one);
            foreach (var r in big.GetComponentsInChildren<Renderer>(true)) b.Encapsulate(r.bounds);
            var go = new GameObject("GreyVolume (회색 세계)");
            go.transform.SetParent(host, false);
            go.transform.position = new Vector3(b.center.x, big.position.y + 25f, b.center.z);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(b.size.x + 6f, 80f, b.size.z + 6f);
            var v = go.AddComponent<Volume>();
            v.isGlobal = false;
            v.blendDistance = 0f;
            v.priority = 10f;
            v.sharedProfile = profile;
            return v;
        }

        static VolumeProfile GreyProfile()
        {
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(GreyProfilePath);
            if (p) return p;
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, GreyProfilePath);
            var ca = p.Add<ColorAdjustments>(true);
            ca.saturation.Override(-100f);
            ca.postExposure.Override(-0.2f);
            ca.name = "ColorAdjustments";
            ca.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(ca, p);
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            return p;
        }

        static GameObject SkyShopFor(Transform host, Transform mini, Transform big, Transform ownDiorama)
        {
            var go = new GameObject("SkyShop (하늘의 수리점)");
            go.transform.SetParent(host, false);
            var s = go.AddComponent<SkyShop>();
            s.miniRoot = mini;
            s.bigRoot = big;
            s.sources = new[] { "--WORKSHOP (수리점)--", "--WORKSHOP 소품 (Props)--", "--진열 모형 (Miniature Models)--", "--LIGHTING--" }
                .Select(n => GameObject.Find(n)).Where(g => g).Select(g => g.transform).ToArray();
            var ex = new List<Transform> { ownDiorama ? ownDiorama : mini };
            var rh = GameObject.Find("--WORKSHOP (수리점)--/RefHuman_1.8m"); if (rh) ex.Add(rh.transform);
            s.exclude = ex.ToArray();
            go.SetActive(false); // 들어갈 때 켜지며 한 번 만들어짐
            return go;
        }

        // ------------------------------------------------------------------
        static T GetOrAdd<T>(Component c) where T : Component => GetOrAdd<T>(c.gameObject);
        static T GetOrAdd<T>(GameObject g) where T : Component { var x = g.GetComponent<T>(); return x ? x : g.AddComponent<T>(); }

        static void Grab(GameObject go)
        {
            var g = go.AddComponent<XRGrabInteractable>();
            g.movementType = XRBaseInteractable.MovementType.Kinematic;
            g.throwOnDetach = false;
            g.useDynamicAttach = true;
            var rb = go.GetComponent<Rigidbody>();
            if (rb) { rb.isKinematic = true; rb.useGravity = false; }
        }

        static Transform Marker(Transform parent, string name, Vector3 local, float yaw)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        static GameObject Box(Transform p, string name, Vector3 lp, Vector3 size, Material m, bool collider)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            if (!collider) Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(p, false);
            g.transform.localPosition = lp;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        static GameObject Cyl(Transform p, string name, Vector3 lp, Vector3 size, Material m, bool collider)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = name;
            if (!collider) Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(p, false);
            g.transform.localPosition = lp;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        static GameObject Text(Transform p, string name, string s, Vector3 lp, float size, Color c)
        {
            var g = new GameObject(name);
            g.transform.SetParent(p, false);
            g.transform.localPosition = lp;
            var tm = g.AddComponent<TextMesh>();
            var font = Miniature.KoreanFont.Get();
            tm.font = font;
            tm.text = s;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.richText = true;
            tm.color = c;
            g.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            g.AddComponent<Text3DFix>();
            return g;
        }

        static Material Mat(string name, Color c, bool emissive = false, bool unlit = false)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            m = new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            if (!unlit) m.SetFloat("_Smoothness", 0.25f);
            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * 0.6f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static IEnumerable<GameObject> FindAll(string name) =>
            Resources.FindObjectsOfTypeAll<Transform>().Where(t => t && t.name == name && t.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(t)).Select(t => t.gameObject).ToList();

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
