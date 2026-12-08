// 태신 영역: Play 중 중세마을 1 집 벽 수리·못 박기 확인용 메뉴 (씬 저장 없음)
// 순서: 테스트/1 → 1b → 5(F9) → 12d 상태 → 12b 벽 끼우기 → 2 (진입) → 12a 집 앞에 서기 → 12c 잡는 키 꾹 (못 하나)
using UnityEditor;
using UnityEngine;

namespace Miniature.Missions.EditorTools
{
    public static class HouseWallPlayTest
    {
        static HouseWallRepair Find() => Object.FindAnyObjectByType<HouseWallRepair>();

        [MenuItem("Tools/Taesin/테스트/12a. 집 벽 앞에 서기 (소인, 벽 왼쪽 위 못 자리 보기)")]
        static void Stand()
        {
            var t = MiniatureTravel.Instance;
            var w = ShopFlow.Instance ? ShopFlow.Instance.World : null;
            var house = w ? w.bigRoot.Find(HouseWallRepair.HousePath) : null;
            var r = Find();
            if (!EditorApplication.isPlaying || !t || !t.InMiniature || !house || !r) { Debug.LogWarning("[집 벽] 마을 안에서만"); return; }
            var n0 = r.nailPoints[0];
            var floor = house.TransformPoint(new Vector3(n0.x, 0f, -2.85f));
            t.PlacePlayer(floor, Quaternion.LookRotation(house.forward).eulerAngles.y);
            HeadBlocker.Teleported();
            var cam = Camera.main;
            if (cam) cam.transform.LookAt(house.TransformPoint(r.nailPoints[0]));
        }

        [MenuItem("Tools/Taesin/테스트/12b. 집 벽 끼우기 (거인)")]
        static void PlaceWall() { var r = Find(); if (EditorApplication.isPlaying && r) r.Place(true); }

        [MenuItem("Tools/Taesin/테스트/12c. 잡는 키 꾹 누르기 켜기·끄기")]
        static void Grip()
        {
            if (!EditorApplication.isPlaying) return;
            HouseWallRepair.TestGrip = !HouseWallRepair.TestGrip;
            Debug.Log("[집 벽] 시험 잡는 키 " + (HouseWallRepair.TestGrip ? "누름" : "뗌"));
        }

        [MenuItem("Tools/Taesin/테스트/12d. 집 벽 상태 출력")]
        static void State()
        {
            var r = Find();
            if (!EditorApplication.isPlaying || !r) return;
            var task = r.GetComponentInParent<RepairTask>();
            var s = $"[집 벽] 벽 끼움 {r.WallPlaced}, 못 {r.NailedCount}/{r.nailPoints.Length}, 망치 보임 {r.HammerShown}, 체크리스트 완료 {(task ? task.Done.ToString() : "없음")}";
            if (r.piece) s += $"\n  작업대 벽: 보임 {r.piece.gameObject.activeInHierarchy} 위치 {r.piece.transform.position:F3} 자리까지 {(r.piece.Target ? Vector3.Distance(r.piece.transform.position, r.piece.Target.position) : -1f):0.000}m";
            for (int i = 0; i < r.nailPoints.Length; i++) s += $"\n  못 {i + 1}: {r.Hits(i)}번";
            var tr = MiniatureTravel.Instance;
            s += $"\n  마을 안 {(tr && tr.InMiniature)}, 단계 {(ShopFlow.Instance ? ShopFlow.Instance.CurrentStage.ToString() : "-")}, 재입장 막힘 {Village1Entry.Suspended}";
            Debug.Log(s);
        }
    }
}
