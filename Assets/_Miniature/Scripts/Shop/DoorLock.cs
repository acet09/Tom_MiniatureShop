using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 문 빗장. 선택(또는 트리거)하면 빗장이 옆으로 밀림.
    ///  잠김 → 풀림 (allowUnlock 일 때) / 풀림 → 잠김 (allowLock 일 때). 1130: 시작은 잠긴 상태
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class DoorLock : MonoBehaviour
    {
        public Transform bolt;
        [Tooltip("잠겼을 때 빗장이 밀려 있는 거리 (풀린 자리 기준)")] public Vector3 lockedOffset = new Vector3(0f, 0f, 0.08f);
        public bool startLocked = true;
        public bool allowLock;
        public bool allowUnlock;
        public UnityEvent onLocked;
        public UnityEvent onUnlocked;
        [HideInInspector] public string notYetMessage = "아직 잠글 때가 아니에요";
        [HideInInspector] public string notYetUnlockMessage = "먼저 문 팻말을 뒤집으세요";
        /// 잠그기 전에 확인 (예: 문이 열려 있으면 false)
        public System.Func<bool> canLock;
        [HideInInspector] public string cantLockMessage = "먼저 문을 닫으세요";
        public bool Locked { get; private set; }

        Vector3 openPos;
        bool busy;

        void Awake()
        {
            var si = GetComponent<XRSimpleInteractable>();
            si.selectEntered.AddListener(a => Toggle(a.interactorObject.transform));
            si.activated.AddListener(a => Toggle(a.interactorObject.transform));
            if (bolt) openPos = bolt.localPosition;
            Locked = startLocked;
            if (bolt && Locked) bolt.localPosition = openPos + lockedOffset;
        }

        public void Toggle(Transform who = null)
        {
            if (Locked) Unlock(who); else Lock(who);
        }

        public void Lock(Transform who = null)
        {
            if (Locked || busy) return;
            if (!allowLock) { Refuse(who, notYetMessage); return; }
            if (canLock != null && !canLock()) { Refuse(who, cantLockMessage); return; }
            Locked = true;
            StartCoroutine(Slide(true, who));
        }

        public void Unlock(Transform who = null)
        {
            if (!Locked || busy) return;
            if (!allowUnlock) { Refuse(who, notYetUnlockMessage); return; }
            Locked = false;
            StartCoroutine(Slide(false, who));
        }

        void Refuse(Transform who, string msg)
        {
            ShopSfx.Play(ShopSfx.Click, 0.5f);
            XRFeedback.Pulse(who, 0.2f, 0.04f);
            if (!string.IsNullOrEmpty(msg)) GuideMessage.Show(msg, 2f);
        }

        IEnumerator Slide(bool toLocked, Transform who)
        {
            busy = true;
            ShopSfx.Play(ShopSfx.Lock, 0.9f);
            XRFeedback.Pulse(who, 0.6f, 0.1f);
            if (bolt)
            {
                var p0 = bolt.localPosition;
                var p1 = toLocked ? openPos + lockedOffset : openPos;
                for (float t = 0f; t < 0.3f; t += Time.deltaTime) { bolt.localPosition = Vector3.Lerp(p0, p1, Mathf.SmoothStep(0f, 1f, t / 0.3f)); yield return null; }
                bolt.localPosition = p1;
            }
            busy = false;
            (toLocked ? onLocked : onUnlocked)?.Invoke();
        }
    }
}
