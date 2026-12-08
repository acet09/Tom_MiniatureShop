using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 작업대 위 미니어처 모형을 회색으로 바꿨다가, 수리가 끝나면 가까운 곳부터 색이 번지듯 복원한다.
    /// 회색 머티리얼·텍스처는 실행 중에 원본을 복사해서 만든다 (에셋 추가 없음).
    /// </summary>
    public class GreySwap : MonoBehaviour
    {
        [Tooltip("비우면 이 오브젝트")] public Transform root;
        public float restoreTime = 1.6f;
        [Range(0f, 1f)] public float greyAmount = 0.92f;

        public bool IsGrey { get; private set; }

        Renderer[] rs;
        Material[][] orig, grey;
        static readonly Dictionary<Material, Material> matCache = new Dictionary<Material, Material>();
        static readonly Dictionary<Texture, Texture2D> texCache = new Dictionary<Texture, Texture2D>();

        void Build()
        {
            if (rs != null) return;
            if (!root) root = transform;
            var list = new List<Renderer>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r.GetComponent<TextMesh>()) continue;
                list.Add(r);
            }
            rs = list.ToArray();
            orig = new Material[rs.Length][];
            grey = new Material[rs.Length][];
            for (int i = 0; i < rs.Length; i++)
            {
                orig[i] = rs[i].sharedMaterials;
                grey[i] = new Material[orig[i].Length];
                for (int k = 0; k < orig[i].Length; k++) grey[i][k] = Grey(orig[i][k], greyAmount);
            }
        }

        public void SetGrey(bool g)
        {
            Build();
            IsGrey = g;
            for (int i = 0; i < rs.Length; i++) if (rs[i]) rs[i].sharedMaterials = g ? grey[i] : orig[i];
        }

        /// 가운데에서 바깥으로 색이 번지며 복원
        public void Restore()
        {
            Build();
            if (!IsGrey) return;
            IsGrey = false;
            StartCoroutine(Sweep());
        }

        IEnumerator Sweep()
        {
            var c = root.position;
            var order = new List<int>();
            for (int i = 0; i < rs.Length; i++) if (rs[i]) order.Add(i);
            order.Sort((a, b) => (rs[a].bounds.center - c).sqrMagnitude.CompareTo((rs[b].bounds.center - c).sqrMagnitude));
            for (int n = 0; n < order.Count; n++)
            {
                int i = order[n];
                rs[i].sharedMaterials = orig[i];
                if (order.Count > 1 && n % Mathf.Max(1, order.Count / 30) == 0)
                    yield return new WaitForSeconds(restoreTime / Mathf.Min(30, order.Count));
            }
        }

        static Material Grey(Material m, float amount)
        {
            if (!m) return m;
            if (matCache.TryGetValue(m, out var g) && g) return g;
            g = new Material(m) { name = m.name + " (grey)" };
            foreach (var p in new[] { "_BaseColor", "_Color" })
                if (g.HasProperty(p)) g.SetColor(p, Desat(g.GetColor(p), amount));
            if (g.HasProperty("_EmissionColor")) g.SetColor("_EmissionColor", Desat(g.GetColor("_EmissionColor"), amount) * 0.3f);
            foreach (var p in new[] { "_BaseMap", "_MainTex" })
            {
                if (!g.HasProperty(p)) continue;
                var t = g.GetTexture(p);
                if (t) g.SetTexture(p, GreyTex(t, amount));
            }
            matCache[m] = g;
            return g;
        }

        static Color Desat(Color c, float amount)
        {
            float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            var gc = Color.Lerp(c, new Color(l, l, l, c.a), amount);
            gc.a = c.a;
            return gc;
        }

        static Texture2D GreyTex(Texture src, float amount)
        {
            if (texCache.TryGetValue(src, out var g) && g) return g;
            int w = Mathf.Min(src.width, 1024), h = Mathf.Min(src.height, 1024);
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            g = new Texture2D(w, h, TextureFormat.RGBA32, false, false) { name = src.name + " (grey)" };
            g.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var px = g.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                px[i] = new Color32((byte)Mathf.Lerp(c.r, l, amount), (byte)Mathf.Lerp(c.g, l, amount), (byte)Mathf.Lerp(c.b, l, amount), c.a);
            }
            g.SetPixels32(px);
            g.filterMode = src.filterMode;
            g.wrapMode = src.wrapMode;
            g.Apply();
            texCache[src] = g;
            return g;
        }
    }
}
