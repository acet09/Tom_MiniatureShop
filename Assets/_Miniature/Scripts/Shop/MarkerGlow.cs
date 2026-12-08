using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 수리할 곳 표시 (깜빡이는 반투명 상자). 주황 = 손으로 고칠 수 있음 / 노랑 = 들어가야 고칠 수 있음.
    /// nearDistance > 0 이면 멀리선 노랑 → 가까이 가면 주황.
    /// </summary>
    public class MarkerGlow : MonoBehaviour
    {
        public static readonly Color Orange = new Color(1f, 0.45f, 0.08f);
        public static readonly Color Yellow = new Color(1f, 0.85f, 0.15f);

        public Vector3 size = Vector3.one;
        public Color color = new Color(1f, 0.45f, 0.08f);
        [Tooltip("0 보다 크면: 플레이어가 이 거리 밖이면 노랑, 안이면 주황")] public float nearDistance;
        public float pulse = 2.4f;
        [Header("1204: 대상 오브젝트 크기에 딱 맞추기")]
        [Tooltip("비우지 않으면 켜질 때마다 이 오브젝트(자식 포함)의 모양 크기에 딱 맞춤")] public Transform fitTarget;
        [Tooltip("모양 둘레 여유 (m)")] public float fitPadding = 0.01f;
        [Tooltip("크기 계산에서 뺄 자식 이름 (예: Antenna)")] public string[] fitExclude = new string[0];
        [Header("1204b: 상자 대신 대상 모양 그대로 빛나기")]
        [Tooltip("켜면 대상의 메시를 그대로 감싸는 빛 껍질로 표시 (상자 없음)")] public bool shell = true;
        [Tooltip("껍질이 모양보다 커지는 두께 (m)")] public float shellThickness = 0.004f;
        [Tooltip("1204j: 숨쉬듯 커졌다 작아지는 폭 (m). 모양 밖으로 이만큼 더 부풀었다가 돌아옴")] public float shellPulse = 0.02f;
        readonly System.Collections.Generic.List<Vector3> shellCenter = new System.Collections.Generic.List<Vector3>();
        readonly System.Collections.Generic.List<Vector3> shellSize = new System.Collections.Generic.List<Vector3>();

        Material mat;
        Transform box;
        readonly System.Collections.Generic.List<GameObject> shells = new System.Collections.Generic.List<GameObject>();
        bool shellsBuilt;

        void Awake()
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(q.GetComponent<Collider>());
            q.name = "MarkerBox";
            box = q.transform;
            box.SetParent(transform, false);
            box.localScale = size;
            mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3100;
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        bool UseShell => shell && fitTarget;

        void OnEnable()
        {
            if (!fitTarget) return;
            if (UseShell)
            {
                if (!shellsBuilt) BuildShells();
                foreach (var g in shells) if (g) g.SetActive(true);
                if (box) box.gameObject.SetActive(false);
            }
            else Fit();
        }

        void OnDisable() { foreach (var g in shells) if (g) g.SetActive(false); }
        void OnDestroy() { foreach (var g in shells) if (g) Destroy(g); }

        /// 대상 메시마다 같은 모양의 빛 껍질을 살짝 크게 덧씌움 → 오브젝트 모양에 딱 맞는 표시
        void BuildShells()
        {
            shellsBuilt = true;
            foreach (var mf in fitTarget.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh || mf.transform.IsChildOf(transform) || mf.name.StartsWith("MarkerShell")) continue;
                var r = mf.GetComponent<Renderer>(); if (!r || !r.enabled) continue;
                bool skip = false;
                foreach (var ex in fitExclude) if (!string.IsNullOrEmpty(ex) && mf.name.Contains(ex)) skip = true;
                if (skip) continue;
                var mb = mf.sharedMesh.bounds;
                var ls = mf.transform.lossyScale;
                Vector3 k;
                k.x = Grow(mb.size.x * Mathf.Abs(ls.x)); k.y = Grow(mb.size.y * Mathf.Abs(ls.y)); k.z = Grow(mb.size.z * Mathf.Abs(ls.z));
                var g = new GameObject("MarkerShell");
                g.transform.SetParent(mf.transform, false);
                g.transform.localScale = k;
                g.transform.localPosition = mb.center - Vector3.Scale(mb.center, k);
                g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var mr = g.AddComponent<MeshRenderer>();
                var mats = new Material[Mathf.Max(1, mf.sharedMesh.subMeshCount)];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                shells.Add(g);
                shellCenter.Add(mb.center);
                shellSize.Add(new Vector3(mb.size.x * Mathf.Abs(ls.x), mb.size.y * Mathf.Abs(ls.y), mb.size.z * Mathf.Abs(ls.z)));
            }
        }

        static float G(float worldSize, float t) => worldSize < 1e-4f ? 1f : Mathf.Min(1.6f, (worldSize + t * 2f) / worldSize);
        float Grow(float worldSize) => worldSize < 1e-4f ? 1f : Mathf.Min(1.25f, (worldSize + shellThickness * 2f) / worldSize);

        /// 대상의 메시 모양을 대상 좌표계에서 감싸는 상자로 맞춤 (회전도 대상과 같게)
        public void Fit()
        {
            if (!fitTarget) return;
            bool any = false; Bounds b = default;
            foreach (var mf in fitTarget.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.sharedMesh || mf.transform.IsChildOf(transform)) continue;
                var r = mf.GetComponent<Renderer>(); if (!r || !r.enabled) continue;
                bool skip = false;
                foreach (var ex in fitExclude) if (!string.IsNullOrEmpty(ex) && mf.name.Contains(ex)) skip = true;
                if (skip) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = fitTarget.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            if (!any) return;
            var ls = fitTarget.lossyScale;
            transform.position = fitTarget.TransformPoint(b.center);
            transform.rotation = fitTarget.rotation;
            var pl = transform.parent ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(1f / pl.x, 1f / pl.y, 1f / pl.z);
            float pad = fitPadding * 2f;
            size = new Vector3(Mathf.Abs(b.size.x * ls.x) + pad, Mathf.Abs(b.size.y * ls.y) + pad, Mathf.Abs(b.size.z * ls.z) + pad);
            if (box) box.localScale = size;
        }

        void Update()
        {
            var c = color;
            if (nearDistance > 0f && Camera.main)
            {
                var d = Camera.main.transform.position - transform.position; d.y = 0f;
                c = d.magnitude > nearDistance ? Yellow : Orange;
            }
            float a = 0.18f + 0.17f * (0.5f + 0.5f * Mathf.Sin(Time.time * pulse * Mathf.PI));
            c.a = UseShell ? a * 1.25f : a;
            mat.SetColor("_BaseColor", c);
            if (UseShell)
            {
                // 모양에 딱 맞는 껍질이 숨쉬듯 조금 밖으로 부풀었다 돌아옴 (가운데 기준)
                float grow = shellThickness + shellPulse * (0.5f + 0.5f * Mathf.Sin(Time.time * pulse * Mathf.PI));
                for (int i = 0; i < shells.Count; i++)
                {
                    var g = shells[i]; if (!g) continue;
                    var sz = shellSize[i];
                    var k = new Vector3(G(sz.x, grow), G(sz.y, grow), G(sz.z, grow));
                    g.transform.localScale = k;
                    g.transform.localPosition = shellCenter[i] - Vector3.Scale(shellCenter[i], k);
                }
                return;
            }
            box.localScale = size * (1f + (fitTarget ? 0.012f : 0.03f) * Mathf.Sin(Time.time * pulse * Mathf.PI));
        }
    }
}
