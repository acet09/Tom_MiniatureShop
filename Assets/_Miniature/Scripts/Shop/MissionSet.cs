using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 【태신 영역】 미니어처 한 곳의 미션 묶음 (프리팹 루트에 붙임).
    /// 실제 크기 세계 루트의 자식으로 배치된다. 안에 넣는 것:
    ///  - StartPoint      : 들어왔을 때 서 있을 위치·방향 (빈 오브젝트)
    ///  - ReturnPadPoint  : 3곳 다 고치면 나타날 귀환 발판 위치 (빈 오브젝트)
    ///  - RepairTask 가 붙은 수리 지점들 (위에서부터 체크리스트 순서)
    /// 용성 쪽 RepairWorld 가 실행할 때 자동으로 찾아 쓴다 → 씬을 고칠 필요 없음.
    /// </summary>
    public class MissionSet : MonoBehaviour
    {
        [Tooltip("처음 들어왔을 때 안내 문구 (비우면 기본 문구)")] [TextArea] public string arrivalHint;
        [Tooltip("설정 메뉴가 만든 구조 버전 (용성 설정 메뉴가 구조를 바꿀 때만 올림)")] public int version;

        /// 이 미션 묶음이 놓인 실제 크기 세계 루트
        public Transform World => transform.parent;

        public Transform StartPoint => Find("StartPoint");
        public Transform ReturnPadPoint => Find("ReturnPadPoint");
        public RepairTask[] Tasks => GetComponentsInChildren<RepairTask>(true);

        Transform Find(string n)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
            return null;
        }

        void OnDrawGizmos()
        {
            var s = StartPoint;
            if (s) { Gizmos.color = Color.green; Gizmos.DrawWireSphere(s.position, 0.5f); Gizmos.DrawRay(s.position + Vector3.up * 0.5f, s.forward * 1.5f); }
            var r = ReturnPadPoint;
            if (r) { Gizmos.color = new Color(1f, 0.8f, 0.3f); Gizmos.DrawWireSphere(r.position, 1.2f); }
        }
    }
}
