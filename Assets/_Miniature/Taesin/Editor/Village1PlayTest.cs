// 태신 영역: Play 중 중세마을 1 진입 확인용 메뉴 (씬 저장 없음)
using System.Collections;
using UnityEditor;
using UnityEngine;

namespace Miniature.Missions.EditorTools
{
    public static class Village1PlayTest
    {
        [MenuItem("Tools/Taesin/테스트/1. 작업대에 마을 올리기까지 진행")]
        static void ToBench()
        {
            var f = ShopFlow.Instance;
            if (!EditorApplication.isPlaying || !f) { Debug.LogWarning("[Village1Test] Play 중에만"); return; }
            f.StartCoroutine(Run(f));
        }

        static IEnumerator Run(ShopFlow f)
        {
            for (int i = 0; i < 8 && f.CurrentStage < ShopFlow.Stage.OnBench; i++)
            {
                yield return f.SkipStep();
                yield return new WaitForSeconds(0.5f);
            }
            Debug.Log($"[Village1Test] 단계: {f.CurrentStage}");
        }

        [MenuItem("Tools/Taesin/테스트/1b. 성당 다 고치기 (다음 수리로)")]
        static void FinishCathedral()
        {
            var rep = CathedralRepairBoot.Instance;
            if (!EditorApplication.isPlaying || !rep) { Debug.LogWarning("[Village1Test] 성당 수리가 없음"); return; }
            var m = typeof(AssemblyRepair).GetMethod("Place", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            int guard = 0;
            while (!rep.Done && guard++ < 50) m.Invoke(rep, new object[] { rep.steps[rep.Next].piece, true });
            Debug.Log($"[Village1Test] 성당 완료: {rep.Done}");
        }

        [MenuItem("Tools/Taesin/테스트/2. 마을 입구에 손 대기 (진입)")]
        static void Enter()
        {
            var e = Object.FindAnyObjectByType<Village1Entry>();
            if (!EditorApplication.isPlaying || !e) { Debug.LogWarning("[Village1Test] Village1Entry 없음"); return; }
            if (MiniatureTravel.Instance) MiniatureTravel.Instance.requireTool = false;
            e.Enter();
            Debug.Log($"[Village1Test] 진입 요청, 단계: {ShopFlow.Instance.CurrentStage}");
        }

        [MenuItem("Tools/Taesin/테스트/4. 마을 밖으로 20m 밀어 보기")]
        static void PushOut()
        {
            var t = MiniatureTravel.Instance;
            if (!EditorApplication.isPlaying || !t || !t.xrOrigin) { Debug.LogWarning("[Village1Test] Play 중 소인 세계에서만"); return; }
            t.xrOrigin.transform.position += new Vector3(0f, 0f, -20f);
            Debug.Log($"[Village1Test] 밀어냄 → 카메라 {Camera.main.transform.position}");
        }

        [MenuItem("Tools/Taesin/테스트/5. F9 누르기 (중세마을 1 로)")]
        static void PressF9()
        {
            var k = Object.FindAnyObjectByType<SkipNextKey>();
            if (!EditorApplication.isPlaying || !k) { Debug.LogWarning("[Village1Test] SkipNextKey 없음"); return; }
            k.StartCoroutine(k.Next());
        }

        [MenuItem("Tools/Taesin/테스트/6. 머리를 앞으로 3m 걷기 (충돌 시험)")]
        static void WalkHead()
        {
            var cam = Camera.main;
            var t = MiniatureTravel.Instance;
            if (!EditorApplication.isPlaying || !cam || !t) return;
            t.StartCoroutine(Walk(cam.transform));
        }

        static IEnumerator Walk(Transform cam)
        {
            var off = cam.parent;
            var dir = cam.forward; dir.y = 0f; dir.Normalize();
            var start = cam.position;
            for (float k = 0f; k < 1.5f; k += Time.deltaTime) { off.position += dir * (2f * Time.deltaTime); yield return null; }
            Debug.Log($"[Village1Test] 머리 걷기: {start} → {cam.position}, 실제 이동 {Vector3.Distance(start, cam.position):0.00}m (막히면 3m 보다 짧음)");
        }

        [MenuItem("Tools/Taesin/테스트/7. 왼손 B (나가기 창)")]
        static void LeftB() { var m = Object.FindAnyObjectByType<MiniatureExitMenu>(); if (EditorApplication.isPlaying && m) m.OnLeftB(); }

        [MenuItem("Tools/Taesin/테스트/8. 나가기 창에서 [나가기]")]
        static void ExitBtn() { var m = Object.FindAnyObjectByType<MiniatureExitMenu>(); if (EditorApplication.isPlaying && m) m.Exit(); }

        [MenuItem("Tools/Taesin/테스트/9a. 계단 A 걸어 오르기")] static void StairA() => StairTest(0);
        [MenuItem("Tools/Taesin/테스트/9b. 계단 B 걸어 오르기")] static void StairB() => StairTest(1);
        [MenuItem("Tools/Taesin/테스트/9c. 계단 C 걸어 오르기")] static void StairC() => StairTest(2);

        [System.Serializable] class Foot { public float[] foot; public float[] up; public float top; }
        [System.Serializable] class Feet { public Foot[] items; }

        static void StairTest(int i)
        {
            var t = MiniatureTravel.Instance;
            if (!EditorApplication.isPlaying || !t || !t.InMiniature) { Debug.LogWarning("[StairTest] 마을 안에서만"); return; }
            var json = System.IO.File.ReadAllText("Assets/_Miniature/Taesin/Meshes/Village1BP/stair_feet.json");
            var f = JsonUtility.FromJson<Feet>("{\"items\":" + json + "}").items[i];
            var v = GameObject.Find("Village1 (태신)");
            var big = t.bigRoot;
            Transform vt = null;
            foreach (Transform c in big) if (c.name == "Village1 (태신)") vt = c;
            var foot = vt.TransformPoint(new Vector3(f.foot[0], f.foot[1], f.foot[2]));
            var up = vt.TransformDirection(new Vector3(f.up[0], 0f, f.up[2])).normalized;
            float topY = vt.TransformPoint(new Vector3(0f, f.top, 0f)).y;
            t.PlacePlayer(foot, Quaternion.LookRotation(up).eulerAngles.y);
            HeadBlocker.Teleported();
            t.StartCoroutine(WalkDir(up, foot.y, topY, i));
        }

        static IEnumerator WalkDir(Vector3 dir, float startY, float topY, int i)
        {
            yield return null; yield return null;
            var cam = Camera.main.transform; var off = cam.parent; var origin = MiniatureTravel.Instance.xrOrigin.transform;
            var start = cam.position;
            float lastLog = 0f;
            for (float k = 0f; k < 3f; k += Time.deltaTime)
            {
                off.position += dir * (1.6f * Time.deltaTime);
                if (k - lastLog > 0.4f)
                {
                    lastLog = k;
                    var p = cam.position; var hit = Physics.Raycast(new Vector3(p.x, origin.position.y + 0.6f, p.z), Vector3.down, out var h, 2f, ~0, QueryTriggerInteraction.Ignore);
                    Debug.Log($"[StairTest]  머리 {p.x:0.00},{p.z:0.00} 발 {origin.position.y:0.00} 아래 {(hit ? h.collider.name + " " + h.point.y.ToString("0.00") : "없음")}");
                }
                yield return null;
            }
            Debug.Log($"[StairTest] 계단 {"ABC"[i]}: 발 높이 {startY:0.00} → {origin.position.y:0.00} (위 단 {topY:0.00}), 수평 이동 {Vector3.Distance(new Vector3(start.x,0,start.z), new Vector3(cam.position.x,0,cam.position.z)):0.00}m → {(origin.position.y > topY - 0.15f ? "올라감 OK" : "못 올라감")}");
        }

        [MenuItem("Tools/Taesin/테스트/3. 상태 출력")]
        static void State()
        {
            var f = ShopFlow.Instance; var t = MiniatureTravel.Instance;
            var cam = Camera.main;
            Debug.Log($"[Village1Test] 단계 {f?.CurrentStage} / 안에 있음 {t?.InMiniature} / 카메라 {cam?.transform.position} / 포탈 켜짐 {(f && f.benchPortal ? f.benchPortal.gameObject.activeSelf : false)}");
        }
    }
}
