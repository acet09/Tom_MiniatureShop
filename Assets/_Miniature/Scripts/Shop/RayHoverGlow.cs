using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace Miniature
{
    /// <summary>
    /// 1208: 컨트롤러 레이저가 '스토리 진행용 미니어처 오브젝트'에 닿았는지 바로 보이게.
    ///  · 잡을 수 있음  → 레이저 하늘색 + 끝에 하늘색 점 + 오브젝트가 하늘색으로 빛남 + 짧은 진동
    ///  · 닿았지만 지금 못 잡음(핀셋 필요 · 먼저 고정할 장미창 있음) → 주황색 + 점 옆에 이유 글자
    ///  · 대상: 성당·비행선·석상·다리·성벽 부품, 수리 파츠, 공구 가방 공구 (일반 소품은 그대로)
    ///  태신 파일은 안 고침 — 컴포넌트 이름으로만 구분.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class RayHoverGlow : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<RayHoverGlow>()) return;
            new GameObject("RayHoverGlow (레이저 닿음 표시)").AddComponent<RayHoverGlow>();
        }

        public Color okColor = new Color(0.35f, 0.85f, 1f, 1f);
        public Color blockedColor = new Color(1f, 0.55f, 0.15f, 1f);
        public float glowStrength = 0.6f;
        public float reticleSize = 0.018f;

        static readonly HashSet<string> StoryTypes = new HashSet<string>
        { "AssemblyPiece", "AirshipPiece", "StatuePiece", "StoneBridgePiece", "HouseWallPiece", "RepairPart" };

        class Hand
        {
            public NearFarInteractor nf;
            public CurveVisualController visual;
            public LineRenderer line;
            public Transform reticle; public Material reticleMat;
            public TextMesh label;
            public XRBaseInteractable target; public bool blocked; public bool far;
            public object hoverProps; public Gradient origGrad; public bool origAdjust; public bool tinted;
        }

        // XRI CurveVisualController 의 '호버 중' 라인 설정(LineProperties.gradient)을 바꿔 레이저 색을 칠함
        static readonly System.Reflection.BindingFlags BF = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        static void SetMember(object o, string name, object v)
        {
            var t = o.GetType();
            var f = t.GetField(name, BF); if (f != null) { f.SetValue(o, v); return; }
            var p = t.GetProperty(name, BF); if (p != null && p.CanWrite) p.SetValue(o, v, null);
        }
        static object GetMember(object o, string name)
        {
            var t = o.GetType();
            var f = t.GetField(name, BF); if (f != null) return f.GetValue(o);
            var p = t.GetProperty(name, BF); return p != null ? p.GetValue(o, null) : null;
        }
        void Tint(Hand h, Color? c)
        {
            if (h.hoverProps == null) return;
            if (c.HasValue)
            {
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(c.Value, 0f), new GradientColorKey(c.Value, 1f) },
                          new[] { new GradientAlphaKey(0.5f, 0f), new GradientAlphaKey(1f, 1f) });
                SetMember(h.hoverProps, "adjustGradient", true);
                SetMember(h.hoverProps, "gradient", g);
                h.tinted = true;
            }
            else if (h.tinted)
            {
                SetMember(h.hoverProps, "adjustGradient", h.origAdjust);
                if (h.origGrad != null) SetMember(h.hoverProps, "gradient", h.origGrad);
                h.tinted = false;
            }
        }

        readonly List<Hand> hands = new List<Hand>();
        readonly Dictionary<XRBaseInteractable, Material[]> glowMats = new Dictionary<XRBaseInteractable, Material[]>();
        readonly Dictionary<Material, Color> baseEmission = new Dictionary<Material, Color>();
        readonly Dictionary<Material, Texture> baseEmissionMap = new Dictionary<Material, Texture>();   // 아틀라스 발광맵이면 색이 어두워져서 강조 중에는 뺌
        readonly HashSet<XRBaseInteractable> glowingNow = new HashSet<XRBaseInteractable>();
        readonly HashSet<XRBaseInteractable> glowingPrev = new HashSet<XRBaseInteractable>();
        float rescan;

        void OnDisable() { foreach (var h in hands) Tint(h, null); }

        void Rescan()
        {
            foreach (var nf in FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None))
            {
                if (hands.Exists(h => h.nf == nf)) continue;
                var h = new Hand { nf = nf };
                var root = nf.transform.parent ? nf.transform.parent : nf.transform;
                h.visual = root.GetComponentInChildren<CurveVisualController>(true);
                h.line = h.visual ? h.visual.GetComponent<LineRenderer>() : null;
                if (!h.line) h.line = root.GetComponentInChildren<LineRenderer>(true);
                if (h.visual)
                {
                    var fi = typeof(CurveVisualController).GetField("m_HoverHitProperties", BF);
                    h.hoverProps = fi != null ? fi.GetValue(h.visual) : null;
                    if (h.hoverProps != null)
                    {
                        h.origGrad = GetMember(h.hoverProps, "gradient") as Gradient;
                        var a = GetMember(h.hoverProps, "adjustGradient"); h.origAdjust = a is bool b && b;
                    }
                }
                MakeReticle(h);
                hands.Add(h);
            }
            hands.RemoveAll(h => !h.nf);
        }

        void MakeReticle(Hand h)
        {
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(s.GetComponent<Collider>());
            s.name = "Reticle (레이저 끝)";
            h.reticle = s.transform;
            h.reticle.localScale = Vector3.one * reticleSize;
            h.reticleMat = new Material(unlit ? unlit : Shader.Find("Standard"));
            h.reticleMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            h.reticleMat.renderQueue = 3990;
            var r = s.GetComponent<Renderer>();
            r.sharedMaterial = h.reticleMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.SetActive(false);

            var g = new GameObject("Reticle Label");
            g.transform.SetParent(h.reticle, false);
            h.label = g.AddComponent<TextMesh>();
            var font = KoreanFont.Get();
            h.label.font = font; h.label.fontSize = 64; h.label.characterSize = 0.06f;
            h.label.anchor = TextAnchor.LowerCenter; h.label.alignment = TextAlignment.Center;
            h.label.color = blockedColor;
            var mr = g.GetComponent<MeshRenderer>(); mr.sharedMaterial = font.material; mr.sortingOrder = 20;
            g.AddComponent<VRPark.Text3DFix>();
            g.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            g.SetActive(false);
        }

        /// 스토리 진행용 대상인지 (+ 지금 못 잡는 이유)
        static bool IsStory(XRBaseInteractable it, out string blockReason)
        {
            blockReason = null;
            if (!it || !it.isActiveAndEnabled) return false;
            bool story = false;
            foreach (var mb in it.GetComponents<MonoBehaviour>())
                if (mb && StoryTypes.Contains(mb.GetType().Name)) { story = true; break; }
            if (!story && it is XRGrabInteractable g && ToolBag.Instance)
                foreach (var t in ToolBag.Instance.AllTools()) if (t == g) { story = true; break; }
            if (!story) return false;
            var tag = it.GetComponent<ToolGateTag>();
            if (tag && !ToolBag.Holding(tag.keys)) blockReason = tag.label == "핀셋" ? "" : tag.label + " 필요";   // 1208d: 장미창은 글자 없이 주황색만
            else if (RepairFasten.BlockedByPending(it)) blockReason = "먼저 장미창 고정";
            return true;
        }

        void Update()
        {
            rescan -= Time.deltaTime;
            if (rescan <= 0f) { rescan = 1f; Rescan(); }

            glowingPrev.Clear(); foreach (var g in glowingNow) glowingPrev.Add(g);
            glowingNow.Clear();
            foreach (var h in hands)
            {
                if (!h.nf) continue;
                XRBaseInteractable best = null; string reason = null;
                if (h.nf.isActiveAndEnabled && !h.nf.hasSelection)
                    foreach (var hv in h.nf.interactablesHovered)
                        if (hv is XRBaseInteractable bi && IsStory(bi, out var why)) { best = bi; reason = why; break; }
                bool changed = best != h.target;
                h.target = best; h.blocked = reason != null;
                if (best)
                {
                    glowingNow.Add(best);
                    if (changed) XRFeedback.Pulse(h.nf, h.blocked ? 0.08f : 0.2f, h.blocked ? 0.02f : 0.04f);
                    SetGlow(best, h.blocked ? blockedColor : okColor);
                }
                // 레이저 끝 점: 멀리서(레이) 가리킬 때만
                bool show = false; Vector3 end = Vector3.zero;
                if (best && h.nf.TryGetCurveEndPoint(out end, false, false) != EndPointType.None)
                    show = (end - h.nf.transform.position).sqrMagnitude > 0.2f * 0.2f;
                h.far = show;
                Tint(h, best ? (h.blocked ? blockedColor : okColor) : (Color?)null);
                if (h.reticle)
                {
                    h.reticle.gameObject.SetActive(show);
                    if (show)
                    {
                        h.reticle.position = end;
                        var cam = Camera.main;
                        if (cam) h.reticle.rotation = Quaternion.LookRotation(end - cam.transform.position);
                        float d = cam ? Vector3.Distance(cam.transform.position, end) : 1f;
                        h.reticle.localScale = Vector3.one * reticleSize * Mathf.Clamp(d, 0.5f, 3f) * (0.85f + 0.15f * Mathf.Sin(Time.time * 8f));
                        var c = h.blocked ? blockedColor : okColor;
                        h.reticleMat.SetColor("_BaseColor", c); h.reticleMat.color = c;
                        h.label.gameObject.SetActive(h.blocked);
                        if (h.blocked) { h.label.text = reason; h.label.color = blockedColor; }
                    }
                }
            }
            foreach (var g in glowingPrev) if (!glowingNow.Contains(g)) ClearGlow(g);
        }

        void SetGlow(XRBaseInteractable it, Color c)
        {
            if (!glowMats.TryGetValue(it, out var mats))
            {
                var list = new List<Material>();
                foreach (var r in it.GetComponentsInChildren<Renderer>())
                {
                    if (r is LineRenderer || r is ParticleSystemRenderer || r.GetComponent<TextMesh>()) continue;
                    foreach (var m in r.materials)
                    {
                        if (!m || !m.HasProperty("_EmissionColor")) continue;
                        if (!baseEmission.ContainsKey(m)) baseEmission[m] = m.IsKeywordEnabled("_EMISSION") ? m.GetColor("_EmissionColor") : Color.black;
                        if (!baseEmissionMap.ContainsKey(m)) baseEmissionMap[m] = m.HasProperty("_EmissionMap") ? m.GetTexture("_EmissionMap") : null;
                        list.Add(m);
                    }
                }
                mats = list.ToArray(); glowMats[it] = mats;
            }
            float k = glowStrength * (0.75f + 0.25f * Mathf.Sin(Time.time * 6f));
            foreach (var m in mats) if (m) { m.EnableKeyword("_EMISSION"); if (baseEmissionMap.TryGetValue(m, out var tx) && tx) m.SetTexture("_EmissionMap", null); m.SetColor("_EmissionColor", c * k); }   // 기본 노란 강조(HoverGlow)와 섞이지 않게 덮어씀
        }

        void ClearGlow(XRBaseInteractable it)
        {
            if (!it || !glowMats.TryGetValue(it, out var mats)) return;
            foreach (var m in mats)
            {
                if (!m) continue;
                if (baseEmission.TryGetValue(m, out var b)) m.SetColor("_EmissionColor", b);
                if (baseEmissionMap.TryGetValue(m, out var tx) && tx) m.SetTexture("_EmissionMap", tx);
            }
            // 기본 강조(HoverGlow)가 있으면 그쪽이 다시 칠하게 함
            foreach (var hg in it.GetComponentsInChildren<HoverGlow>())
            {
                var f = typeof(HoverGlow).GetField("last", BF);
                if (f != null) f.SetValue(hg, -1f);
            }
        }
    }
}
