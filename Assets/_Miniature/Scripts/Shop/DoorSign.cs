using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>문 팻말 OPEN ↔ CLOSED. 선택(또는 트리거)하면 빙글 뒤집힘. pivot 이 Y축으로 180° 돈다.</summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class DoorSign : MonoBehaviour
    {
        public Transform pivot;
        public bool isOpen;
        public UnityEvent<bool> onFlipped;
        [Tooltip("지금 뒤집을 수 있는지 (흐름에서 제어)")] public bool allowFlip = true;

        bool busy;

        void Awake()
        {
            var si = GetComponent<XRSimpleInteractable>();
            si.selectEntered.AddListener(a => Flip(a.interactorObject.transform));
            si.activated.AddListener(a => Flip(a.interactorObject.transform));
            if (pivot) pivot.localRotation = Quaternion.Euler(0f, isOpen ? 180f : 0f, 0f);
        }

        public void Flip(Transform who = null)
        {
            if (busy) return;
            if (!allowFlip) { ShopSfx.Play(ShopSfx.Click, 0.5f); return; }
            StartCoroutine(Run(who));
        }

        IEnumerator Run(Transform who)
        {
            busy = true;
            isOpen = !isOpen;
            ShopSfx.Play(ShopSfx.Click, 0.9f);
            XRFeedback.Pulse(who, 0.45f, 0.08f);
            float a0 = isOpen ? 0f : 180f, a1 = isOpen ? 180f : 360f;
            for (float t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                if (pivot) pivot.localRotation = Quaternion.Euler(0f, Mathf.Lerp(a0, a1, Mathf.SmoothStep(0f, 1f, t / 0.45f)), 0f);
                yield return null;
            }
            if (pivot) pivot.localRotation = Quaternion.Euler(0f, isOpen ? 180f : 0f, 0f);
            XRFeedback.Pulse(who, 0.3f, 0.05f);
            busy = false;
            onFlipped?.Invoke(isOpen);
        }
    }
}
