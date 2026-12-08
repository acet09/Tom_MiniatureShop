using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 1205h~k: 스토리 진행에 따라 시간대가 바뀜 (창밖 하늘 · 햇빛 방향/색 · 환경광 · 창문 불빛)
    ///  - 오프닝 ~ S3 수리 동안 : 아침 (오전 7:30 · 낮게 뜬 해, 복숭앗빛 햇살, 서늘한 푸른 그늘, 분홍빛 하늘)
    ///  - 마지막 미니어처(S3) 수리 완료 : 해가 하늘을 가로질러 → 한낮(정오, 흰 햇빛·파란 하늘·짧은 그림자)을 지나
    ///                                    늦은 점심(오후 3시, 금빛)으로 천천히 흐름
    ///  - 엔딩 (라디오 끄기 ~ 가게 닫기) : 노을(오후 5시 반, 주황) 을 지나 밤
    /// 직접 플레이 · 자동 시연 모두 같은 단계 이름을 보고 바뀜. TimeOfDay 가 있는 씬에서 자동으로 붙음.
    /// 씬에 저장된 TimeOfDay 프리셋 값은 실행 중에만 아래 값으로 덮어씀 (씬 파일은 그대로)
    /// </summary>
    public class StoryTime : MonoBehaviour
    {
        [Tooltip("아침 (TimeOfDay 0 아침 · 1 점심 · 2 저녁 · 3 밤)")] public float morning = 0f;
        [Tooltip("늦은 점심 (점심과 저녁 사이)")] public float lateLunch = 1.45f;
        public float night = 3f;
        [Tooltip("아침 → 늦은 점심으로 흐르는 시간 (초) — 해가 하늘을 가로지르는 게 보이게")] public float dayFlowSeconds = 9f;
        [Tooltip("늦은 점심 → 밤으로 흐르는 시간 (초)")] public float nightFlowSeconds = 7f;
        [Tooltip("아침·점심·저녁·밤을 더 뚜렷하게 구분되는 색으로 (실행 중에만)")] public bool vividPresets = true;

        static readonly string[] endingPhases = { "라디오 끄기", "불 끄기", "가게 나가기", "문 닫기", "팻말 닫기", "끝" };

        TimeOfDay tod; PlanTutorial tut; StoryDirector story;
        float applied = -1f;
        Material sky;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<StoryTime>() || !FindAnyObjectByType<TimeOfDay>()) return;
            new GameObject("StoryTime (시간대 · 아침→한낮→늦은 점심→밤)").AddComponent<StoryTime>();
        }

        /// 시간대 값(0~3) → 시계 시각 (시) : 0 = 07:30, 1 = 12:30, 2 = 17:30, 3 = 21:30
        public static float HourOf(float blend)
        {
            float[] h = { 7.5f, 12.5f, 17.5f, 21.5f };
            blend = Mathf.Clamp(blend, 0f, 3f);
            int i = Mathf.Min(2, Mathf.FloorToInt(blend));
            return Mathf.Lerp(h[i], h[i + 1], blend - i);
        }

        /// "오전 7:30 · 아침" 같은 표시
        public static string Label(float blend)
        {
            float hr = HourOf(blend);
            int hh = Mathf.FloorToInt(hr), mm = Mathf.FloorToInt((hr - hh) * 60f / 10f) * 10;
            string ap = hh < 12 ? "오전" : "오후";
            int h12 = hh % 12; if (h12 == 0) h12 = 12;
            string name = hr < 10.5f ? "아침" : hr < 14f ? "한낮" : hr < 16.5f ? "늦은 점심" : hr < 19f ? "노을" : "밤";
            return ap + " " + h12 + ":" + mm.ToString("00") + " · " + name;
        }

        void Start()
        {
            tod = FindAnyObjectByType<TimeOfDay>();
            if (tod && vividPresets && tod.presets != null && tod.presets.Length >= 4)
            {
                // 아침: 동쪽 낮은 해 · 복숭앗빛 햇살 · 서늘한 푸른 환경광 · 창문 불빛 조금
                Set(tod.presets[0], "아침", new Vector3(13f, 80f, 0f), new Color(1f, 0.8f, 0.6f), 1.15f, new Color(0.33f, 0.36f, 0.45f), 1.0f, new Color(0.72f, 0.6f, 0.68f), 0.35f);
                // 한낮: 머리 위 해 · 하얀 햇빛 · 밝고 중성적인 환경광 · 파란 하늘
                Set(tod.presets[1], "점심", new Vector3(72f, 170f, 0f), new Color(1f, 0.99f, 0.95f), 1.8f, new Color(0.55f, 0.53f, 0.5f), 1.55f, new Color(0.42f, 0.55f, 0.8f), 0.03f);
                // 저녁(노을): 서쪽 낮은 해 · 진한 주황 · 붉은 하늘 · 창문 불빛 켜짐
                Set(tod.presets[2], "저녁", new Vector3(7f, 262f, 0f), new Color(1f, 0.45f, 0.18f), 1.05f, new Color(0.36f, 0.23f, 0.17f), 0.9f, new Color(0.9f, 0.4f, 0.25f), 1.1f);
            }
        }

        static void Set(TimeOfDay.Preset p, string n, Vector3 sun, Color col, float inten, Color amb, float exp, Color tint, float glow)
        {
            p.name = n; p.sunEuler = sun; p.sunColor = col; p.sunIntensity = inten; p.ambient = amb; p.skyExposure = exp; p.skyTint = tint; p.windowGlow = glow;
        }

        float Wanted()
        {
            var phase = story ? story.Phase : "";
            if (System.Array.IndexOf(endingPhases, phase) >= 0) return night;
            var step = tut ? tut.Step : "";
            // 1205i: 수리하는 동안은 계속 아침 → 마지막 미니어처(S3)까지 다 고친 순간부터 시간이 흐름
            if (step == "S3 포장" || step == "S3 진열" || step == "S3 완료") return lateLunch;
            return morning;
        }

        void Update()
        {
            if (!tod) tod = FindAnyObjectByType<TimeOfDay>();
            if (!tut) tut = FindAnyObjectByType<PlanTutorial>();
            if (!story) story = FindAnyObjectByType<StoryDirector>();
            if (!tod) return;
            float w = Wanted();
            if (!Mathf.Approximately(w, applied))
            {
                if (applied < 0f || Time.timeSinceLevelLoad < 1f) tod.ApplyBlend(w);   // 처음엔 바로
                else tod.FadeTo(w, w > applied ? (w >= night ? nightFlowSeconds : dayFlowSeconds) : 2f);
                applied = w;
            }
            // 절차 하늘: 아침·노을엔 대기를 두껍게(분홍·주황 하늘), 한낮엔 얇게(맑은 파랑)
            if (!sky) sky = RenderSettings.skybox;
            if (sky && sky.HasProperty("_AtmosphereThickness"))
            {
                float b = tod.Blend;
                float thick = b <= 1f ? Mathf.Lerp(1.35f, 0.85f, b) : b <= 2f ? Mathf.Lerp(0.85f, 1.7f, b - 1f) : Mathf.Lerp(1.7f, 1f, b - 2f);
                sky.SetFloat("_AtmosphereThickness", thick);
            }
        }
    }
}
