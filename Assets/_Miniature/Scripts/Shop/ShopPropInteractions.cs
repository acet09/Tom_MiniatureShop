using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 1204b: 가게 안 소품을 모두 상호작용 가능하게 (씬은 바꾸지 않음, Play 때 자동으로 붙음).
    /// - 불빛이 있는 소품(랜턴·스탠드·조명): 가리키고 트리거 → 켜기/끄기
    /// - 작은 소품(0.6m 이하): 잡아서 들 수 있음. 놓으면 떨어지고, 바닥 밑으로 빠지거나 오래 방치되면 제자리로 돌아옴
    /// - 큰 구조물(진열장·선반 등): 가리키고 트리거 → 살짝 흔들리며 소리 (반응)
    /// 이미 상호작용이 있는 것(스토리 물건, 태신 에셋, 라디오·스위치 등)은 건드리지 않음.
    /// </summary>
    public class ShopPropInteractions : MonoBehaviour
    {
        static readonly string[] Roots =
        {
            "--WORKSHOP 소품 (Props)--",
            "--THEME (톰의 공방 테마)--/Workbench Props (작업대 소품)",
            "--진열 모형 (Miniature Models)--",
        };
        static readonly string[] BigRoots =
        {
            "--WORKSHOP (수리점)--/DisplayCase_A (상품진열장 A)",
            "--WORKSHOP (수리점)--/DisplayCase_B (상품진열장 B)",
        };

        [Tooltip("이 크기(m) 이하는 잡을 수 있는 소품")] public float grabMaxSize = 0.6f;
        [Tooltip("이 크기(m)보다 큰 건 반응도 붙이지 않음 (통로 막힘 방지)")] public float maxReactSize = 3f;
        public bool lightsToggle = true, smallGrab = true;
        [Tooltip("1205: 진열장 같은 큰 구조물 흔들림 반응 — 레이를 크게 가로막고 노란 박스가 떠서 끔")] public bool bigReact = false;
        [Tooltip("1205: 스토리와 상관없는 소품에도 레이 닿으면 노란 강조 — 스토리 흐름 대상만 강조하도록 기본 끔")] public bool showHoverGlow = false;

        public int LightCount { get; private set; }
        public int GrabCount { get; private set; }
        public int ReactCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!GameObject.Find(Roots[0])) return; // 가게 씬에서만
            if (FindAnyObjectByType<ShopPropInteractions>()) return;
            new GameObject("ShopPropInteractions (소품 상호작용)").AddComponent<ShopPropInteractions>();
        }

        void Start()
        {
            foreach (var path in Roots)
            {
                var root = GameObject.Find(path);
                if (!root) continue;
                foreach (var item in Items(root.transform)) Setup(item, false);
            }
            if (bigReact)
                foreach (var path in BigRoots)
                {
                    var g = GameObject.Find(path);
                    if (g) Setup(g.transform, true);
                }
            Debug.Log($"[소품 상호작용] 불 켜고 끄기 {LightCount} · 잡기 {GrabCount} · 반응 {ReactCount}");
        }

        /// 정리용 그룹("1_수리 작업 구역", "진열장 A — …")은 펼쳐서 실제 소품 단위로
        static IEnumerable<Transform> Items(Transform root)
        {
            foreach (Transform c in root)
            {
                if (IsGroup(c)) { foreach (var x in Items(c)) yield return x; }
                else yield return c;
            }
        }

        static bool IsGroup(Transform c)
        {
            if (c.GetComponent<Renderer>() || c.GetComponent<Light>() || c.childCount == 0) return false;
            var n = c.name;
            return (n.Length > 1 && char.IsDigit(n[0]) && n.Contains("_")) || n.StartsWith("진열장 ");
        }

        /// 가구의 일부(선반판·기둥·받침 등)는 들지 않고 흔들림 반응만
        static readonly string[] PartNames = { "Bracket", "LED", "Shelf", "Plank", "Post", "Board", "Back", "Trim", "Cord", "Sign", "Rim", "Leg", "Frame", "Poster", "Wall" };
        static bool IsPart(Transform t)
        {
            foreach (var p in PartNames) if (t.name.Contains(p)) return true;
            return false;
        }

        static bool HasLight(Transform t) => t.GetComponentInChildren<Light>(true);

        static bool Taken(Transform t)
        {
            if (t.GetComponentInParent<XRBaseInteractable>(true) || t.GetComponentInChildren<XRBaseInteractable>(true)) return true;
            if (t.GetComponentInChildren<MarkerGlow>(true)) return true;
            var p = t; while (p) { if (p.name.Contains("Taesin") || p.name.StartsWith("P_A_") || p.name.StartsWith("P_B_")) return true; p = p.parent; }
            return false;
        }

        void Setup(Transform t, bool big)
        {
            if (!t || !t.gameObject.activeInHierarchy || Taken(t)) return;
            if (!TryBounds(t, out var b)) return;
            if (lightsToggle && HasLight(t)) { AddLightToggle(t, b); return; }
            float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
            if (!big && smallGrab && size <= grabMaxSize && !IsPart(t)) { AddGrab(t, b); return; }
            // 1204i 안전장치: 3m 넘는 건 소품이 아니라 묶음(그룹)이거나 벽·바닥 → 충돌 상자를 붙이면 통로(문)를 막음
            if (!big && size > maxReactSize) return;
            if (bigReact) AddReact(t, b);
        }

        static bool TryBounds(Transform t, out Bounds b)
        {
            b = default; bool any = false;
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is LineRenderer || r.GetComponent<TextMesh>()) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any;
        }

        /// 렌더러 범위를 감싸는 BoxCollider (대상 로컬 좌표). 기존 콜라이더가 없을 때만
        static void EnsureCollider(Transform t, Bounds wb, bool forGrab)
        {
            var own = t.GetComponentsInChildren<Collider>();
            bool hasSolid = false;
            foreach (var c in own) if (c.enabled && !c.isTrigger) hasSolid = true;
            if (forGrab)
            {
                // 잡는 물건: 볼록하지 않은 메시 콜라이더는 물리와 같이 못 쓰므로 끄고 상자 하나로
                foreach (var c in own) if (c is MeshCollider mc && !mc.convex) { c.enabled = false; hasSolid = false; }
                if (hasSolid) return;
            }
            else if (own.Length > 0) return;
            var box = t.gameObject.AddComponent<BoxCollider>();
            var ls = t.lossyScale;
            box.center = t.InverseTransformPoint(wb.center);
            var sz = new Vector3(wb.size.x / Mathf.Max(1e-4f, Mathf.Abs(ls.x)), wb.size.y / Mathf.Max(1e-4f, Mathf.Abs(ls.y)), wb.size.z / Mathf.Max(1e-4f, Mathf.Abs(ls.z)));
            // 회전된 물건은 월드 범위가 커지므로 회전을 되돌린 크기로 근사
            if (t.rotation != Quaternion.identity) sz = Abs(Quaternion.Inverse(t.rotation) * sz);
            box.size = Vector3.Max(sz, Vector3.one * 0.02f);
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        void AddLightToggle(Transform t, Bounds b)
        {
            EnsureCollider(t, b, false);
            var inter = t.gameObject.AddComponent<XRSimpleInteractable>();
            var lt = t.gameObject.AddComponent<PropLightToggle>();
            inter.selectEntered.AddListener(_ => lt.Toggle());
            AddGlow(t);
            LightCount++;
        }

        void AddGrab(Transform t, Bounds b)
        {
            EnsureCollider(t, b, true);
            var rb = t.GetComponent<Rigidbody>();
            if (!rb) rb = t.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var g = t.gameObject.AddComponent<XRGrabInteractable>();
            g.movementType = XRBaseInteractable.MovementType.Instantaneous;
            g.throwOnDetach = true;
            g.useDynamicAttach = true;
            t.gameObject.AddComponent<PropHome>().Init(g, rb);
            AddGlow(t);
            GrabCount++;
        }

        void AddReact(Transform t, Bounds b)
        {
            EnsureCollider(t, b, false);
            var inter = t.gameObject.AddComponent<XRSimpleInteractable>();
            var w = t.gameObject.AddComponent<PropWobble>();
            inter.selectEntered.AddListener(_ => w.Wobble());
            AddGlow(t);
            ReactCount++;
        }

        void AddGlow(Transform t)
        {
            if (!showHoverGlow) return;
            if (!t.GetComponent<HoverGlow>()) t.gameObject.AddComponent<HoverGlow>();
        }
    }

    /// 소품 불 켜기/끄기 (빛 + 빛나는 재질)
    public class PropLightToggle : MonoBehaviour
    {
        Light[] lights; float[] intensity;
        Renderer[] glowR; MaterialPropertyBlock mpb;
        public bool IsOn { get; private set; } = true;

        void Awake()
        {
            lights = GetComponentsInChildren<Light>(true);
            intensity = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) intensity[i] = lights[i].intensity;
            IsOn = false; foreach (var l in lights) if (l.enabled && l.gameObject.activeInHierarchy) IsOn = true;
            var list = new List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m && m.IsKeywordEnabled("_EMISSION")) { list.Add(r); break; }
            glowR = list.ToArray();
            mpb = new MaterialPropertyBlock();
        }

        public void Toggle() => Set(!IsOn);

        public void Set(bool on)
        {
            IsOn = on;
            StopAllCoroutines();
            StartCoroutine(Fade(on));
            ShopSfx.Play(ShopSfx.Click, 0.6f);
            XRFeedback.PulseBoth(0.25f, 0.05f);
            foreach (var r in glowR)
            {
                r.GetPropertyBlock(mpb);
                if (on) mpb.Clear(); else mpb.SetColor("_EmissionColor", Color.black);
                r.SetPropertyBlock(mpb);
            }
        }

        IEnumerator Fade(bool on)
        {
            for (int i = 0; i < lights.Length; i++) { if (on) { lights[i].enabled = true; lights[i].gameObject.SetActive(true); } }
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                float k = on ? t / 0.25f : 1f - t / 0.25f;
                for (int i = 0; i < lights.Length; i++) lights[i].intensity = intensity[i] * k;
                yield return null;
            }
            for (int i = 0; i < lights.Length; i++) { lights[i].intensity = intensity[i]; lights[i].enabled = on; }
        }
    }

    /// 잡을 수 있는 소품: 놓으면 물리로 떨어지고, 빠지거나 오래 방치되면 제자리로
    public class PropHome : MonoBehaviour
    {
        XRGrabInteractable grab; Rigidbody rb;
        Vector3 homePos; Quaternion homeRot; Transform homeParent;
        float idle;

        public void Init(XRGrabInteractable g, Rigidbody body)
        {
            grab = g; rb = body;
            homeParent = transform.parent; homePos = transform.localPosition; homeRot = transform.localRotation;
            grab.selectExited.AddListener(_ => StartCoroutine(Drop()));
            grab.selectEntered.AddListener(_ => { idle = 0f; ShopSfx.Play(ShopSfx.Click, 0.35f); });
        }

        IEnumerator Drop()
        {
            yield return null; // XRI 가 Rigidbody 설정을 되돌린 다음
            if (!rb || grab.isSelected) yield break;
            rb.isKinematic = false; rb.useGravity = true;
        }

        void Update()
        {
            if (!rb || grab.isSelected || rb.isKinematic) { idle = 0f; return; }
            idle += Time.deltaTime;
            var hp = homeParent ? homeParent.TransformPoint(homePos) : homePos;
            bool fell = transform.position.y < -0.5f;
            bool lost = idle > 45f && (transform.position - hp).sqrMagnitude > 0.04f;
            if (fell || lost) GoHome();
        }

        public void GoHome()
        {
            rb.isKinematic = true;
            transform.SetParent(homeParent, false);
            transform.localPosition = homePos; transform.localRotation = homeRot;
            idle = 0f;
        }
    }

    /// 큰 구조물 반응: 살짝 흔들림 + 소리
    public class PropWobble : MonoBehaviour
    {
        bool busy;
        public void Wobble() { if (!busy) StartCoroutine(Run()); }
        IEnumerator Run()
        {
            busy = true;
            ShopSfx.Play(ShopSfx.Click, 0.5f);
            XRFeedback.PulseBoth(0.3f, 0.06f);
            var r0 = transform.localRotation;
            for (float t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                float a = Mathf.Sin(t / 0.45f * Mathf.PI * 4f) * (1f - t / 0.45f) * 1.2f;
                transform.localRotation = r0 * Quaternion.Euler(0f, 0f, a);
                yield return null;
            }
            transform.localRotation = r0;
            busy = false;
        }
    }
}
