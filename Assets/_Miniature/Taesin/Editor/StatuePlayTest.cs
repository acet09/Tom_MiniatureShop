// 태신 영역: Play 중 중세마을 1 석상 수리 확인용 메뉴 (씬 저장 없음)
// 순서: 테스트/5 (F9) 또는 1 → 2 로 마을 안에 들어간 뒤 10a → 10b(3번) → 10c
using UnityEditor;
using UnityEngine;

namespace Miniature.Missions.EditorTools
{
    public static class StatuePlayTest
    {
        static StatueRepair Find() => Object.FindAnyObjectByType<StatueRepair>();

        [MenuItem("Tools/Taesin/테스트/10a. 석상 앞에 서기")]
        static void StandFront()
        {
            var t = MiniatureTravel.Instance; var r = Find();
            if (!EditorApplication.isPlaying || !t || !t.InMiniature || !r) { Debug.LogWarning("[석상] 마을 안에서만"); return; }
            var fwd = r.transform.forward; fwd.y = 0f; fwd.Normalize();
            var pos = r.transform.position + fwd * 3.2f;
            t.PlacePlayer(pos, Quaternion.LookRotation(-fwd).eulerAngles.y);
            HeadBlocker.Teleported();
        }

        [MenuItem("Tools/Taesin/테스트/10b. 석상 부품 하나 끼우기")]
        static void PlaceOne()
        {
            var r = Find();
            if (!EditorApplication.isPlaying || !r) return;
            foreach (var p in r.pieces) if (!p.Placed) { r.Place(p, true); return; }
        }

        [MenuItem("Tools/Taesin/테스트/10c. 석상 상태 출력")]
        static void State()
        {
            var r = Find();
            if (!EditorApplication.isPlaying || !r) return;
            var task = r.GetComponentInParent<RepairTask>();
            var s = $"[석상] 끼움 {r.PlacedCount}/{r.pieces.Length}, 체크리스트 완료 {(task ? task.Done.ToString() : "RepairTask 없음")}";
            foreach (var p in r.pieces)
                s += $"\n  {p.label}: 위치 {p.transform.position} 자리까지 {Vector3.Distance(p.transform.position, p.target.position):0.00}m 끼움 {p.Placed}";
            Debug.Log(s);
        }
    }
}
