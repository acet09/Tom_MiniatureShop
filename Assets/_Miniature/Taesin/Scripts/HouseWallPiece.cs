using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions
{
    /// <summary>
    /// 떨어진 집 정면 벽 (작업대 위에 놓이는 것). 거인이 잡아서 작업대 모형 집의 빈자리 근처에서 놓으면
    /// HouseWallRepair 가 끼워 준다.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class HouseWallPiece : MonoBehaviour
    {
        [Tooltip("체크리스트·안내에 쓸 이름")] public string label = "집 벽";
        [HideInInspector] public HouseWallRepair owner;

        public XRGrabInteractable Grab { get; private set; }
        public Rigidbody Body { get; private set; }
        public bool Placed { get; internal set; }
        public bool Held => Grab && Grab.isSelected;
        /// 작업대 모형 집 안 제자리 (실행 중에 만듦)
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
