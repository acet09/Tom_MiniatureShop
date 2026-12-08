using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions
{
    /// <summary>
    /// 석상 부품 하나 (투구·방패·팔). 잡아서 제자리(target) 근처에서 놓으면 StatueRepair 가 끼워 준다.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class StatuePiece : MonoBehaviour
    {
        [Tooltip("이 부품이 들어갈 자리 (위치·방향)")] public Transform target;
        [Tooltip("체크리스트·안내에 쓸 이름")] public string label = "부품";
        [HideInInspector] public StatueRepair owner;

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
