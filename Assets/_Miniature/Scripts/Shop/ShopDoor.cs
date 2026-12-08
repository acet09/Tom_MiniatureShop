using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 가게 손님 출입문 (1130). 경첩을 축으로 바깥쪽으로 열림.
    ///  · 손잡이(Door_Knob)를 선택/트리거하면 열기·닫기
    ///  · 빗장(DoorLock)이 잠겨 있으면 덜컹거리기만 하고 안 열림
    ///  · 시작할 때 문짝 부품(Door·Door_Glass·손잡이)과 attach(팻말·빗장)를 경첩 아래로 옮김 → 문과 함께 돎
    /// </summary>
    public class ShopDoor : MonoBehaviour
    {
        [Tooltip("문짝 부품 이름 (이 오브젝트의 자식)")] public string[] leafParts = { "Door", "Door_Glass", "Door_Knob", "Door_Knob_Out" };
        [Tooltip("문과 같이 움직일 것 (팻말·빗장)")] public Transform[] attach;
        [Tooltip("경첩 위치 (로컬 x). 문 폭 0.96 → 왼쪽 끝")] public float hingeX = -0.48f;
        [Tooltip("열리는 각도. + = 바깥쪽")] public float openAngle = 100f;
        public float openTime = 0.9f;
        public DoorLock doorLock;
        [Tooltip("이 팻말이 OPEN 이어야 문이 열림 (1130: 빗장 대신)")] public DoorSign sign;
        [HideInInspector] public HoverGlow[] knobGlows;
        public UnityEvent onOpened, onClosed;
        [Tooltip("잠긴 문고리를 돌렸을 때 (1204 스토리 v2)")] public UnityEvent onRattled = new UnityEvent();

        public bool IsOpen { get; private set; }
        public bool Busy { get; private set; }
        public bool Locked => (doorLock && doorLock.Locked) || (sign && !sign.isOpen);
        /// 잠겨 있을 때 손잡이를 당기면 보여 줄 안내 (흐름에서 바꿈)
        [HideInInspector] public string lockedMessage = "문이 잠겨 있어요\n팻말을 OPEN으로 바꾸세요";

        Transform hinge;
        float angle;

        void Awake()
        {
            hinge = transform.Find("Hinge");
            if (!hinge)
            {
                hinge = new GameObject("Hinge").transform;
                hinge.SetParent(transform, false);
                hinge.localPosition = new Vector3(hingeX, 0f, 0f);
            }
            foreach (var n in leafParts)
            {
                var p = transform.Find(n);
                if (p) p.SetParent(hinge, true);
            }
            if (attach != null) foreach (var a in attach) if (a) a.SetParent(hinge, true);
            foreach (var r in hinge.GetComponentsInChildren<Transform>(true)) r.gameObject.isStatic = false;

            // 안·밖 손잡이 둘 다 잡을 수 있음 (1130: 가게 밖에서 시작)
            var glows = new System.Collections.Generic.List<HoverGlow>();
            foreach (var kn in new[] { "Door_Knob_Out", "Door_Knob" })
            {
                var knob = hinge.Find(kn);
                if (!knob) continue;
                var col = knob.GetComponent<SphereCollider>();
                if (!col) col = knob.gameObject.AddComponent<SphereCollider>();
                col.radius = 1.6f; // 손잡이(지름 6cm)보다 넉넉하게
                var si = knob.GetComponent<XRSimpleInteractable>();
                if (!si) si = knob.gameObject.AddComponent<XRSimpleInteractable>();
                si.selectEntered.AddListener(a => Toggle(a.interactorObject.transform));
                si.activated.AddListener(a => Toggle(a.interactorObject.transform));
                var hg = knob.GetComponent<HoverGlow>();
                if (!hg) hg = knob.gameObject.AddComponent<HoverGlow>();
                glows.Add(hg);
            }
            knobGlows = glows.ToArray();
            if (closerVisual) BuildCloser();
        }

        // ---------------- 1207: 도어클로저 ----------------
        [Header("1207: 도어클로저 (열린 문을 천천히 자동으로 닫음)")]
        [Tooltip("열려 있고 문 근처에 아무도 없으면 자동으로 닫음")] public bool autoClose = true;
        [Tooltip("문 앞이 비고 나서 몇 초 뒤 닫기 시작")] public float closerDelay = 1.2f;
        [Tooltip("아직 아무도 문을 지나가지 않았을 때 기다리는 시간")] public float closerDelayIdle = 6f;
        [Tooltip("이 거리(m) 안에 사장님·손님이 있으면 닫지 않음")] public float closerClearRadius = 1.4f;
        [Tooltip("클로저가 닫는 데 걸리는 시간")] public float closerTime = 2.6f;
        public bool closerVisual = true;
        float clearFor, npcScan; bool crossed, wasInside; Vector3[] npcPos = new Vector3[0];
        System.Collections.Generic.List<Transform> npcs = new System.Collections.Generic.List<Transform>();
        Transform cBody, cArm1, cArm2, cShoe; float cLen;
        [Tooltip("1208b: 도어클로저를 가게 안쪽(로컬 +z, IsInside 쪽) 면에 닮. 끄면 예전처럼 바깥면")] public bool closerInside = true;
        // 1208b: 문짝 안쪽 면 z = +0.05, 인방(Lintel) 안쪽 면 z = +0.075 → 본체는 문짝 안쪽 면에, 팔·받침은 인방 앞(z > 0.075)·문 위끝(2.1m) 위에
        Vector3 cSpindle => new Vector3(0.15f, 2.115f, closerInside ? 0.13f : -0.085f);   // 경첩 기준 (문짝에 붙음)
        Vector3 cShoeAt => new Vector3(0.42f, 2.115f, closerInside ? 0.105f : -0.105f);    // 경첩 기준 (문틀에 고정)
        float cBodyZ => closerInside ? 0.08f : -0.035f;
        float cSide => closerInside ? 1f : -1f;   // 클로저가 달린 쪽 (로컬 z 부호)

        void Update()
        {
            if (!autoClose) return;
            var cam = Camera.main;
            bool inside = cam && IsInside(cam.transform.position);
            if (!IsOpen || Busy) { clearFor = 0f; if (!IsOpen) crossed = false; wasInside = inside; return; }
            if (inside != wasInside) crossed = true;
            wasInside = inside;
            npcScan -= Time.deltaTime;
            if (npcScan <= 0f)
            {
                npcScan = 0.5f; npcs.Clear();
                foreach (var n in FindObjectsByType<SimpleNPC>(FindObjectsSortMode.None)) if (n.isActiveAndEnabled) npcs.Add(n.transform);
            }
            bool near = cam && Near(cam.transform.position);
            foreach (var n in npcs) if (n && n.gameObject.activeInHierarchy && Near(n.position)) { near = true; crossed = true; }
            clearFor = near ? 0f : clearFor + Time.deltaTime;
            if (clearFor > (crossed ? closerDelay : closerDelayIdle)) { clearFor = 0f; Close(); }
        }

        bool Near(Vector3 p)
        {
            var d = p - transform.position; d.y = 0f;
            return d.magnitude < closerClearRadius;
        }

        Vector3 HingeOrigin => transform.TransformPoint(new Vector3(hingeX, 0f, 0f));

        void BuildCloser()
        {
            var body = MakeCloserMat(new Color(0.18f, 0.18f, 0.2f), 0.55f);
            var arm = MakeCloserMat(new Color(0.55f, 0.55f, 0.58f), 0.7f);
            var root = new GameObject("DoorCloser (도어클로저)").transform;
            root.SetParent(transform, false);
            // 본체: 문짝 위쪽 (1208b: 가게 안쪽 면) — 문과 함께 돎
            cBody = Box(hinge, "Body", new Vector3(0.24f, 2.04f, cBodyZ), new Vector3(0.30f, 0.07f, 0.06f), body);
            Box(cBody, "Cap_L", new Vector3(-0.52f, 0f, 0f), new Vector3(0.04f, 1.05f, 1.05f), arm, true);
            Box(cBody, "Cap_R", new Vector3(0.52f, 0f, 0f), new Vector3(0.04f, 1.05f, 1.05f), arm, true);
            var sp = Cyl(hinge, "Spindle", new Vector3(cSpindle.x, 2.09f, cSpindle.z), new Vector3(0.022f, 0.025f, 0.022f), arm);
            sp.SetParent(hinge, true);
            // 문틀(인방) 받침
            cShoe = Box(root, "Shoe", new Vector3(hingeX + cShoeAt.x, cShoeAt.y + 0.005f, cShoeAt.z - cSide * 0.02f), new Vector3(0.07f, 0.05f, 0.04f), body);   // 인방 쪽으로 붙임
            cArm1 = Box(root, "Arm_A", Vector3.zero, Vector3.one, arm);
            cArm2 = Box(root, "Arm_B", Vector3.zero, Vector3.one, arm);
            // 팔 길이: 열림 각도 전체에서 두 점 거리의 절반보다 조금 길게
            float m = 0f;
            for (float a = 0f; a <= Mathf.Abs(openAngle) + 0.1f; a += 5f) m = Mathf.Max(m, (SpindleLocal(Mathf.Sign(openAngle) * a) - ShoeLocal).magnitude);
            cLen = m * 0.5f + 0.02f;
            UpdateCloser();
        }

        Vector3 ShoeLocal => new Vector3(hingeX + cShoeAt.x, cShoeAt.y, cShoeAt.z);
        Vector3 SpindleLocal(float a) => new Vector3(hingeX, 0f, 0f) + Quaternion.Euler(0f, a, 0f) * cSpindle;

        void LateUpdate() { if (cArm1) UpdateCloser(); }

        void UpdateCloser()
        {
            var A = SpindleLocal(angle); var F = ShoeLocal;
            var d = F - A; d.y = 0f; float L = d.magnitude;
            var mid = (A + F) * 0.5f;
            float h = Mathf.Sqrt(Mathf.Max(0f, cLen * cLen - L * L * 0.25f));
            var perp = L > 1e-4f ? Vector3.Cross(Vector3.up, d / L) : Vector3.back;
            if (perp.z * cSide < 0f) perp = -perp;   // 팔꿈치는 클로저가 달린 쪽(벽 반대)으로 꺾임 — 1208b: 안쪽이면 +z
            var E = mid + perp * h; E.y = A.y;
            Link(cArm1, A, E); Link(cArm2, E, new Vector3(F.x, A.y, F.z));
        }

        void Link(Transform t, Vector3 a, Vector3 b)
        {
            var d = b - a; float len = Mathf.Max(0.001f, d.magnitude);
            t.localPosition = (a + b) * 0.5f;
            t.localRotation = Quaternion.LookRotation(d / len, Vector3.up);
            t.localScale = new Vector3(0.022f, 0.008f, len + 0.02f);
        }

        static Material MakeCloserMat(Color c, float smooth)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh); m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.8f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        static Transform Box(Transform parent, string name, Vector3 lp, Vector3 size, Material mat, bool scaled = false)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.name = name; var t = g.transform; t.SetParent(parent, false);
            t.localPosition = lp; t.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return t;
        }

        Transform Cyl(Transform parent, string name, Vector3 lp, Vector3 size, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(g.GetComponent<Collider>());
            g.name = name; var t = g.transform; t.SetParent(parent, false);
            t.localPosition = lp - new Vector3(hingeX, 0f, 0f) * 0f; t.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return t;
        }

        /// 손잡이를 깜박여 "다음에 할 것" 표시
        public void SetAttention(bool on)
        {
            if (knobGlows != null) foreach (var g in knobGlows) if (g) g.attention = on;
        }

        /// 플레이어(카메라)가 가게 안쪽에 있는지 (이 오브젝트 로컬 +z = 가게 안)
        public bool IsInside(Vector3 worldPos) => transform.InverseTransformPoint(worldPos).z > 0.15f;

        public void Toggle(Transform who = null)
        {
            if (Busy) return;
            if (IsOpen) StartCoroutine(Swing(false, who));
            else if (Locked) StartCoroutine(Rattle(who));
            else StartCoroutine(Swing(true, who));
        }

        public Coroutine Open() => !IsOpen && !Busy && !Locked ? StartCoroutine(Swing(true, null)) : null;
        public Coroutine Close() => IsOpen && !Busy ? StartCoroutine(Swing(false, null)) : null;

        IEnumerator Swing(bool open, Transform who)
        {
            Busy = true;
            // 1205: 실제 녹음 소리 — 여닫는 소리는 두 개 중 랜덤, 문 자리에서 들림. 열 때는 문 안쪽 종도 바로 딸랑
            var at = hinge ? hinge.position + Vector3.up * 1.2f : transform.position + Vector3.up * 1.2f;
            bool closer = !open && autoClose;   // 1207: 닫힐 때는 도어클로저처럼 천천히 → 끝에서 '딸깍'
            if (!closer) ShopSfx.PlayAt(open ? ShopSfx.DoorOpen : ShopSfx.DoorClose, at, doorVolume);
            if (open) StartCoroutine(BellSoon(at));
            XRFeedback.Pulse(who, 0.35f, 0.06f);
            float a0 = angle, a1 = open ? openAngle : 0f;
            float dur = closer ? closerTime : openTime;
            bool latched = false;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                // 열 때는 처음에 천천히 → 쭉, 닫을 때는 끝에서 탁
                // 1207 클로저: 일정하게 스르르 → 마지막 15%에서 살짝 감속했다가 래치가 '딸깍' 걸림
                float e = open ? 1f - Mathf.Pow(1f - k, 2.4f) : closer ? (k < 0.85f ? Mathf.SmoothStep(0f, 0.93f, k / 0.85f) : Mathf.Lerp(0.93f, 1f, Mathf.Pow((k - 0.85f) / 0.15f, 2f))) : k * k;
                SetAngle(Mathf.Lerp(a0, a1, e));
                if (closer && !latched && k > 0.9f) { latched = true; ShopSfx.PlayAt(ShopSfx.DoorClose, at, doorVolume * 0.85f); }
                yield return null;
            }
            if (closer && !latched) ShopSfx.PlayAt(ShopSfx.DoorClose, at, doorVolume * 0.85f);
            SetAngle(a1);
            IsOpen = open;
            if (!open) XRFeedback.Pulse(who, 0.5f, 0.08f);
            Busy = false;
            (open ? onOpened : onClosed)?.Invoke();
        }

        [Header("1205: 문 소리")]
        [Tooltip("문 여닫는 소리 크기")] public float doorVolume = 0.9f;
        [Tooltip("문 종소리 크기 · 문이 움직이기 시작하고 몇 초 뒤에 울릴지")] public float bellVolume = 0.85f, bellDelay = 0.15f;
        IEnumerator BellSoon(Vector3 at)
        {
            yield return new WaitForSeconds(bellDelay);
            ShopSfx.PlayAt(ShopSfx.DoorBell, at + Vector3.up * 0.8f, bellVolume);
        }

        IEnumerator Rattle(Transform who)
        {
            Busy = true;
            ShopSfx.Play(ShopSfx.Lock, 0.6f);
            XRFeedback.Pulse(who, 0.7f, 0.15f);
            if (!string.IsNullOrEmpty(lockedMessage)) GuideMessage.Show(lockedMessage, 2.5f);
            onRattled?.Invoke();
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                SetAngle(Mathf.Sin(t * 60f) * 1.2f * (1f - t / 0.35f));
                yield return null;
            }
            SetAngle(0f);
            Busy = false;
        }

        void SetAngle(float a)
        {
            angle = a;
            if (hinge) hinge.localRotation = Quaternion.Euler(0f, a, 0f);
        }
    }
}
