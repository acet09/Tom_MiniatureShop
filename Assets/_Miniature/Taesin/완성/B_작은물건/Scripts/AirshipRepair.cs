// 태신 영역: 모형 B 비행선 (수리 순서 A 성당 → B 비행선 → 중세마을 1)
// - 성당(A)을 다 고치면 작업대에 비행선 모형이 놓임 (CathedralRepairBoot 가 Begin 을 부름)
// - 곤돌라 옆 노란 표시(PortalPoint)에 손을 대거나 레이로 누르면 → 비행선 내부 한 곳(StartPoint)으로 바로 들어감 (소인)
// - 나가기: 중세마을 1 과 같음 = 수리 완료 30초 뒤 자동 귀환, 그 전에 왼손 X(나가기 창)로 직접 나가도 됨, 완료 뒤 재입장 불가
// - 가게로 돌아왔을 때 완료돼 있으면 비행선을 치우고 작업대에 중세마을 1 을 보여 줌
// - 내부 수리 3개(레버·조타 핸들·톱니)는 AirshipInteriorRepair. 셋 다 끼우면 Complete(). 시험 키 F10 = 하나씩 자동 끼우기
// - 씬에 미리 놓인 비행선(--미니어처 (태신)--/B 비행선/외부, 내부)이 있으면 그것을 씀 (편집 화면에서 보이고 고칠 수 있음).
//   Play 중 차례가 오기 전에는 꺼 두었다가, 성당이 끝나면 작업대 자리로 옮겨서 켬. 씬에 없으면 Resources 프리팹을 새로 만듦
// 가게 흐름(ShopFlow, 용성)을 건드리지 않으려고 MiniatureTravel.EnterWorld 대신 페이드·이동 공개 함수만 씀
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions
{
    public class AirshipRepair : MonoBehaviour
    {
        public const string PrefabPath = "B_Airship/P_B_Airship";
        public static AirshipRepair Instance { get; private set; }
        /// 지금 비행선 안에 있음 (MiniatureTravel.InMiniature 와 별개)
        public static bool Inside { get; private set; }
        public static bool Busy { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; Inside = false; Busy = false; started = false; }
        static bool started;

        [Header("순서")]
        [Tooltip("끄면 B 를 건너뛰고 성당 다음에 바로 중세마을 1")] public bool useInOrder = true;

        [Header("연결 (빌더가 채움)")]
        public Transform model;
        public Transform portalPoint;
        public Transform gondolaTrigger;
        public GameObject interiorPrefab;
        [Tooltip("내부(실제 크기)를 놓을 곳 — 가게·마을과 멀리")] public Vector3 interiorPosition = new Vector3(260f, 0f, 260f);

        [Header("진입 표시")]
        [Tooltip("손이 이만큼(m) 가까이 오면 들어감")] public float touchRadius = 0.07f;
        public float markerSize = 0.04f;
        public Color markerColor = new Color(1f, 0.78f, 0.25f);

        [Header("귀환")]
        [Tooltip("완료 후 자동으로 나갈 때까지 (초)")] public float autoReturnDelay = 30f;
        [TextArea] public string waitText = "비행선 수리를 마쳤어요!\n{0}초 뒤 가게로 돌아가요 (지금 나가려면 왼손 X 버튼)";
        [TextArea] public string countText = "{0}초 뒤 가게로 돌아가요";

        [Header("문구")]
        public string taskTitle = "비행선";
        [TextArea] public string benchText = "다음 수리: 비행선\n곤돌라 옆 노란 표시에 손을 대면 안으로 들어가요";
        [TextArea] public string arrivalText = "비행선 안에 들어왔어요!";
        public string goalText = "비행선 안을 고쳐 주세요";
        public string doneText = "비행선 수리 완료!";

        [Tooltip("가게로 돌아온 뒤 작업대 모형 프로펠러가 도는 걸 보여 줄 시간(초), 그다음 중세마을 1")] public float showSpinSeconds = 4f;

        public UnityEvent onCompleted;

        public bool Done { get; private set; }
        public Transform Interior { get; private set; }
        public Transform StartPoint { get; private set; }

        Transform carrier, beacon;
        Material beaconMat;
        Transform[] hands;
        float hintCooldown, hudCheck;
        string hudList, hudGoal;
        Coroutine autoRet;

        /// 성당 다음에 부름. 비행선 모형을 작업대에 놓으면 true (프리팹이 없거나 꺼져 있으면 false → 바로 중세마을 1)
        public static bool Begin(Transform bench, Transform villageCarrier)
        {
            // 성당 완료 처리가 여러 번 불릴 수 있음(F9 로 한꺼번에 끼우면) → Play 한 번에 비행선은 한 번만
            if (started) return true;
            if (!bench) return false;
            // 씬에 미리 놓인 비행선 (편집 화면에서 보이는 것) 우선
            var placed = FindAnyObjectByType<AirshipRepair>(FindObjectsInactive.Include);
            GameObject go;
            if (placed)
            {
                if (!placed.useInOrder) return false;
                go = placed.gameObject;
                go.transform.SetPositionAndRotation(bench.position, bench.rotation);
            }
            else
            {
                var pf = Resources.Load<GameObject>(PrefabPath);
                if (!pf) return false;
                var cfg = pf.GetComponent<AirshipRepair>();
                if (!cfg || !cfg.useInOrder) return false;
                go = Instantiate(pf, bench.position, bench.rotation);
                go.name = pf.name + " (작업대)";
                MiniatureHierarchy.Put(go, MiniatureHierarchy.BOut);   // Hierarchy: --미니어처 (태신)--/B 비행선/외부
            }
            started = true;
            Instance = go.GetComponent<AirshipRepair>();
            Instance.carrier = villageCarrier;
            Instance.begun = true;
            go.SetActive(true);   // 꺼져 있었으면 여기서 Start
            return true;
        }

        bool begun;
        public AirshipInteriorRepair InteriorRepair { get; private set; }

        // 씬에 놓인 비행선: Play 중 차례가 오기 전에는 숨김 (편집 화면에서는 그대로 보임)
        void Awake()
        {
            if (!begun) gameObject.SetActive(false);
        }

        void Start()
        {
            if (!begun) return;
            var placedInside = FindAnyObjectByType<AirshipInteriorRepair>(FindObjectsInactive.Include);
            if (placedInside)
            {
                Interior = placedInside.transform;
                Interior.gameObject.SetActive(true);
                StartPoint = Interior.Find("StartPoint (B 내부 시작)");
            }
            else if (interiorPrefab)
            {
                var g = Instantiate(interiorPrefab, interiorPosition, Quaternion.identity);
                g.name = interiorPrefab.name + " (비행선 내부, Play 중)";
                Interior = g.transform;
                MiniatureHierarchy.Put(g, MiniatureHierarchy.BIn);      // Hierarchy: B 비행선/내부 (수리_1·수리_2 자리 옆)
                StartPoint = Interior.Find("StartPoint (B 내부 시작)");
            }
            if (Interior) InteriorRepair = Interior.GetComponent<AirshipInteriorRepair>();
            MakeBeacon();
            StartCoroutine(Appear());
            ShopSfx.Play(ShopSfx.Success, 0.6f);
            GuideMessage.Show(benchText, 5f, true);
            RefreshHud();
            Debug.Log("[Airship] 작업대에 비행선 B. 곤돌라 옆 노란 표시 = 들어가기, F10 = 내부 부품 하나씩 자동 끼우기(시험)");
        }

        IEnumerator Appear()
        {
            if (!model) yield break;
            Vector3 s = model.localScale;
            for (float k = 0f; k < 0.6f; k += Time.deltaTime)
            {
                model.localScale = s * Mathf.SmoothStep(0f, 1f, k / 0.6f);
                yield return null;
            }
            model.localScale = s;
        }

        void OnDestroy()
        {
            if (Instance == this) { Instance = null; Inside = false; Busy = false; }
            if (Interior) Destroy(Interior.gameObject);
        }

        // ------------------------------------------------------------------
        void LateUpdate()
        {
            if (!begun) return;
            // 다른 길(용성 나가기 버튼, 시험 키 등)로 비행선 밖으로 나간 경우: 안에 있다는 표시를 풀고, 수리를 마쳤으면 다음(중세마을 1)으로
            if (Inside && !Busy && Interior && Camera.main && (Camera.main.transform.position - Interior.position).sqrMagnitude > 40f * 40f)
            {
                Inside = false;
                Debug.Log("[Airship] 다른 방법으로 비행선에서 나옴 → " + (Done ? "다음 수리(중세마을 1)" : "비행선은 작업대에 그대로"));
                if (Done) StartCoroutine(GoNext());
            }
            bool can = CanEnter();
            if (beacon)
            {
                beacon.gameObject.SetActive(can);
                if (can)
                {
                    beacon.position = (portalPoint ? portalPoint.position : transform.position) + Vector3.up * markerSize * 0.9f;
                    float pulse = 1f + Mathf.Sin(Time.time * 4f) * 0.12f;
                    beacon.localScale = Vector3.one * markerSize * pulse;
                    beacon.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);
                    if (beaconMat) beaconMat.SetColor("_BaseColor", markerColor * (0.85f + 0.15f * pulse));
                }
            }
            if (can && HandNear()) Enter();

            hudCheck -= Time.deltaTime;
            if (hudCheck <= 0f)
            {
                hudCheck = 1f;
                var hud = GoalHud.Instance;
                bool inner = InteriorRepair && Inside;   // 안에서는 내부 수리 목록이 목표창을 씀
                if (hud && hudList != null && !inner && !hud.CurrentText.Contains(hudList)) PushHud();
            }

#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f10Key.wasPressedThisFrame && !Done)
            {
                if (!InteriorRepair || !InteriorRepair.AutoPlaceNext()) Complete();
            }
#endif
        }

        bool CanEnter()
        {
            var tr = MiniatureTravel.Instance;
            return !Done && !Inside && !Busy && StartPoint && tr && !tr.Busy && !tr.InMiniature;
        }

        bool HandNear()
        {
            if (hands == null || hands.Length == 0 || hands[0] == null)
            {
                var hs = FindObjectsByType<ControllerHand>(FindObjectsSortMode.None);
                hands = new Transform[hs.Length];
                for (int i = 0; i < hs.Length; i++) hands[i] = hs[i].transform;
            }
            var c = beacon ? beacon.position : portalPoint.position;
            foreach (var h in hands) if (h && (h.position - c).sqrMagnitude < touchRadius * touchRadius) return true;
            return false;
        }

        // ------------------------------------------------------------------
        public void Enter()
        {
            if (!CanEnter()) return;
            var tr = MiniatureTravel.Instance;
            if (tr.requireTool && !ToolInventory.HasScrewdriver)
            {
                if (Time.time > hintCooldown)
                {
                    hintCooldown = Time.time + 4f;
                    ToolInventory.Request();
                    GuideMessage.Show("공구세트가 없어 미니어처에 들어갈 수 없어요\n작업대의 공구세트를 눌러 드라이버를 집으세요", 4f);
                }
                return;
            }
            StartCoroutine(Move(true));
        }

        public void Exit()
        {
            if (!Inside || Busy) return;
            StartCoroutine(Move(false));
        }

        IEnumerator Move(bool enter)
        {
            var tr = MiniatureTravel.Instance;
            if (!tr) yield break;
            Busy = true;
            ShopSfx.Play(enter ? ShopSfx.Shrink : ShopSfx.Success, 0.8f);
            if (enter) XRFeedback.PulseBoth(0.6f, 0.3f);
            tr.LockLocomotion(true);
            ToolBag.Instance?.Close();
            yield return tr.FadeTo(0f, 1f, tr.fadeOutTime);
            var to = enter ? StartPoint : tr.workshopStandPoint;
            tr.PlacePlayer(to.position, to.eulerAngles.y);
            HeadBlocker.Teleported();
            Inside = enter;
            yield return new WaitForSeconds(tr.blackHoldTime);
            yield return tr.FadeTo(1f, 0f, tr.fadeInTime);
            tr.LockLocomotion(false);
            Busy = false;
            if (enter)
            {
                GuideMessage.Show(arrivalText, 5f, true);
                RefreshHud();
            }
            else if (Done) StartCoroutine(GoNext());
        }

        // ------------------------------------------------------------------
        /// 수리 완료 (미션이 부름). 30초 뒤 자동 귀환, 재입장 불가
        public void Complete()
        {
            if (Done) return;
            Done = true;
            ShopSfx.Play(ShopSfx.Success, 0.9f);
            XRFeedback.PulseBoth(0.9f, 0.25f);
            GuideMessage.Show(doneText, 4f, true);
            RefreshHud();
            onCompleted?.Invoke();
            if (InteriorRepair)   // 수리 다 끝남 → 작업대 모형 프로펠러도 돎 (톱니 때 이미 돌기 시작)
                foreach (var sp in model.GetComponentsInChildren<AirshipSpinner>(true)) if (!sp.running) sp.Run();
            if (Inside) { if (autoRet == null) autoRet = StartCoroutine(AutoReturn()); }
            else if (!Busy) StartCoroutine(GoNext());
        }

        IEnumerator AutoReturn()
        {
            // 완료 문구와 함께 바로 "30초 뒤" 안내 (중간 숫자 26초 같은 것 안 보이게), 마지막 5초만 카운트다운
            float end = Time.time + autoReturnDelay;
            yield return null;   // Complete 의 "수리 완료!" 문구 대신 바로 이 안내 (30초)
            if (Inside) GuideMessage.Show(string.Format(waitText, Mathf.RoundToInt(autoReturnDelay)), 6f, true);
            while (Time.time < end)
            {
                if (!Inside) { autoRet = null; yield break; }   // 이미 나감
                float left = end - Time.time;
                if (left <= 5.05f)
                {
                    GuideMessage.Show(string.Format(countText, Mathf.Max(1, Mathf.RoundToInt(left))), 1.1f);
                    yield return new WaitForSeconds(Mathf.Min(1f, left));
                    continue;
                }
                yield return null;
            }
            while (Busy) yield return null;
            if (Inside) Exit();
            autoRet = null;
        }

        /// 가게에 돌아온 뒤: 비행선을 치우고 작업대에 중세마을 1
        IEnumerator GoNext()
        {
            yield return new WaitForSeconds(Mathf.Max(1.5f, showSpinSeconds));
            if (model)
            {
                Vector3 s0 = model.localScale;
                for (float k = 0f; k < 0.6f; k += Time.deltaTime)
                {
                    model.localScale = s0 * (1f - Mathf.SmoothStep(0f, 1f, k / 0.6f));
                    yield return null;
                }
            }
            CathedralRepairBoot.ShowVillage(carrier);
            Destroy(gameObject);
        }

        /// 시험용(F9): 바로 완료 처리하고 안에 있으면 바로 나감
        public void SkipNow()
        {
            if (!Done) Complete();
            if (Inside && !Busy) Exit();
        }

        // ------------------------------------------------------------------
        void RefreshHud()
        {
            hudList = Done ? $"<color=#8BE08B>■ {taskTitle}</color>" : "□ " + taskTitle;
            hudGoal = Done ? doneText : goalText;
            PushHud();
        }

        void PushHud()
        {
            var hud = GoalHud.Instance;
            if (!hud || (InteriorRepair && Inside)) return;
            hud.Show(true);
            hud.Set(hudGoal, hudList);
        }

        void MakeBeacon()
        {
            if (!portalPoint) return;
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            g.name = "B 비행선 진입 표시";
            Destroy(g.GetComponent<Collider>());
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            beaconMat = new Material(sh ? sh : Shader.Find("Unlit/Color"));
            beaconMat.SetColor("_BaseColor", markerColor);
            beaconMat.color = markerColor;
            g.GetComponent<Renderer>().sharedMaterial = beaconMat;
            g.transform.SetParent(transform, false);
            beacon = g.transform;
            beacon.localScale = Vector3.one * markerSize;
            var col = g.AddComponent<SphereCollider>();
            col.radius = 1.6f;   // 레이로 맞추기 쉽게
            var si = g.AddComponent<XRSimpleInteractable>();
            si.selectEntered.AddListener(_ => Enter());
            si.activated.AddListener(_ => Enter());
        }
    }
}
