using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions
{
    /// <summary>
    /// 돌다리 조각 하나 (작업대 위에 놓이는 것). 거인이 잡아서 작업대 마을 모형의 빈자리 근처에서 놓으면
    /// StoneBridgeRepair 가 끼워 준다.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class StoneBridgePiece : MonoBehaviour
    {
        [Tooltip("마을(P_TownA) 안 같은 조각 오브젝트 이름 (Bridge_Split 아래)")] public string townPieceName;
        [Tooltip("체크리스트·안내에 쓸 이름")] public string label = "다리 조각";
        [Tooltip("양쪽 조각을 먼저 끼워야 끼울 수 있음 (가운데 조각)")] public bool needsOthersFirst;
        [HideInInspector] public StoneBridgeRepair owner;

        public XRGrabInteractable Grab { get; private set; }
        public Rigidbody Body { get; private set; }
        public bool Placed { get; internal set; }
        public bool Held => Grab && Grab.isSelected;
        /// 작업대 모형 안 제자리 (실행 중에 만듦)
        public Transform Target { get; internal set; }

        void Awake()
        {
            Grab = GetComponent<XRGrabInteractable>();
            Body = GetComponent<Rigidbody>();
            Grab.selectEntered.AddListener(_ => { if (owner) owner.OnGrabbed(this); });
            Grab.selectExited.AddListener(_ => { if (owner) owner.OnReleased(this); });
        }
    }
}
