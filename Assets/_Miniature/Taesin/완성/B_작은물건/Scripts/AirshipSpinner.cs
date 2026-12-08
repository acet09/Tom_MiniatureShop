// 태신 영역: 비행선 움직이는 부품 (3D뷰어 html 과 같은 값)
//  - 프로펠러 9 rad/s, 엔진 바퀴(Flywheel) 2.5 rad/s, 톱니 1.2 rad/s × 잇수 비 (A 12 → B 9 → C 10)
//  - 앞에서 볼 때 A 시계, B·C 반시계
// 톱니 수리를 마치면 AirshipInteriorRepair 가 Run() 을 부름 (처음엔 멈춰 있음)
using UnityEngine;

namespace Miniature.Missions
{
    public class AirshipSpinner : MonoBehaviour
    {
        [Tooltip("자기(local) 좌표 회전축")] public Vector3 localAxis = Vector3.up;
        [Tooltip("초당 각도 (음수 = 반대 방향)")] public float degreesPerSecond = 60f;
        [Tooltip("켜면 처음부터 돎")] public bool running;
        [Tooltip("돌기 시작할 때 이 시간(초) 동안 서서히 빨라짐")] public float spinUp = 1.5f;

        float k;

        public void Run(bool on = true) { running = on; if (on) k = 0f; }

        void Update()
        {
            if (!running) return;
            k += Time.deltaTime;
            float s = spinUp > 0f ? Mathf.Clamp01(k / spinUp) : 1f;
            transform.Rotate(localAxis, degreesPerSecond * s * Time.deltaTime, Space.Self);
        }
    }
}
