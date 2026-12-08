using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 미니어처(받침째) 옮기기. 잡고 들어서 목표 자리(작업대·카운터) 근처에 놓으면 그 자리에 딱 맞게 내려앉는다.
    /// 목표가 아닌 곳에 놓으면 원래 자리로 돌아감.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class DioramaCarry : MonoBehaviour
    {
        public Transform[] spots;
        public float snapRadius = 1.3f;
        [Tooltip("지금 놓을 수 있는 자리 이름 (비우면 아무 데나)")] public string allowedSpot;
        public UnityEvent<string> onPlaced;

        public string CurrentSpot { get; private set; }
        XRGrabInteractable grab;
        Transform last;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            grab.selectExited.AddListener(_ => { if (isActiveAndEnabled) StartCoroutine(Release()); });
            grab.selectEntered.AddListener(_ => ShopSfx.Play(ShopSfx.Plank, 0.6f));
        }

        public void SetGrabbable(bool on)
        {
            if (!grab) grab = GetComponent<XRGrabInteractable>();
            grab.enabled = on;
        }

        public Transform Spot(string n)
        {
            foreach (var s in spots) if (s && s.name == n) return s;
            return null;
        }

        /// 즉시 놓기 (초기 배치)
        public void SnapTo(string n)
        {
            var s = Spot(n);
            if (!s) return;
            transform.SetPositionAndRotation(s.position, s.rotation);
            last = s;
            CurrentSpot = n;
        }

        /// 천천히 옮겨 놓기 (자동 시연·연출)
        public IEnumerator MoveTo(string n, float time = 1.2f, bool notify = true)
        {
            var s = Spot(n);
            if (!s) yield break;
            yield return Glide(s.position, s.rotation, time);
            last = s;
            CurrentSpot = n;
            ShopSfx.Play(ShopSfx.Plank, 0.8f);
            if (notify) onPlaced?.Invoke(n);
        }

        IEnumerator Release()
        {
            Transform best = null;
            float bd = snapRadius;
            foreach (var s in spots)
            {
                if (!s || (!string.IsNullOrEmpty(allowedSpot) && s.name != allowedSpot)) continue;
                float d = Vector3.Distance(transform.position, s.position);
                if (d < bd) { bd = d; best = s; }
            }
            if (best)
            {
                yield return Glide(best.position, best.rotation, 0.45f);
                last = best;
                CurrentSpot = best.name;
                ShopSfx.Play(ShopSfx.Plank, 0.8f);
                XRFeedback.PulseBoth(0.4f, 0.08f);
                onPlaced?.Invoke(best.name);
            }
            else if (last)
            {
                if (!string.IsNullOrEmpty(allowedSpot)) GuideMessage.Show("여기가 아니에요 — 빛나는 자리에 내려놓으세요", 2.5f);
                yield return Glide(last.position, last.rotation, 0.6f);
            }
        }

        IEnumerator Glide(Vector3 p, Quaternion r, float time)
        {
            var p0 = transform.position; var r0 = transform.rotation;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float e = Mathf.SmoothStep(0f, 1f, t / time);
                transform.SetPositionAndRotation(Vector3.Lerp(p0, p, e), Quaternion.Slerp(r0, r, e));
                yield return null;
            }
            transform.SetPositionAndRotation(p, r);
        }
    }
}
