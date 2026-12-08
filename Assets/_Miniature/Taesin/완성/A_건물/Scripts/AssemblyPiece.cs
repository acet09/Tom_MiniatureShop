using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions
{
    /// <summary>
    /// 조립 수리의 부품 하나 (성당 첨탑 층, 기둥, 창문, 장미창 원판 등).
    /// 잡아서 들고 다니다가 제자리 근처에서 놓으면 AssemblyRepair 가 끼워 준다.
    /// group 이 같은 부품끼리는 서로 바꿔 끼울 수 있다 (예: 모양이 같은 기둥 3개).
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class AssemblyPiece : MonoBehaviour
    {
        [Tooltip("같은 이름끼리는 어느 자리에 끼워도 됨. 비우면 자기 자리에만")]
        public string group = "";
        [HideInInspector] public AssemblyRepair owner;
        [HideInInspector] public GameObject goldShell;   // 금색 표시 (실행 중 생성)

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

        public bool SameKind(AssemblyPiece other)
        {
            if (other == this) return true;
            return other && !string.IsNullOrEmpty(group) && group == other.group;
        }
    }
}
