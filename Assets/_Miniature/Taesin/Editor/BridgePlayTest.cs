// 태신 영역: Play 중 중세마을 1 돌다리 수리 확인용 메뉴 (씬 저장 없음)
// 순서: 테스트/1 → 1b (성당 끝내기) → 11d 로 작업대 조각 확인 → 11b 로 조각 끼우기
//       소인 막기: 2 (진입) → 11a (다리 왼쪽 끝에 서기) → 6 (앞으로 3m 걷기, 막히면 짧게 감)
using UnityEditor;
using UnityEngine;

namespace Miniature.Missions.EditorTools
{
    public static class BridgePlayTest
    {
        static StoneBridgeRepair Find() => Object.FindAnyObjectByType<StoneBridgeRepair>();

        [MenuItem("Tools/Taesin/테스트/11a. 다리 왼쪽 끝에 서기 (소인, 다리 쪽 보기)")]
        static void StandBridge()
        {
            var t = MiniatureTravel.Instance;
            var w = ShopFlow.Instance ? ShopFlow.Instance.World : null;
            var end = w ? w.bigRoot.Find(StoneBridgeRepair.SplitPath + "/BridgeEnd_L (왼쪽 끝)") : null;
            if (!EditorApplication.isPlaying || !t || !t.InMiniature || !end) { Debug.LogWarning("[다리] 마을 안에서만"); return; }
            var col = end.GetComponent<Collider>();
            var pos = new Vector3(end.position.x - 0.3f, end.position.y, end.position.z);
            if (col && col.Raycast(new Ray(pos + Vector3.up * 5f, Vector3.down), out var hit, 10f)) pos.y = hit.point.y;
            t.PlacePlayer(pos, Quaternion.LookRotation(end.right).eulerAngles.y);
            HeadBlocker.Teleported();
        }

        [MenuItem("Tools/Taesin/테스트/11b. 다리 조각 하나 끼우기")]
        static void PlaceOne()
        {
            var r = Find();
            if (!EditorApplication.isPlaying || !r) return;
            foreach (var p in r.pieces)
                if (!p.Placed && (!p.needsOthersFirst || r.PlacedCount >= r.pieces.Length - 1)) { r.Place(p, true); return; }
        }

        [MenuItem("Tools/Taesin/테스트/11c. 다리 조각을 작업대 밖으로 떨어뜨리기")]
        static void DropOne()
        {
            var r = Find();
            if (!EditorApplication.isPlaying || !r) return;
            foreach (var p in r.pieces)
                if (!p.Placed) { p.transform.position += Vector3.down * 0.6f + Vector3.right * 0.5f; if (p.Body) p.Body.position = p.transform.position; return; }
        }

        [MenuItem("Tools/Taesin/테스트/11d. 다리 상태 출력")]
        static void State()
        {
            var r = Find();
            if (!EditorApplication.isPlaying || !r) return;
            var task = r.GetComponentInParent<RepairTask>();
            var s = $"[다리] 끼움 {r.PlacedCount}/{r.pieces.Length}, 체크리스트 완료 {(task ? task.Done.ToString() : "RepairTask 없음")}";
            foreach (var p in r.pieces)
                s += $"\n  {p.label}: 보임 {p.gameObject.activeInHierarchy} 위치 {p.transform.position:F3} 자리까지 {(p.Target ? Vector3.Distance(p.transform.position, p.Target.position) : -1f):0.000}m 끼움 {p.Placed}";
            Debug.Log(s);
        }
    }
}
