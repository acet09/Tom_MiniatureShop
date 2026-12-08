#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 1205: 자동 시연 검사 기록기 (에디터 전용, 빌드에는 안 들어감)
    ///
    ///  ■ 원버튼: F12 = 검사 시연 시작/중지 (지금 단계부터 자동 시연을 돌리면서 기록)
    ///    F9 로 시작한 자동 시연도 똑같이 기록함
    ///  ■ 저장 위치: 프로젝트 폴더/DemoReports/날짜_시간/   (Assets 밖이라 Unity 가 가져오지 않음)
    ///      - 이상/   이상한 일이 생긴 순간의 화면 (아래 목록)
    ///      - 단계/   단계가 바뀔 때마다의 화면
    ///      - 사용자/ F11 로 직접 찍은 화면
    ///      - 기록.txt  전체 시간표,  이상_요약.txt  이상만 모은 목록
    ///  ■ 자동으로 잡는 이상
    ///      오류(예외·Error·Assert) · 같은 단계에서 오래 멈춤(40초) · 떨어짐(눈 높이가 바닥 아래 / 1초에 3m 넘게 떨어짐)
    ///      · 세상 밖으로 나감 · 화면 끊김(프레임 0.1초 이상이 1초 넘게) · 자동 시연이 '완료 처리'로 건너뜀
    ///  ■ 메뉴: Tools/Miniature/시연 기록 폴더 열기
    /// </summary>
    public class DemoWatch : MonoBehaviour
    {
        public static string ReportRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "DemoReports"));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<DemoWatch>()) return;
            var go = new GameObject("DemoWatch (시연 검사 기록)");
            DontDestroyOnLoad(go);
            go.AddComponent<DemoWatch>();
        }

        [Tooltip("같은 단계에서 움직임도 없이 이 시간(초)이 지나면 '멈춤'")] public float stallSeconds = 40f;
        float stallTimer; Vector3 stallPos;

        string dir;
        string lastKey = "";
        float since, lastErrShot = -99f, slowTime, lastY = float.NaN, lastYTime, sessionStart;
        readonly System.Collections.Generic.Queue<string> shots = new System.Collections.Generic.Queue<string>();
        bool stallLogged, wasRunning, fallLogged, outLogged, slowLogged;
        int shot, anomalies;
        readonly StringBuilder log = new StringBuilder(), bad = new StringBuilder();

        void Awake() { Application.logMessageReceived += OnLog; }
        void OnDestroy() { Application.logMessageReceived -= OnLog; if (dir != null) Write("=== Play 끝 t=" + Time.time.ToString("F0") + " ==="); }

        // ---------------------------------------------------------------- 세션
        void StartSession(string why)
        {
            dir = Path.Combine(ReportRoot, System.DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(Path.Combine(dir, "이상"));
            Directory.CreateDirectory(Path.Combine(dir, "단계"));
            Directory.CreateDirectory(Path.Combine(dir, "사용자"));
            log.Length = 0; bad.Length = 0; shot = 0; anomalies = 0;
            Write("=== 자동 시연 기록 시작 " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " (" + why + ") ===");
            Write("저장 위치: " + dir);
            Debug.Log("[DemoWatch] 기록 폴더: " + dir);
            lastKey = ""; since = 0f; stallLogged = fallLogged = outLogged = slowLogged = false;
            sessionStart = Time.unscaledTime;
        }

        // ---------------------------------------------------------------- 로그
        void OnLog(string msg, string stack, LogType type)
        {
            if (dir == null) return;
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                string first = stack;
                if (!string.IsNullOrEmpty(first)) { int n = first.IndexOf('\n'); if (n > 0) first = first.Substring(0, n); }
                bool shotNow = Time.unscaledTime - lastErrShot > 2f;   // 같은 오류가 매 프레임 나도 사진은 2초에 한 장
                if (shotNow) lastErrShot = Time.unscaledTime;
                Anomaly("오류", msg + (string.IsNullOrEmpty(first) ? "" : " @ " + first), shotNow);
            }
            else if (msg.StartsWith("[AutoDemo]"))
            {
                Write("[로그] t=" + Time.time.ToString("F1") + " " + msg);
                if (msg.Contains("완료 처리")) Anomaly("건너뜀", msg, true);
            }
        }

        string Key()
        {
            var f = ShopFlow.Instance;
            string phase = f && f.story ? f.story.Phase : "-";
            string step = f && f.tutorial ? f.tutorial.Step : "-";
            string stage = f ? f.CurrentStage.ToString() : "-";
            return phase + " | " + step + " | " + stage;
        }

        // ---------------------------------------------------------------- 매 프레임
        void LateUpdate()
        {
            if (shots.Count > 0) ScreenCapture.CaptureScreenshot(shots.Dequeue());
        }

        void Update()
        {
            var demo = FindAnyObjectByType<AutoDemo>();
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f12Key.wasPressedThisFrame && demo)   // 원버튼: 검사 시연 시작/중지
            {
                if (demo.Running) demo.Stop();
                else { StartSession("F12 검사 시연"); demo.Begin(); }
            }
            if (kb != null && kb.f11Key.wasPressedThisFrame)            // 직접 찍기
            {
                if (dir == null) StartSession("F11 직접 찍기");
                Write("[사용자 캡처] t=" + Time.time.ToString("F1") + " " + Key() + (Time.timeScale == 0f ? " (일시정지 중)" : ""));
                Shot("사용자", "USER_" + Key());
            }
