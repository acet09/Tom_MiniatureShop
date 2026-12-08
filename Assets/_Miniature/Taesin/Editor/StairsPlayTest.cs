// 태신 영역: Play 중 곡선 계단 A(1층 ↔ 2층) 걸어 오르기 확인 (씬 저장 없음)
// 순서: 테스트/5 (F9) → 2 (진입) → 9d
// 계단 위치는 씬에서 손으로 옮겨도 되도록 Stairs_A/Mesh 기준 좌표로 계산함
using System.Collections;
using UnityEditor;
using UnityEngine;

namespace Miniature.Missions.EditorTools
{
    public static class StairsPlayTest
    {
        // 곡선 계단 메시(Stairs_A_Curved3) 안의 부채꼴 중심과 방향 (메시 로컬)
        static readonly Vector3 CenterLocal = new Vector3(-9.93f, -2.40f, -4.14f);
        static readonly Vector3 SouthLocal = new Vector3(0.417f, 0f, -0.909f);  // 첫 단 쪽
        static readonly Vector3 WestLocal = new Vector3(-0.909f, 0f, -0.417f);  // 오른쪽으로 돌아 나가는 쪽
        const float Radius = 1.4f, Bottom = 2.52f, Top = 4.92f;

        static Transform FindStairs(Transform town)
        {
            foreach (var t in town.GetComponentsInChildren<Transform>(true))
                if (t.name == "Mesh" && t.parent && t.parent.name.StartsWith("Stairs_A")) return t;
            return null;
        }

        [MenuItem("Tools/Taesin/테스트/9d. 곡선 계단 A 걸어 오르기")]
        static void Walk()
        {
            var t = MiniatureTravel.Instance;
            if (!EditorApplication.isPlaying || !t || !t.InMiniature) { Debug.LogWarning("[StairTest] 마을 안에서만"); return; }
            var mt = FindStairs(t.bigRoot);
            if (!mt) { Debug.LogWarning("[StairTest] Stairs_A/Mesh 없음"); return; }
            var c = mt.TransformPoint(CenterLocal);
            var south = mt.TransformDirection(SouthLocal).normalized;
            var west = mt.TransformDirection(WestLocal).normalized;
            var start = c + south * Radius - west * 0.9f;   // 첫 단 앞 (반대쪽 길에서 들어옴)
            start.y = t.bigRoot.TransformPoint(new Vector3(0f, Bottom, 0f)).y;
            t.PlacePlayer(start, Quaternion.LookRotation(west).eulerAngles.y);
            HeadBlocker.Teleported();
            t.StartCoroutine(Run(t, c, south, west));
        }

        static IEnumerator Run(MiniatureTravel t, Vector3 c, Vector3 south, Vector3 west)
        {
            yield return null; yield return null;
            var cam = Camera.main.transform; var off = cam.parent; var origin = t.xrOrigin.transform;
            float topY = t.bigRoot.TransformPoint(new Vector3(0f, Top, 0f)).y;
            var north = -south;
            // 경로: 첫 단 앞 → 호를 따라 90° (오른쪽으로 돎) → 위로 1.2m 더 (광장)
            var pts = new System.Collections.Generic.List<Vector3>();
            for (int k = 0; k <= 12; k++)
            {
                float a = 90f * k / 12f * Mathf.Deg2Rad;
                pts.Add(c + (south * Mathf.Cos(a) + west * Mathf.Sin(a)) * Radius);
            }
            pts.Add(c + west * Radius + north * 1.2f);
            foreach (var p in pts)
            {
                for (int guard = 0; guard < 120; guard++)
                {
                    var d = p - cam.position; d.y = 0f;
                    if (d.magnitude < 0.05f) break;
                    off.position += d.normalized * Mathf.Min(d.magnitude, 1.2f * Time.deltaTime);
                    yield return null;
                }
            }
            Debug.Log($"[StairTest] 곡선 계단 A: 발 높이 {origin.position.y:0.00} (위 {topY:0.00}) 머리 {cam.position.x:0.00},{cam.position.z:0.00} → {(origin.position.y > topY - 0.15f ? "올라감 OK" : "못 올라감")}");
        }
    }
}
