using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Miniature
{
    /// <summary>
    /// 작업대의 공구세트. 레이로 선택(클릭)하면 선택한 손에 드라이버를 쥐여 준다.
    /// 공구 없이 미니어처에 들어가려 했으면 공구세트가 깜박이며 강조된다.
    /// 테스트 키(키보드): T = 오른손에 드라이버
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class ToolBoxPickup : MonoBehaviour
    {
        [Tooltip("집으면 작업대에서 사라질 드라이버")] public GameObject tableScrewdriver;
        [Tooltip("공구 없이 진입하려 할 때 깜박일 가방 렌더러")] public Renderer highlight;
        [Tooltip("호버 시 빛나고 살짝 들리는 드라이버 렌더러 (클릭 대상)")] public Renderer toolHighlight;
        public Color highlightColor = new Color(1f, 0.75f, 0.25f);

        XRSimpleInteractable interactable;
        Material mat;
        Color baseEmission;
        bool hovered;
        Material toolMat;
        Vector3 toolBasePos;

        void Awake()
        {
            interactable = GetComponent<XRSimpleInteractable>();
            interactable.selectEntered.AddListener(OnSelect);
            interactable.hoverEntered.AddListener(_ => hovered = true);
            interactable.hoverExited.AddListener(_ => hovered = false);
            if (toolHighlight)
            {
                toolMat = toolHighlight.material; // 인스턴스
                toolMat.EnableKeyword("_EMISSION");
                toolBasePos = toolHighlight.transform.localPosition;
            }
            if (highlight)
            {
                mat = highlight.material; // 인스턴스
                mat.EnableKeyword("_EMISSION");
                baseEmission = mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black;
            }
        }

        void OnSelect(SelectEnterEventArgs args)
        {
            if (ToolInventory.HasScrewdriver)
            {
                GuideMessage.Show("이미 드라이버를 들고 있습니다", 2.5f, true);
                return;
            }
            Give(FindHand(args.interactorObject != null ? args.interactorObject.transform : null));
        }

        void Give(ControllerHand hand)
        {
            if (!hand)
            {
                foreach (var h in FindObjectsByType<ControllerHand>(FindObjectsSortMode.None))
                    if (!h.isLeft || !hand) hand = h;
            }
            if (hand) hand.HoldScrewdriver(true);
            if (tableScrewdriver) tableScrewdriver.SetActive(false);
            ToolInventory.GiveScrewdriver();
            GuideMessage.Show("드라이버를 집었습니다!\n미니어처의 1번 핀을 다시 잡으세요", 5f, true);
        }

        static ControllerHand FindHand(Transform interactor)
        {
            for (var t = interactor; t; t = t.parent)
            {
                var h = t.GetComponentInChildren<ControllerHand>(true);
                if (h) return h;
            }
            return null;
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.tKey.wasPressedThisFrame && !ToolInventory.HasScrewdriver) Give(null);
#endif
            bool want = !ToolInventory.HasScrewdriver;
            float pulse = Mathf.Abs(Mathf.Sin(Time.time * 4f));
            if (toolMat)
            {
                Color te = Color.black;
                if (want && hovered) te = highlightColor * 1.4f;
                else if (want && ToolInventory.Requested) te = highlightColor * (0.3f + 0.9f * pulse);
                toolMat.SetColor("_EmissionColor", te);
                float lift = want && hovered ? 0.02f : 0f;
                var tt = toolHighlight.transform;
                tt.localPosition = Vector3.Lerp(tt.localPosition, toolBasePos + Vector3.up * lift, 1f - Mathf.Exp(-15f * Time.deltaTime));
            }
            if (!mat) return;
            Color e = baseEmission;
            if (want && ToolInventory.Requested && !hovered) e = highlightColor * (0.15f + 0.35f * pulse);
            mat.SetColor("_EmissionColor", e);
        }
    }
}
