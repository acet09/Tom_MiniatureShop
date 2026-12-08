using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 손님 후보 시연용 (1130): 두 지점 사이를 왔다 갔다 걸으며, 양손 사이에 상자를 들고 있음.
    /// 애니메이터는 Walk_Carry 동작을 계속 재생. 손 뼈는 이름에 "hand"와 l/r 가 들어간 것을 찾음.
    /// </summary>
    public class CarryWalkDemo : MonoBehaviour
    {
        public Transform box;
        public Vector3 pointA, pointB;
        public float speed = 1.0f;
        [Tooltip("양손 가운데에서 앞쪽으로 (m)")] public float forward = 0.06f;
        [Tooltip("양손 가운데에서 위쪽으로 (m)")] public float up = 0.0f;
        public float turnTime = 0.6f;

        Transform handL, handR;
        bool toB = true;
        float turnT;

        void Start()
        {
            foreach (var t in GetComponentsInChildren<Transform>())
            {
                var n = t.name.ToLowerInvariant();
                if (!(n.Contains("hand") || n.Contains("fist")) || n.EndsWith("_end") || n.Contains("thumb") || n.Contains("index") || n.Contains("finger")) continue; // Quaternius: Fist.L / Fist.R
                bool l = n.EndsWith(".l") || n.EndsWith("_l") || n.EndsWith("left") || n.Contains("hand.l") || n.Contains("handl") || n.Contains("left");
                bool r = n.EndsWith(".r") || n.EndsWith("_r") || n.EndsWith("right") || n.Contains("hand.r") || n.Contains("handr") || n.Contains("right");
                if (l && !handL) handL = t; else if (r && !handR) handR = t;
            }
            transform.position = pointA;
        }

        void Update()
        {
            var target = toB ? pointB : pointA;
            var d = target - transform.position; d.y = 0f;
            if (d.magnitude < 0.05f)
            {
                turnT += Time.deltaTime;
                var back = (toB ? pointA : pointB) - transform.position; back.y = 0f;
                if (back.sqrMagnitude > 1e-4f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(back), Time.deltaTime / Mathf.Max(0.05f, turnTime) * 4f);
                if (turnT > turnTime) { toB = !toB; turnT = 0f; }
                return;
            }
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), Time.deltaTime * 8f);
            transform.position += d.normalized * Mathf.Min(speed * transform.lossyScale.y * Time.deltaTime, d.magnitude);
        }

        void LateUpdate()
        {
            if (!box) return;
            Vector3 mid = handL && handR ? (handL.position + handR.position) * 0.5f : transform.position + Vector3.up * transform.lossyScale.y * 1.0f;
            box.SetPositionAndRotation(mid + transform.forward * forward + Vector3.up * up, transform.rotation);
        }
    }
}
