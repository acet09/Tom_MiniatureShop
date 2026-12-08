using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 공구 가방 (왼손 Y 버튼). 열면 눈앞 허리 높이에 가방이 펼쳐지고 공구를 꺼낼 수 있다.
    /// 공구를 놓으면 가방 자리로 돌아가고, 가방을 닫으면 손에 든 것 외에는 사라진다.
    /// </summary>
    public class ToolBag : MonoBehaviour
    {
        public static ToolBag Instance { get; private set; }
        /// 1204 오프닝: 작업대의 공구 가방을 챙기기 전에는 Y 로 열리지 않음
        public static bool Unlocked = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Unlocked = true; EverOpened = false; }
        /// 1208c: 가방을 한 번이라도 열어 봤는지 (안내에 "(왼손 Y)"를 붙일지 정함)
        public static bool EverOpened;

        public Transform bagVisual;
        public Transform[] slots;
        public XRGrabInteractable[] tools;
        public float autoCloseDistance = 3f;

        [Header("1204k: 두루마리 공구 가방 (눈앞에서 촤르륵 펼쳐짐)")]
        [Tooltip("켜면 상자 대신 가죽 공구 롤이 왼쪽에서 오른쪽으로 펼쳐짐")] public bool rollStyle = true;
        [Tooltip("펼친 가죽 폭 / 깊이 (m)")] public float rollWidth = 0.6f, rollDepth = 0.24f;
        [Tooltip("눈에서 앞으로 / 아래로 거리 (m)")] public float forward = 0.45f, down = 0.38f;
        [Tooltip("사용자 쪽으로 기울이기 (도)")] public float tilt = 35f;
        public float unrollTime = 0.55f;
        [Tooltip("작업대 공구 롤 복사본 회전 (도) — 공구 칸이 좌→우로 늘어서게")] public float benchRollYaw = 180f;

        [Header("1204n: 가방 펼친 동안 시점·이동 고정")]
        [Tooltip("펼쳐진 동안 머리를 돌려도 화면(카메라) 고정")] public bool lockView = true;
        [Tooltip("펼쳐진 동안 이동·회전(스틱/텔레포트) 막기")] public bool lockMove = true;
        readonly System.Collections.Generic.List<Behaviour> frozen = new System.Collections.Generic.List<Behaviour>();
        GameObject clickArea;

        [Header("1204o: 펼칠 때 내용물이 잘 보이게 시점 맞추기")]
        [Tooltip("펼치면 카메라가 가방 쪽으로 내려다봄 (Lock View 켜져 있을 때)")] public bool aimViewAtBag = true;
        [Tooltip("눈에서 가방까지 앞 / 아래 거리 (m)")] public float viewDist = 0.5f, viewDrop = 0.32f;
        [Tooltip("가방을 눈 쪽으로 세우는 정도 (1 = 정면으로 마주봄)")] public float viewTiltFactor = 0.85f;
        Coroutine aimCo;
        [Tooltip("1204t: 시선 정면에서 가방을 조금 아래로 (m)")] public float bagBelowCenter = 0.05f;

        [Header("1204o: 가방 속 연장도 집어 볼 수 있게")]
        [Tooltip("1205h: 가방에 남길 작업대 연장 (나머지는 안 씀 → 가방에서 뺌). 망치·핀셋은 따로 늘 들어 있음")] public string[] keepBenchTools = { "드라이버 (초록)", "스패너", "펜치" };
        [Tooltip("1205i: 망치 크기 배율")] public float hammerSize2 = 0.45f;
        [Tooltip("1205i: 망치 머리 길이만 더 줄임 (머리 방향 축)")] public float hammerHeadLength = 0.72f;
        [Tooltip("1205i: 망치 머리가 앞(손등 바깥)으로 향하게 — 반대로 나오면 체크")] public bool hammerFaceFlip = false;
        [Tooltip("1205i: 가방 가죽을 남은 공구 수에 맞는 주머니로 새로 만듦")] public bool fitPockets = true;
        float pocketY;
        [Tooltip("1207: 공구 5개를 위쪽 주머니 한 줄에 가로로 나란히 (아래 칸 없음)")] public bool oneRow5 = true;
        [Tooltip("1207: 한 줄 배치에서 망치·핀셋 방향이 거꾸로면 체크")] public bool rowFlip = false;
        [Tooltip("1207: 한 줄 배치에서 망치·핀셋 윗끝을 주머니 끝에서 얼마나(m) 아래로 내릴지")] public float rowTuck = 0.06f;
        float LowerPocket => oneRow5 ? 0f : lowerPocket;
        readonly System.Collections.Generic.List<Vector3> rowSlotW = new System.Collections.Generic.List<Vector3>();   // 망치·핀셋 자리 (월드, 주머니 끝)
        Vector3 rowDirW;   // 주머니 → 공구 끝 방향 (월드)
        [Tooltip("1205h: 가방 아래쪽(망치·핀셋 칸)을 이만큼(m) 세로로 늘림")] public float lowerPocket = 0.1f;
        [Tooltip("작업대 롤 Roll_Tools 메쉬에서 공구별 중심 x (메쉬 로컬)")]
        public float[] benchToolCenters = { 0.202f, 0.153f, 0.103f, 0.052f, 0f, -0.049f, -0.10f, -0.154f };
        [Tooltip("이 x 보다 바깥은 끈·버클이라 공구에서 제외")] public float benchToolMaxX = 0.235f;
        [Tooltip("1205: 공구 이름 (benchToolCenters 순서)")] public string[] benchToolNames = { "드라이버 (초록)", "줄", "송곳", "커터칼", "스패너", "펜치", "니퍼", "드라이버 (파랑)" };

        // ---------- 1205: 수리에 필요한 공구 확인 (ToolGate 가 씀) ----------
        public System.Collections.Generic.IEnumerable<XRGrabInteractable> AllTools()
        {
            if (tools != null) foreach (var g in tools) if (g) yield return g;
            foreach (var h in loose) if (h.t) { var g = h.t.GetComponent<XRGrabInteractable>(); if (g) yield return g; }
        }
        public static bool NameMatch(string n, string[] keys) { foreach (var k in keys) if (!string.IsNullOrEmpty(k) && n.Contains(k)) return true; return false; }
        /// 이 이름(일부)의 공구를 지금 손에 들고 있는지
        public static bool Holding(params string[] keys)
        {
            var b = Instance; if (!b) return false;
            foreach (var g in b.AllTools()) if (g.isSelected && NameMatch(g.name, keys)) return true;
            return false;
        }
        /// 이 이름(일부)의 공구 (자동 시연이 손에 쥐어 줄 때)
        public XRGrabInteractable FindTool(params string[] keys)
        {
            foreach (var g in AllTools()) if (NameMatch(g.name, keys)) return g;
            return null;
        }
        [Header("1204q: 공구 선택 = 손에 장착")]
        [Tooltip("집으면 손으로 날아와 쥐어지고, 버튼을 놓아도 계속 들고 있음 (다시 누르면 내려놓음)")] public bool equipToHand = true;
        readonly System.Collections.Generic.Dictionary<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor, UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor.InputTriggerType> prevTrigger
            = new System.Collections.Generic.Dictionary<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor, UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor.InputTriggerType>();
        class LooseHome { public Transform t, parent; public Vector3 lp, ls; public Quaternion lr; }
        readonly System.Collections.Generic.List<LooseHome> loose = new System.Collections.Generic.List<LooseHome>();

        Transform rollRoot, sheet, rolled;
        Material leather, leatherDark, stitch;
        float unroll;                // 0 = 말림, 1 = 다 펼침
        bool cloneMode;              // 작업대 공구 롤(가죽 + 꽂혀 있던 공구들)을 그대로 복사해 펼침
        Coroutine anim;

        public bool IsOpen { get; private set; }

        void Awake()
        {
            Instance = this;
            for (int i = 0; i < tools.Length; i++)
            {
                int k = i;
                var g = tools[i];
                if (!g) continue;
                g.selectExited.AddListener(_ => { if (isActiveAndEnabled) StartCoroutine(Return(k)); });
                bool hammer = g.name.Contains("망치") || g.name.Contains("Hammer");
                if (hammer && hammerSize2 > 0f)   // 1205h/i: 망치가 너무 커서 줄임 + 머리(가로 축)는 더 짧게
                {
                    int hx = HeadAxis(g.transform);
                    var sc = Vector3.one * hammerSize2; sc[hx] *= hammerHeadLength;
                    g.transform.localScale = Vector3.Scale(g.transform.localScale, sc);
                    var old = g.transform.Find("Grip (장착 위치)"); if (old && g.attachTransform == old) g.attachTransform = null;
                    if (old) Destroy(old.gameObject);
                    g.attachTransform = MakeHammerGrip(g.transform, hx);
                }
                g.selectEntered.AddListener(_ => StowOthers(g));
                SetupEquip(g, hammer);
            }
            if (rollStyle) BuildRoll();
            SetOpen(false, true);
        }

        // ---------------- 1204k: 두루마리 모양 만들기 ----------------
        void BuildRoll()
        {
            if (bagVisual) bagVisual.gameObject.SetActive(false);
            leather = MakeMat(new Color(0.45f, 0.27f, 0.15f), 0.35f);
            leatherDark = MakeMat(new Color(0.3f, 0.17f, 0.09f), 0.3f);
            stitch = MakeMat(new Color(0.85f, 0.72f, 0.45f), 0.2f);
            // 작업대에 있던 공구 롤과 같은 가죽 재질이 있으면 그걸 씀
            var pack = FindAnyObjectByType<ToolRollPack>(FindObjectsInactive.Include);
            if (pack && pack.rolledVisual) { var r = pack.rolledVisual.GetComponentInChildren<Renderer>(true); if (r && r.sharedMaterial) leather = r.sharedMaterial; }

            rollRoot = new GameObject("ToolRoll (두루마리)").transform;
            rollRoot.SetParent(transform, false);
            // 1204m: 작업대에서 챙긴 그 공구 롤을 그대로 (가죽 + 꽂혀 있던 연장들)
            if (pack && pack.openRoll && BuildFromBench(pack.openRoll))
            {
                rollRoot.localRotation = Quaternion.Euler(-tilt, 0f, 0f);
                rollRoot.gameObject.SetActive(false);
                return;
            }
            rollRoot.localRotation = Quaternion.Euler(-tilt, 0f, 0f);
            // 펼쳐지는 가죽 판 (왼쪽 끝 기준으로 늘어남)
            sheet = new GameObject("Sheet").transform; sheet.SetParent(rollRoot, false);
            sheet.localPosition = new Vector3(-rollWidth * 0.5f, 0f, 0f);
            Part(sheet, PrimitiveType.Cube, new Vector3(0.5f, 0f, 0f), new Vector3(1f, 0.008f, rollDepth), leather);
            // 주머니 줄(어두운 띠)과 바느질 선
            int n = Mathf.Max(2, slots.Length);
            for (int i = 0; i < n + 1; i++)
            {
                float u = (i + 0.5f) / (n + 1f);
                Part(sheet, PrimitiveType.Cube, new Vector3(u, 0.006f, -rollDepth * 0.22f), new Vector3(0.9f / (n + 1f), 0.006f, rollDepth * 0.42f), leatherDark);
            }
            foreach (float z in new[] { -rollDepth * 0.46f, rollDepth * 0.46f })
                Part(sheet, PrimitiveType.Cube, new Vector3(0.5f, 0.005f, z), new Vector3(0.98f, 0.004f, 0.004f), stitch);
            // 끈 (왼쪽 끝에 매달린 가죽끈)
            Part(sheet, PrimitiveType.Cube, new Vector3(0.0f, 0.004f, 0f), new Vector3(0.012f, 0.004f, rollDepth * 1.25f), leatherDark);
            // 말려 있는 부분 (펼쳐질수록 오른쪽으로 굴러가며 가늘어짐)
            rolled = new GameObject("Rolled").transform; rolled.SetParent(rollRoot, false);
            var cyl = Part(rolled, PrimitiveType.Cylinder, Vector3.zero, new Vector3(1f, rollDepth * 0.5f, 1f), leather);
            cyl.localRotation = Quaternion.Euler(90f, 0f, 0f);
            // 공구 자리: 가죽 위에 고르게
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i]) continue;
                var lr = slots[i].localRotation;
                slots[i].SetParent(rollRoot, false);
                float u = (i + 1f) / (slots.Length + 1f);
                slots[i].localPosition = new Vector3(-rollWidth * 0.5f + rollWidth * u, 0.03f, 0.02f);
                slots[i].localRotation = lr;
            }
            rollRoot.gameObject.SetActive(false);
        }

        /// 작업대 공구 롤(펼친 모양)을 복사: 길이 방향(z) → 좌우(x). 상호작용·스크립트는 떼고 모양만
        bool BuildFromBench(Transform src)
        {
            sheet = new GameObject("Sheet").transform; sheet.SetParent(rollRoot, false);
            var clone = Instantiate(src.gameObject, sheet);
            clone.name = "공구 롤 (작업대 복사)";
            clone.SetActive(true);
            foreach (var c in clone.GetComponentsInChildren<Component>(true))
                if (!(c is Transform) && !(c is MeshFilter) && !(c is MeshRenderer)) Destroy(c);
            foreach (var t in clone.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
            var ct = clone.transform;
            ct.localRotation = Quaternion.Euler(0f, benchRollYaw, 0f);
            ct.localScale = src.lossyScale;
            ct.localPosition = Vector3.zero;
            if (!LocalBounds(sheet, clone, out var b)) { Destroy(sheet.gameObject); sheet = null; return false; }
            float pocket = Mathf.Max(0f, LowerPocket);
            ct.localPosition = new Vector3(-b.min.x, -b.min.y, -b.center.z + pocket * 0.5f);   // 1205h: 아래쪽에 망치·핀셋 칸을 붙이려고 위로 비켜 둠
            MakeLooseTools(ct);
            rollWidth = b.size.x; rollDepth = b.size.z + pocket;
            // 1205i: 남은 연장 수에 맞춘 가죽 → 아래 칸·망치 자리도 그 가죽 폭에 맞춤
            float x0 = 0f, x1 = rollWidth;
            var baseT = fitPockets ? FitPockets(ct) : null;
            if (baseT)
            {
                var rb = baseT.GetComponent<Renderer>().bounds; bool f0 = true;
                for (int i = 0; i < 8; i++)
                {
                    var c = rb.center + Vector3.Scale(rb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    float x = sheet.InverseTransformPoint(c).x;
                    if (f0) { x0 = x1 = x; f0 = false; } else { x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); }
                }
            }
            padX0 = x0; padX1 = x1;
            if (pocket > 0f)
            {
                // 가죽 아래 칸 (망치·핀셋이 눕는 넓은 주머니) + 바느질 + 고정 끈
                float zc = -rollDepth * 0.5f + pocket * 0.5f;
                float py = pocketY = fitPockets ? 0.012f : b.size.y;   // 1205i: 덮개 없는 새 가죽이면 바닥 높이에 붙임   // 앞 덮개 끝 높이에 맞춰 이어 붙임 (덮개에 가려지지 않게)
                var dark = MakeMat(new Color(0.3f, 0.17f, 0.09f), 0.3f);
                var thread = MakeMat(new Color(0.85f, 0.72f, 0.45f), 0.2f);
                float cx = (x0 + x1) * 0.5f, w = x1 - x0;
                Part(sheet, PrimitiveType.Cube, new Vector3(cx, py - 0.003f, zc), new Vector3(w, 0.006f, pocket), MakeMat(new Color(0.42f, 0.25f, 0.14f), 0.3f));
                Part(sheet, PrimitiveType.Cube, new Vector3(cx, py + 0.0005f, zc - pocket * 0.18f), new Vector3(w * 0.97f, 0.003f, pocket * 0.45f), dark);
                foreach (float z in new[] { zc - pocket * 0.45f, zc + pocket * 0.45f })
                    Part(sheet, PrimitiveType.Cube, new Vector3(cx, py + 0.0015f, z), new Vector3(w * 0.96f, 0.002f, 0.003f), thread);
            }
            sheet.localPosition = new Vector3(-rollWidth * 0.5f, 0f, 0f);
            // (아틀라스 재질은 원통에 줄무늬로 나와서 말린 부분은 단색 가죽 재질 유지)
            leather = MakeMat(new Color(0.36f, 0.2f, 0.12f), 0.3f);
            // 말린 부분
            rolled = new GameObject("Rolled").transform; rolled.SetParent(rollRoot, false);
            var cyl = Part(rolled, PrimitiveType.Cylinder, Vector3.zero, new Vector3(1f, rollDepth * 0.5f, 1f), leather);
            cyl.localRotation = Quaternion.Euler(90f, 0f, 0f);
            // 수리에 쓰는 공구(망치·핀셋)는 가죽 앞쪽 가장자리 위에
            float top = b.size.y + 0.015f;
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i]) continue;
                var r = slots[i].localRotation;
                slots[i].SetParent(rollRoot, false);
                float u = (i + 1f) / (slots.Length + 1f);
                slots[i].localRotation = r;
                var spot = new Vector3(-rollWidth * 0.5f + padX0 + (padX1 - padX0) * (0.1f + 0.8f * u), LowerPocket > 0f ? pocketY + 0.003f : 0.004f, LowerPocket > 0f ? -rollDepth * 0.5f + LowerPocket * 0.5f : -rollDepth * 0.36f);
                slots[i].localPosition = spot;
                // 1204o: 망치·핀셋을 가죽 위에 눕혀 놓기 (가장 긴 축 = 좌우, 가장 얇은 축 = 위)
                if (i < tools.Length && tools[i] && LocalBounds(tools[i].transform, tools[i].gameObject, out var tb))
                {
                    float sc = rollRoot.lossyScale.x > 1e-5f ? tools[i].transform.lossyScale.x / rollRoot.lossyScale.x : 1f;
                    var sz = tb.size * sc; tb.center *= sc;
                    Vector3 L = sz.x >= sz.y && sz.x >= sz.z ? Vector3.right : (sz.y >= sz.z ? Vector3.up : Vector3.forward);
                    Vector3 T = sz.x <= sz.y && sz.x <= sz.z ? Vector3.right : (sz.y <= sz.z ? Vector3.up : Vector3.forward);
                    if (L == T) T = L == Vector3.up ? Vector3.forward : Vector3.up;
                    var rot = Quaternion.LookRotation(Vector3.forward, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(L, T), T));
                    slots[i].localRotation = rot;
                    float half = Mathf.Min(sz.x, Mathf.Min(sz.y, sz.z)) * 0.5f;
                    slots[i].localPosition = spot + Vector3.up * half - rot * tb.center;
                    // 1207: 한 줄 배치 → 위쪽 주머니 줄에 세워서 (다른 연장처럼 끝이 주머니에 꽂힘)
                    if (oneRow5 && i < rowSlotW.Count)
                    {
                        var D = rollRoot.InverseTransformDirection(sheet.TransformDirection(rowDirW)).normalized; D.y = 0f; D.Normalize();
                        if (rowFlip) L = -L;
                        var rot2 = Quaternion.LookRotation(D, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(L, T));
                        float len = Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z));
                        var endR = rollRoot.InverseTransformPoint(sheet.TransformPoint(rowSlotW[i]));
                        var cen = endR + D * (len * 0.5f + rowTuck);
                        cen.y = 0.004f + half;
                        slots[i].localRotation = rot2;
                        slots[i].localPosition = cen - rot2 * tb.center;
                    }
                }
            }
            cloneMode = true;
            // 가방 다시 클릭 → 닫힘 (레이/손으로 가죽을 선택)
            // 1204q: 가방 닫기는 단축키(왼손 Y)로만
            return true;
        }

        /// 1205i: 작업대 가죽(주머니 9칸)을 숨기고, 남은 연장 수만큼 주머니가 있는 가죽으로 새로 만듦
        float padX0, padX1;
        Transform FitPockets(Transform ct)
        {
            var lt = ct.Find("Roll_Leather"); var rt = ct.Find("Roll_Tools");
            var lmf = lt ? lt.GetComponent<MeshFilter>() : null;
            if (!lmf || !lmf.sharedMesh || !rt) return null;
            var m = lmf.sharedMesh;
            var lb = m.bounds;
            // 주머니 줄 위치: 가죽에서 두꺼운(높은) 부분
            float pocketZ = lb.max.z - lb.size.z * 0.15f, pocketDepth = lb.size.z * 0.3f;
            if (m.isReadable)
            {
                var v = m.vertices; bool any = false; var pb = new Bounds();
                float yCut = lb.min.y + lb.size.y * 0.55f;
                foreach (var p in v) if (p.y > yCut) { if (!any) { pb = new Bounds(p, Vector3.zero); any = true; } else pb.Encapsulate(p); }
                if (any) { pocketZ = pb.center.z; pocketDepth = Mathf.Max(0.03f, pb.size.z); }
            }
            var tools = new System.Collections.Generic.List<Transform>();
            foreach (Transform c in rt) if (c.GetComponent<XRGrabInteractable>()) tools.Add(c);
            if (tools.Count == 0) return null;
            // 남은 연장을 가죽 폭 가운데로 고르게 (집기 자리 '집'도 같이 옮김)
            tools.Sort((ta, tz) => lt.InverseTransformPoint(ta.position).x.CompareTo(lt.InverseTransformPoint(tz.position).x));
            int extra = 0; if (oneRow5) foreach (var sl in slots) if (sl) extra++;
            int N = tools.Count + extra;
            float m0 = oneRow5 ? 0.1f : 0.2f;
            // 1208b: 주머니를 몸 쪽으로 돌리면(pocketsNear) 좌우가 바뀌므로 칸 순서도 뒤집어 "망치 · 드라이버 · 스패너 · 펜치 · 핀셋" 유지
            System.Func<int, float> RowX = j => Mathf.Lerp(lb.min.x + lb.size.x * m0, lb.max.x - lb.size.x * m0, N == 1 ? 0.5f : (pocketsNear ? N - 1 - j : j) / (N - 1f));
            // 1207: 순서 = 핀셋 | 기존 연장들 | 망치  (slots[0]=망치, slots[1]=핀셋)
            int first = extra > 1 ? 1 : 0;
            for (int k = 0; k < tools.Count; k++)
            {
                var lp0 = lt.InverseTransformPoint(tools[k].position);
                lp0.x = RowX(k + first);
                tools[k].position = lt.TransformPoint(lp0);
                foreach (var h in loose) if (h.t == tools[k]) h.lp = tools[k].localPosition;
            }
            lt.gameObject.SetActive(false);
            // 가죽 바탕 (Roll_Leather 와 같은 자리·크기, 얇게)
            var baseMat = MakeMat(new Color(0.36f, 0.2f, 0.12f), 0.3f);
            var pocketMat = MakeMat(new Color(0.26f, 0.14f, 0.08f), 0.3f);
            var thread = MakeMat(new Color(0.85f, 0.72f, 0.45f), 0.2f);
            var root = new GameObject("Leather (주머니 " + tools.Count + "칸)").transform;
            root.SetParent(lt.parent, false);
            root.localPosition = lt.localPosition; root.localRotation = lt.localRotation; root.localScale = lt.localScale;
            float y0 = lb.min.y;
            var baseT = Part(root, PrimitiveType.Cube, new Vector3(lb.center.x, y0 + 0.004f, lb.center.z), new Vector3(lb.size.x, 0.008f, lb.size.z), baseMat);
            foreach (float z in new[] { lb.min.z + 0.012f, lb.max.z - 0.012f })
                Part(root, PrimitiveType.Cube, new Vector3(lb.center.x, y0 + 0.0085f, z), new Vector3(lb.size.x * 0.96f, 0.002f, 0.003f), thread);
            foreach (float x in new[] { lb.min.x + 0.012f, lb.max.x - 0.012f })
                Part(root, PrimitiveType.Cube, new Vector3(x, y0 + 0.0085f, lb.center.z), new Vector3(0.003f, 0.002f, lb.size.z * 0.94f), thread);
            // 연장마다 주머니 하나 — 원래 주머니 줄(두꺼운 쪽)의 반대편이 아니라, 연장 끝 중 '위쪽' 끝을 덮게
            //  (작업대 가죽은 두꺼운 덮개가 아래, 주머니는 위 → 두꺼운 쪽 반대편 끝에 주머니)
            float pw = Mathf.Min(0.075f, lb.size.x / (N + 1));
            float side = pocketZ >= lb.center.z ? -1f : 1f;   // 주머니가 갈 쪽 (z 부호)
            // 연장마다 그 쪽 끝 → 가장 먼 끝에 주머니 줄을 맞추고, 가장 짧은 연장 끝까지 덮는 깊이로 (한 줄로 가지런히)
            var ends = new System.Collections.Generic.List<float>();
            foreach (var t in tools)
            {
                float endZ = root.InverseTransformPoint(t.position).z;
                foreach (var r in t.GetComponentsInChildren<Renderer>())
                    for (int i = 0; i < 8; i++)
                    {
                        var c = r.bounds.center + Vector3.Scale(r.bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        float z = root.InverseTransformPoint(c).z;
                        if (side > 0 ? z > endZ : z < endZ) endZ = z;
                    }
                ends.Add(endZ);
            }
            float far = ends[0], near = ends[0];
            foreach (var e in ends) { if (side > 0 ? e > far : e < far) far = e; if (side > 0 ? e < near : e > near) near = e; }
            float pd = Mathf.Abs(far - near) + 0.05f;
            var xs = new System.Collections.Generic.List<float>();
            foreach (var t in tools) xs.Add(root.InverseTransformPoint(t.position).x);
            rowSlotW.Clear();
            if (oneRow5 && extra > 0)
            {
                // 망치(slots[0]) → 오른쪽 끝, 핀셋(slots[1]) → 왼쪽 끝 — root 기준 x 를 lt 기준 x 와 맞춤
                var a = root.InverseTransformPoint(lt.TransformPoint(new Vector3(RowX(N - 1), lb.center.y, lb.center.z))).x;
                var b2 = root.InverseTransformPoint(lt.TransformPoint(new Vector3(RowX(0), lb.center.y, lb.center.z))).x;
                float[] sx = { a, b2 };
                for (int i = 0; i < slots.Length && i < 2; i++)
                {
                    float x = extra > 1 ? sx[i] : a;
                    xs.Add(x);
                    rowSlotW.Add(sheet.InverseTransformPoint(root.TransformPoint(new Vector3(x, y0, far))));   // 시트 기준 (시트가 나중에 옮겨지므로)
                }
                rowDirW = sheet.InverseTransformDirection(root.TransformDirection(new Vector3(0f, 0f, -side)));
            }
            foreach (float px in xs)
            {
                var lp = new Vector3(px, 0f, 0f);
                float zc = far + side * 0.012f - side * pd * 0.5f;
                Part(root, PrimitiveType.Cube, new Vector3(lp.x, y0 + 0.018f, zc), new Vector3(pw, 0.024f, pd), pocketMat);
                Part(root, PrimitiveType.Cube, new Vector3(lp.x, y0 + 0.0305f, zc - side * (pd * 0.5f - 0.004f)), new Vector3(pw * 0.92f, 0.002f, 0.003f), thread);
            }
            return baseT;
        }

        // ---------- 1204o: 가방 속 연장 하나하나 잡을 수 있게 ----------
        void MakeLooseTools(Transform cloneRoot)
        {
            var rt = cloneRoot.Find("Roll_Tools");
            if (rt)
            {
                var mf = rt.GetComponent<MeshFilter>(); var mr = rt.GetComponent<MeshRenderer>();
                if (mf && mr && mf.sharedMesh && mf.sharedMesh.isReadable)
                {
                    var centers = new System.Collections.Generic.List<Vector3>();
                    var parts = SplitTools(mf.sharedMesh, centers);
                    var kept = new System.Collections.Generic.List<Transform>();
                    for (int i = 0; i < parts.Count; i++)
                    {
                        int gi = 0; int.TryParse(parts[i].name.Replace("BagTool_", ""), out gi);
                        string nm = gi >= 0 && gi < benchToolNames.Length ? benchToolNames[gi] : "연장 " + (i + 1);
                        if (keepBenchTools != null && keepBenchTools.Length > 0 && System.Array.IndexOf(keepBenchTools, nm) < 0) continue;   // 1205h: 안 쓰는 연장은 가방에서 뺌
                        var go = new GameObject(nm);
                        go.transform.SetParent(rt, false);
                        go.transform.localPosition = centers[i];
                        go.AddComponent<MeshFilter>().sharedMesh = parts[i];
                        go.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
                        kept.Add(go.transform);
                    }
                    // 1205h: 남은 연장은 빈자리 없이 고르게 벌려 놓음
                    if (kept.Count > 1)
                    {
                        float a = benchToolCenters[0] - 0.03f, z = benchToolCenters[benchToolCenters.Length - 1] + 0.03f;
                        for (int k = 0; k < kept.Count; k++) { var lp = kept[k].localPosition; lp.x = Mathf.Lerp(a, z, (k + 0.5f) / kept.Count); kept[k].localPosition = lp; }
                    }
                    foreach (var k in kept) MakeLoose(k);
                    if (parts.Count > 0) mr.enabled = false;
                }
            }
            var sd = cloneRoot.Find("Screwdriver (정밀 드라이버)");
            if (sd) sd.gameObject.SetActive(false);   // 1205h: 정밀 드라이버는 스토리에서 안 씀 (드라이버 = 초록)
        }

        /// 한 덩어리 메쉬 → 이어진 조각(섬)을 찾고, 가장 가까운 공구 중심 x 로 묶어 공구별 메쉬로
        System.Collections.Generic.List<Mesh> SplitTools(Mesh m, System.Collections.Generic.List<Vector3> centers)
        {
            var v = m.vertices; var tri = m.triangles; int n = v.Length;
            var par = new int[n]; for (int i = 0; i < n; i++) par[i] = i;
            System.Func<int, int> find = null;
            find = a => { while (par[a] != a) { par[a] = par[par[a]]; a = par[a]; } return a; };
            var key = new System.Collections.Generic.Dictionary<long, int>();
            for (int i = 0; i < n; i++)
            {
                long k = ((long)Mathf.RoundToInt(v[i].x * 2000) & 0xFFFFF) | (((long)Mathf.RoundToInt(v[i].y * 2000) & 0xFFFFF) << 20) | (((long)Mathf.RoundToInt(v[i].z * 2000) & 0xFFFFF) << 40);
                if (key.TryGetValue(k, out int o)) par[find(i)] = find(o); else key[k] = i;
            }
            for (int i = 0; i < tri.Length; i += 3) { par[find(tri[i])] = find(tri[i + 1]); par[find(tri[i + 1])] = find(tri[i + 2]); }
            var cb = new System.Collections.Generic.Dictionary<int, Bounds>();
            for (int i = 0; i < n; i++) { int r = find(i); if (cb.TryGetValue(r, out var bb)) { bb.Encapsulate(v[i]); cb[r] = bb; } else cb[r] = new Bounds(v[i], Vector3.zero); }
            var groupOf = new System.Collections.Generic.Dictionary<int, int>();
            foreach (var kv in cb)
            {
                float x = kv.Value.center.x;
                if (x > benchToolMaxX) continue;
                int best = 0; float bd = float.MaxValue;
                for (int g = 0; g < benchToolCenters.Length; g++) { float d = Mathf.Abs(benchToolCenters[g] - x); if (d < bd) { bd = d; best = g; } }
                groupOf[kv.Key] = best;
            }
            var nrm = m.normals; var uv = m.uv; var col = m.colors; var tan = m.tangents;
            var result = new System.Collections.Generic.List<Mesh>();
            for (int g = 0; g < benchToolCenters.Length; g++)
            {
                var map = new System.Collections.Generic.Dictionary<int, int>();
                var nv = new System.Collections.Generic.List<Vector3>(); var nt = new System.Collections.Generic.List<int>();
                var nn = new System.Collections.Generic.List<Vector3>(); var nu = new System.Collections.Generic.List<Vector2>();
                var nc = new System.Collections.Generic.List<Color>(); var nta = new System.Collections.Generic.List<Vector4>();
                for (int i = 0; i < tri.Length; i += 3)
                {
                    if (!groupOf.TryGetValue(find(tri[i]), out int gg) || gg != g) continue;
                    for (int j = 0; j < 3; j++)
                    {
                        int vi = tri[i + j];
                        if (!map.TryGetValue(vi, out int ni))
                        {
                            ni = nv.Count; map[vi] = ni; nv.Add(v[vi]);
                            if (nrm.Length == n) nn.Add(nrm[vi]);
                            if (uv.Length == n) nu.Add(uv[vi]);
                            if (col.Length == n) nc.Add(col[vi]);
                            if (tan.Length == n) nta.Add(tan[vi]);
                        }
                        nt.Add(ni);
                    }
                }
                if (nv.Count == 0) continue;
                var bnd = new Bounds(nv[0], Vector3.zero); foreach (var p in nv) bnd.Encapsulate(p);
                for (int i = 0; i < nv.Count; i++) nv[i] -= bnd.center;
                var mesh = new Mesh { name = "BagTool_" + g };
                mesh.SetVertices(nv);
                if (nn.Count == nv.Count) mesh.SetNormals(nn);
                if (nu.Count == nv.Count) mesh.SetUVs(0, nu);
                if (nc.Count == nv.Count) mesh.SetColors(nc);
                if (nta.Count == nv.Count) mesh.SetTangents(nta);
                mesh.SetTriangles(nt, 0);
                mesh.RecalculateBounds();
                if (nn.Count != nv.Count) mesh.RecalculateNormals();
                result.Add(mesh); centers.Add(bnd.center);
            }
            return result;
        }

        void MakeLoose(Transform t)
        {
            var go = t.gameObject;
            var bc = go.AddComponent<BoxCollider>();
            var mf = go.GetComponent<MeshFilter>();
            if (mf && mf.sharedMesh) { var mb = mf.sharedMesh.bounds; bc.center = mb.center; bc.size = Vector3.Max(mb.size, new Vector3(0.02f, 0.02f, 0.02f)); }
            var rb = go.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            var g = go.AddComponent<XRGrabInteractable>();
            g.movementType = XRBaseInteractable.MovementType.Instantaneous;
            g.throwOnDetach = false;
            g.useDynamicAttach = true;
            g.retainTransformParent = false;
            go.AddComponent<HoverGlow>();
            SetupEquip(g, false);
            var h = new LooseHome { t = t, parent = t.parent, lp = t.localPosition, lr = t.localRotation, ls = t.localScale };
            loose.Add(h);
            g.selectEntered.AddListener(_ => { t.SetParent(null, true); ShopSfx.Play(ShopSfx.Click, 0.35f); StowOthers(g); });
            g.selectExited.AddListener(_ => { if (isActiveAndEnabled) StartCoroutine(ReturnLoose(h, g)); else Home(h); });
        }

        /// 1204q: 선택하면 손으로 와서 쥐어짐(손잡이 위치·방향), 버튼을 놓아도 유지 → 한 번 더 누르면 내려놓음
        void SetupEquip(XRGrabInteractable g, bool gripAtThinEnd)
        {
            if (!equipToHand || !g) return;
            g.farAttachMode = UnityEngine.XR.Interaction.Toolkit.Attachment.InteractableFarAttachMode.Near;
            var grip = g.attachTransform ? g.attachTransform : MakeGrip(g.transform, gripAtThinEnd);
            if (grip) { g.attachTransform = grip; g.useDynamicAttach = false; }
            // 1204r: 손마다 주먹 가운데에 손잡이가 오도록 붙는 자리 계산 (호버 때 미리 → 잡는 순간 바로 맞게)
            g.hoverEntered.AddListener(a => FitAttach(g, grip, a.interactorObject.transform));
            g.selectEntered.AddListener(a =>
            {
                FitAttach(g, grip, a.interactorObject.transform);
                var hand = HandOf(a.interactorObject.transform);
                if (hand) hand.SetGripOverride(true);
                if (a.interactorObject is UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor bi)
                {
                    if (!prevTrigger.ContainsKey(bi)) prevTrigger[bi] = bi.selectActionTrigger;
                    bi.selectActionTrigger = UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor.InputTriggerType.Sticky;
                }
            });
            g.selectExited.AddListener(a =>
            {
                var hand = HandOf(a.interactorObject.transform);
                if (hand) hand.SetGripOverride(false);
                if (a.interactorObject is UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor bi && prevTrigger.TryGetValue(bi, out var t))
                {
                    bi.selectActionTrigger = t;
                    prevTrigger.Remove(bi);
                }
            });
        }

        static ControllerHand HandOf(Transform interactor)
        {
            if (!interactor) return null;
            for (var p = interactor; p; p = p.parent)
            {
                var h = p.GetComponentInChildren<ControllerHand>();
                if (h) return h;
            }
            return null;
        }

        /// 공구의 붙는 자리(attach)를 "이 손으로 잡으면 손잡이(grip)가 주먹 가운데" 가 되도록 맞춤
        static void FitAttach(XRGrabInteractable g, Transform grip, Transform interactor)
        {
            if (!g || !grip || !interactor) return;
            var hand = HandOf(interactor);
            if (!hand) return;
            var P = hand.GripAnchor;
            var A = interactor;
            Vector3 dPos = A.InverseTransformPoint(P.position);
            Quaternion dRot = Quaternion.Inverse(A.rotation) * P.rotation;
            string key = hand.isLeft ? "Attach_L (왼손)" : "Attach_R (오른손)";
            var T = g.transform.Find(key);
            if (!T) { T = new GameObject(key).transform; T.SetParent(g.transform, false); }
            // grip 의 공구 기준 자세
            Vector3 pG = g.transform.InverseTransformPoint(grip.position);
            Quaternion rG = Quaternion.Inverse(g.transform.rotation) * grip.rotation;
            var rT = rG * Quaternion.Inverse(dRot);
            T.localRotation = rT;
            T.localPosition = pG - rT * dPos;
            if (!g.isSelected) g.attachTransform = T;
            else if (g.firstInteractorSelecting != null && g.firstInteractorSelecting.transform == interactor) g.attachTransform = T;
        }

        /// 1205i: 망치 머리 축 = 자루(가장 긴 축)를 뺀 두 축 중 긴 쪽
        static int HeadAxis(Transform tool)
        {
            var mf = tool.GetComponent<MeshFilter>();
            var s = mf && mf.sharedMesh ? mf.sharedMesh.bounds.size : Vector3.one;
            int ax = s.x >= s.y && s.x >= s.z ? 0 : (s.y >= s.z ? 1 : 2);
            int a = (ax + 1) % 3, b = (ax + 2) % 3;
            return s[a] >= s[b] ? a : b;
        }

        /// 1205i: 망치 쥐는 자리 — 자루 끝을 주먹에, 자루는 손 앞쪽(공구 끝 방향)으로, 머리는 앞뒤(휘두르는 방향)로 서게
        Transform MakeHammerGrip(Transform tool, int headAx)
        {
            var grip = MakeGrip(tool, true);
            if (!grip) return null;
            var H = headAx == 0 ? Vector3.right : headAx == 1 ? Vector3.up : Vector3.forward;
            var f = grip.localRotation * Vector3.forward;            // 자루 방향 (머리 쪽)
            var up = Vector3.ProjectOnPlane(hammerFaceFlip ? -H : H, f);
            if (up.sqrMagnitude > 1e-6f) grip.localRotation = Quaternion.LookRotation(f, up.normalized);
            return grip;
        }

        /// 공구 모양에서 손잡이 쪽을 찾아 쥘 자리(앞 = 공구 끝 방향) 만들기
        static Transform MakeGrip(Transform tool, bool gripAtThinEnd)
        {
            var pts = new System.Collections.Generic.List<Vector3>();
            foreach (var mf in tool.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh; if (!m) continue;
                if (m.isReadable) foreach (var v in m.vertices) pts.Add(tool.InverseTransformPoint(mf.transform.TransformPoint(v)));
                else { var mb = m.bounds; for (int i = 0; i < 8; i++) pts.Add(tool.InverseTransformPoint(mf.transform.TransformPoint(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))))); }
            }
            if (pts.Count == 0) return null;
            var b = new Bounds(pts[0], Vector3.zero); foreach (var p in pts) b.Encapsulate(p);
            var s = b.size;
            int ax = s.x >= s.y && s.x >= s.z ? 0 : (s.y >= s.z ? 1 : 2);
            float c = b.center[ax], half = s[ax] * 0.5f;
            // 양 끝 35% 구간의 단면 크기 비교 → 굵은 쪽
            Bounds lo = new Bounds(), hi = new Bounds(); bool hasLo = false, hasHi = false;
            foreach (var p in pts)
            {
                float u = p[ax] - c;
                if (u < -half * 0.3f) { if (!hasLo) { lo = new Bounds(p, Vector3.zero); hasLo = true; } else lo.Encapsulate(p); }
                else if (u > half * 0.3f) { if (!hasHi) { hi = new Bounds(p, Vector3.zero); hasHi = true; } else hi.Encapsulate(p); }
            }
            float wLo = 0f, wHi = 0f;
            for (int k = 0; k < 3; k++) if (k != ax) { wLo = Mathf.Max(wLo, lo.size[k]); wHi = Mathf.Max(wHi, hi.size[k]); }
            bool thickIsHi = wHi > wLo * 1.05f;
            int sign = (thickIsHi != gripAtThinEnd) ? 1 : -1;   // 쥘 쪽
            var L = ax == 0 ? Vector3.right : ax == 1 ? Vector3.up : Vector3.forward;
            var grip = new GameObject("Grip (장착 위치)").transform;
            grip.SetParent(tool, false);
            grip.localPosition = b.center + L * (sign * half * (gripAtThinEnd ? 0.72f : 0.55f));  // 망치는 자루 끝 쪽을 쥠
            grip.localRotation = Quaternion.LookRotation(-L * sign, ax == 1 ? Vector3.forward : Vector3.up);
            return grip;
        }

        static void Home(LooseHome h)
        {
            if (!h.t) return;
            h.t.SetParent(h.parent, false);
            h.t.localPosition = h.lp; h.t.localRotation = h.lr; h.t.localScale = h.ls;
        }

        IEnumerator ReturnLoose(LooseHome h, XRGrabInteractable g)
        {
            yield return new WaitForSeconds(0.6f);
            if (!g || g.isSelected || !h.t) yield break;
            if (!h.parent || !IsOpen || !h.parent.gameObject.activeInHierarchy) { Home(h); yield break; }
            var t = h.t;
            t.SetParent(h.parent, true);
            var p0 = t.localPosition; var r0 = t.localRotation;
            for (float k = 0f; k < 0.4f; k += Time.deltaTime)
            {
                if (g.isSelected) yield break;
                float e = Mathf.SmoothStep(0f, 1f, k / 0.4f);
                t.localPosition = Vector3.Lerp(p0, h.lp, e); t.localRotation = Quaternion.Slerp(r0, h.lr, e);
                yield return null;
            }
            Home(h);
        }

        IEnumerator AimCamera(Transform cam, Vector3 target)
        {
            var r0 = cam.rotation;
            var r1 = Quaternion.LookRotation(target - cam.position, Vector3.up);
            float dur = Mathf.Max(0.2f, unrollTime);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                if (frozen.Count == 0) yield break;   // 이미 닫혀 머리 추적 복귀
                cam.rotation = Quaternion.Slerp(r0, r1, Mathf.SmoothStep(0f, 1f, t / dur));
                yield return null;
            }
            if (frozen.Count > 0) cam.rotation = r1;
            aimCo = null;
        }

        static bool LocalBounds(Transform space, GameObject g, out Bounds b)
        {
            b = default; bool any = false;
            foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = space.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return any;
        }

        static Transform Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = scale;
            var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        static Material MakeMat(Color c, float smooth)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth);
            return m;
        }

        /// 펼침 정도 k (0~1) 에 맞춰 가죽 길이·말린 부분 위치·굵기
        void ApplyUnroll(float k)
        {
            unroll = k;
            if (!sheet) return;
            sheet.localScale = cloneMode ? new Vector3(Mathf.Max(0.001f, k), 1f, 1f) : new Vector3(Mathf.Max(0.001f, rollWidth * k), 1f, 1f);
            // 자식들이 x 로 같이 늘어나지 않게: 판(자식 0) 은 폭 1 기준이라 그대로, 나머지는 0~1 위치 기준
            float r = cloneMode ? Mathf.Lerp(0.05f, 0.015f, k) : Mathf.Lerp(0.055f, 0.022f, k);
            if (rolled) rolled.gameObject.SetActive(!cloneMode || k < 0.99f);
            rolled.localPosition = new Vector3(-rollWidth * 0.5f + rollWidth * k, r, 0f);
            rolled.localScale = new Vector3(r * 2f, r * 2f, 1f);   // 원통 축 = z (가죽 깊이 방향)
            rolled.localRotation = Quaternion.Euler(0f, 0f, -k * rollWidth / Mathf.Max(0.01f, r) * Mathf.Rad2Deg * 0.5f);
            // 공구: 가죽이 그 자리까지 펼쳐지면 톡 튀어나옴
            for (int i = 0; i < tools.Length && i < slots.Length; i++)
            {
                var g = tools[i];
                if (!g || g.isSelected || !slots[i]) continue;
                float u = (i + 1f) / (slots.Length + 1f);
                bool show = IsOpen && k >= u;
                if (g.gameObject.activeSelf != show)
                {
                    g.gameObject.SetActive(show);
                    if (show) { ShopSfx.Play(ShopSfx.Click, 0.4f); StartCoroutine(PopTool(g.transform, slots[i])); }
                }
            }
        }

        IEnumerator PopTool(Transform t, Transform slot)
        {
            var s0 = t.localScale;
            for (float e = 0f; e < 0.18f; e += Time.deltaTime)
            {
                t.SetPositionAndRotation(slot.position + slot.up * 0.04f * (1f - e / 0.18f), slot.rotation);
                yield return null;
            }
            t.SetPositionAndRotation(slot.position, slot.rotation);
        }

        IEnumerator Animate(bool open)
        {
            if (open) rollRoot.gameObject.SetActive(true);
            float from = unroll, to = open ? 1f : 0f;
            float dur = unrollTime * Mathf.Abs(to - from);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                ApplyUnroll(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / dur)));
                yield return null;
            }
            ApplyUnroll(to);
            if (!open) { rollRoot.gameObject.SetActive(false); Freeze(false); }
            anim = null;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public void Toggle()
        {
            if (!IsOpen && !Unlocked)
            {
                GuideMessage.Show("먼저 작업대 위의 공구 가방을 챙기세요", 2.2f, false);
                return;
            }
            SetOpen(!IsOpen);
        }
        public void Open() => SetOpen(true);
        public void Close() => SetOpen(false);

        /// 1204n: 펼친 동안 머리 추적(카메라)·이동 제공자를 잠시 끔, 닫으면 원래대로
        void Freeze(bool on)
        {
            if (!on)
            {
                foreach (var b in frozen) if (b) b.enabled = true;
                frozen.Clear();
                return;
            }
            if (frozen.Count > 0) return;
            // 1208b: 머리 추적(TrackedPoseDriver)은 절대 끄지 않음 — VR 에서 끄면 세상이 머리에 붙어 움직여 멀미가 남 (lockView 무시)
            if (lockMove)
                foreach (var b in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
                    if (b && b.enabled && IsLocomotion(b.GetType())) { b.enabled = false; frozen.Add(b); }
        }

        static bool IsLocomotion(System.Type t)
        {
            for (; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                if (t.Name == "LocomotionProvider") return true;
            return false;
        }

        void OnDisable() { Freeze(false); }

        Coroutine unfreezeCo;

        /// 1204r: 닫을 때 카메라를 실제 머리 자세로 천천히 돌려 놓은 뒤 머리 추적을 켬 (시야가 확 튀지 않게)
        IEnumerator UnfreezeSmooth()
        {
            var cam = Camera.main ? Camera.main.transform : null;
            var head = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.CenterEye);
            if (!head.isValid) head = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head);
            if (cam && head.isValid)
            {
                Vector3 p0 = cam.localPosition; Quaternion r0 = cam.localRotation;
                const float dur = 0.35f;
                for (float t = 0f; t < dur; t += Time.deltaTime)
                {
                    float e = Mathf.SmoothStep(0f, 1f, t / dur);
                    if (head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out Quaternion hr)) cam.localRotation = Quaternion.Slerp(r0, hr, e);
                    if (head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out Vector3 hp)) cam.localPosition = Vector3.Lerp(p0, hp, e);
                    yield return null;
                }
            }
            Freeze(false);
            unfreezeCo = null;
        }

        void SetOpen(bool open, bool silent = false)
        {
            IsOpen = open;
            if (open && !silent) EverOpened = true;
            if (unfreezeCo != null) { StopCoroutine(unfreezeCo); unfreezeCo = null; }
            if (open && !silent) { if (aimCo != null) StopCoroutine(aimCo); Freeze(true); }
            else if (!open)
            {
                if (aimCo != null) { StopCoroutine(aimCo); aimCo = null; }
                // 1204s: 가방이 완전히 말려 닫힐 때까지 시야·이동 고정 유지 → 닫힘 확인 후 해제 (Animate 끝에서)
                if (!(frozen.Count > 0 && isActiveAndEnabled && !silent && rollStyle && rollRoot)) Freeze(false);
            }
            var cam = Camera.main;
            if (open && cam)
            {
                var f = cam.transform.forward; f.y = 0f;
                if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
                f.Normalize();
                transform.position = cam.transform.position + f * 0.42f + Vector3.down * 0.5f;
                transform.rotation = Quaternion.LookRotation(f);
            }
            if (rollStyle && rollRoot)
            {
                // 눈앞에 촤르륵: 말린 채 나타나 왼쪽에서 오른쪽으로 펼쳐짐 (닫으면 다시 말림)
                if (open && cam) PlaceOnce(cam.transform);
                if (!open) for (int i = 0; i < tools.Length; i++) { var g = tools[i]; if (g && !g.isSelected) g.gameObject.SetActive(false); }
                if (anim != null) StopCoroutine(anim);
                if (isActiveAndEnabled && !silent) anim = StartCoroutine(Animate(open));
                else { ApplyUnroll(open ? 1f : 0f); rollRoot.gameObject.SetActive(open); }
                if (!silent) ShopSfx.Play(open ? ShopSfx.Paper : ShopSfx.Click, 0.8f);
                return;
            }
            if (bagVisual) bagVisual.gameObject.SetActive(open);
            for (int i = 0; i < tools.Length; i++)
            {
                var g = tools[i];
                if (!g || g.isSelected) continue;
                if (open)
                {
                    g.gameObject.SetActive(true);
                    g.transform.SetPositionAndRotation(slots[i].position, slots[i].rotation);
                }
                else g.gameObject.SetActive(false);
            }
            if (!silent)
            {
                ShopSfx.Play(open ? ShopSfx.Paper : ShopSfx.Click, 0.8f);
                if (open) GuideMessage.Show("공구 가방 (왼손 Y 버튼으로 닫기)", 1.6f, true);
            }
        }

        [Header("1208b: 가방 자리 (열 때 한 번만 정하고 월드에 고정)")]
        [Tooltip("눈에서 수평으로 앞 (m)")] public float placeForward = 0.42f;
        [Tooltip("눈높이에서 아래 (m) — 허리 앞, 손이 닿는 높이")] public float placeDrop = 0.5f;
        [Tooltip("가방 면이 눈을 마주 보는 정도 (1 = 눈과 수직, 0 = 바닥과 평행)")][Range(0f, 1f)] public float placeFaceEye = 0.9f;
        [Tooltip("주머니를 사용자 몸 쪽(아래)에 두고 공구가 위로 꽂히게 (가방을 면 축으로 180° 돌림)")] public bool pocketsNear = true;

        /// 1208b: 여는 순간의 시점 기준으로 한 번만 배치 — 수평 방향(yaw)만 따르고, 그 뒤로는 머리를 움직여도 제자리
        void PlaceOnce(Transform ct)
        {
            var f = Vector3.ProjectOnPlane(ct.forward, Vector3.up);
            if (f.sqrMagnitude < 1e-4f) f = Vector3.ProjectOnPlane(ct.up, Vector3.up);
            if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            f.Normalize();
            var yaw = Quaternion.LookRotation(f, Vector3.up);
            transform.SetPositionAndRotation(ct.position + f * placeForward + Vector3.down * placeDrop, yaw);
            if (!rollRoot) return;
            // 가방 면(로컬 +y)이 위에서 내려다보는 눈을 향하게: 바닥에서 (90° - 눈 올려다본 각) 만큼 사용자 쪽으로 세움
            float elev = Mathf.Atan2(placeDrop, Mathf.Max(0.05f, placeForward)) * Mathf.Rad2Deg;
            float lift = (90f - elev) * placeFaceEye;
            rollRoot.rotation = yaw * Quaternion.Euler(-lift, 0f, 0f) * (pocketsNear ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity);
        }

        IEnumerator Return(int i)
        {
            yield return new WaitForSeconds(0.6f);
            var g = tools[i];
            if (!g || g.isSelected) yield break;
            if (!IsOpen) { g.gameObject.SetActive(false); yield break; }
            var t = g.transform;
            var p0 = t.position; var r0 = t.rotation;
            for (float k = 0f; k < 0.4f; k += Time.deltaTime)
            {
                if (g.isSelected) yield break;
                float e = Mathf.SmoothStep(0f, 1f, k / 0.4f);
                t.SetPositionAndRotation(Vector3.Lerp(p0, slots[i].position, e), Quaternion.Slerp(r0, slots[i].rotation, e));
                yield return null;
            }
            t.SetPositionAndRotation(slots[i].position, slots[i].rotation);
        }

        void Update()
        {
            if (!IsOpen || frozen.Count > 0) return;
            var cam = Camera.main;
            if (!cam) return;
            var d = cam.transform.position - transform.position; d.y = 0f;
            if (d.magnitude > autoCloseDistance) SetOpen(false);
        }

        // ------------------------------------------------------------------
        // 1205h: 공구 수납 — 손에 든 공구를 가방으로 돌려보냄 (내려놓기와 같음: 가방이 닫혀 있으면 바로 가방 속으로)
        // ------------------------------------------------------------------
        /// 이 공구 하나 수납
        public void Stow(XRGrabInteractable g)
        {
            if (!g || !g.isSelected || !g.interactionManager) return;
            g.interactionManager.CancelInteractableSelection((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)g);
        }
        /// 이름이 맞는 공구를 들고 있으면 수납
        public void StowHeld(params string[] keys) { foreach (var g in AllTools()) if (g && g.isSelected && NameMatch(g.name, keys)) Stow(g); }
        /// 손에 든 공구 모두 수납
        public void StowAll() { foreach (var g in AllTools()) if (g && g.isSelected) Stow(g); }
        /// 새 공구를 들면 들고 있던 다른 공구는 가방으로 (한 번에 공구 하나)
        void StowOthers(XRGrabInteractable keep)
        {
            foreach (var g in AllTools()) if (g && g != keep && g.isSelected) Stow(g);
        }

        // 수리 끝·현실 복귀 때 자동 수납
        string lastStep = ""; bool wasMini, wasAir; PlanTutorial tutRef;
        void LateUpdate()
        {
            if (!tutRef) tutRef = FindAnyObjectByType<PlanTutorial>();
            var tut = tutRef;
            var step = tut ? tut.Step : "";
            if (step != lastStep)
            {
                lastStep = step;
                if (step.Contains("포장") || step.Contains("귀환") || step.Contains("완료")) StowAll();
            }
            var tr = MiniatureTravel.Instance;
            bool mini = tr && tr.InMiniature;
            bool air = Missions.AirshipRepair.Inside;
            if ((wasMini && !mini) || (wasAir && !air)) StowAll();
            wasMini = mini; wasAir = air;
        }

        public XRGrabInteractable Tool<T>() where T : Component
        {
            foreach (var g in tools) if (g && g.GetComponent<T>()) return g;
            return null;
        }
    }
}
