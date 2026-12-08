using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 1204 오프닝: 작업대 위에 끈으로 잘 말려 있는 공구 가방.
    /// 가리키고 트리거(또는 그립) → 살짝 들렸다가 작업대 위로 촤르륵 펼쳐지고, 펼쳐진 공구세트(ToolSet)가 나타난다.
    /// 펼쳐지면 Picked 이벤트 (오프닝이 왼손 Y 공구 가방을 잠금 해제).
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class ToolRollPack : MonoBehaviour
    {
        [Tooltip("작업대의 펼쳐진 공구세트 (ToolSet (공구세트))")] public Transform toolSet;
        [Tooltip("펼쳐지는 가죽 (ToolSet 아래 ToolRoll)")] public Transform openRoll;
        [Tooltip("말린 가방 모양 (이 오브젝트의 자식)")] public Transform rolledVisual;
        [Tooltip("ToolSet 기준: 펼친 가죽의 먼쪽 끝 z / 가까운 끝 z")] public float farZ = 0.255f, nearZ = -0.395f;
        public float radius = 0.055f;
        public float unrollTime = 1.1f;
        [Header("1204b: 누르면 바로 손으로 습득")]
        [Tooltip("켜면 펼치지 않고 가방이 손으로 날아와 바로 습득됨 (공구 가방이 열려 보임)")] public bool acquireToHand = true;
        public float flyTime = 0.55f;

        public bool Packed { get; private set; }
        public bool Busy { get; private set; }
        public event System.Action Picked;

        XRSimpleInteractable inter;
        XRSimpleInteractable toolSetInter;
        Vector3 openScale, openPos;

        void Awake()
        {
            inter = GetComponent<XRSimpleInteractable>();
            inter.selectEntered.AddListener(_ => Pick());
            inter.activated.AddListener(_ => Pick());
            if (toolSet) toolSetInter = toolSet.GetComponent<XRSimpleInteractable>();
            if (openRoll) { openScale = openRoll.localScale; openPos = openRoll.localPosition; }
        }

        /// 말린 상태로 만들기 (오프닝 시작)
        public void Pack()
        {
            Packed = true; Busy = false;
            gameObject.SetActive(true);
            if (openRoll) openRoll.gameObject.SetActive(false);
            if (toolSetInter) toolSetInter.enabled = false;
            if (rolledVisual) { rolledVisual.localPosition = Vector3.zero; rolledVisual.localRotation = Quaternion.identity; rolledVisual.localScale = Vector3.one; }
        }

        /// 1208g: 장면 바로가기 — 연출 없이 바로 챙긴 상태로 (가방은 사라지고 왼손 Y 로 열림)
        public void AcquireNow()
        {
            StopAllCoroutines();
            gameObject.SetActive(false);
            if (toolSetInter) toolSetInter.enabled = true;
            Packed = false; Busy = false;
            ToolBag.Unlocked = true;
            ToolInventory.GiveScrewdriver();
        }

        public void Pick()
        {
            if (!Packed || Busy || !isActiveAndEnabled) return;
            StartCoroutine(acquireToHand ? Acquire() : Unroll());
        }

        IEnumerator Unroll()
        {
            Busy = true;
            ShopSfx.Play(ShopSfx.Paper, 0.8f);
            var vis = rolledVisual ? rolledVisual : transform;
            // 1) 살짝 들었다 내려놓기 (끈 풀기)
            for (float t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                float k = t / 0.45f;
                vis.localPosition = Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.07f);
                vis.localRotation = Quaternion.Euler(0f, Mathf.Sin(k * Mathf.PI * 2f) * 8f, 0f);
                yield return null;
            }
            vis.localPosition = Vector3.zero; vis.localRotation = Quaternion.identity;
            ShopSfx.Play(ShopSfx.Click, 0.6f);
            yield return new WaitForSeconds(0.15f);

            // 2) 먼 끝에서 가까운 끝으로 굴러오며 펼쳐짐
            if (openRoll)
            {
                openRoll.gameObject.SetActive(true);
                SetOpen(0.02f);
            }
            var start = transform.position;
            Vector3 dir = toolSet ? -toolSet.forward : -transform.forward;
            float dist = farZ - nearZ;
            ShopSfx.Play(ShopSfx.Paper, 0.7f);
            for (float t = 0f; t < unrollTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / unrollTime);
                SetOpen(Mathf.Max(0.02f, k));
                float r = Mathf.Lerp(1f, 0.35f, k);
                transform.position = start + dir * (dist * k) + Vector3.down * (radius * (1f - r));
                vis.localScale = new Vector3(1f, r, r);
                vis.localRotation = Quaternion.Euler(-k * dist / radius * Mathf.Rad2Deg, 0f, 0f);
                yield return null;
            }
            SetOpen(1f);
            gameObject.SetActive(false);
            transform.position = start;
            if (toolSetInter) toolSetInter.enabled = true;
            Packed = false; Busy = false;
            ShopSfx.Play(ShopSfx.Accept, 0.6f);
            Picked?.Invoke();
        }

        /// 1204b→1204s: 가방이 살짝 떠올랐다가 몸 쪽으로 쏙 들어가며 습득 → 공구 가방 잠금 해제 + 한 번 열어서 보여 줌
        IEnumerator Acquire()
        {
            Busy = true;
            ShopSfx.Play(ShopSfx.Paper, 0.8f);
            XRFeedback.PulseBoth(0.3f, 0.06f);
            var vis = rolledVisual ? rolledVisual : transform;
            Vector3 start = transform.position, s0 = transform.localScale;
            Quaternion r0 = transform.rotation;
            // 1) 살짝 떠오름
            for (float t = 0f; t < 0.2f; t += Time.deltaTime)
            {
                transform.position = start + Vector3.up * (0.06f * Mathf.SmoothStep(0f, 1f, t / 0.2f));
                yield return null;
            }
            // 2) 1204s: 몸 쪽(가슴~허리)으로 쏙 들어가며 작아짐
            Vector3 lift = transform.position;
            for (float t = 0f; t < flyTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / flyTime);
                Vector3 to = BodyPoint();
                var p = Vector3.Lerp(lift, to, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.08f);
                transform.position = p;
                transform.rotation = Quaternion.Slerp(r0, r0 * Quaternion.Euler(0f, 160f, 0f), k);
                transform.localScale = s0 * Mathf.Lerp(1f, 0.04f, k * k);
                yield return null;
            }
            ShopSfx.Play(ShopSfx.Accept, 0.7f);
            XRFeedback.PulseBoth(0.6f, 0.12f);
            gameObject.SetActive(false);
            transform.SetPositionAndRotation(start, r0);
            transform.localScale = s0;
            if (toolSetInter) toolSetInter.enabled = true;
            Packed = false; Busy = false;
            ToolBag.Unlocked = true;
            ToolInventory.GiveScrewdriver();   // 1205c: 공구 가방 = 공구세트 → 미니어처(비행선·마을)로 들어갈 수 있음
            // 1204k: 습득만 하고 사라짐 (가방은 왼손 Y 로 열 때 눈앞에서 펼쳐짐)
            Picked?.Invoke();
        }

        /// 몸 안쪽 지점: 머리 아래 약 45cm, 앞으로 10cm (가슴~명치)
        static Vector3 BodyPoint()
        {
            var cam = Camera.main;
            if (!cam) return Vector3.zero;
            var f = cam.transform.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            return cam.transform.position + f.normalized * 0.1f + Vector3.down * 0.45f;
        }

        static Transform FindHand()
        {
            foreach (var n in new[] { "Left Controller", "LeftHand Controller", "Left Hand", "Right Controller" })
            {
                var g = GameObject.Find(n);
                if (g && g.activeInHierarchy) return g.transform;
            }
            return null;
        }

        static Vector3 HandPoint(Transform hand)
        {
            if (hand) return hand.position;
            var cam = Camera.main;
            if (cam) return cam.transform.position + cam.transform.forward * 0.3f - Vector3.up * 0.45f;
            return Vector3.zero;
        }

        void SetOpen(float s)
        {
            if (!openRoll) return;
            openRoll.localScale = new Vector3(openScale.x, openScale.y, openScale.z * s);
            openRoll.localPosition = openPos + Vector3.forward * (farZ * (1f - s));
        }
    }
}
