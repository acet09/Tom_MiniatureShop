using UnityEngine;
using VRPark;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Miniature
{
    /// <summary>
    /// 3인칭 관전 카메라 (모니터·녹화 화면 전용 — 헤드셋은 계속 1인칭).
    /// V = 시점 바꾸기 : 1인칭 → 3인칭(뒤) → 3인칭(옆) → 3인칭(앞) → 1인칭
    /// 헤드셋 화면의 안내·목표·페이드를 이 화면에도 따라 그린다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class SpectatorCamera : MonoBehaviour
    {
        public enum Mode { FirstPerson, Behind, Side, Front }
        public Mode mode = Mode.FirstPerson;
        public TomAvatar target;
        public float distance = 2.3f, height = 0.75f, smooth = 0.25f;
        public Shader overlayShader;
        [Tooltip("가게 안 공간 (톰이 이 안에 있으면 카메라도 이 안으로 제한, 거리 짧게)")]
        public Bounds indoor = new Bounds(new Vector3(0f, 1.55f, 0f), new Vector3(9.6f, 2.4f, 5.6f));
        public float indoorDistance = 1.7f, indoorHeight = 0.55f;

        static readonly string[] Names = { "1인칭", "3인칭 · 뒤", "3인칭 · 옆", "3인칭 · 앞" };

        Camera cam;
        Vector3 vel, lastHead;
        bool snap = true;
        Material fadeMat, msgBgMat;
        Transform fadeQ, msgRoot, msgBg, goalRoot, goalBg;
        TextMesh msg, goal, modeLabel;
        float modeLabelT;
        int blockMask;

        void Awake()
        {
            cam = GetComponent<Camera>();
            // URP: 헤드셋(XR)으로는 그리지 않고 모니터에만
            var ucd = GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (ucd) ucd.allowXRRendering = false;
            int avatar = LayerMask.NameToLayer("ThirdPerson");
            blockMask = ~((1 << 5) | (avatar >= 0 ? 1 << avatar : 0) | (1 << 2));
            BuildOverlay(avatar >= 0 ? avatar : 0);
            Apply();
        }

        public void SetMode(Mode m)
        {
            mode = m;
            snap = true;
            modeLabelT = 2f;
            Apply();
        }

        void Apply()
        {
            cam.enabled = mode != Mode.FirstPerson;
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.vKey.wasPressedThisFrame)
            {
                SetMode((Mode)(((int)mode + 1) % 4));
                if (mode == Mode.FirstPerson) GuideMessage.Show("시점: 1인칭", 1.5f, true);
            }
#endif
        }

        void LateUpdate()
        {
            if (!target) target = TomAvatar.Instance;
            if (mode == Mode.FirstPerson || !target || !target.head) return;

            var t = target.transform;
            var head = target.head.position + Vector3.up * 0.1f;
            bool inside = indoor.Contains(new Vector3(t.position.x, indoor.center.y, t.position.z));
            float d = inside ? indoorDistance : distance, hgt = inside ? indoorHeight : height;
            Vector3 want = mode switch
            {
                Mode.Side => head + t.right * (d * 0.9f) + Vector3.up * 0.25f - t.forward * 0.3f,
                Mode.Front => head + t.forward * (d * 0.9f) + Vector3.up * 0.1f,
                _ => head - t.forward * d + Vector3.up * hgt,
            };
            // 벽에 막히면 앞으로 당김
            var dir = want - head;
            if (Physics.SphereCast(head, 0.12f, dir.normalized, out var hit, dir.magnitude, blockMask, QueryTriggerInteraction.Ignore))
                want = head + dir.normalized * Mathf.Max(0.3f, hit.distance - 0.05f);
            if (inside)
            {
                var mn = indoor.min + Vector3.one * 0.2f;
                var mx = indoor.max - Vector3.one * 0.2f;
                want = new Vector3(Mathf.Clamp(want.x, mn.x, mx.x), Mathf.Clamp(want.y, mn.y, mx.y), Mathf.Clamp(want.z, mn.z, mx.z));
            }

            if (snap || (head - lastHead).sqrMagnitude > 9f)
            {
                transform.position = want;
                vel = Vector3.zero;
                snap = false;
            }
            else transform.position = Vector3.SmoothDamp(transform.position, want, ref vel, smooth);
            lastHead = head;
            var look = head + Vector3.down * (mode == Mode.Behind ? 0.25f : 0.1f) - transform.position;
            if (look.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(look);

            UpdateOverlay();
        }

        // ------------------------------------------------------------------
        // 화면 위 표시 (자막·목표·페이드)
        // ------------------------------------------------------------------
        void UpdateOverlay()
        {
            float fa = MiniatureTravel.FadeAlpha;
            fadeMat.SetColor("_BaseColor", new Color(0f, 0f, 0f, fa));
            fadeQ.gameObject.SetActive(fa > 0.001f);

            float a = GuideMessage.CurrentAlpha;
            msgRoot.gameObject.SetActive(a > 0.01f);
            if (a > 0.01f)
            {
                msg.text = GuideMessage.CurrentText;
                var c = GuideMessage.CurrentPositive ? new Color(0.75f, 1f, 0.7f) : new Color(1f, 0.85f, 0.55f);
                c.a = a;
                msg.color = c;
                var lines = msg.text.Split('\n');
                int max = 0;
                foreach (var l in lines) max = Mathf.Max(max, l.Length);
                msgBg.localScale = new Vector3(0.02f * max + 0.05f, 0.037f * lines.Length + 0.025f, 1f);
                msgBgMat.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.08f, 0.6f * a));
            }

            var hud = GoalHud.Instance;
            bool showGoal = hud && hud.Visible && !string.IsNullOrEmpty(hud.CurrentText);
            goalRoot.gameObject.SetActive(showGoal);
            if (showGoal && goal.text != hud.CurrentText)
            {
                goal.text = hud.CurrentText;
                var gl = goal.text.Split('\n');
                int gm = 0;
                foreach (var l in gl) gm = Mathf.Max(gm, System.Text.RegularExpressions.Regex.Replace(l, "<.*?>", "").Length);
                float gw = 0.0125f * gm + 0.02f, gh = 0.0225f * gl.Length + 0.015f;
                goalBg.localScale = new Vector3(gw, gh, 1f);
                goalBg.localPosition = new Vector3(gw * 0.5f - 0.008f, -gh * 0.5f + 0.008f, 0.001f);
            }

            modeLabelT -= Time.deltaTime;
            modeLabel.gameObject.SetActive(modeLabelT > 0f);
            if (modeLabelT > 0f) modeLabel.text = "시점: " + Names[(int)mode] + "   (V)";
        }

        void BuildOverlay(int layer)
        {
            if (!overlayShader) overlayShader = Shader.Find("VRPark/HudOverlay");
            var font = Miniature.KoreanFont.Get();
            const float z = 0.5f;
            float h = 2f * z * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float w = h * 1.78f;

            Transform Quad(string n, Transform p, Vector3 lp, Vector3 sc, Material m)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.name = n;
                q.transform.SetParent(p, false);
                q.transform.localPosition = lp;
                q.transform.localScale = sc;
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return q.transform;
            }
            TextMesh Text(string n, Transform p, Vector3 lp, float size, TextAnchor anchor, int queue)
            {
                var g = new GameObject(n);
                g.transform.SetParent(p, false);
                g.transform.localPosition = lp;
                var tm = g.AddComponent<TextMesh>();
                tm.font = font;
                tm.fontSize = 64;
                tm.characterSize = size;
                tm.anchor = anchor;
                tm.alignment = anchor == TextAnchor.UpperLeft ? TextAlignment.Left : TextAlignment.Center;
                tm.richText = true;
                tm.color = new Color(1f, 0.95f, 0.85f);
                g.GetComponent<MeshRenderer>().sharedMaterial = new Material(overlayShader) { renderQueue = queue, mainTexture = font.material.mainTexture };
                g.AddComponent<Text3DFix>();
                return tm;
            }

            fadeMat = new Material(overlayShader) { renderQueue = 4020 };
            fadeQ = Quad("Fade", transform, new Vector3(0f, 0f, z * 0.9f), new Vector3(w * 1.2f, h * 1.2f, 1f), fadeMat);

            msgRoot = new GameObject("Subtitle").transform;
            msgRoot.SetParent(transform, false);
            msgRoot.localPosition = new Vector3(0f, -h * 0.3f, z);
            msgBgMat = new Material(overlayShader) { renderQueue = 4010 };
            msgBg = Quad("Bg", msgRoot, new Vector3(0f, 0f, 0.001f), Vector3.one * 0.1f, msgBgMat);
            msg = Text("Text", msgRoot, Vector3.zero, 0.0022f, TextAnchor.MiddleCenter, 4011);

            goalRoot = new GameObject("Goal").transform;
            goalRoot.SetParent(transform, false);
            goalRoot.localPosition = new Vector3(-w * 0.47f, h * 0.45f, z);
            var gbm = new Material(overlayShader) { renderQueue = 4010 };
            gbm.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.08f, 0.55f));
            goalBg = Quad("Bg", goalRoot, new Vector3(0.075f, -0.05f, 0.001f), new Vector3(0.16f, 0.11f, 1f), gbm);
            goal = Text("Text", goalRoot, Vector3.zero, 0.0014f, TextAnchor.UpperLeft, 4011);

            modeLabel = Text("Mode", transform, new Vector3(w * 0.42f, h * 0.44f, z), 0.0011f, TextAnchor.UpperRight, 4011);
            modeLabel.alignment = TextAlignment.Right;

            foreach (var tr in GetComponentsInChildren<Transform>(true))
                if (tr != transform) tr.gameObject.layer = layer;
        }
    }
}
