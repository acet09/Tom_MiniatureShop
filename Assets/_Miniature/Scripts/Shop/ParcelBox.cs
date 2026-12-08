using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 손님이 들고 오는 작은 소포 상자 (1130).
    /// 실제 미니어처 대신 간이 상자로 옮기고, 작업대에 놓으면 끈이 풀리고 뚜껑이 열리며
    /// 안에서 미니어처가 커지면서 작업대 자리에 내려앉는다.
    /// 피벗 = 상자 바닥 가운데. 모양은 Build() 로 기본 도형을 조립 (씬에 저장됨).
    /// </summary>
    public class ParcelBox : MonoBehaviour
    {
        [Header("크기 (m)")]
        public Vector3 size = new Vector3(0.34f, 0.22f, 0.26f);
        public float wall = 0.008f;

        [Header("재질")]
        public Material cardboard;
        public Material cardboardInside;
        public Material tape;
        public Material twine;
        public Material label;

        [Header("연출")]
        public float flapOpen = 125f;
        [Tooltip("내용물이 상자에서 나올 때 처음 크기 (실제 크기 대비)")] public float startScale = 0.08f;
        public float growTime = 1.1f;

        [SerializeField, HideInInspector] Transform flapF, flapB, flapL, flapR, twineRoot, body;

        // 숨긴 내용물
        readonly List<Renderer> hiddenR = new List<Renderer>();
        readonly List<Collider> hiddenC = new List<Collider>();

        public bool Opened { get; private set; }

        void Awake()
        {
            if (!body) Build();
        }

        // ------------------------------------------------------------------
        // 모양
        // ------------------------------------------------------------------
        public void Build()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i).gameObject;
                c.transform.SetParent(null, false);
                if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            }
            float W = size.x, H = size.y, D = size.z, t = wall;
            var cb = cardboard ? cardboard : Mat(new Color(0.74f, 0.56f, 0.36f), 0.15f);
            var cbIn = cardboardInside ? cardboardInside : Mat(new Color(0.55f, 0.4f, 0.25f), 0.1f);
            var tp = tape ? tape : Mat(new Color(0.86f, 0.72f, 0.48f), 0.55f);
            var tw = twine ? twine : Mat(new Color(0.62f, 0.2f, 0.16f), 0.2f);
            var lb = label ? label : Mat(new Color(0.96f, 0.94f, 0.88f), 0.1f);

            body = new GameObject("Body").transform; body.SetParent(transform, false);
            Box("Bottom", body, new Vector3(0, t / 2, 0), new Vector3(W, t, D), cb);
            Box("Side_F", body, new Vector3(0, H / 2, -D / 2 + t / 2), new Vector3(W, H, t), cb);
            Box("Side_B", body, new Vector3(0, H / 2, D / 2 - t / 2), new Vector3(W, H, t), cb);
            Box("Side_L", body, new Vector3(-W / 2 + t / 2, H / 2, 0), new Vector3(t, H, D - 2 * t), cb);
            Box("Side_R", body, new Vector3(W / 2 - t / 2, H / 2, 0), new Vector3(t, H, D - 2 * t), cb);
            Box("Inside", body, new Vector3(0, t * 1.5f, 0), new Vector3(W - 2.2f * t, t, D - 2.2f * t), cbIn);
            // 앞면 라벨 (손글씨 느낌 메모지)
            var lab = Box("Label", body, new Vector3(-W * 0.18f, H * 0.52f, -D / 2 - 0.001f), new Vector3(W * 0.42f, H * 0.42f, 0.002f), lb);
            Text(lab.transform.parent, "미니어처\n취급 주의", new Vector3(-W * 0.18f, H * 0.52f, -D / 2 - 0.004f), new Color(0.3f, 0.18f, 0.1f));

            // 뚜껑: 짧은 옆 날개(아래) + 긴 앞뒤 날개(위). 각자 경첩에서 돈다
            flapL = Hinge("Flap_L", new Vector3(-W / 2, H - t, 0));
            Box("Leaf", flapL, new Vector3(W * 0.2f, t / 2, 0), new Vector3(W * 0.4f, t, D - 2 * t), cb);
            flapR = Hinge("Flap_R", new Vector3(W / 2, H - t, 0));
            Box("Leaf", flapR, new Vector3(-W * 0.2f, t / 2, 0), new Vector3(W * 0.4f, t, D - 2 * t), cb);
            flapF = Hinge("Flap_F", new Vector3(0, H, -D / 2));
            Box("Leaf", flapF, new Vector3(0, t / 2, D / 4), new Vector3(W, t, D / 2), cb);
            Box("Tape", flapF, new Vector3(0, t + 0.0008f, D / 2 - 0.025f), new Vector3(W + 0.002f, 0.0015f, 0.05f), tp);
            flapB = Hinge("Flap_B", new Vector3(0, H, D / 2));
            Box("Leaf", flapB, new Vector3(0, t / 2, -D / 4), new Vector3(W, t, D / 2), cb);
            Box("Tape", flapB, new Vector3(0, t + 0.0008f, -D / 2 + 0.025f), new Vector3(W + 0.002f, 0.0015f, 0.05f), tp);

            // 끈 (십자로 묶음 + 위 매듭)
            twineRoot = new GameObject("Twine").transform; twineRoot.SetParent(transform, false);
            float s = 0.007f, e = 0.004f;
            Box("Top_X", twineRoot, new Vector3(0, H + t + e, 0), new Vector3(W + 2 * e, s, s), tw);
            Box("Top_Z", twineRoot, new Vector3(0, H + t + e, 0), new Vector3(s, s, D + 2 * e), tw);
            Box("L", twineRoot, new Vector3(-W / 2 - e, (H + t) / 2, 0), new Vector3(s, H + t, s), tw);
            Box("R", twineRoot, new Vector3(W / 2 + e, (H + t) / 2, 0), new Vector3(s, H + t, s), tw);
            Box("F", twineRoot, new Vector3(0, (H + t) / 2, -D / 2 - e), new Vector3(s, H + t, s), tw);
            Box("B", twineRoot, new Vector3(0, (H + t) / 2, D / 2 + e), new Vector3(s, H + t, s), tw);
            var knot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            knot.name = "Knot"; DestroyCol(knot); knot.transform.SetParent(twineRoot, false);
            knot.transform.localPosition = new Vector3(0, H + t + e + 0.008f, 0); knot.transform.localScale = Vector3.one * 0.022f;
            knot.GetComponent<Renderer>().sharedMaterial = tw;
            for (int i = 0; i < 2; i++) // 리본 고리
            {
                var loop = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                loop.name = "Bow_" + i; DestroyCol(loop); loop.transform.SetParent(twineRoot, false);
                loop.transform.localPosition = new Vector3(i == 0 ? -0.022f : 0.022f, H + t + e + 0.012f, 0);
                loop.transform.localRotation = Quaternion.Euler(0, 0, i == 0 ? 60f : -60f);
                loop.transform.localScale = new Vector3(0.014f, 0.02f, 0.008f);
                loop.GetComponent<Renderer>().sharedMaterial = tw;
            }

            var col = GetComponent<BoxCollider>();
            if (!col) col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, (H + t) / 2, 0);
            col.size = new Vector3(W + 0.02f, H + t + 0.02f, D + 0.02f);
            ResetFlaps();
        }

        Transform Hinge(string n, Vector3 p)
        {
            var h = new GameObject(n).transform;
            h.SetParent(transform, false);
            h.localPosition = p;
            return h;
        }

        static void DestroyCol(GameObject g)
        {
            var c = g.GetComponent<Collider>();
            if (!c) return;
            if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
        }

        static GameObject Box(string n, Transform p, Vector3 pos, Vector3 scl, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = n; DestroyCol(g);
            g.transform.SetParent(p, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scl;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return g;
        }

        static void Text(Transform p, string s, Vector3 pos, Color c)
        {
            var g = new GameObject("LabelText");
            g.transform.SetParent(p, false);
            g.transform.localPosition = pos;
            var tm = g.AddComponent<TextMesh>();
            var font = KoreanFont.Get();
            tm.font = font; tm.text = s; tm.fontSize = 64; tm.characterSize = 0.0022f;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = c;
            var sh = Shader.Find("VRPark/Text3D");
            var mr = g.GetComponent<MeshRenderer>();
            if (sh && font) { var m = new Material(sh) { mainTexture = font.material.mainTexture }; mr.sharedMaterial = m; g.AddComponent<VRPark.Text3DFix>(); }
            else if (font) mr.sharedMaterial = font.material;
        }

        static Material Mat(Color c, float smooth)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(sh ? sh : Shader.Find("Standard"));
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        void ResetFlaps()
        {
            if (flapF) flapF.localRotation = Quaternion.identity;
            if (flapB) flapB.localRotation = Quaternion.identity;
            if (flapL) flapL.localRotation = Quaternion.identity;
            if (flapR) flapR.localRotation = Quaternion.identity;
            if (twineRoot) { twineRoot.gameObject.SetActive(true); twineRoot.localScale = Vector3.one; }
            Opened = false;
        }

        // ------------------------------------------------------------------
        // 내용물 숨기기 / 풀기
        // ------------------------------------------------------------------
        /// 내용물(미니어처)을 안 보이게 (렌더러·콜라이더 끔). 상자를 풀 때 다시 켬
        public void HideContents(Transform contents)
        {
            hiddenR.Clear(); hiddenC.Clear();
            foreach (var r in contents.GetComponentsInChildren<Renderer>(true)) if (r.enabled) { r.enabled = false; hiddenR.Add(r); }
            foreach (var c in contents.GetComponentsInChildren<Collider>(true)) if (c.enabled) { c.enabled = false; hiddenC.Add(c); }
        }

        void ShowContents()
        {
            foreach (var r in hiddenR) if (r) r.enabled = true;
            foreach (var c in hiddenC) if (c) c.enabled = true;
            hiddenR.Clear(); hiddenC.Clear();
        }

        /// 끈 풀림 → 뚜껑 열림 → 내용물이 작게 나와 커지며 target 자리에 내려앉음 → 상자 접혀 사라짐
        public IEnumerator Unpack(Transform contents, Transform target)
        {
            if (Opened) yield break;
            Opened = true;
            var grab = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grab) grab.enabled = false;

            // 1) 상자가 살짝 들썩 + 끈이 툭 풀림
            yield return Hop(0.035f, 0.18f);
            ShopSfx.Play(ShopSfx.Paper, 0.8f);
            XRFeedback.PulseBoth(0.3f, 0.06f);
            if (twineRoot)
            {
                for (float k = 0f; k < 0.22f; k += Time.deltaTime)
                {
                    float a = k / 0.22f;
                    twineRoot.localScale = new Vector3(1f + a * 0.25f, 1f - a, 1f + a * 0.25f);
                    yield return null;
                }
                twineRoot.gameObject.SetActive(false);
            }
            yield return new WaitForSeconds(0.12f);

            // 2) 뚜껑: 앞뒤 날개 → 옆 날개 (톡톡 튀듯이)
            ShopSfx.Play(ShopSfx.Paper, 0.6f);
            yield return Flaps(flapF, Vector3.right, -flapOpen, flapB, Vector3.right, flapOpen, 0.38f);
            ShopSfx.Play(ShopSfx.Paper, 0.5f);
            yield return Flaps(flapL, Vector3.forward, flapOpen, flapR, Vector3.forward, -flapOpen, 0.32f);
            yield return new WaitForSeconds(0.15f);

            // 3) 내용물: 상자 안에서 작게 떠올라 → 커지면서 작업대 자리로
            if (contents && target)
            {
                var full = contents.localScale;
                var top = transform.position + transform.up * (size.y + 0.05f);
                var start = transform.position + transform.up * (size.y * 0.4f);
                var above = target.position + Vector3.up * 0.25f;
                contents.SetPositionAndRotation(start, target.rotation);
                contents.localScale = full * startScale;
                ShowContents();
                ShopSfx.Play(ShopSfx.PowerUp, 0.7f);

                // 3-1 쏙 올라옴
                for (float k = 0f; k < 0.35f; k += Time.deltaTime)
                {
                    float a = Mathf.SmoothStep(0f, 1f, k / 0.35f);
                    contents.position = Vector3.Lerp(start, top, a);
                    contents.localScale = full * startScale * (1f + 0.4f * a);
                    yield return null;
                }
                // 3-2 상자는 접혀 들어가고, 내용물은 커지며 자리 위로
                StartCoroutine(FoldAway(0.6f));
                float s0 = startScale * 1.4f;
                for (float k = 0f; k < growTime; k += Time.deltaTime)
                {
                    float a = k / growTime;
                    float grow = BackOut(a);
                    contents.position = Vector3.Lerp(top, above, Mathf.SmoothStep(0f, 1f, a));
                    contents.localScale = full * Mathf.LerpUnclamped(s0, 1f, grow);
                    contents.rotation = target.rotation * Quaternion.Euler(0f, (1f - Mathf.SmoothStep(0f, 1f, a)) * 180f, 0f);
                    yield return null;
                }
                contents.localScale = full;
                contents.rotation = target.rotation;
                // 3-3 톡 내려앉음
                for (float k = 0f; k < 0.3f; k += Time.deltaTime)
                {
                    float a = k / 0.3f;
                    contents.position = Vector3.Lerp(above, target.position, a * a);
                    yield return null;
                }
                contents.SetPositionAndRotation(target.position, target.rotation);
                ShopSfx.Play(ShopSfx.Plank, 0.9f);
                ShopSfx.Play(ShopSfx.Success, 0.5f);
                XRFeedback.PulseBoth(0.5f, 0.1f);
                yield return Squash(contents, full);
            }
            else
            {
                yield return FoldAway(0.5f);
            }
            gameObject.SetActive(false);
        }

        IEnumerator Hop(float h, float time)
        {
            var p0 = transform.localPosition;
            for (float k = 0f; k < time; k += Time.deltaTime)
            {
                transform.localPosition = p0 + Vector3.up * h * Mathf.Sin(Mathf.PI * k / time);
                yield return null;
            }
            transform.localPosition = p0;
        }

        IEnumerator Flaps(Transform a, Vector3 axisA, float angA, Transform b, Vector3 axisB, float angB, float time)
        {
            for (float k = 0f; k < time; k += Time.deltaTime)
            {
                float e = BackOut(k / time);
                if (a) a.localRotation = Quaternion.AngleAxis(angA * e, axisA);
                if (b) b.localRotation = Quaternion.AngleAxis(angB * e, axisB);
                yield return null;
            }
            if (a) a.localRotation = Quaternion.AngleAxis(angA, axisA);
            if (b) b.localRotation = Quaternion.AngleAxis(angB, axisB);
        }

        IEnumerator FoldAway(float time)
        {
            var s0 = transform.localScale;
            var p0 = transform.position;
            for (float k = 0f; k < time; k += Time.deltaTime)
            {
                float a = k / time;
                transform.localScale = new Vector3(s0.x * (1f - a * a), s0.y * (1f - a), s0.z * (1f - a * a));
                transform.position = p0 - transform.up * 0.02f * a;
                yield return null;
            }
            transform.localScale = Vector3.zero;
        }

        static IEnumerator Squash(Transform t, Vector3 full)
        {
            for (float k = 0f; k < 0.25f; k += Time.deltaTime)
            {
                float a = Mathf.Sin(Mathf.PI * k / 0.25f) * 0.04f;
                t.localScale = new Vector3(full.x * (1f + a), full.y * (1f - a), full.z * (1f + a));
                yield return null;
            }
            t.localScale = full;
        }

        static float BackOut(float x)
        {
            x = Mathf.Clamp01(x);
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }
    }
}
