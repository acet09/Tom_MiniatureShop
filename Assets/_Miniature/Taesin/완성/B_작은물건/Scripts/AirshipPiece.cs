// 태신 영역: 비행선 내부 수리 부품 하나 (레버, 조타 핸들, 톱니). 잡아서 흰 자리에 대면 끼워짐
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions
{
    [RequireComponent(typeof(XRGrabInteractable))]
    public class AirshipPiece : MonoBehaviour
    {
        [HideInInspector] public AirshipInteriorRepair owner;
        [HideInInspector] public GameObject hintShell;   // 노랑 표시 (실행 중 생성)

        public XRGrabInteractable Grab { get; private set; }
        public Rigidbody Body { get; private set; }
        public bool Placed { get; internal set; }
        public bool Held => Grab && Grab.isSelected;

        void Awake()
        {
            Grab = GetComponent<XRGrabInteractable>();
            Body = GetComponent<Rigidbody>();
            Grab.selectEntered.AddListener(_ => { if (owner) owner.OnGrabbed(this); });
            Grab.selectExited.AddListener(_ => { if (owner) owner.OnReleased(this); });
        }
    }
}
