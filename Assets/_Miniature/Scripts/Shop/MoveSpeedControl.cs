using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

namespace Miniature
{
    /// <summary>
    /// 썸스틱 이동 속도: 걷기 / 달리기 (1204).
    ///  - 왼손 썸스틱을 살짝 밀면 천천히, 끝까지 밀면 걷기 속도 (기본 동작: 기울인 만큼 비례)
    ///  - 왼손 썸스틱을 눌러(클릭) 달리기 켜기/끄기. 멈추면 자동으로 걷기로 돌아옴
    ///  - 키보드(XR 시뮬레이터): Left Shift 를 누르고 있는 동안 달리기
    /// </summary>
    public class MoveSpeedControl : MonoBehaviour
    {
        public ContinuousMoveProvider move;
        [Tooltip("걷기 속도 (m/s)")] public float walkSpeed = 1.6f;
        [Tooltip("달리기 속도 (m/s)")] public float runSpeed = 3.2f;
        [Tooltip("속도가 바뀌는 데 걸리는 시간 (초) — 갑자기 빨라지면 멀미")] public float blend = 0.35f;
        [Tooltip("멈춘 지 이만큼 지나면 걷기로 돌아옴 (초)")] public float autoWalkAfter = 0.6f;

        public bool Running { get; private set; }

        InputAction toggle, stick;
        float idle, speed;

        void Awake()
        {
            if (!move) move = GetComponentInChildren<ContinuousMoveProvider>();
            toggle = new InputAction("RunToggle", InputActionType.Button, "<XRController>{LeftHand}/{Primary2DAxisClick}");
            stick = new InputAction("RunStick", InputActionType.Value, "<XRController>{LeftHand}/{Primary2DAxis}");
            speed = walkSpeed;
        }

        void OnEnable() { toggle.Enable(); stick.Enable(); }
        void OnDisable() { toggle.Disable(); stick.Disable(); }
        void OnDestroy() { toggle.Dispose(); stick.Dispose(); }

        void Update()
        {
            if (!move) return;
            if (toggle.WasPressedThisFrame()) SetRunning(!Running);

            var v = stick.ReadValue<Vector2>();
            if (v.sqrMagnitude < 0.04f) { idle += Time.deltaTime; if (Running && idle > autoWalkAfter) SetRunning(false); }
            else idle = 0f;

            bool shift = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
            float target = Running || shift ? runSpeed : walkSpeed;
            speed = Mathf.MoveTowards(speed, target, (runSpeed - walkSpeed) / Mathf.Max(0.01f, blend) * Time.deltaTime);
            move.moveSpeed = speed;
        }

        void SetRunning(bool on)
        {
            if (Running == on) return;
            Running = on;
            XRFeedback.PulseBoth(on ? 0.25f : 0.12f, 0.05f);
        }
    }
}
