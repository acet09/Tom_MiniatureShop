using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>S3 손으로 고쳐 보기: 공구를 잡고 미니어처에 대고 트리거(Activate) → ShopFlow 가 판단 (너무 작아 실패)</summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class HandRepairAttempt : MonoBehaviour
    {
        [Tooltip("공구 끝 (비우면 공구 가운데)")] public Transform tip;

        void Awake()
        {
            GetComponent<XRGrabInteractable>().activated.AddListener(a =>
            {
                if (ShopFlow.Instance) ShopFlow.Instance.OnToolUsed(tip ? tip.position : transform.position, a.interactorObject.transform);
            });
        }
    }
}
