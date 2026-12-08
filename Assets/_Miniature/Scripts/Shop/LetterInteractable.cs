using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>S2 의뢰 편지: 잡으면 편지 내용 창이 열리고, [수락] 버튼을 누르면 의뢰 수락.</summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class LetterInteractable : MonoBehaviour
    {
        [Tooltip("편지 내용 + 수락 버튼 창 (처음엔 꺼둠)")] public GameObject panel;
        public PressButton acceptButton;
        public UnityEvent onAccepted;
        [Tooltip("편지 창이 펼쳐질 거리·높이 (눈 기준)")] public float panelDistance = 0.75f;
        public float panelHeight = -0.12f;

        public bool Accepted { get; private set; }

        void Awake()
        {
            var g = GetComponent<XRGrabInteractable>();
            g.selectEntered.AddListener(_ => Open());
            if (acceptButton) acceptButton.onPressed.AddListener(Accept);
            if (panel) panel.SetActive(false);
        }

        public void Open()
        {
            if (Accepted || !panel || panel.activeSelf) return;
            panel.SetActive(true);
            ShopSfx.Play(ShopSfx.Paper, 0.9f);
            var cam = Camera.main;
            if (cam)
            {
                // 눈앞 (조금 아래) 에 펼쳐짐
                var f = cam.transform.forward; f.y = 0f;
                if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
                f.Normalize();
                panel.transform.position = cam.transform.position + f * panelDistance + Vector3.up * panelHeight;
                panel.transform.rotation = Quaternion.LookRotation(f) * Quaternion.Euler(10f, 0f, 0f);
            }
        }

        public void Accept()
        {
            if (Accepted) return;
            Accepted = true;
            if (panel) panel.SetActive(false);
            ShopSfx.Play(ShopSfx.Accept, 0.9f);
            onAccepted?.Invoke();
        }
    }
}
