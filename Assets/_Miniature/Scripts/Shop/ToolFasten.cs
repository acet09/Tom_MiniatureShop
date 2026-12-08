using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 1205f: 공구로 조이는 자리 (구조물 장착 → 공구 들기 → 공구로 수리 → 수리 완료).
    ///  - 장착된 부품 위에 볼트 머리 + 빛나는 고리가 생김
    ///  - 맞는 공구(공구 가방에서 꺼내 든 것)의 끝을 볼트에 대고 있으면 볼트가 돌며 조여지고 게이지가 참
    ///  - 다른 공구를 대면 "○○ 필요" 안내, 다 조이면 onDone
    /// </summary>
    public class ToolFasten : MonoBehaviour
    {
        public static readonly List<ToolFasten> Active = new List<ToolFasten>();

        public string label = "드라이버";
        public string[] keys = { "드라이버" };
        [Tooltip("공구 끝을 대고 있어야 하는 시간(초)")] public float seconds = 1.6f;
        [Tooltip("공구 끝이 이 거리(m) 안이면 조임")] public float reach = 0.09f;
        public System.Action onDone;
        [Tooltip("1208d: 단계형 수리 (있고 RepairActions.Enabled 면 진행을 이쪽이 맡음)")] public RepairAction action;
        public System.Func<bool> obsolete;   // 1208d: 참이면 남은 수리 정리 (미션이 이미 끝남)
        [Tooltip("1208: 공구 끝을 대고 트리거(클릭)해야 완료 (핀셋 장미창)")] public bool clickToFinish;
        [Tooltip("다 조이면 공구를 가방으로 돌려보냄")] public bool stowOnDone = true;

        // 1208: 공구별 마지막 트리거 시각 (클릭 완료 판정)
        static readonly Dictionary<XRGrabInteractable, float> lastActivate = new Dictionary<XRGrabInteractable, float>();
        static void HookActivate(XRGrabInteractable g)
        {
            if (!g || lastActivate.ContainsKey(g)) return;
            lastActivate[g] = -99f;
            g.activated.AddListener(_ => lastActivate[g] = Time.time);
        }
        static bool ClickedRecently(XRGrabInteractable g) => g && lastActivate.TryGetValue(g, out var t) && Time.time - t < 0.3f;
        float lastClickHint;

        public float Progress { get; private set; }
        public bool Engaged { get; private set; }
        public bool Finished { get; private set; }
        public Vector3 Position => transform.position;

        Transform bolt, ring;
        Material ringMat;
        float nextTick, lastWrongHint;
        Vector3 boltStart;

        public static ToolFasten Create(Vector3 pos, Vector3 outward, string label, string[] keys, System.Action onDone)
        {
            var go = new GameObject("ToolFasten (" + label + "로 조이기)");
            go.transform.position = pos;
            if (outward.sqrMagnitude < 1e-4f) outward = Vector3.up;
            go.transform.rotation = Quaternion.LookRotation(outward.normalized);
            var f = go.AddComponent<ToolFasten>();
            f.label = label; f.keys = keys; f.onDone = onDone;
            f.Build();
            return f;
        }

        void Build()
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            // 볼트 머리 (6각 느낌의 낮은 원기둥)
            bolt = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
            Destroy(bolt.GetComponent<Collider>());
            bolt.SetParent(transform, false);
            bolt.localRotation = Quaternion.Euler(90f, 0f, 0f);
            bolt.localScale = new Vector3(0.028f, 0.006f, 0.028f);
            bolt.localPosition = Vector3.forward * 0.012f;
            boltStart = bolt.localPosition;
            var bm = new Material(sh); bm.SetColor("_BaseColor", new Color(0.55f, 0.57f, 0.6f)); bm.SetFloat("_Metallic", 0.8f); bm.SetFloat("_Smoothness", 0.6f);
            bolt.GetComponent<Renderer>().sharedMaterial = bm;
            // 홈 (드라이버 자리 표시)
            var slot = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            Destroy(slot.GetComponent<Collider>());
            slot.SetParent(bolt, false);
            slot.localScale = new Vector3(0.75f, 1.2f, 0.15f);
            slot.localPosition = Vector3.up * 0.3f;
            var sm = new Material(sh); sm.SetColor("_BaseColor", new Color(0.15f, 0.15f, 0.17f));
            slot.GetComponent<Renderer>().sharedMaterial = sm;
            // 빛나는 고리 (어디에 공구를 대야 하는지)
            ring = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
            Destroy(ring.GetComponent<Collider>());
            ring.SetParent(transform, false);
            ring.localPosition = Vector3.forward * 0.012f;
            ring.localScale = Vector3.one * 0.06f;
            ringMat = new Material(unlit ? unlit : sh);
            ringMat.SetFloat("_Surface", 1f); ringMat.SetFloat("_Blend", 0f);
            ringMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            ringMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            ringMat.SetInt("_ZWrite", 0);
            ringMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            ringMat.renderQueue = 3000;
            ring.GetComponent<Renderer>().sharedMaterial = ringMat;
            ring.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (RepairCue.Minimal) BuildToolLabel();
        }

        // 1208c: 볼트 위에 필요한 공구 이름 (글 안내 대신) — 늘 사용자 쪽을 봄
        TextMesh toolLabel;
        void BuildToolLabel()
        {
            var g = new GameObject("ToolLabel (" + label + ")");
            g.transform.SetParent(transform, false);
            toolLabel = g.AddComponent<TextMesh>();
            var font = KoreanFont.Get();
            toolLabel.font = font;
            toolLabel.text = label;
            toolLabel.fontSize = 64;
            toolLabel.characterSize = 0.0024f;
            toolLabel.anchor = TextAnchor.LowerCenter;
            toolLabel.alignment = TextAlignment.Center;
            toolLabel.color = new Color(1f, 0.88f, 0.35f);
            var mr = g.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.sortingOrder = 15;
            g.AddComponent<VRPark.Text3DFix>();
            PlaceLabel();
        }
        void PlaceLabel()
        {
            if (!toolLabel) return;
            var t = toolLabel.transform;
            var cam = Camera.main;
            // 1208c: 멀어도 같은 크기로 읽히게 거리만큼 키움 (0.5m 기준, 0.6~5배)
            float k = cam ? Mathf.Clamp(Vector3.Distance(cam.transform.position, transform.position) / 0.5f, 0.6f, 5f) : 1f;
            t.localScale = Vector3.one * k;
            t.position = transform.position + Vector3.up * (0.04f * k);
            if (!cam) return;
            var d = t.position - cam.transform.position; d.y = 0f;
            if (d.sqrMagnitude > 1e-6f) t.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }
        float engagedFor; bool clickHinted;

        void OnEnable() { Active.Add(this); }
        void OnDisable() { Active.Remove(this); }

        /// 들고 있는 공구 끝이 볼트에 닿았는지
        static bool Touching(XRGrabInteractable g, Vector3 p, float reach)
        {
            if (!g || !g.isSelected) return false;
            foreach (var r in g.GetComponentsInChildren<Renderer>())
                if (r.enabled && r.bounds.SqrDistance(p) < reach * reach) return true;
            return false;
        }

        /// 1208d: 볼트 머리 숨김 (레버처럼 볼트가 없는 수리)
        public void HideBolt() { if (bolt) bolt.gameObject.SetActive(false); }

        void Update()
        {
            if (Finished) return;
            if (obsolete != null && obsolete()) { Finished = true; Destroy(gameObject); return; }   // 1208d: 미션이 이미 끝났으면 남은 수리 정리
            if (action && RepairActions.Enabled)
            {
                // 1208d: 단계형 수리 — 진행은 action, 여기는 고리·공구 이름만 따라감
                Engaged = action.Engaged; Progress = action.Progress;
                label = action.Label; keys = action.Keys;
                if (toolLabel && toolLabel.text != label) toolLabel.text = label;
                transform.position = action.Point - transform.forward * 0.012f;
                PlaceLabel();
                float pl = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
                var ca = Color.Lerp(new Color(1f, 0.85f, 0.2f), new Color(0.4f, 1f, 0.45f), Progress);
                ca.a = Engaged ? 0.55f : Mathf.Lerp(0.25f, 0.5f, pl);
                ringMat.SetColor("_BaseColor", ca);
                ring.localScale = Vector3.one * Mathf.Lerp(0.06f, 0.04f, Progress) * (Engaged ? 1.1f : 1f);
                return;
            }
            var bag = ToolBag.Instance;
            var p = transform.position + transform.forward * 0.012f;
            Engaged = false;
            XRGrabInteractable engagedTool = null;
            if (bag)
                foreach (var g in bag.AllTools())
                {
                    if (clickToFinish) HookActivate(g);
                    if (!Touching(g, p, reach)) continue;
                    if (ToolBag.NameMatch(g.name, keys)) { Engaged = true; engagedTool = g; break; }
                    if (Time.time - lastWrongHint > 3f) { lastWrongHint = Time.time; ToolGate.Hint(label); }
                }

            if (clickToFinish)
            {
                // 1208: 대고 있는 동안 게이지는 반쯤 차 있고, 트리거를 누르는 순간 완료
                Progress = Engaged ? Mathf.Min(0.5f, Progress + Time.deltaTime * 3f) : Mathf.Max(0f, Progress - Time.deltaTime * 2f);
                if (Engaged && Time.time >= nextTick) { nextTick = Time.time + 0.5f; XRFeedback.PulseBoth(0.12f, 0.03f); }
                engagedFor = Engaged ? engagedFor + Time.deltaTime : 0f;
                if (RepairCue.Minimal)
                {
                    // 1208c: 대고 2초 동안 트리거를 안 누르면 한 번만
                    if (!clickHinted && engagedFor > 2f) { clickHinted = true; HintToast.Show("트리거를 눌러 고정해요", 2.5f); }
                }
                else if (Engaged && Time.time - lastClickHint > 4f) { lastClickHint = Time.time; HintToast.Show("트리거를 눌러 " + label + "으로 고정하세요", 2.5f); }
                if (Engaged && ClickedRecently(engagedTool)) Finish();
            }
            else if (Engaged)
            {
                Progress = Mathf.Min(1f, Progress + Time.deltaTime / Mathf.Max(0.1f, seconds));
                if (Time.time >= nextTick)
                {
                    nextTick = Time.time + 0.22f;
                    ShopSfx.PlayAt(ShopSfx.Lock, p, 0.55f);
                    XRFeedback.PulseBoth(0.25f, 0.05f);
                }
                if (Progress >= 1f) Finish();
            }

            PlaceLabel();
            // 볼트가 돌면서 조금씩 들어감, 고리는 조일수록 노랑 → 초록
            bolt.localRotation = Quaternion.Euler(90f, Progress * 900f, 0f);
            bolt.localPosition = boltStart - Vector3.forward * (0.008f * Progress);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
            var c = Color.Lerp(new Color(1f, 0.85f, 0.2f), new Color(0.4f, 1f, 0.45f), Progress);
            c.a = Engaged ? 0.55f : Mathf.Lerp(0.25f, 0.5f, pulse);
            ringMat.SetColor("_BaseColor", c);
            ring.localScale = Vector3.one * Mathf.Lerp(0.06f, 0.035f, Progress) * (Engaged ? 1.1f : 1f);
        }

        /// 다 조임 (자동 시연이 공구를 못 대는 경우에도 이걸로 마무리)
        public void Finish()
        {
            if (Finished) return;
            Finished = true; Progress = 1f;
            ShopSfx.PlayAt(ShopSfx.Metal, transform.position, 0.8f);
            XRFeedback.PulseBoth(0.6f, 0.12f);
            if (ring) ring.gameObject.SetActive(false);
            if (toolLabel) toolLabel.gameObject.SetActive(false);
            if (RepairCue.Minimal) RepairCue.Burst(transform.position, 0.8f, false);   // 1208c: 완료 반짝임 (소리는 위 Metal)
            try { onDone?.Invoke(); } catch (System.Exception e) { Debug.LogException(e); }
            if (stowOnDone && ToolBag.Instance) ToolBag.Instance.StowHeld(keys);   // 1205h: 다 조인 공구는 가방으로
            Destroy(gameObject, 0.8f);
        }
    }
}
