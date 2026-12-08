using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Miniature
{
    /// <summary>
    /// 1205k: 시연 단축키 안내판 — 모니터(Game 화면)에만 보임 (VR 헤드셋 안 시야는 가리지 않음).
    ///  · 자동 시연 중: 상태(시연 중/일시정지) · 속도 · 지금 단계 · 경과 시간 + 단축키 목록
    ///  · 시연 전: 한 줄 안내 (F9 시연 · Shift+F9 마을부터 · F2·F3·F4 장면 바로가기 · ` 안내)
    ///  · ` (숫자 1 왼쪽 키) = 안내판 숨기기 / 보이기
    /// </summary>
    public class DemoHud : MonoBehaviour
    {
        public bool visible = true;

        AutoDemo demo; StoryDirector story; PlanTutorial tut; TimeOfDay tod;
        GUIStyle box, title, line, key, small;
        Texture2D bg;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<DemoHud>() || !FindAnyObjectByType<AutoDemo>()) return;
            var go = new GameObject("DemoHud (시연 단축키 안내 · 모니터 전용)");
            DontDestroyOnLoad(go);
            go.AddComponent<DemoHud>();
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.backquoteKey.wasPressedThisFrame) visible = !visible;   // ` (숫자 1 왼쪽) — F1 은 ShopFlow 단계 건너뛰기
#endif
        }

        void Styles()
        {
            if (box != null) return;
            var font = KoreanFont.Get();
            bg = new Texture2D(1, 1); bg.SetPixel(0, 0, new Color(0.06f, 0.07f, 0.1f, 0.82f)); bg.Apply();
            box = new GUIStyle { normal = { background = bg }, padding = new RectOffset(14, 14, 10, 10) };
            title = new GUIStyle { font = font, fontSize = 17, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.72f, 0.3f) } };
            line = new GUIStyle { font = font, fontSize = 14, normal = { textColor = Color.white }, richText = true };
            key = new GUIStyle { font = font, fontSize = 14, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.55f, 0.85f, 1f) } };
            small = new GUIStyle { font = font, fontSize = 12, normal = { textColor = new Color(0.75f, 0.78f, 0.85f) }, richText = true };
        }

        static string Clock(float s) { int m = Mathf.FloorToInt(s / 60f); return m.ToString("00") + ":" + Mathf.FloorToInt(s % 60f).ToString("00"); }

        void OnGUI()
        {
            if (!visible) return;
            if (!demo) demo = FindAnyObjectByType<AutoDemo>();
            if (!demo) return;
            if (!story) story = FindAnyObjectByType<StoryDirector>();
            if (!tut) tut = FindAnyObjectByType<PlanTutorial>();
            if (!tod) tod = FindAnyObjectByType<TimeOfDay>();
            Styles();

            const float W = 300f;
            float x = Screen.width - W - 12f, y = 12f;

            if (!demo.Running)
            {
                GUILayout.BeginArea(new Rect(x, y, W, 82f), box);
                GUILayout.Label("자동 시연 대기", title);
                GUILayout.Label("<b>F9</b> 시연 · <b>Shift+F9</b> 마을부터 · <b>`</b> 안내 숨기기", small);
                GUILayout.Label("<b>F2 · F3 · F4</b> S1 · S2 · S3 장면 바로가기", small);   // 1208g
                GUILayout.EndArea();
                return;
            }

            string state = demo.Paused ? "<color=#FFD166>■ 일시정지</color>" : "<color=#7CE38B>● 시연 중</color>";
            string phase = story ? story.Phase : "-";
            string step = tut ? tut.Step : "-";
            string where = phase == "영업" ? step : (phase + (step != "대기" && step != "-" ? " · " + step : ""));
            if (demo.Mode.Contains("마을")) where = "마을 수리 (석상 → 집 벽 못 → 귀환)";

            GUILayout.BeginArea(new Rect(x, y, W, 312f), box);
            GUILayout.Label("자동 시연", title);
            GUILayout.Label(state + "   속도 <b>" + demo.Speed + "배</b>   " + Clock(demo.Elapsed), line);
            GUILayout.Label("방식: " + demo.Mode, small);
            GUILayout.Label("단계: <b>" + where + "</b>", line);
            if (tod) GUILayout.Label("시간: <b>" + StoryTime.Label(tod.Blend) + "</b>", line);   // 1205k: 지금 가게 시각
            GUILayout.Space(8f);
            Row("F9", "시연 시작 / 중지");
            Row("Shift+F9", "마을 수리부터 시작");
            Row("F2·F3·F4", "S1 · S2 · S3 장면 바로가기");   // 1208g
            Row("F5", "빨리 감기 (1 · 2 · 4배)");
            Row("F6", "일시정지 / 다시 진행");
            Row("F11", "지금 화면 저장");
            Row("F12", "검사 시연 (이상 장면 기록)");
            Row("` 키", "이 안내 숨기기 (숫자 1 왼쪽)");
            GUILayout.EndArea();
        }

        void Row(string k, string what)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(k, key, GUILayout.Width(86f));
            GUILayout.Label(what, line);
            GUILayout.EndHorizontal();
        }
    }
}
