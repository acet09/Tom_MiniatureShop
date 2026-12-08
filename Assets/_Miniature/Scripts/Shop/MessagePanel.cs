using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Miniature
{
    /// <summary>
    /// 안내 자막 (1204 개선). 월드에 표지판처럼 고정되어 떴다가(fixedInWorld), 글 길이만큼 보여 준 뒤 스르르 사라짐.
    ///  · PinAt(자리) 로 손님 머리 위·작업대 위 등 상황에 맞는 곳에 띄움 (안 주면 그때 눈앞 1.5m 에 고정)
    ///  · 버튼 없음 → 레이저·손을 가로막지 않음 (콜라이더 없음)
    ///  · 여러 장 안내(ShowList)는 자동으로 넘어가고 끝나면 onComplete
    ///  · 고개를 크게 돌렸을 때만 천천히 따라옴
    /// 테스트: 키보드 Enter = 다음 장으로 바로 넘김
    /// </summary>
    public class MessagePanel : MonoBehaviour
    {
        public static MessagePanel Instance { get; private set; }

        [Tooltip("눈에서 떨어진 거리 (m)")] public float distance = 1.1f;
        [Tooltip("시선에서 왼쪽으로 돌린 각도")] public float leftAngle = 0f;
        [Tooltip("눈높이보다 위(+)/아래(-) (m) — 아래로 내려서 시야 가운데를 가리지 않음")] public float up = -0.3f;
        [Tooltip("시선이 이 각도 이상 벗어나면 따라옴")] public float followAngle = 35f;
        public float followSpeed = 2.5f;
        public Vector2 size = new Vector2(0.56f, 0.13f);
        [Header("보여 주는 시간")]
        [Tooltip("최소 (초)")] public float minSeconds = 2.6f;
        [Tooltip("글자당 (초)")] public float perChar = 0.065f;
        [Tooltip("최대 (초)")] public float maxSeconds = 7f;
        public float fadeTime = 0.35f;
        [Range(0f, 1f)] public float backAlpha = 0.55f;
        [Tooltip("1205h: 안내창 배경 불투명도 (뒤 물건과 겹쳐 보이지 않게)")][Range(0f, 1f)] public float panelOpacity = 0.93f;
        [Header("월드 고정 (1204)")]
        [Tooltip("켜면 시선을 따라다니지 않고, 뜬 자리에 표지판처럼 고정")] public bool fixedInWorld = true;
        [Tooltip("고정 자리를 따로 안 줬을 때: 눈앞 거리 (m)")] public float fixedDistance = 1.5f;
        [Tooltip("고정 자리를 따로 안 줬을 때: 눈높이 기준 위(+)/아래(-) (m)")] public float fixedHeight = -0.1f;
        [Tooltip("멀리 있어도 같은 크기로 읽히게 거리만큼 키움 (기준 거리 m)")] public float readableDistance = 1.1f;
        [Tooltip("1205: 안내창은 눈에서 이 거리(m)보다 멀리 뜨지 않음 — 멀면 눈 쪽으로 당겨 옴")] public float maxReadDistance = 0.75f;
        [Tooltip("1205: 자리를 안 줬을 때 눈앞 거리 (m)")] public float nearDistance = 0.7f;
        [Tooltip("1208b: 멀리 떠도 읽히게 키우는 최대 배율")] public float maxScale = 3f;
        [Tooltip("1208b: 오브젝트 옆에 고정한 안내창이 물건에 묻혔는지 볼 거리 (안내창 앞 m)")] public float buryCheck = 0.6f;

        public bool IsOpen => root && root.activeSelf;
        public int Page { get; private set; }
        public int PageCount => pages != null ? pages.Length : 0;

        GameObject root;
        TextMesh body, pageLabel;
        Material backMat, edgeMat;
        Color backColor = new Color(0.08f, 0.1f, 0.14f), edgeColor = new Color(0.95f, 0.62f, 0.2f);
        string[] pages;
        Action done;
        bool following;
        float shown, hold, alpha, targetAlpha;
        bool closing;
        bool hasPin; Vector3 pin;
        float fixedScale = 1f;
        bool hasFace; Vector3 face;      // 1208d: 오브젝트 기준 방향 (읽는 사람이 설 쪽)
        bool objectFixed;                // 지금 떠 있는 창이 오브젝트 기준인지 (거리 따라 크기만 계속 맞춤)

        /// 다음 안내를 이 자리(월드 좌표)에 고정해서 띄움 (손님 머리 위, 작업대 위 등)
        public void PinAt(Vector3 worldPos) { hasPin = true; pin = worldPos; hasFace = false; }

        /// 1208d: 다음 안내를 이 자리에, 이 방향(faceDir = 읽는 사람이 설 쪽, 수평)을 보게 고정. 사용자 위치·시선과 무관
        public void PinFacing(Vector3 worldPos, Vector3 faceDir)
        {
            PinAt(worldPos);
            faceDir.y = 0f;
            hasFace = faceDir.sqrMagnitude > 1e-6f;
            if (hasFace) face = faceDir.normalized;
        }

        /// 1208d: 오브젝트 기준 — 오브젝트 정면(forward 를 yaw 도 돌린 방향) 쪽으로 toward m, 위로 above m. 높이는 1.3~2.3m
        public void PinTo(Transform obj, float above, float toward, float yaw)
        {
            if (!obj) return;
            var f = FaceOf(obj, yaw);
            var p = obj.position + Vector3.up * above + f * toward;
            p.y = Mathf.Clamp(p.y, 1.3f, 2.3f);
            PinFacing(p, f);
        }

        /// 오브젝트 정면(수평) — forward 를 yaw 도 돌림
        public static Vector3 FaceOf(Transform obj, float yaw)
        {
            var f = obj ? obj.forward : Vector3.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-6f) f = Vector3.forward;
            return Quaternion.Euler(0f, yaw, 0f) * f.normalized;
        }

        /// 1208b: 다음 안내를 이 오브젝트 근처(위로 above, 사용자 쪽으로 toward m)에 고정. 높이는 읽기 편한 1.3~2.3m
        public void PinNear(Transform obj, float above = 0.35f, float toward = 0.3f)
        {
            if (!obj) return;
            var p = obj.position + Vector3.up * above;
            var cam = Camera.main;
            if (cam)
            {
                var d = cam.transform.position - obj.position; d.y = 0f;
                if (d.sqrMagnitude > 1e-4f) p += d.normalized * Mathf.Min(toward, d.magnitude * 0.5f);
            }
            p.y = Mathf.Clamp(p.y, 1.3f, 2.3f);
            PinAt(p);
        }

        void Awake()
        {
            Instance = this;
            Build();
            root.SetActive(false);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>여러 장 안내: 한 장씩 자동으로 넘어가고, 마지막 장이 사라지면 onComplete</summary>
        public void ShowList(string[] lines, Action onComplete = null)
        {
            if (lines == null || lines.Length == 0) { onComplete?.Invoke(); return; }
            pages = lines; done = onComplete; Page = 0;
            Refresh();
            Open();
        }

        /// <summary>한 줄 안내: 잠깐 보여 주고 스스로 사라짐</summary>
        public void Show(string text)
        {
            if (IsOpen && !closing && pages != null && pages.Length == 1 && pages[0] == text) return; // 같은 안내 반복 호출
            pages = new[] { text }; done = null; Page = 0;
            Refresh();
            Open();
        }

        /// 1208c: 한 줄 안내를 정해진 시간(초) 동안 보여 줌 (글 길이로 정하지 않음 — "10초 뒤에 나갑니다" 등)
        public void ShowFor(string text, float seconds)
        {
            Show(text);
            hold = Mathf.Max(0.5f, seconds);
            shown = 0f;
        }

        public void Hide()
        {
            if (!IsOpen) return;
            closing = true; targetAlpha = 0f;
        }

        /// <summary>다음 장으로 바로 (Enter · 자동 시연용). 마지막 장이면 닫고 onComplete</summary>
        public void Next()
        {
            if (!IsOpen || pages == null) return;
            if (Page < pages.Length - 1) { Page++; Refresh(); shown = 0f; return; }
            Finish();
        }

        void Finish()
        {
            var cb = done; done = null;
            closing = true; targetAlpha = 0f;
            cb?.Invoke();
        }

        void Open()
        {
            bool wasOpen = IsOpen && !closing;
            root.SetActive(true);
            closing = false; targetAlpha = 1f; shown = 0f;
            if (!wasOpen) alpha = 0f;
            if (!wasOpen || (fixedInWorld && hasPin)) Place(true);   // 1208b: 열린 채 글만 바뀌면(카운트다운 등) 자리 유지
            Apply();
        }

        void Refresh()
        {
            body.text = pages[Page];
            pageLabel.text = pages.Length > 1 ? (Page + 1) + "/" + pages.Length : "";
            int chars = pages[Page] != null ? pages[Page].Replace("\n", "").Length : 0;
            hold = Mathf.Clamp(minSeconds + chars * perChar, minSeconds, maxSeconds);
        }

        void LateUpdate()
        {
            if (!IsOpen) return;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) Next();
#endif
            if (!closing)
            {
                shown += Time.deltaTime;
                if (shown >= hold)
                {
                    if (Page < pages.Length - 1) { Page++; Refresh(); shown = 0f; }
                    else Finish();
                }
            }
            alpha = Mathf.MoveTowards(alpha, targetAlpha, Time.deltaTime / Mathf.Max(0.01f, fadeTime));
            Apply();
            if (closing && alpha <= 0.001f) { root.SetActive(false); closing = false; }
            Place(false);
            // 1208d: 오브젝트 기준 창은 자리·방향은 그대로, 크기만 거리에 맞춰 천천히 (멀리서 떠도 읽히고, 다가가면 작아짐)
            if (objectFixed && fixedInWorld && Camera.main)
                fixedScale = Mathf.Lerp(fixedScale, ScaleAt(Camera.main.transform.position, root.transform.position), 1f - Mathf.Exp(-3f * Time.deltaTime));
        }

        void Apply()
        {
            float a = Mathf.SmoothStep(0f, 1f, alpha);
            if (backMat) { var c = backColor; c.a = Mathf.Max(backAlpha, panelOpacity) * a; backMat.SetColor("_BaseColor", c); }
            if (edgeMat) { var c = edgeColor; c.a = 0.9f * a; edgeMat.SetColor("_BaseColor", c); }
            if (body) { var c = body.color; c.a = a; body.color = c; }
            if (pageLabel) { var c = pageLabel.color; c.a = 0.8f * a; pageLabel.color = c; }
            root.transform.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, a) * (fixedInWorld ? fixedScale : 1f);
        }

        float ScaleAt(Vector3 eye, Vector3 pos) => Mathf.Clamp(Vector3.Distance(eye, pos) / Mathf.Max(0.3f, readableDistance), 1f, maxScale);

        void Place(bool snap)
        {
            var cam = Camera.main; if (!cam) return;
            var head = cam.transform;
            if (fixedInWorld)
            {
                if (!snap) return;   // 한 번 뜬 자리에 그대로
                var hf = head.forward; hf.y = 0f; if (hf.sqrMagnitude < 0.0001f) hf = Vector3.forward; hf.Normalize();
                bool pinned = hasPin;
                var pos = hasPin ? pin : head.position + hf * nearDistance + Vector3.up * fixedHeight;
                hasPin = false;
                objectFixed = false;
                if (pinned && hasFace)
                {
                    // 1208d: 오브젝트 기준 — 자리·방향 모두 오브젝트로 정함 (사용자 위치 안 봄 → 사용자를 따라 돌지 않음)
                    hasFace = false; objectFixed = true;
                    var orot = Quaternion.LookRotation(-face, Vector3.up);
                    // 벽·물건에 묻히지 않게: 창 앞(읽는 쪽) buryCheck 거리에서 창 쪽으로 BoxCast → 물건이 있으면 그 앞으로
                    var sc0 = ScaleAt(head.position, pos);
                    var oext = new Vector3(size.x * 0.5f, size.y * 0.5f, 0.01f) * sc0;
                    var start = pos + face * buryCheck;
                    float onear = buryCheck;
                    foreach (var h in Physics.BoxCastAll(start, oext * 0.9f, -face, orot, buryCheck, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (h.distance <= 0f || h.collider.transform.IsChildOf(head.root)) continue;
                        if (h.collider.GetComponentInParent<SimpleNPC>()) continue;
                        if (h.rigidbody && !h.rigidbody.isKinematic) continue;   // 들고 다니는 상자·부품
                        onear = Mathf.Min(onear, h.distance - 0.04f);
                    }
                    if (onear < buryCheck) pos = start - face * Mathf.Max(0f, onear);
                    var otr = root.transform;
                    otr.SetPositionAndRotation(pos, orot);
                    fixedScale = ScaleAt(head.position, pos);
                    return;
                }
                hasFace = false;
                // 1208b: 자리(PinAt)를 준 안내는 그 오브젝트 옆에 그대로 고정 (예전: 0.75m 넘으면 눈앞으로 당겨 와서 사용자를 따라다니는 것처럼 보였음)
                if (!pinned)
                {
                    var toPos = pos - head.position;
                    if (toPos.magnitude > maxReadDistance) pos = head.position + toPos.normalized * maxReadDistance;
                }
                // 1205i: 안내창이 벽·기계 속에 묻혀 반쯤 가려지지 않게 — 안내창 자리 근처에 물건이 있으면 그 앞으로 당겨 옴
                //  1208b: 안내창에서 먼 곳(눈 가까이)의 물건·손님 몸 때문에 눈앞까지 끌려오지 않게, 안내창 앞 buryCheck(m) 안의 물건만 봄
                {
                    var d = pos - head.position; float dist = d.magnitude;
                    if (dist > 0.05f)
                    {
                        var fl = d; fl.y = 0f; if (fl.sqrMagnitude < 1e-4f) fl = head.forward;
                        var rot = Quaternion.LookRotation(fl.normalized, Vector3.up);
                        float near = dist;
                        var ext = new Vector3(size.x * 0.5f, size.y * 0.5f, 0.01f) * Mathf.Clamp(dist / Mathf.Max(0.3f, readableDistance), 1f, maxScale);
                        foreach (var h in Physics.BoxCastAll(head.position, ext * 0.9f, d / dist, rot, dist + 0.05f, ~0, QueryTriggerInteraction.Ignore))
                        {
                            if (h.distance <= 0f || h.collider.transform.IsChildOf(head.root)) continue;
                            if (pinned && h.distance < dist - buryCheck) continue;
                            if (h.collider.GetComponentInParent<SimpleNPC>()) continue;
                            near = Mathf.Min(near, h.distance - 0.05f);
                        }
                        if (near < dist) pos = head.position + d / dist * Mathf.Max(0.32f, near);
                    }
                }
                var tr = root.transform;
                tr.position = pos;
                var lk = pos - head.position; lk.y = 0f;
                if (lk.sqrMagnitude > 0.0001f) tr.rotation = Quaternion.LookRotation(lk.normalized, Vector3.up);
                fixedScale = Mathf.Clamp(Vector3.Distance(head.position, pos) / Mathf.Max(0.3f, readableDistance), 1f, maxScale);
                return;
            }
            var fwd = head.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = head.up;
            fwd.Normalize();
            var dir = Quaternion.AngleAxis(-leftAngle, Vector3.up) * fwd;
            var target = head.position + dir * distance + Vector3.up * up;
            var t = root.transform;
            if (snap) { t.position = target; following = false; }
            else
            {
                var cur = t.position - head.position; cur.y = 0f;
                float ang = Vector3.Angle(cur, dir);
                float off = Vector3.Distance(t.position, target);
                if (ang > followAngle || off > 0.6f) following = true;
                if (following)
                {
                    t.position = Vector3.Lerp(t.position, target, 1f - Mathf.Exp(-followSpeed * Time.deltaTime));
                    if (Vector3.Distance(t.position, target) < 0.02f) following = false;
                }
            }
            var look = t.position - head.position;
            if (look.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
        }

        // ------------------------------------------------------------------
        void Build()
        {
            root = new GameObject("Panel");
            root.transform.SetParent(transform, false);

            backMat = Quad("Back", root.transform, new Vector3(0f, 0f, 0.004f), new Vector3(size.x, size.y, 0.002f));
            edgeMat = Quad("Edge", root.transform, new Vector3(-size.x * 0.5f + 0.004f, 0f, 0.002f), new Vector3(0.008f, size.y, 0.003f));

            body = Label("Body", root.transform, "", new Vector3(-size.x * 0.5f + 0.026f, 0f, -0.002f), 0.0032f, Color.white);
            body.anchor = TextAnchor.MiddleLeft; body.alignment = TextAlignment.Left; body.lineSpacing = 1.05f;

            pageLabel = Label("Page", root.transform, "", new Vector3(size.x * 0.5f - 0.02f, -size.y * 0.5f + 0.018f, -0.002f), 0.0018f, new Color(0.75f, 0.82f, 0.92f));
            pageLabel.anchor = TextAnchor.MiddleRight; pageLabel.alignment = TextAlignment.Right;
        }

        static Material Quad(string name, Transform p, Vector3 lp, Vector3 scale)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            Destroy(g.GetComponent<Collider>());   // 레이저·손을 막지 않음
            g.transform.SetParent(p, false);
            g.transform.localPosition = lp;
            g.transform.localScale = scale;
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return m;
        }

        static TextMesh Label(string name, Transform p, string s, Vector3 lp, float charSize, Color c)
        {
            var g = new GameObject(name);
            g.transform.SetParent(p, false);
            g.transform.localPosition = lp;
            var tm = g.AddComponent<TextMesh>();
            var font = KoreanFont.Get();
            tm.font = font;
            tm.text = s;
            tm.fontSize = 64;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = c;
            var mr = g.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.sortingOrder = 10;
            g.AddComponent<VRPark.Text3DFix>();
            return tm;
        }
    }
}
