using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 1208g: 라디오 볼륨 다이얼 — 잡고(그립) 손목을 돌리면 볼륨이 바뀜.
    ///  · 시계 방향(앞에서 볼 때) = 크게, 반대 = 작게. 0 ~ maxDegrees 사이에서 멈춤
    ///  · 가까이서 잡아도, 멀리서 레이로 잡아도 손목 비틀기로 돌림 (작은 노브라 손을 원으로 돌리지 않음)
    ///  · 10% 마다 딸깍 + 진동
    /// RadioPlayer 가 Play 때 Knob_Vol 에 붙여 줌 (씬에 저장되는 컴포넌트 아님)
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class RadioDial : MonoBehaviour
    {
        public RadioPlayer radio;
        [Tooltip("회전축 (이 오브젝트 로컬). +Z = 라디오 앞쪽")] public Vector3 localAxis = Vector3.forward;
        [Tooltip("볼륨 0 → 1 까지 돌리는 각도")] public float maxDegrees = 270f;
        [Tooltip("손목 회전 대비 다이얼 회전 배율")] public float gain = 1.3f;

        public float Value => maxDegrees > 0f ? angle / maxDegrees : 0f;
        public bool Held => hand;

        XRSimpleInteractable inter;
        Transform hand;
        Vector3 prev;
        bool hasPrev;
        Quaternion baseRot;
        float angle, tickAcc;

        void Awake()
        {
            inter = GetComponent<XRSimpleInteractable>();
            baseRot = transform.localRotation;
            inter.selectEntered.AddListener(a => { hand = a.interactorObject.transform; hasPrev = false; XRFeedback.Pulse(hand, 0.25f, 0.04f); });
            inter.selectExited.AddListener(_ => hand = null);
        }

        /// 볼륨 값(0~1)에 맞게 다이얼 위치만 맞춤 (소리 없음)
        public void SetValue(float v)
        {
            angle = Mathf.Clamp01(v) * maxDegrees;
            Apply();
        }

        void Update()
        {
            if (!hand) return;
            var axis = transform.TransformDirection(localAxis).normalized;
            var s = Vector3.ProjectOnPlane(hand.up, axis);
            if (s.sqrMagnitude < 1e-6f) return;
            if (hasPrev)
            {
                float d = Vector3.SignedAngle(prev, s, axis);   // 축이 사용자 쪽 → + = 반시계
                if (Mathf.Abs(d) < 90f) AddRotation(-d * gain);
            }
            prev = s; hasPrev = true;
        }

        /// 시계 방향 + (테스트·다른 입력용)
        public void AddRotation(float degrees)
        {
            float a0 = angle;
            angle = Mathf.Clamp(angle + degrees, 0f, maxDegrees);
            if (Mathf.Approximately(a0, angle)) return;
            Apply();
            if (radio) radio.SetVolume(Value);
            tickAcc += Mathf.Abs(angle - a0);
            if (tickAcc >= maxDegrees * 0.1f)
            {
                tickAcc = 0f;
                ShopSfx.PlayAt(ShopSfx.Tick, transform.position, 0.5f);
                XRFeedback.Pulse(hand, 0.12f + 0.4f * Value, 0.03f);
            }
        }

        void Apply() => transform.localRotation = baseRot * Quaternion.AngleAxis(-angle, localAxis);
    }
}
