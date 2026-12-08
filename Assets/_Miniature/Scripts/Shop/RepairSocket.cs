using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Miniature
{
    /// <summary>
    /// 맞는 부품(RepairPart.partId == acceptId)만 끼워지는 소켓. 끼우면 딸깍 소리·진동 → 부품 고정 → 완료.
    /// XRSocketInteractor 를 그대로 확장했으므로 Attach Transform 등 기존 설정을 그대로 쓴다.
    /// </summary>
    public class RepairSocket : XRSocketInteractor
    {
        [Header("수리")]
        [Tooltip("받을 부품 ID (비우면 RepairPart 아무거나)")] public string acceptId = "part";
        [Tooltip("완료 보고할 수리 지점 (선택)")] public RepairTask task;
        [Tooltip("끼운 부품을 더 이상 못 빼게 고정")] public bool lockPart = true;
        public UnityEvent onPlaced;

        public bool Filled { get; private set; }

        bool Match(IXRInteractable i)
        {
            if (i == null) return false;
            var p = i.transform.GetComponent<RepairPart>();
            return p && (string.IsNullOrEmpty(acceptId) || p.partId == acceptId);
        }

        public override bool CanHover(IXRHoverInteractable interactable) => !Filled && base.CanHover(interactable) && Match(interactable);
        public override bool CanSelect(IXRSelectInteractable interactable) => base.CanSelect(interactable) && Match(interactable);

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            if (Filled || !Match(args.interactableObject)) return;
            Filled = true;
            ShopSfx.Play(ShopSfx.Click, 0.9f);
            onPlaced?.Invoke();
            if (task) task.Complete();
            if (lockPart) StartCoroutine(Lock(args.interactableObject));
        }

        /// 손을 거치지 않고 부품을 바로 끼움 (자동 시연·연출)
        public void ForcePlace(RepairPart part)
        {
            if (Filled || !part) return;
            var g = part.GetComponent<XRGrabInteractable>();
            if (!g || !interactionManager) return;
            if (g.isSelected) interactionManager.CancelInteractableSelection((IXRSelectInteractable)g);
            interactionManager.SelectEnter((IXRSelectInteractor)this, (IXRSelectInteractable)g);
        }

        // 맞지 않는 부품이 들어오면 튕겨 냄
        float lastReject;
        Collider zone;
        readonly Collider[] overlap = new Collider[16];
        void LateUpdate()
        {
            if (Filled || string.IsNullOrEmpty(acceptId) || Time.time - lastReject < 0.6f) return;
            if (!zone) zone = GetComponent<Collider>();
            if (!zone) return;
            var b = zone.bounds;
            int n = Physics.OverlapBoxNonAlloc(b.center, b.extents, overlap, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var part = overlap[i].GetComponentInParent<RepairPart>();
                if (!part || part.partId == acceptId) continue;
                var g = part.GetComponent<XRGrabInteractable>();
                if (!g || !g.isSelected) continue;
                // 손에 들린 부품이 다른 소켓에 들어가 있는 경우는 제외
                if (g.firstInteractorSelecting is RepairSocket) continue;
                lastReject = Time.time;
                StartCoroutine(Reject(part, g));
                return;
            }
        }

        IEnumerator Reject(RepairPart part, XRGrabInteractable g)
        {
            var who = g.firstInteractorSelecting != null ? g.firstInteractorSelecting.transform : null;
            ShopSfx.Play(ShopSfx.Fail, 0.6f);
            XRFeedback.Pulse(who, 0.9f, 0.15f);
            GuideMessage.Show("모양이 맞지 않아요!", 1.5f);
            if (interactionManager) interactionManager.CancelInteractableSelection((IXRSelectInteractable)g);
            var t = part.transform;
            var away = t.position - transform.position; away.y = 0f;
            away = (away.sqrMagnitude < 1e-4f ? -transform.forward : away.normalized) * 0.45f + Vector3.up * 0.1f;
            var p0 = t.position;
            for (float k = 0f; k < 0.25f; k += Time.deltaTime) { t.position = p0 + away * Mathf.Sin(k / 0.25f * Mathf.PI * 0.5f); yield return null; }
        }

        IEnumerator Lock(IXRSelectInteractable part)
        {
            yield return null;
            var t = part.transform;
            var attach = GetAttachTransform(part);
            if (part is XRGrabInteractable g) g.enabled = false;
            var rb = t.GetComponent<Rigidbody>();
            if (rb) { rb.isKinematic = true; rb.useGravity = false; }
            t.SetParent(transform, true);
            if (attach) t.SetPositionAndRotation(attach.position, attach.rotation);
            socketActive = false;
        }
    }
}
