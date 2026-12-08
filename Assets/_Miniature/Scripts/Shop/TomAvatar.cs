using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 가게 주인 "톰" 몸 — VR 플레이어(머리·두 손)를 따라 움직인다.
    /// 헤드셋(1인칭)에는 안 보이고(ThirdPerson 레이어), 3인칭 관전 카메라·녹화 화면에만 보인다.
    /// 걷기: 이동 속도로 다리·팔 흔들기 / 손: 컨트롤러 쪽으로 팔을 뻗음 / 머리: 시선 방향
    /// </summary>
    public class TomAvatar : MonoBehaviour
    {
        public Transform body, head, armL, armR, legL, legR;
        [Tooltip("아래팔 (있으면 2관절 IK로 손이 컨트롤러에 정확히 닿음)")] public Transform forearmL, forearmR;
        public float upperLength = 0.31f, foreLength = 0.31f;
        [Tooltip("모델의 눈높이 (m)")] public float eyeHeight = 1.6f;
        [Tooltip("어깨~손 길이 (m)")] public float armLength = 0.62f;
        [Tooltip("머리(카메라) 기준 몸이 뒤로 물러난 거리")] public float bodyBack = 0.1f;

        public static TomAvatar Instance { get; private set; }

        Transform cam, handL, handR, overrideL, overrideR;
        float layerCheck;
        float yaw, speed, phase;
        Vector3 lastPos, body0;
        Quaternion head0, armL0, armR0, legL0, legR0;
        bool init;

        void Awake()
        {
            Instance = this;
            if (body) body0 = body.localPosition;
            if (head) head0 = head.localRotation;
            if (armL) armL0 = armL.localRotation;
            if (armR) armR0 = armR.localRotation;
            if (legL) legL0 = legL.localRotation;
            if (legR) legR0 = legR.localRotation;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// 자동 시연 등에서 손이 잡을 물체 지정 (null 이면 컨트롤러로)
        public void SetHandOverride(bool right, Transform target)
        {
            if (right) overrideR = target; else overrideL = target;
        }

        bool Bind()
        {
            var tr = MiniatureTravel.Instance;
            if (!tr || !tr.xrOrigin || !tr.xrOrigin.Camera) return false;
            cam = tr.xrOrigin.Camera.transform;
            BindHands();
            return true;
        }

        /// 손 모델(ControllerHand)의 손목(Cuff)을 팔 목표로. 손 모델이 늦게 생기면 다시 시도 (1129)
        void BindHands()
        {
            foreach (var h in FindObjectsByType<ControllerHand>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform t = null;
                foreach (var c in h.GetComponentsInChildren<Transform>(true)) if (c.name == "Cuff") { t = c; break; }
                if (!t) t = h.transform.parent ? h.transform.parent : h.transform;
                if (h.isLeft) handL = t; else handR = t;
            }
        }

        void LateUpdate()
        {
            if (!cam && !Bind()) return;
            var origin = MiniatureTravel.Instance.xrOrigin.transform;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            float floorY = origin.position.y;
            float s = Mathf.Clamp((cam.position.y - floorY) / eyeHeight, 0.8f, 1.2f);
            transform.localScale = Vector3.one * s;

            float camYaw = cam.eulerAngles.y;
            var flat = new Vector3(cam.position.x, floorY, cam.position.z);
            var pos = flat - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * bodyBack * s;
            var v = (pos - lastPos) / dt; v.y = 0f;
            bool jumped = !init || v.magnitude > 8f; // 순간이동·텔레포트
            if (jumped)
            {
                yaw = camYaw;
                speed = 0f;
                pos = flat - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * bodyBack * s;
                init = true;
            }
            else
            {
                speed = Mathf.Lerp(speed, v.magnitude, dt * 8f);
                float diff = Mathf.DeltaAngle(yaw, camYaw);
                if (Mathf.Abs(diff) > 35f || speed > 0.3f)
                    yaw = Mathf.MoveTowardsAngle(yaw, camYaw, (speed > 0.3f ? 260f : 140f) * dt);
            }
            lastPos = pos;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

            // 머리 = 시선
            if (head)
            {
                var local = (Quaternion.Inverse(transform.rotation) * cam.rotation).eulerAngles;
                float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, local.x), -45f, 55f);
                float hy = Mathf.Clamp(Mathf.DeltaAngle(0f, local.y), -70f, 70f);
                head.localRotation = head0 * Quaternion.Euler(pitch, hy, 0f);
            }

            // 걷기
            float k = Mathf.Clamp01(speed / 1.4f);
            phase += dt * (3f + speed * 4f) * (k > 0.02f ? 1f : 0f);
            float sw = Mathf.Sin(phase);
            if (legL) legL.localRotation = legL0 * Quaternion.Euler(sw * 30f * k, 0f, 0f);
            if (legR) legR.localRotation = legR0 * Quaternion.Euler(-sw * 30f * k, 0f, 0f);
            if (body) body.localPosition = body0 + Vector3.up * Mathf.Abs(Mathf.Cos(phase)) * 0.025f * k;

            if (forearmL && forearmR)
            {
                IK(armL, forearmL, overrideL ? overrideL : handL, true, -sw * 26f * k, s);
                IK(armR, forearmR, overrideR ? overrideR : handR, false, sw * 26f * k, s);
            }
            else
            {
                Arm(armL, handL, armL0, -sw * 26f * k, s, dt);
                Arm(armR, handR, armR0, sw * 26f * k, s, dt);
            }

            // 손 모델은 1인칭·3인칭 모두에 보임 (톰 팔 끝 = 손목). 예전 FirstPersonOnly 레이어가 남아 있으면 Default 로 (1129)
            layerCheck -= dt;
            if (layerCheck <= 0f)
            {
                layerCheck = 1f;
                if (!handL || !handR) BindHands();
                int fp = LayerMask.NameToLayer("FirstPersonOnly");
                foreach (var h in FindObjectsByType<ControllerHand>(FindObjectsSortMode.None))
                    foreach (var t in h.GetComponentsInChildren<Transform>(true))
                        if (t.gameObject.layer == fp) t.gameObject.layer = 0;
            }
        }

        /// 2관절 IK: 어깨 → 팔꿈치 → 손(목표). 닿지 않으면 팔이 조금 늘어남(최대 1.5배)
        void IK(Transform upper, Transform fore, Transform target, bool left, float swing, float s)
        {
            var S = upper.position;
            float a = upperLength * s, b = foreLength * s;
            Vector3 T;
            bool active = target && target.gameObject.activeInHierarchy;
            if (active) T = target.position;
            else T = S + Quaternion.AngleAxis(swing, transform.right) * (Vector3.down * (a + b) * 0.97f);
            var d = T - S;
            float dist = Mathf.Max(d.magnitude, 0.05f);
            var dir = d / dist;
            float stretch = 1f;
            if (dist > (a + b) * 0.995f)
            {
                stretch = Mathf.Min(dist / ((a + b) * 0.995f), 2.0f);
                a *= stretch; b *= stretch;
            }
            // 팔꿈치는 몸 바깥·아래·약간 뒤로
            var pole = S + transform.right * (left ? -0.4f : 0.4f) * s + Vector3.down * 0.5f * s - transform.forward * 0.25f * s;
            var n = (pole - S) - dir * Vector3.Dot(pole - S, dir);
            if (n.sqrMagnitude < 1e-6f) n = Vector3.down;
            n.Normalize();
            float reach = Mathf.Min(dist, a + b - 1e-4f);
            float cosA = Mathf.Clamp((a * a + reach * reach - b * b) / (2f * a * reach), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            var E = S + dir * a * cosA + n * a * sinA;

            Orient(upper, E - S);
            fore.position = E;
            Orient(fore, (S + dir * Mathf.Min(dist, (a + b) * 2.0f)) - E);
            upper.localScale = new Vector3(1f, stretch, 1f);
            fore.localScale = new Vector3(1f, stretch, 1f);
        }

        void Orient(Transform t, Vector3 along)
        {
            if (along.sqrMagnitude < 1e-8f) return;
            var up = -along.normalized;
            var f = transform.forward - up * Vector3.Dot(transform.forward, up);
            if (f.sqrMagnitude < 1e-4f) f = -transform.up;
            t.rotation = Quaternion.LookRotation(f.normalized, up);
        }

        void Arm(Transform arm, Transform hand, Quaternion rest, float swing, float s, float dt)
        {
            if (!arm) return;
            var target = rest * Quaternion.Euler(swing, 0f, 0f);
            if (hand && hand.gameObject.activeInHierarchy)
            {
                var to = hand.position - arm.position;
                if (to.magnitude < armLength * s * 1.8f && to.sqrMagnitude > 1e-4f)
                {
                    // 팔(-Y 방향)이 손을 향하도록, 팔꿈치는 몸 바깥·아래로
                    var fwd = Vector3.Cross(to, transform.right);
                    if (fwd.sqrMagnitude < 1e-5f) fwd = transform.forward;
                    var world = Quaternion.LookRotation(fwd.normalized, -to.normalized);
                    target = Quaternion.Inverse(arm.parent.rotation) * world;
                }
            }
            arm.localRotation = Quaternion.Slerp(arm.localRotation, target, dt * 14f);
        }
    }
}