#endif
            bool running = demo && demo.Running;
            if (running && !wasRunning && dir == null) StartSession("F9 자동 시연");
            if (dir == null) { wasRunning = running; return; }
            var key = Key();
            if (running != wasRunning)
            {
                Write((running ? "[시연 시작] " : "[시연 끝/중지] ") + "t=" + Time.time.ToString("F1") + " " + key);
                if (!running) Summary();
                wasRunning = running;
            }
            if (key != lastKey)
            {
                var cam = Camera.main;
                string pos = cam ? cam.transform.position.ToString("F2") : "-";
                Write("t=" + Time.time.ToString("F1") + " (+" + since.ToString("F0") + "s) → " + key + "  눈=" + pos + (MiniatureTravel.Instance && MiniatureTravel.Instance.InMiniature ? " [미니어처 안]" : ""));
                lastKey = key; since = 0f; stallTimer = 0f; stallLogged = false; slowLogged = false;
                Shot("단계", key);
            }
            else
            {
                since += Time.deltaTime;   // 일시정지(시간 0) 중에는 안 늘어남
                // 단계가 길어도 걸어 다니며 일하는 중이면 멈춤 아님 → 0.5m 넘게 움직이면 다시 셈
                var cp = Camera.main ? Camera.main.transform.position : Vector3.zero;
                if ((cp - stallPos).sqrMagnitude > 0.25f) { stallPos = cp; stallTimer = 0f; } else stallTimer += Time.deltaTime;
                if (running && !stallLogged && stallTimer > stallSeconds) { stallLogged = true; Anomaly("멈춤", "같은 단계에서 " + stallSeconds + "초 넘게 움직임 없음: " + key, true); }
            }
            if (running) CheckBody();
        }

        /// 떨어짐 · 세상 밖 · 화면 끊김
        void CheckBody()
        {
            var cam = Camera.main;
            var tr = MiniatureTravel.Instance;
            bool moving = tr && tr.Busy;   // 페이드·순간이동 중은 제외
            if (cam && !moving && Time.timeScale > 0f)
            {
                var p = cam.transform.position;
                float floor = FloorBelow(p);
                if (!fallLogged && ((!float.IsNaN(floor) && p.y < floor - 0.05f) || p.y < -3f))
                { fallLogged = true; Anomaly("떨어짐", "눈 높이 " + p.y.ToString("F2") + " (바닥 " + (float.IsNaN(floor) ? "없음" : floor.ToString("F2")) + ")", true); }
                // 1초 안에 2.5m 넘게 내려감 = 떨어짐 (계단·턱 한 칸 내려가는 건 무시)
                if (float.IsNaN(lastY) || Time.time - lastYTime > 1f) { lastY = p.y; lastYTime = Time.time; }
                else if (!fallLogged && lastY - p.y > 2.5f) { fallLogged = true; Anomaly("떨어짐", (Time.time - lastYTime).ToString("F1") + "초 사이 " + (lastY - p.y).ToString("F1") + "m 떨어짐, 눈=" + p.ToString("F1"), true); }
                if (!outLogged && (p.magnitude > 2000f || float.IsNaN(p.x))) { outLogged = true; Anomaly("세상 밖", "눈=" + p.ToString("F0"), true); }
            }
            else lastY = float.NaN;
            // 화면 끊김: 0.15초 넘는 프레임이 이어져 2초 이상 (시작 직후 5초 · 단 한 번 툭 끊기는 건 무시)
            if (Time.unscaledTime - sessionStart > 5f && Time.unscaledDeltaTime > 0.15f && Time.unscaledDeltaTime < 3f) slowTime += Time.unscaledDeltaTime; else slowTime = 0f;
            if (!slowLogged && slowTime > 2f) { slowLogged = true; Anomaly("화면 끊김", "느린 프레임(0.15초+)이 2초 넘게 이어짐 (" + (1f / Mathf.Max(1e-3f, Time.unscaledDeltaTime)).ToString("F0") + "fps)", true); }
        }

        static float FloorBelow(Vector3 p)
        {
            var tr = MiniatureTravel.Instance;
            var origin = tr && tr.xrOrigin ? tr.xrOrigin.transform : null;
            float best = float.NaN;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 0.05f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (origin && h.collider.transform.IsChildOf(origin)) continue;
                if (float.IsNaN(best) || h.point.y > best) best = h.point.y;
            }
            return best;
        }

        // ---------------------------------------------------------------- 기록
        void Anomaly(string kind, string detail, bool withShot)
        {
            anomalies++;
            string line = "[이상 #" + anomalies + " · " + kind + "] t=" + Time.time.ToString("F1") + " " + Key() + " :: " + detail;
            Write(line);
            bad.AppendLine(line);
            if (withShot) { var f = Shot("이상", anomalies.ToString("D2") + "_" + kind + "_" + Key()); bad.AppendLine("    화면: 이상/" + f); }
            TryWrite(Path.Combine(dir, "이상_요약.txt"), bad.ToString());
            Debug.LogWarning("[DemoWatch] " + line.Replace("\n", " "));
        }

        void Summary()
        {
            Write("— 이상 " + anomalies + "건 —");
            TryWrite(Path.Combine(dir, "이상_요약.txt"), anomalies == 0 ? "이상 없음\n" : bad.ToString());
        }

        string Shot(string sub, string key)
        {
            shot++;
            var safe = key;
            foreach (var c in Path.GetInvalidFileNameChars()) safe = safe.Replace(c, '_');
            safe = safe.Replace(' ', '_').Replace('|', '-');
            if (safe.Length > 70) safe = safe.Substring(0, 70);
            var file = shot.ToString("D3") + "_" + safe + ".png";
            shots.Enqueue(Path.Combine(dir, sub, file));   // 한 프레임에 한 장만 찍혀서 줄 세움
            return file;
        }

        void Write(string line)
        {
            if (dir == null) return;
            log.AppendLine(line);
            TryWrite(Path.Combine(dir, "기록.txt"), log.ToString());
        }

        static void TryWrite(string path, string text) { try { File.WriteAllText(path, text); } catch { } }
    }
}
#endif
