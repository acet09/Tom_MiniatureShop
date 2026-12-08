using System.Collections;
using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 1204 오프닝 (가게 안): ① 조명 스위치로 불 켜기 → ② 라디오 켜기 → ③ 작업대 위 말린 공구 가방 챙기기.
    /// 끝나면 왼손 Y 공구 가방이 열리고 ShopFlow 의 환영 안내로 이어진다.
    /// 끄려면 이 컴포넌트를 비활성화 (그러면 예전처럼 바로 환영 안내).
    /// </summary>
    public class OpeningSequence : MonoBehaviour
    {
        public ShopFlow flow;
        public MessagePanel panel;
        public ShopLightSwitch lightSwitch;
        public RadioPlayer radio;
        public ToolRollPack toolRoll;
        public GameObject switchMarker, radioMarker, rollMarker;
        [Tooltip("안내 글을 띄울지 (끄면 반짝이는 표시로만 안내)")] public bool showText = true;

        [TextArea] public string lightLine = "가게 안이 아직 어둡네요.\n벽의 조명 스위치를 눌러 불을 켜 주세요.";
        [TextArea] public string radioLine = "좋아요! 이제 라디오를 켜서\n오늘 하루를 시작해 볼까요?";
        [TextArea] public string rollLine = "작업대 위에 말아 둔 공구 가방을 챙겨 주세요.\n(가방을 가리키고 트리거)";
        [TextArea] public string doneLine = "공구 가방을 챙겼어요!\n이제 왼손 Y 버튼으로 언제든 공구를 꺼낼 수 있어요.";

        /// 0 = 조명, 1 = 라디오, 2 = 공구 가방, 3 = 끝
        public int StepIndex { get; private set; } = -1;
        public bool Running { get; private set; }
        public bool Done { get; private set; }

        /// 화면이 밝아지기 전에 불러 둠: 불 끄기 · 라디오 끄기 · 가방 말기 · Y 잠금
        public void Prepare()
        {
            ToolBag.Unlocked = false;
            if (lightSwitch) { lightSwitch.allowTurnOff = false; lightSwitch.SetOn(false, false); }
            if (radio) radio.SetOn(false);
            if (toolRoll) toolRoll.Pack();
            Mark(-1);
        }

        /// 1208g: 장면 바로가기(F2 · F3 · F4) — 오프닝을 끝난 상태로: 불 켜짐 · 라디오 켜짐 · 공구 가방 챙김
        public void FinishNow()
        {
            StopAllCoroutines();
            if (lightSwitch) { lightSwitch.SetOn(true, false); lightSwitch.allowTurnOff = true; }
            if (radio && !radio.IsOn) radio.SetOn(true);
            if (toolRoll) toolRoll.AcquireNow();
            ToolBag.Unlocked = true;
            Mark(-1);
            if (panel && showText) panel.Hide();
            StepIndex = 3; Running = false; Done = true;
        }

        public IEnumerator Run()
        {
            Running = true;
            // ① 불 켜기
            StepIndex = 0; Mark(0); Say(lightLine, lightSwitch ? lightSwitch.transform : null);
            while (lightSwitch && !lightSwitch.IsOn) yield return null;
            Mark(-1);
            if (lightSwitch) lightSwitch.allowTurnOff = true;
            yield return new WaitForSeconds(1.4f);

            // ② 라디오
            StepIndex = 1; Mark(1); Say(radioLine, radio ? radio.transform : null);
            while (radio && !radio.IsOn) yield return null;
            Mark(-1);
            yield return new WaitForSeconds(1.6f);

            // ③ 공구 가방 챙기기
            StepIndex = 2; Mark(2); Say(rollLine, toolRoll ? toolRoll.transform : null);
            while (toolRoll && (toolRoll.Packed || toolRoll.Busy)) yield return null;
            Mark(-1);
            ToolBag.Unlocked = true;
            StepIndex = 3;
            Say(doneLine, toolRoll ? toolRoll.transform : null);
            yield return new WaitForSeconds(showText ? 3.2f : 0.8f);
            if (panel && showText) panel.Hide();
            Running = false; Done = true;
        }

        [Tooltip("1208d: 공구 가방 안내 방향 (가방 forward=+Z → 90 = 작업대 앞 사장님 쪽). 스위치·라디오는 forward 그대로")] public float toolRollYaw = 90f;
        void Say(string s, Transform near = null)   // 1208b: 스위치·라디오·공구 가방 근처에 월드 고정
        {
            if (!showText) return;
            if (panel && near) panel.PinTo(near, 0.35f, 0.3f, toolRoll && near == toolRoll.transform ? toolRollYaw : 0f);   // 1208d: 오브젝트 정면 기준
            if (panel) panel.Show(s);
            else GuideMessage.Show(s, 5f, true);
        }

        void Mark(int i)
        {
            if (switchMarker) switchMarker.SetActive(i == 0);
            if (radioMarker) radioMarker.SetActive(i == 1);
            if (rollMarker) rollMarker.SetActive(i == 2);
        }
    }
}
