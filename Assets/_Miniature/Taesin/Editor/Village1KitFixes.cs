// 태신 영역: 키트집 마을 손보기 (2026-12-08)
// 메뉴: Tools/Taesin/중세마을1 집 콜라이더·계단 경사 맞추기
// 1) 집 BoxCollider 를 지붕·처마를 빼고 벽(1층~꼭대기 벽)에 딱 맞게 → 집 사이 길로 다닐 수 있게
// 2) 계단마다 안 보이는 경사판(BoxCollider)을 깔아서 빠르게(조이스틱) 가도 올라가게 (계단 한 칸 0.3m 가 넘기 높이와 비슷해서 걸림)
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Miniature.Missions.EditorTools
{
    public static class Village1KitFixes
    {
        const string V = "Village1 (태신)";
        const string Houses = V + "/Buildings (건물)";
        const string Ground = V + "/Walkable (텔레포트 바닥)/KitGround (키트 마을 바닥)";
        const string RampRoot = "StairRamps (계단 경사판, 안 보임)";
        /// 벽 바깥으로 더 잡는 여유 (m)
        const float Margin = 0.05f;
        /// 계단 메시 번호 묶음 (키트 마을_Mesh_37~52)
        static readonly int[][] Flights = { new[] { 37, 44 }, new[] { 45, 48 }, new[] { 49, 52 } };

        [MenuItem("Tools/Taesin/중세마을1 집 콜라이더·계단 경사 맞추기")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[키트 마을] Play 를 끄고 실행하세요"); return; }
            var root = PrefabUtility.LoadPrefabContents(Village1KitBuilder.TownPrefab);
            try
            {
                var houses = root.transform.Find(Houses);
                var ground = root.transform.Find(Ground);
                if (!houses || !ground) { Debug.LogError("[키트 마을] 키트 마을이 없음"); return; }
                int nh = 0;
                foreach (Transform h in houses) if (FitHouse(h)) nh++;
                int nr = MakeRamps(ground);
                PrefabUtility.SaveAsPrefabAsset(root, Village1KitBuilder.TownPrefab);
                Debug.Log($"[키트 마을] 집 콜라이더 {nh}개 맞춤, 계단 경사판 {nr}개");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static bool IsBody(string n) =>
            n.StartsWith("Wall_") || n.StartsWith("Corner_") || n.StartsWith("Floor_") || n.StartsWith("돌띠") || n.StartsWith("Door_");

        /// 지붕·처마·굴뚝은 빼고 벽 몸통만으로 상자
        public static bool FitHouse(Transform house)
        {
            var inv = house.worldToLocalMatrix;
            Bounds b = new Bounds(); bool has = false;
            foreach (var mf in house.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh || !IsBody(mf.name)) continue;
                var m = inv * mf.transform.localToWorldMatrix; var mb = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                    if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
                }
            }
            if (!has) return false;
            var bc = house.GetComponent<BoxCollider>();
            if (!bc) bc = house.gameObject.AddComponent<BoxCollider>();
            var s = house.lossyScale;
            bc.center = b.center;
            bc.size = new Vector3(b.size.x + 2f * Margin / Mathf.Abs(s.x), b.size.y, b.size.z + 2f * Margin / Mathf.Abs(s.z));
            return true;
        }

        static Bounds WorldBounds(MeshFilter mf)
        {
            var m = mf.transform.localToWorldMatrix; var mb = mf.sharedMesh.bounds;
            Bounds b = new Bounds(m.MultiplyPoint3x4(mb.center), Vector3.zero);
            for (int k = 0; k < 8; k++)
                b.Encapsulate(m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))));
            return b;
        }

        /// 계단 한 줄마다: 각 칸 앞 모서리를 이은 선을 따라 얇은 상자 (안 보임, 텔레포트·걷기 바닥)
        static int MakeRamps(Transform ground)
        {
            var old = ground.Find(RampRoot);
            if (old) Object.DestroyImmediate(old.gameObject);
            var rr = new GameObject(RampRoot).transform;
            rr.SetParent(ground, false);
            int made = 0;
            foreach (var f in Flights)
            {
                var tops = new List<Vector3>(); var mfs = new List<MeshFilter>();
                for (int k = f[0]; k <= f[1]; k++)
                {
                    var t = ground.Find("마을_Mesh_" + k);
                    var mf = t ? t.GetComponent<MeshFilter>() : null;
                    if (!mf || !mf.sharedMesh) continue;
                    var bb = WorldBounds(mf);
                    tops.Add(new Vector3(bb.center.x, bb.max.y, bb.center.z));
                    mfs.Add(mf);
                }
                if (tops.Count < 2) continue;
                tops.Sort((a, c) => a.y.CompareTo(c.y));
                Vector3 lo = tops[0], hi = tops[tops.Count - 1];
                var dir = (hi - lo) / (tops.Count - 1);   // 한 칸
                // 계단 폭 = 오르는 방향에 수직인 가로 길이
                var side = Vector3.Cross(Vector3.up, new Vector3(dir.x, 0f, dir.z)).normalized;
                float width = 0f;
                foreach (var mf in mfs)
                {
                    float a = float.MaxValue, z = float.MinValue; var m = mf.transform.localToWorldMatrix;
                    foreach (var vtx in mf.sharedMesh.vertices) { float d = Vector3.Dot(m.MultiplyPoint3x4(vtx), side); a = Mathf.Min(a, d); z = Mathf.Max(z, d); }
                    width = Mathf.Max(width, z - a);
                }
                // 각 칸의 앞 모서리(디딤판 앞 끝)를 잇는 선 → 모서리가 경사판 위로 튀어나오지 않음
                // (CharacterController 의 stepOffset 이 0.16 이라 0.16 넘게 튀어나오면 달릴 때 걸림)
                var half = new Vector3(dir.x, 0f, dir.z) * 0.5f;
                hi -= half;            // 맨 위 칸 앞 모서리 (그 뒤는 평평한 윗층)
                lo = lo - half - dir;  // 맨 아래 칸 앞 모서리에서 한 칸 내려간 곳 = 땅
                var g = new GameObject($"Ramp_{f[0]}-{f[1]}");
                g.transform.SetParent(rr, true);
                var along = hi - lo;
                g.transform.position = (lo + hi) * 0.5f + Vector3.down * 0.05f;
                g.transform.rotation = Quaternion.LookRotation(along.normalized, Vector3.up);
                g.transform.localScale = Vector3.one;
                var bc = g.AddComponent<BoxCollider>();
                bc.size = new Vector3(Mathf.Max(width, 0.8f), 0.1f, along.magnitude);
                made++;
            }
            return made;
        }
    }
}
