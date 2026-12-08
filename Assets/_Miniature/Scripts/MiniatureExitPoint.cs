using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 실제 크기 마을 안의 "작업실로 돌아가기" 문. 선택하면 커지면서 작업실로 돌아간다.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class MiniatureExitPoint : MonoBehaviour
    {
        [Tooltip("호버 시 밝아지는 패널 (선택)")] public Renderer glowPanel;
        public Color idleEmission = new Color(1f, 0.75f, 0.4f) * 0.8f;
        public Color hoverEmission = new Color(1f, 0.85f, 0.55f) * 2.2f;

        XRSimpleInteractable interactable;
        Material panelMat;

        void Awake()
        {
            interactable = GetComponent<XRSimpleInteractable>();
            if (glowPanel)
            {
                panelMat = glowPanel.material; // 인스턴스
                panelMat.EnableKeyword("_EMISSION");
                panelMat.SetColor("_EmissionColor", idleEmission);
            }
            interactable.selectEntered.AddListener(_ =>
            {
                if (MiniatureTravel.Instance) MiniatureTravel.Instance.ExitToWorkshop();
            });
            interactable.hoverEntered.AddListener(_ => { if (panelMat) panelMat.SetColor("_EmissionColor", hoverEmission); });
            interactable.hoverExited.AddListener(_ => { if (panelMat) panelMat.SetColor("_EmissionColor", idleEmission); });
        }
    }
}
