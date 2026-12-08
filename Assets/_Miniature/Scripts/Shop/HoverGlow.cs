using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 호버하면 빛나고, attention = true 면 깜박여서 "다음에 할 것" 을 알려 준다.
    /// 같은 오브젝트(또는 부모)의 XR 인터랙터블 호버 이벤트를 사용.
    /// </summary>
    public class HoverGlow : MonoBehaviour
    {
        [Tooltip("빛낼 렌더러 (비우면 자식 전부, 글자 제외)")] public Renderer[] renderers;
        public Color color = new Color(1f, 0.78f, 0.3f);
        public float hoverStrength = 1.3f;
        [Tooltip("깜박여서 다음 목표임을 알림")] public bool attention;

        Material[] mats;
        bool hovered;
        float last = -1f;

        void Awake()
        {
            var inter = GetComponent<XRBaseInteractable>();
            if (!inter) inter = GetComponentInParent<XRBaseInteractable>();
            if (inter)
            {
                inter.hoverEntered.AddListener(_ => hovered = true);
                inter.hoverExited.AddListener(_ => hovered = false);
            }
            if (renderers == null || renderers.Length == 0)
            {
                var list = new System.Collections.Generic.List<Renderer>();
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                    if (!r.GetComponent<TextMesh>() && !(r is LineRenderer)) list.Add(r);
                renderers = list.ToArray();
            }
            var ms = new System.Collections.Generic.List<Material>();
            foreach (var r in renderers)
            {
                if (!r) continue;
                foreach (var m in r.materials) // 인스턴스
                {
                    if (!m || !m.HasProperty("_EmissionColor")) continue;
                    m.EnableKeyword("_EMISSION");
                    ms.Add(m);
                }
            }
            mats = ms.ToArray();
        }

        void Update()
        {
            float k = hovered ? hoverStrength : attention ? 0.2f + 0.7f * Mathf.Abs(Mathf.Sin(Time.time * 3.5f)) : 0f;
            if (Mathf.Abs(k - last) < 0.01f) return;
            last = k;
            var c = color * k;
            foreach (var m in mats) if (m) m.SetColor("_EmissionColor", c);
        }
    }
}
