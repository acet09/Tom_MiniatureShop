using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 1204b: 가게 문 안쪽 위에 달린 출입 종. 문이 열리기 시작하면 딸랑 흔들리며 종소리.
    /// (문 각도가 변하는 것을 보고 판단 → 사장님이 열든 손님이 열든 다 울림)
    /// </summary>
    public class DoorBellRinger : MonoBehaviour
    {
        [Tooltip("문짝 (회전하는 오브젝트)")] public Transform door;
        [Tooltip("흔들릴 종 (매달린 피벗)")] public Transform bell;
        [Tooltip("흔들림 각도 / 줄어드는 시간")] public float swing = 28f, decay = 1.6f;
        public float volume = 0.9f;
        [Tooltip("문이 열릴 때 종소리도 낼지 (ShopDoor 가 이미 종소리를 내므로 기본은 흔들림만)")] public bool soundOnOpen = false;

        Quaternion doorClosed, bellRest;
        float t = 99f, lastAngle;
        bool wasOpen;

        void Start()
        {
            if (door) doorClosed = door.rotation;
            if (bell) bellRest = bell.localRotation;
        }

        /// 직접 울리기 (다른 스크립트에서)
        public void Ring() => Ring(true);

        void Ring(bool sound)
        {
            if (t < 0.25f) return;
            t = 0f;
            if (sound) ShopSfx.Play(ShopSfx.DoorBell, volume);
        }

        void Update()
        {
            if (door)
            {
                float a = Quaternion.Angle(doorClosed, door.rotation);
                bool open = a > 4f;
                if (open && !wasOpen) Ring(soundOnOpen);         // 열리기 시작할 때
                if (!open && wasOpen && lastAngle > 10f) t = Mathf.Min(t, 0.4f); // 닫힐 때는 작게 한 번 더 흔들림 (소리 없음)
                wasOpen = open; lastAngle = a;
            }
            if (!bell) return;
            t += Time.deltaTime;
            float k = Mathf.Exp(-t * 3f / decay);
            float ang = Mathf.Sin(t * 22f) * swing * k;
            bell.localRotation = bellRest * Quaternion.Euler(ang, 0f, ang * 0.35f);
        }
    }

    /// 1204b 꾸밈 작업 때 숨긴 원래 오브젝트 표시 (되돌리기용, 동작 없음)
    public class DecorHidden : MonoBehaviour { }
}
