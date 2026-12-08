using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>잡았다 놓으면 잠시 뒤 제자리로 천천히 돌아감 (편지·공구·소인화 장치 등)</summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class ReturnHome : MonoBehaviour
    {
        public float delay = 1.2f;
        public float moveTime = 0.5f;

        XRGrabInteractable grab;
        Transform homeParent;
        Vector3 homePos;
        Quaternion homeRot;
        Coroutine co;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            homeParent = transform.parent;
            homePos = transform.localPosition;
            homeRot = transform.localRotation;
            grab.selectEntered.AddListener(_ => { if (co != null) StopCoroutine(co); co = null; });
            grab.selectExited.AddListener(_ => { if (isActiveAndEnabled) co = StartCoroutine(Back()); });
        }

        /// 잡고 있어도 바로 놓게 하고 제자리로
        public void Now()
        {
            if (grab.isSelected && grab.interactionManager) grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
            if (co != null) StopCoroutine(co);
            co = null;
            transform.SetParent(homeParent, true);
            transform.localPosition = homePos;
            transform.localRotation = homeRot;
        }

        IEnumerator Back()
        {
            yield return new WaitForSeconds(delay);
            transform.SetParent(homeParent, true);
            Vector3 p0 = transform.localPosition;
            Quaternion r0 = transform.localRotation;
            for (float t = 0f; t < moveTime; t += Time.deltaTime)
            {
                float e = Mathf.SmoothStep(0f, 1f, t / moveTime);
                transform.localPosition = Vector3.Lerp(p0, homePos, e);
                transform.localRotation = Quaternion.Slerp(r0, homeRot, e);
                yield return null;
            }
            transform.localPosition = homePos;
            transform.localRotation = homeRot;
            co = null;
        }
    }
}
