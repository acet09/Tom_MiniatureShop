using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Miniature.Missions
{
    /// <summary>
    /// 피라미드 한 층. 잡아서 들고 다니다가 제자리 근처에서 놓으면 PyramidRepair 가 끼워 준다.
    /// index 0 = 맨 아래층.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class PyramidLayer : MonoBehaviour
    {
        [Tooltip("0 = 맨 아래층")] public int index;
        [HideInInspector] public PyramidRepair owner;

        public XRGrabInteractable Grab { get; private set; }
        public Rigidbody Body { get; private set; }
        public bool Placed { get; internal set; }
        public bool Held => Grab && Grab.isSelected;
        public IXRSelectInteractor Holder => Grab && Grab.isSelected ? Grab.firstInteractorSelecting : null;

        void Awake()
        {
            Grab = GetComponent<XRGrabInteractable>();
            Body = GetComponent<Rigidbody>();
            Grab.selectEntered.AddListener(e => { if (owner) owner.OnGrabbed(this, e.interactorObject); });
            Grab.selectExited.AddListener(e => { if (owner) owner.OnReleased(this); });
        }
    }
}
