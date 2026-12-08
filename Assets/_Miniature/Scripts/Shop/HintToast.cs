using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 1208: 짧은 안내 (눈앞 약 0.7m, 몇 초 뒤 사라짐).
    ///  GuideMessage 가 전역으로 숨겨져 있어(ShopFlow.hideTextUi) "핀셋 필요" 같은 즉석 안내가 안 보이던 문제 → 이걸로 표시.
    ///  스토리 대사창(MessagePanel)은 건드리지 않음.
    /// </summary>
    public class HintToast : MonoBehaviour
    {
        static HintToast inst;
        TextMesh tm;
        Transform bg;
        float until;

        /// 안내 표시 (GuideMessage 가 보이는 설정이면 그쪽으로)
        public static void Show(string text, float seconds = 3f)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (!GuideMessage.HideAll) { GuideMessage.Show(text, seconds); return; }
            if (!inst) inst = new GameObject("HintToast (짧은 안내)").AddComponent<HintToast>();
            inst.Set(text, seconds);
        }

        void Build()
        {
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            bg = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
            Destroy(bg.GetComponent<Collider>());
            bg.SetParent(transform, false);
            bg.localPosition = new Vector3(0f, 0f, 0.002f);
            var m = new Material(unlit ? unlit : Shader.Find("Sprites/Default"));
            var c = new Color(0.06f, 0.05f, 0.04f, 0.88f);
            m.SetColor("_BaseColor", c); m.color = c;
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 4000;
            var r = bg.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var g = new GameObject("Text");
            g.transform.SetParent(transform, false);
            tm = g.AddComponent<TextMesh>();
            var font = KoreanFont.Get();
            tm.font = font;
            tm.fontSize = 64;
            tm.characterSize = 0.0042f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(1f, 0.9f, 0.55f);
            var mr = g.GetComponent<MeshRenderer>();
            // 1208c: 글자도 벽·물건에 가려지지 않게 (배경판과 같이 맨 위에)
            var tmat = new Material(font.material);
            tmat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            tmat.renderQueue = 4001;
            mr.sharedMaterial = tmat;
            mr.sortingOrder = 20;
            g.AddComponent<VRPark.Text3DFix>();
        }

        void Set(string text, float seconds)
        {
            if (!tm) Build();
            tm.text = text;
            until = Time.time + seconds;
            var lines = text.Split('\n');
            int w = 0; foreach (var l in lines) w = Mathf.Max(w, l.Length);
            bg.localScale = new Vector3(Mathf.Clamp(w * 0.024f + 0.05f, 0.18f, 0.8f), lines.Length * 0.034f + 0.03f, 1f);
            gameObject.SetActive(true);
            Follow(true);
        }

        void LateUpdate()
        {
            if (Time.time > until) { gameObject.SetActive(false); return; }
            Follow(false);
        }

        static readonly RaycastHit[] hits = new RaycastHit[16];
        static float NearDist(Vector3 from, Vector3 dir, float max)
        {
            int n = Physics.RaycastNonAlloc(from, dir, hits, max, ~0, QueryTriggerInteraction.Ignore);
            var cam = Camera.main; var rig = cam ? cam.transform.root : null;
            float best = max;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (rig && h.collider.transform.IsChildOf(rig)) continue;     // 내 몸·손
                if (h.rigidbody && !h.rigidbody.isKinematic) continue;        // 들고 있는 부품·공구 등 움직이는 물건
                best = Mathf.Min(best, h.distance - 0.04f);
            }
            return Mathf.Max(0.25f, best);
        }

        // 1208b: 머리를 조금 움직일 때는 가만히 있고(멀미 방지), 시선이 크게 벗어나거나 멀어지면 천천히 따라옴
        const float DeadAngle = 18f, DeadMove = 0.25f, FollowSpeed = 2.5f;
        bool following;
        void Follow(bool snap)
        {
            var cam = Camera.main; if (!cam) return;
            var c = cam.transform;
            // 1208c: 실제 시선(위아래 포함: 아래 40°, 위 20° 까지)을 따라 — 아래(가방·작업대)를 보고 있을 때도 시야 안에 뜨게
            var flat = Vector3.ProjectOnPlane(c.forward, Vector3.up); if (flat.sqrMagnitude < 1e-4f) flat = Vector3.ProjectOnPlane(c.up, Vector3.up); flat.Normalize();
            float pitch = Mathf.Clamp(Vector3.SignedAngle(flat, c.forward, Vector3.Cross(Vector3.up, flat)) , -20f, 40f);   // + = 아래
            var fwd = Quaternion.AngleAxis(pitch, Vector3.Cross(Vector3.up, flat)) * flat;
            // 1208c: 눈앞 0.7m 안에 벽 등이 있으면 그 앞으로 당기고, 그만큼 작게 (보이는 크기는 같음)
            float dist = NearDist(c.position, fwd, 0.7f);
            transform.localScale = Vector3.one * (dist / 0.7f);
            var pos = c.position + fwd * dist + Vector3.up * (-0.06f * dist / 0.7f);
            if (snap) { transform.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - c.position, Vector3.up)); following = false; return; }
            var cur = transform.position - c.position;
            if (Vector3.Angle(cur, fwd) > DeadAngle || Vector3.Distance(transform.position, pos) > DeadMove) following = true;
            if (following)
            {
                float k = 1f - Mathf.Exp(-Time.deltaTime * FollowSpeed);
                transform.position = Vector3.Lerp(transform.position, pos, k);
                if (Vector3.Distance(transform.position, pos) < 0.02f) following = false;
            }
            // 글은 늘 사용자 쪽을 봄 (기울어진 시선에서도 마주 보게)
            var look = transform.position - c.position;
            if (look.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
        }
    }
}
