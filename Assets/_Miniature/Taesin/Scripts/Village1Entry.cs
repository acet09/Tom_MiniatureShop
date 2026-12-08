// 태신 영역: 중세마을 1 진입 (작업대 포탈 대신 미니어처 마을 입구에 손을 대면 작아져서 들어감)
// 씬을 저장하지 않으려고 Play 시작 때 스스로 만들어진다 (RuntimeInitializeOnLoadMethod).
// - 작업대 포탈(BenchPortal)은 쓰지 않으므로 Play 동안 계속 숨김 (ShopFlow 가 켜도 바로 끔)
// - 작업대 위 작은 마을의 EntryMarker 자리에 빛나는 진입 표시를 띄우고, 손이 닿으면 ShopFlow 흐름대로 마을 안으로 들어감
// - 실제 크기 마을(Village1 (태신)/Walkable) 에는 텔레포트 바닥을 붙임 (모형 쪽에는 안 붙임)
using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace Miniature.Missions
{
    public class Village1Entry : MonoBehaviour
    {
        public const string VillageName = "Village1 (태신)";
        public const string MarkerName = "EntryMarker (미니어처 진입 표시 자리)";
        /// 다른 수리(예: 모형 A 성당)가 작업대를 쓰는 동안 진입 표시를 숨김 (Play 중에만)
        public static bool Suspended;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Suspended = false; }

        [Tooltip("손이 이만큼(m) 가까이 오면 들어감")] public float touchRadius = 0.07f;
        [Tooltip("진입 표시 크기(m, 작업대 기준)")] public float markerSize = 0.05f;
        public Color markerColor = new Color(1f, 0.78f, 0.25f);

        ShopFlow flow;
        Transform mini, big, markerPoint, beacon;
        GameObject townLights;   // 씬의 옛 마을 등불 (용성) — 새 마을과 안 맞아서 Play 동안 끔
        Material beaconMat;
        Transform[] hands;
        bool entering, teleportReady;
        float hintCooldown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!ShopFlow.Instance || FindAnyObjectByType<Village1Entry>()) return;
            var w = ShopFlow.Instance.World;
            if (!w || !w.miniRoot || !w.miniRoot.Find(VillageName)) return; // 새 마을이 없으면 아무것도 안 함
            new GameObject("Village1Entry (태신, Play 중에만)").AddComponent<Village1Entry>();
        }

        void Start()
        {
            flow = ShopFlow.Instance;
            var w = flow ? flow.World : null;
            if (!w) { enabled = false; return; }
            mini = w.miniRoot; big = w.bigRoot;
            var v = mini.Find(VillageName);
            markerPoint = v ? v.Find(MarkerName) : null;
            foreach (var r in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (r.name.StartsWith("TownLights")) { townLights = r.gameObject; break; }
            MakeBeacon();
            SetupTeleport();
            FitPlinth(v);
        }

        /// 작업대 모형 받침판(씬, 용성)을 새 마을 크기에 맞춤 — Play 중에만 (씬 저장 안 함)
        void FitPlinth(Transform village)
        {
            if (!village) return;
            Transform carrier = mini;
            for (int i = 0; i < 4 && carrier && !carrier.Find("Diorama_Plinth"); i++) carrier = carrier.parent;
            if (!carrier) return;
            var plinth = carrier.Find("Diorama_Plinth");
            var pbase = carrier.Find("Diorama_PlinthBase");
            Bounds b = default; bool has = false;
            foreach (var r in village.GetComponentsInChildren<Renderer>())
            {
                if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
            }
            if (!has) return;
            var c = carrier.InverseTransformPoint(b.center);
            var size = carrier.InverseTransformVector(b.size);
            float sx = Mathf.Abs(size.x), sz = Mathf.Abs(size.z);
            if (plinth)
            {
                plinth.localScale = new Vector3(sx + 0.05f, plinth.localScale.y, sz + 0.05f);
                plinth.localPosition = new Vector3(c.x, plinth.localPosition.y, c.z);
            }
            if (pbase)
            {
                pbase.localScale = new Vector3(sx + 0.10f, pbase.localScale.y, sz + 0.10f);
                pbase.localPosition = new Vector3(c.x, pbase.localPosition.y, c.z);
            }
        }

        // ------------------------------------------------------------------
        void LateUpdate()
        {
            if (!flow) return;
            // 작업대 포탈은 사용하지 않음
            if (flow.benchPortal && flow.benchPortal.gameObject.activeSelf) flow.benchPortal.gameObject.SetActive(false);
            // 옛 임시 마을용 물건(용성 ShopFlow): 작업대 성벽 조각·표시, "오늘의 의뢰" 메모판 → Play 동안 숨김
            foreach (var g in new GameObject[] { flow.merlonMarker, flow.bridgeMarker, flow.checklistBoardRoot, flow.bigMerlon, flow.bigFallenMerlon })
                if (g && g.activeSelf) g.SetActive(false);
            if (flow.merlonPiece)   // 흐름(손 수리 단계)이 쓰므로 끄지 않고 안 보이게·못 잡게만
            {
                foreach (var r in flow.merlonPiece.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
                foreach (var c in flow.merlonPiece.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            }
            if (townLights && townLights.activeSelf) townLights.SetActive(false);

            var tr = MiniatureTravel.Instance;
            KeepInside(tr);
            bool can = CanEnter(tr);
            if (beacon)
            {
                beacon.gameObject.SetActive(can);
                if (can)
                {
                    beacon.position = markerPoint ? markerPoint.position + Vector3.up * markerSize * 0.9f : beacon.position;
                    float pulse = 1f + Mathf.Sin(Time.time * 4f) * 0.12f;
                    beacon.localScale = Vector3.one * markerSize * pulse;
                    beacon.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);
                    if (beaconMat) beaconMat.SetColor("_BaseColor", markerColor * (0.85f + 0.15f * pulse));
                }
            }
            if (!can) return;
            if (HandNear()) Enter();
        }

        // ------------------------------------------------------------------
        // 소인 세계 밖으로 못 나가게: 카메라(머리)가 마을 밖으로 나가면 XR Origin 을 마지막 안쪽 위치로 되돌림
        // (보이지 않는 벽은 조이스틱 이동만 막고, 몸을 움직여 걷는 이동은 못 막아서 이 처리가 필요)
        Vector3 lastInside; bool hasInside;
        void KeepInside(MiniatureTravel tr)
        {
            if (!tr || !tr.InMiniature || tr.Busy || !big || !tr.xrOrigin) { hasInside = false; return; }
            var v = big.Find(VillageName);
            var cam = Camera.main;
            if (!v || !cam) return;
            var p = v.InverseTransformPoint(cam.transform.position);   // 설계도 좌표 (x, -z 뒤집힘 포함, 중심 0,0)
            if (Inside(p)) { lastInside = cam.transform.position; hasInside = true; return; }
            if (!hasInside) return;
            var back = lastInside - cam.transform.position; back.y = 0f;
            tr.xrOrigin.transform.position += back;
            HeadBlocker.Teleported();
        }

        static bool Inside(Vector3 p)
        {
            float x = p.x, z = p.z;
            if (x * x + z * z < 14.2f * 14.2f) return true;                         // 본 마을
            float ix = (x - 31.5f) / 5.0f, iz = z / 4.2f;
            if (ix * ix + iz * iz < 1f) return true;                                 // 외딴 섬
            if (x > 13.5f && x < 27.5f && Mathf.Abs(z) < 0.95f) return true;        // 다리 위
            return false;
        }

        bool CanEnter(MiniatureTravel tr)
        {
            if (Suspended || entering || !markerPoint || !tr || tr.Busy || tr.InMiniature) return false;
            var s = flow.CurrentStage;
            return s >= ShopFlow.Stage.OnBench && s <= ShopFlow.Stage.PortalOpen;
        }

        bool HandNear()
        {
            if (hands == null || hands.Length == 0 || hands[0] == null)
            {
                var hs = FindObjectsByType<ControllerHand>(FindObjectsSortMode.None);
                hands = new Transform[hs.Length];
                for (int i = 0; i < hs.Length; i++) hands[i] = hs[i].transform;
            }
            float r = touchRadius;
            var c = beacon ? beacon.position : markerPoint.position;
            foreach (var h in hands) if (h && (h.position - c).sqrMagnitude < r * r) return true;
            return false;
        }

        /// 진입 (공구 확인 → ShopFlow 단계를 포탈 단계까지 넘긴 뒤 포탈 터치와 같은 처리)
        public void Enter()
        {
            if (entering) return;
            if (MiniatureTravel.Instance && MiniatureTravel.Instance.requireTool && !ToolInventory.HasScrewdriver)
            {
                if (Time.time > hintCooldown)
                {
                    hintCooldown = Time.time + 4f;
                    ToolInventory.Request();
                    GuideMessage.Show("공구세트가 없어 미니어처에 들어갈 수 없어요\n작업대의 공구세트를 눌러 드라이버를 집으세요", 4f);
                }
                return;
            }
            StartCoroutine(EnterRoutine());
        }

        IEnumerator EnterRoutine()
        {
            entering = true;
            ShopSfx.Play(ShopSfx.Shrink, 0.9f);
            XRFeedback.PulseBoth(0.6f, 0.3f);
            for (int guard = 0; guard < 4 && flow.CurrentStage < ShopFlow.Stage.PortalOpen; guard++)
            {
                // 옛 마을의 손 수리용 성벽 조각(MerlonPiece)을 씬에서 지웠으면 SkipStep 이 작업대 단계에서 멈춤
                // → 조각이 끼워졌을 때와 같은 신호(onPlaced)를 직접 보내 다음 단계로 (용성 코드는 그대로)
                if (flow.CurrentStage == ShopFlow.Stage.OnBench && !flow.merlonPiece && flow.merlonSocket)
                {
                    flow.merlonSocket.onPlaced?.Invoke();
                    yield return null;
                    continue;
                }
                yield return flow.SkipStep();
                yield return null;
            }
            if (flow.CurrentStage == ShopFlow.Stage.PortalOpen)
            {
                if (flow.benchPortal) flow.benchPortal.Touch();      // ShopFlow.OnBenchPortal → EnterWorld
                else if (flow.World) MiniatureTravel.Instance.EnterWorld(flow.World.miniRoot, flow.World.bigRoot, flow.World.startPoint);
            }
            yield return new WaitForSeconds(1f);
            while (MiniatureTravel.Instance && MiniatureTravel.Instance.Busy) yield return null;
            entering = false;
        }

        // ------------------------------------------------------------------
        void MakeBeacon()
        {
            if (!markerPoint) return;
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            g.name = "Village1 진입 표시";
            Destroy(g.GetComponent<Collider>());
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            beaconMat = new Material(sh ? sh : Shader.Find("Unlit/Color"));
            beaconMat.SetColor("_BaseColor", markerColor);
            beaconMat.color = markerColor;
            g.GetComponent<Renderer>().sharedMaterial = beaconMat;
            g.transform.SetParent(transform, false);
            beacon = g.transform;
            beacon.localScale = Vector3.one * markerSize;
            // 아래로 내려오는 가는 빛 기둥
            var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.name = "Beam";
            Destroy(pillar.GetComponent<Collider>());
            pillar.GetComponent<Renderer>().sharedMaterial = beaconMat;
            pillar.transform.SetParent(beacon, false);
            pillar.transform.localPosition = new Vector3(0f, -0.9f, 0f);
            pillar.transform.localScale = new Vector3(0.12f, 0.9f, 0.12f);
            // 레이로도 선택할 수 있게
            var col = g.AddComponent<SphereCollider>();
            col.isTrigger = false; col.radius = 1.6f;   // 레이로 맞추기 쉽게 조금 크게
            var si = g.AddComponent<XRSimpleInteractable>();
            si.selectEntered.AddListener(_ => { if (CanEnter(MiniatureTravel.Instance)) Enter(); });
            si.activated.AddListener(_ => { if (CanEnter(MiniatureTravel.Instance)) Enter(); });   // 레이로 클릭(트리거)해도 들어감
        }

        /// 실제 크기 마을의 걷는 바닥에 텔레포트 영역 (씬의 기존 바닥 설정을 복사)
        void SetupTeleport()
        {
            if (teleportReady || !big) return;
            var v = big.Find(VillageName);
            var walk = v ? v.Find("Walkable (텔레포트 바닥)") : null;
            if (!walk) return;
            TeleportationArea template = null;
            foreach (var ta in big.GetComponentsInChildren<TeleportationArea>(true)) { template = ta; break; }
            bool was = walk.gameObject.activeSelf;
            walk.gameObject.SetActive(false);
            var area = walk.gameObject.AddComponent<TeleportationArea>();
            if (template) JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(template), area);
            area.colliders.Clear(); // 켜질 때 아래 콜라이더를 모두 모음
            walk.gameObject.SetActive(was);
            teleportReady = true;
        }
    }
}
