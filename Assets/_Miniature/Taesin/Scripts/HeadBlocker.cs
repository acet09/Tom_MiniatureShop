// 태신 영역: 몸(머리)을 움직여 걷는 이동(시뮬레이터 기본 이동, VR 에서 실제로 걷기)이 벽·물건을 통과하지 않게 막음
// 조이스틱/Shift 이동은 CharacterController 가 막지만, 머리 이동은 물리 충돌을 거치지 않아서 그대로 통과함.
// 매 프레임 몸 높이의 캡슐을 지난 위치 → 새 위치로 쓸어 보고, 부딪히면 XR Origin 을 되돌려 머리가 그 앞에 멈추게 함.
// Play 때 스스로 만들어짐 (씬 저장 없음)
using UnityEngine;

namespace Miniature.Missions
{
    public class HeadBlocker : MonoBehaviour
    {
        public float radius = 0.15f;
        [Tooltip("이 높이(발 기준)보다 낮은 것은 넘어감 (계단·문턱)")] public float stepHeight = 0.35f;

        Transform cam, origin;
        Vector3 last; bool has;
        readonly RaycastHit[] hits = new RaycastHit[16];
        static bool resetRequest;
        /// 스크립트로 순간이동시킨 직후 부르면 그 이동은 막지 않음
        public static void Teleported() => resetRequest = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!MiniatureTravel.Instance || FindAnyObjectByType<HeadBlocker>()) return;
            new GameObject("HeadBlocker (태신, 머리 이동 충돌)").AddComponent<HeadBlocker>();
        }

        void LateUpdate()
        {
            var tr = MiniatureTravel.Instance;
            if (!tr || !tr.xrOrigin) return;
            origin = tr.xrOrigin.transform;
            if (!cam) { var c = Camera.main; if (!c) return; cam = c.transform; }
            if (tr.Busy || resetRequest) { has = false; resetRequest = false; return; }   // 페이드 순간이동 중엔 검사 안 함

            var now = cam.position;
            if (!has) { last = now; has = true; return; }
            var move = now - last; move.y = 0f;
            float dist = move.magnitude;
            if (dist < 0.0005f) { last = now; FollowGround(now); return; }
            if (dist > 2f) { last = now; return; }      // 텔레포트 등 큰 이동은 통과

            float feet = origin.position.y;
            var p1 = new Vector3(last.x, feet + stepHeight + radius, last.z);
            var p2 = new Vector3(last.x, Mathf.Max(p1.y, now.y - 0.1f), last.z);
            var dir = move / dist;
            int n = Physics.CapsuleCastNonAlloc(p1, p2, radius, dir, hits, dist, ~0, QueryTriggerInteraction.Ignore);
            float allowed = dist;
            for (int i = 0; i < n; i++)
            {
                var col = hits[i].collider;
                if (!col || col.transform.IsChildOf(origin)) continue;            // 내 몸·손
                if (hits[i].distance <= 0f) continue;                              // 이미 겹친 것(시작부터)은 무시
                var rb = col.attachedRigidbody;
                if (rb && !rb.isKinematic && rb.mass < 5f && IsHeld(rb)) continue; // 손에 든 물건
                allowed = Mathf.Min(allowed, Mathf.Max(0f, hits[i].distance - 0.02f));
            }
            if (allowed < dist)
            {
                var back = dir * (allowed - dist);   // 음수 방향으로 되돌림
                origin.position += back;
                now += back;
            }
            last = now;
            FollowGround(now);
        }

        /// 걸어서(머리 이동) 계단·경사를 오르내리게: 머리 아래 땅 높이에 발을 맞춤 (한 번에 stepHeight 까지만 올라감)
        void FollowGround(Vector3 head)
        {
            float feet = origin.position.y;
            var from = new Vector3(head.x, feet + stepHeight + 0.2f, head.z);
            if (!Physics.SphereCast(from, 0.08f, Vector3.down, out var hit, stepHeight + 0.2f + 8f, ~0, QueryTriggerInteraction.Ignore)) return;
            if (hit.collider.transform.IsChildOf(origin)) return;
            float dy = hit.point.y - feet;
            if (dy > 0.01f && dy <= stepHeight) origin.position += Vector3.up * dy;                       // 올라감
            else if (dy < -0.01f) origin.position += Vector3.up * Mathf.Max(dy, -6f * Time.deltaTime - 0.05f); // 내려감 (떠 있지 않게 땅까지)
        }

        static bool IsHeld(Rigidbody rb)
        {
            var gi = rb.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            return gi && gi.isSelected;
        }
    }
}
