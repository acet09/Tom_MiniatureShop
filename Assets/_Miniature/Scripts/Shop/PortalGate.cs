using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 포탈. 손(컨트롤러)을 대거나 몸이 들어가거나, 레이로 선택하면 작동.
    /// Exit 모드 = 수리점으로 귀환 / Custom = onTouched 이벤트만.
    /// </summary>
    public class PortalGate : MonoBehaviour
    {
        public enum Mode { Custom, ExitToShop }
        public Mode mode = Mode.Custom;
        public float radius = 0.5f;
        public Transform ring;
        public UnityEvent onTouched;

        bool used, armed;
        float appear;
        Transform[] hands;

        void OnEnable()
        {
            used = false;
            appear = 0f;
            armed = false;
            ShopSfx.Play(ShopSfx.Portal, 0.7f);
            var si = GetComponent<XRSimpleInteractable>();
            if (si) { si.selectEntered.RemoveListener(OnSelect); si.selectEntered.AddListener(OnSelect); }
        }

        void OnSelect(UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs a) => Touch();

        void Update()
        {
            appear = Mathf.MoveTowards(appear, 1f, Time.deltaTime * 1.5f);
            float s = Mathf.SmoothStep(0f, 1f, appear);
            transform.localScale = Vector3.one * Mathf.Max(0.001f, s);
            if (ring) ring.Rotate(0f, 0f, 90f * Time.deltaTime, Space.Self);
            if (used || appear < 1f) return;

            var tr = MiniatureTravel.Instance;
            if (tr && tr.Busy) return;
            float r = radius * transform.lossyScale.x;
            bool near = false;
            if (hands == null || hands.Length == 0)
            {
                var hs = FindObjectsByType<ControllerHand>(FindObjectsSortMode.None);
                hands = new Transform[hs.Length];
                for (int i = 0; i < hs.Length; i++) hands[i] = hs[i].transform;
            }
            foreach (var h in hands) if (h && (h.position - transform.position).sqrMagnitude < r * r) near = true;
            var cam = Camera.main;
            if (cam && (cam.transform.position - transform.position).sqrMagnitude < r * r * 1.5f) near = true;
            // 시작할 때 이미 안에 있으면 한 번 나갔다 와야 함
            if (!armed) { armed = !near; return; }
            if (near) Touch();
        }

        public void Touch()
        {
            if (used) return;
            used = true;
            ShopSfx.Play(ShopSfx.Shrink, 0.9f);
            XRFeedback.Pulse((Transform)null, 0.7f, 0.4f);
            onTouched?.Invoke();
            if (mode == Mode.ExitToShop && MiniatureTravel.Instance) MiniatureTravel.Instance.ExitToWorkshop();
        }
    }
}
