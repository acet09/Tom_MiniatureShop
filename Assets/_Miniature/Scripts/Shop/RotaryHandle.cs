using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 잡고 돌리는 손잡이 (도르래·밸브·태엽·크랭크). 정해진 각도만큼 돌리면 완료.
    ///  - 손이 가까우면 손 위치로 원을 그리며 돌리고, 멀리서 레이로 잡으면 손목을 비틀어 돌린다.
    ///  - 30도마다 딸깍 소리 + 진동 (진행될수록 진동이 강해짐)
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class RotaryHandle : MonoBehaviour
    {
        [Tooltip("실제로 돌아가는 부분 (바퀴·손잡이). 비우면 이 오브젝트")] public Transform pivot;
        [Tooltip("pivot 의 로컬 회전축")] public Vector3 localAxis = Vector3.right;
        [Tooltip("완료까지 돌려야 하는 각도")] public float requiredDegrees = 720f;
        [Tooltip("손 움직임 대비 회전 배율")] public float gain = 1.5f;
        [Tooltip("이 거리(m) 안이면 손 위치로 돌림, 밖이면 손목 비틀기")] public float nearRadius = 0.6f;
        [Tooltip("완료 보고할 수리 지점 (선택)")] public RepairTask task;
        public UnityEvent<float> onProgress;
        public UnityEvent onCompleted;

        public float Progress { get; private set; }
        public bool Done { get; private set; }

        XRSimpleInteractable inter;
        Transform hand;
        Vector3 prev;
        bool hasPrev, prevNear;
        float accum, tickAcc;
        Quaternion baseRot;

        void Awake()
        {
            inter = GetComponent<XRSimpleInteractable>();
            if (!pivot) pivot = transform;
            baseRot = pivot.localRotation;
            inter.selectEntered.AddListener(a => { hand = a.interactorObject.transform; hasPrev = false; });
            inter.selectExited.AddListener(_ => hand = null);
        }

        void Update()
        {
            if (Done || !hand) return;
            Vector3 axis = pivot.TransformDirection(localAxis).normalized;
            bool near = (hand.position - pivot.position).magnitude < nearRadius;
            Vector3 s = near ? hand.position - pivot.position : hand.up;
            s = Vector3.ProjectOnPlane(s, axis);
            if (s.sqrMagnitude < 1e-8f) return;
            if (hasPrev && near == prevNear)
            {
                float d = Vector3.SignedAngle(prev, s, axis);
                if (Mathf.Abs(d) < 90f) AddRotation(d * gain);
            }
            prev = s;
            prevNear = near;
            hasPrev = true;
        }

        /// 회전 더하기 (테스트·다른 입력용으로도 사용 가능)
        public void AddRotation(float degrees)
        {
            if (Done) return;
            accum += degrees;
            pivot.localRotation = baseRot * Quaternion.AngleAxis(accum, localAxis);
            Progress = Mathf.Clamp01(Mathf.Abs(accum) / requiredDegrees);
            onProgress?.Invoke(Progress);
            tickAcc += Mathf.Abs(degrees);
            if (tickAcc >= 30f)
            {
                tickAcc = 0f;
                ShopSfx.Play(ShopSfx.Tick, 0.6f);
                XRFeedback.Pulse(hand, 0.15f + 0.45f * Progress, 0.03f);
            }
            if (Progress >= 1f) Finish();
        }

        void Finish()
        {
            Done = true;
            XRFeedback.Pulse(hand, 0.7f, 0.2f);
            if (inter.isSelected && inter.interactionManager) inter.interactionManager.CancelInteractableSelection((IXRSelectInteractable)inter);
            inter.enabled = false;
            onCompleted?.Invoke();
            if (task) task.Complete();
        }
    }
}
