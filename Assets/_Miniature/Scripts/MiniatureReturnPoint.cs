using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 마을 안의 "작업실로 돌아가기" 지점 (바닥의 빛나는 원).
    /// 플레이어가 원 안에 들어와 dwellTime 초 동안 머물면 커지면서 작업실로 돌아간다.
    /// 문을 선택하는 방식 대신, 특정 위치에 도달하면 돌아오는 방식.
    /// 원 안에서 마을에 도착한 경우에는 한 번 밖으로 나갔다 와야 작동한다 (도착하자마자 돌아가는 것 방지).
    /// </summary>
    public class MiniatureReturnPoint : MonoBehaviour
    {
        [Tooltip("도달 반경 (m, 실제 크기 기준)")] public float radius = 1.2f;
        [Tooltip("원 안에 머물러야 하는 시간 (초)")] public float dwellTime = 0.8f;
        [Tooltip("높이 허용 범위 (m)")] public float heightTolerance = 1.5f;

        [Header("Visual")]
        [Tooltip("바닥 원 (머무는 동안 차오름)")] public Transform ring;
        [Tooltip("빛 기둥 (천천히 회전·숨쉬기)")] public Transform beam;
        [Tooltip("차오르는 안쪽 원")] public Transform fill;

        float inside;      // 머문 시간
        bool armed;        // 원 밖에 한 번 나갔는지
        Vector3 ringScale, beamScale;

        void Awake()
        {
            if (ring) ringScale = ring.localScale;
            if (beam) beamScale = beam.localScale;
            if (fill) fill.localScale = new Vector3(0f, fill.localScale.y, 0f);
        }

        void OnEnable() { MiniatureTravel.Arrived += OnArrived; }
        void OnDisable() { MiniatureTravel.Arrived -= OnArrived; }

        void OnArrived()
        {
            inside = 0f;
            armed = !IsInside();
        }

        bool IsInside()
        {
            var tr = MiniatureTravel.Instance;
            if (!tr) return false;
            Vector3 p = tr.PlayerFloor;
            Vector3 c = transform.position;
            if (Mathf.Abs(p.y - c.y) > heightTolerance) return false;
            p.y = c.y = 0f;
            return (p - c).sqrMagnitude <= radius * radius;
        }

        void Update()
        {
            float k = 0f;
            var tr = MiniatureTravel.Instance;
            if (tr && tr.InMiniature && !tr.Busy)
            {
                bool inNow = IsInside();
                if (!inNow) armed = true;
                inside = inNow && armed ? inside + Time.deltaTime : 0f;
                k = Mathf.Clamp01(inside / dwellTime);
                if (inside >= dwellTime)
                {
                    inside = 0f;
                    armed = false;
                    tr.ExitToWorkshop();
                }
            }
            else inside = 0f;

            // 연출
            float breathe = 1f + Mathf.Sin(Time.time * 2.2f) * 0.05f;
            if (ring) ring.localScale = new Vector3(ringScale.x * breathe, ringScale.y, ringScale.z * breathe);
            if (beam)
            {
                beam.Rotate(0f, 25f * Time.deltaTime, 0f, Space.Self);
                beam.localScale = new Vector3(beamScale.x * (1f + k * 0.4f), beamScale.y, beamScale.z * (1f + k * 0.4f));
            }
            if (fill)
            {
                float r = ringScale.x * k;
                fill.localScale = new Vector3(r, fill.localScale.y, r);
            }
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
