using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>누르는 버튼 (레이로 선택하거나 트리거). 눌리는 움직임 + 딸깍 + 진동 + onPressed</summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class PressButton : MonoBehaviour
    {
        [Tooltip("눌려 들어가는 부분 (비우면 움직임 없음)")] public Transform cap;
        public Vector3 pressOffset = new Vector3(0f, -0.006f, 0f);
        public AudioClip clip;
        public float cooldown = 0.4f;
        public UnityEvent onPressed;

        float next;

        void Awake()
        {
            var inter = GetComponent<XRSimpleInteractable>();
            inter.selectEntered.AddListener(a => Press(a.interactorObject.transform));
            inter.activated.AddListener(a => Press(a.interactorObject.transform));
        }

        public void Press(Transform who = null)
        {
            if (Time.time < next) return;
            next = Time.time + cooldown;
            if (cap) StartCoroutine(Anim());
            ShopSfx.Play(clip ? clip : ShopSfx.Click, 0.8f);
            XRFeedback.Pulse(who, 0.35f, 0.06f);
            onPressed?.Invoke();
        }

        IEnumerator Anim()
        {
            var p0 = cap.localPosition;
            cap.localPosition = p0 + pressOffset;
            yield return new WaitForSeconds(0.12f);
            cap.localPosition = p0;
        }
    }
}
