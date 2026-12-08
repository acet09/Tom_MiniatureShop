using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Miniature
{
    /// <summary>
    /// 1208d Phase 0: 단계형 수리 설정 (인스펙터에서 조절). 씬에 없으면 실행 중 자동 생성.
    ///  끄면(Enabled=false) 예전처럼 공구 끝을 대고 있으면 조여지는 ToolFasten 동작.
    /// </summary>
    public class RepairActions : MonoBehaviour
    {
        static RepairActions inst;
        public static RepairActions S
        {
            get
            {
                if (!inst) inst = FindAnyObjectByType<RepairActions>();
                if (!inst) inst = new GameObject("RepairActions (단계형 수리 설정)").AddComponent<RepairActions>();
                return inst;
            }
        }
        public static bool Enabled => S.useActions;

        [Tooltip("끄면 예전처럼 공구 끝만 대고 있으면 조여짐")] public bool useActions = true;

        [Header("공통 — 물리기")]
        [Tooltip("공구 끝이 표시 지점에서 이 거리(m) 안일 때 트리거로 물림")] public float engageReach = 0.09f;
        [Tooltip("진행이 이 시간(초) 동안 없으면 안내 강화 + 쉬운 모드")] public float stuckSeconds = 40f;
        [Tooltip("쉬운 모드에서 필요한 동작량 배율 (0.5 = 절반)")] public float easyFactor = 0.5f;
        [Tooltip("진행 틱(소리·진동) 간격 (진행도 0~1 기준)")] public float tickStep = 0.1f;
        [Tooltip("공구를 물리면 공구가 표시 지점에 고정되어 보임 (끄면 손에 든 그대로)")] public bool lockToolVisual = true;

        [Header("Phase 1 — S2 레버 (펜치로 펴기 → 망치로 박기)")]
        [Tooltip("처음 휜 각도 (도)")] public float leverBendAngle = 35f;
        [Tooltip("레버 아래에서 몇 % 지점이 꺾이는지")] [Range(0.2f, 0.8f)] public float leverBendAt = 0.45f;
        [Tooltip("손 이동 1cm 당 펴지는 각도 배율 (1 = 실제 각도)")] public float leverPullGain = 1.3f;
        [Tooltip("성공 구간 ± (도)")] public float leverOkZone = 5f;
        [Tooltip("장착 직후 레버가 튀어나온 높이 (m)")] public float leverProud = 0.02f;
        [Tooltip("다 박는 데 필요한 망치질 횟수")] public int leverHits = 3;

        [Header("디버그 (에디터 전용 키)")]
        [Tooltip("P = 공구 없이 물리기 on/off · [ ] = 동작 입력(당기기·돌리기) · H = 망치 한 번 · K = 지금 단계 자동 완료")]
        public bool debugKeys = true;
    }

    /// <summary>
    /// 1208d Phase 0: 단계형 수리의 공통 틀 — 물리기(Engage) → 실제 동작(Motion, 진행도 0~1) → 확인(Complete).
    ///  - 맞는 공구 끝을 표시 지점에 대고 트리거 = 물림. 트리거를 누르고 있는 동안 공구가 그 자리에 고정되어 보이고,
    ///    놓으면 풀림(진행도는 유지). 다른 공구로 바꾸면 일시정지.
    ///  - 진행 링 = 붙어 있는 ToolFasten 의 고리, 완료 = ToolFasten.Finish (소리·진동·반짝임·onDone 그대로)
    ///  - stuckSeconds 동안 진척이 없으면 안내를 다시 + 쉬운 모드
    ///  - AutoComplete() = 자동 시연용 (동작 연출 후 완료)
    /// </summary>
    public abstract class RepairAction : MonoBehaviour
    {
        public ToolFasten host;

        /// 지금 단계에 필요한 공구 (이름 일부)
        public abstract string[] Keys { get; }
        public abstract string Label { get; }
        /// 공구 끝을 대는 곳
        public abstract Vector3 Point { get; }
        /// 처음 물렸을 때 한 번만 보이는 안내
        protected abstract string HowTo { get; }
        /// 오래 막혔을 때 강화 안내
        protected virtual string StuckHint => HowTo;
        /// 지금 단계가 트리거로 물리는 단계인지 (망치 단계는 아님)
        public virtual bool NeedsEngage => true;

        public float Progress { get; protected set; }
        public bool Engaged { get; private set; }
        public bool Done { get; private set; }
        public bool Easy { get; private set; }
        protected XRGrabInteractable Tool { get; private set; }
        protected Transform Hand => Tool && Tool.isSelected && Tool.firstInteractorSelecting != null ? Tool.firstInteractorSelecting.transform : null;

        /// 자동 시연이 트리거를 누른 것처럼
        public bool DemoTrigger;
        protected bool debugHold;

        float lastProgress, lastProgressTime, lastWrong;
        bool howToShown;
        int lastTickIndex;

        protected virtual void Start() { lastProgressTime = Time.time; }

        // ------------------------------------------------------------------ 트리거 상태 (공구별)
        static readonly Dictionary<XRGrabInteractable, bool> trig = new Dictionary<XRGrabInteractable, bool>();
        static void Hook(XRGrabInteractable g)
        {
            if (!g || trig.ContainsKey(g)) return;
            trig[g] = false;
            g.activated.AddListener(_ => trig[g] = true);
            g.deactivated.AddListener(_ => trig[g] = false);
            g.selectExited.AddListener(_ => trig[g] = false);
        }
        protected bool TriggerHeld(XRGrabInteractable g) => DemoTrigger || (g && trig.TryGetValue(g, out var on) && on);

        protected XRGrabInteractable HeldTool()
        {
            var bag = ToolBag.Instance; if (!bag) return null;
            foreach (var g in bag.AllTools())
            {
                Hook(g);
                if (g && g.isSelected && ToolBag.NameMatch(g.name, Keys)) return g;
            }
            return null;
        }

        /// 공구 끝(공구 렌더러 중 표시 지점에 가장 가까운 점)까지 거리
        protected static float TipDistance(XRGrabInteractable g, Vector3 p)
        {
            float best = float.MaxValue;
            foreach (var r in g.GetComponentsInChildren<Renderer>())
                if (r.enabled && !(r is ParticleSystemRenderer)) best = Mathf.Min(best, r.bounds.SqrDistance(p));
            return Mathf.Sqrt(best);
        }

        // ------------------------------------------------------------------ 하위 단계가 구현
        protected virtual void OnEngage() { }
        protected virtual void OnRelease() { }
        /// 물린 동안 매 프레임 (Hand 위치·회전으로 진행도 계산)
        protected abstract void Motion(float dt);
        /// 물리기 없이 도는 단계(망치)는 여기서
        protected virtual void Idle(float dt) { }
        /// 디버그 키 [ ] 입력 (한 번 누를 때 ±1)
        protected virtual void DebugNudge(float amount) { }
        /// 디버그 키 H
        protected virtual void DebugHit() { }
        /// 자동 시연: 동작 연출 후 완료
        public abstract IEnumerator AutoComplete();
        /// 고정된 공구가 향할 방향(공구 끝 쪽) · 공구 축 회전(도)
        protected virtual Vector3 ToolDir => Hand ? (Point - Hand.position).normalized : -host.transform.forward;
        protected virtual float ToolRoll => 0f;

        // ------------------------------------------------------------------ 공통 흐름
        protected virtual void Update()
        {
            if (Done || !host || !RepairActions.Enabled) return;
            var S = RepairActions.S;
            DebugInput(S);

            var held = HeldTool();
            if (!NeedsEngage)
            {
                if (Engaged) Release();
                Idle(Time.deltaTime);
            }
            else if (Engaged)
            {
                bool keep = debugHold || (held && held == Tool && TriggerHeld(held));
                if (!keep) Release();
                else Motion(Time.deltaTime);
            }
            else
            {
                bool near = held && TipDistance(held, Point) < S.engageReach;
                if (debugHold) Engage(null);
                else if (near && TriggerHeld(held)) Engage(held);
                else if (near && !howToShown) { howToShown = true; HintToast.Show(HowTo, 3.5f); }
                else if (!held && !debugHold) WrongToolHint();
            }

            // 진척 감시 → 오래 막히면 안내 + 쉬운 모드
            if (Progress > lastProgress + 0.01f) { lastProgress = Progress; lastProgressTime = Time.time; }
            if (!Easy && Time.time - lastProgressTime > S.stuckSeconds)
            {
                Easy = true; lastProgressTime = Time.time;
                HintToast.Show(StuckHint, 4.5f);
            }
            Ticks(S);
            if (Engaged) PlaceProxy();
        }

        void WrongToolHint()
        {
            var bag = ToolBag.Instance; if (!bag || Time.time - lastWrong < 3f) return;
            foreach (var g in bag.AllTools())
                if (g && g.isSelected && TipDistance(g, Point) < RepairActions.S.engageReach)
                { lastWrong = Time.time; ToolGate.Hint(Label); return; }
        }

        void Ticks(RepairActions S)
        {
            int i = Mathf.FloorToInt(Progress / Mathf.Max(0.02f, S.tickStep));
            if (i > lastTickIndex) { ShopSfx.PlayAt(ShopSfx.Tick, Point, 0.6f); Pulse(0.25f, 0.04f); }
            lastTickIndex = i;
        }

        protected void Pulse(float a, float d)
        {
            if (Tool && Tool.firstInteractorSelecting != null) XRFeedback.Pulse(Tool.firstInteractorSelecting, a, d);
            else XRFeedback.PulseBoth(a, d);
        }
        /// 미끄러짐(너무 빠름·반대 방향) 약한 틱
        protected void Slip()
        {
            ShopSfx.PlayAt(ShopSfx.Tick, Point, 0.3f);
            Pulse(0.08f, 0.02f);
        }

        void Engage(XRGrabInteractable g)
        {
            Engaged = true; Tool = g;
            ShopSfx.PlayAt(ShopSfx.Click, Point, 0.6f);
            Pulse(0.35f, 0.05f);
            if (g && RepairActions.S.lockToolVisual) MakeProxy(g);
            OnEngage();
        }

        void Release()
        {
            if (!Engaged) return;
            Engaged = false;
            DropProxy();
            OnRelease();
            Tool = null;
        }

        /// 이 단계를 끝냄 → ToolFasten 완료(소리·진동·반짝임·onDone)
        protected void Complete()
        {
            if (Done) return;
            Release();
            Done = true; Progress = 1f;
            if (host) host.Finish();
        }

        protected virtual void OnDestroy() { DropProxy(); }

        // ------------------------------------------------------------------ 물린 공구를 그 자리에 고정해 보이기 (진짜 공구는 숨김)
        Transform proxy;
        readonly List<Renderer> hidden = new List<Renderer>();
        Vector3 tipLocal;

        void MakeProxy(XRGrabInteractable g)
        {
            DropProxy();
            var t = g.transform;
            proxy = new GameObject("ToolProxy (물린 공구)").transform;
            proxy.SetPositionAndRotation(t.position, t.rotation);
            proxy.localScale = t.lossyScale;
            var b = new Bounds(); bool any = false;
            foreach (var mf in g.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (!r || !r.enabled || !mf.sharedMesh) continue;
                var c = new GameObject(mf.name).transform;
                c.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                c.localScale = mf.transform.lossyScale;
                c.SetParent(proxy, true);
                c.gameObject.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var cr = c.gameObject.AddComponent<MeshRenderer>(); cr.sharedMaterials = r.sharedMaterials;
                r.enabled = false; hidden.Add(r);
                // 공구 로컬 범위 (끝 계산용)
                var mb = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    var lp = t.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(lp, Vector3.zero); any = true; } else b.Encapsulate(lp);
                }
            }
            // 공구 끝 = 가장 긴 축에서 손잡이(attach)와 먼 쪽 끝
            int ax = b.size.x > b.size.y ? (b.size.x > b.size.z ? 0 : 2) : (b.size.y > b.size.z ? 1 : 2);
            var grip = g.attachTransform ? t.InverseTransformPoint(g.attachTransform.position) : Vector3.zero;
            var dir = Vector3.zero; dir[ax] = grip[ax] < b.center[ax] ? 1f : -1f;
            tipLocal = b.center + Vector3.Scale(dir, b.extents);
            tipAxisLocal = dir;
            PlaceProxy();
        }
        Vector3 tipAxisLocal = Vector3.forward;

        void PlaceProxy()
        {
            if (!proxy) return;
            var R0 = Tool ? Tool.transform.rotation : proxy.rotation;
            var want = ToolDir; if (want.sqrMagnitude < 1e-6f) want = -host.transform.forward;
            var R = Quaternion.FromToRotation(R0 * tipAxisLocal, want) * R0;
            R = Quaternion.AngleAxis(ToolRoll, want) * R;
            proxy.rotation = R;
            proxy.position = Point - (proxy.TransformPoint(tipLocal) - proxy.position);
        }

        void DropProxy()
        {
            foreach (var r in hidden) if (r) r.enabled = true;
            hidden.Clear();
            if (proxy) Destroy(proxy.gameObject);
            proxy = null;
        }

        // ------------------------------------------------------------------ 에디터 디버그 키
        void DebugInput(RepairActions S)
        {
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
            if (!S.debugKeys) return;
            var kb = Keyboard.current; if (kb == null) return;
            // 지금 화면에서 가장 가까운(눈 기준) 미완료 단계만 반응
            if (Current != this) return;
            if (kb.pKey.wasPressedThisFrame && NeedsEngage) { debugHold = !debugHold; Debug.Log("[RepairAction] 디버그 물리기 " + (debugHold ? "on" : "off") + " — " + name); }
            if (kb.leftBracketKey.isPressed) DebugNudge(-Time.deltaTime * 4f);
            if (kb.rightBracketKey.isPressed) DebugNudge(Time.deltaTime * 4f);
            if (kb.hKey.wasPressedThisFrame) DebugHit();
            if (kb.kKey.wasPressedThisFrame) StartCoroutine(AutoComplete());
#endif
        }

        public static readonly List<RepairAction> All = new List<RepairAction>();
        protected virtual void OnEnable() { All.Add(this); }
        protected virtual void OnDisable() { All.Remove(this); }
        /// 눈에서 가장 가까운 미완료 단계
        public static RepairAction Current
        {
            get
            {
                var cam = Camera.main; RepairAction best = null; float bd = float.MaxValue;
                foreach (var a in All)
                {
                    if (!a || a.Done) continue;
                    float d = cam ? (a.Point - cam.transform.position).sqrMagnitude : 0f;
                    if (d < bd) { bd = d; best = a; }
                }
                return best;
            }
        }
    }
}
