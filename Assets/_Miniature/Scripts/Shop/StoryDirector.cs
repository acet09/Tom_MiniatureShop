using System.Collections;
using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Miniature
{
    /// <summary>
    /// 1204 스토리 v2 — 전체 흐름
    ///  오프닝: 화면이 밝아지며 가게 문 앞 → 문고리(철컥, 잠김) → 팻말이 빛남 → 팻말 CLOSE→OPEN → 문고리 → 문 열림 → 입장
    ///          → 가게 오픈 준비 ① 불 켜기 ② 라디오 ③ 공구 가방 (OpeningSequence) ④ 카운터 뒤에 서기
    ///  S1 손님 1 · a 성당 / S2 손님 2 · b 비행선 / S3 손님 3 · c·d 중세마을 (PlanTutorial.RunStory)
    ///   — 박스를 카운터에 맡김 → 메인 수리대로 옮겨 언박싱 → 수리 → 카운터 밖 수리 완료 선반에 진열
    ///  엔딩: 라디오 끄기 → 불 끄기 → 팻말 OPEN→CLOSE → 문 닫힘 → 페이드아웃
    ///  1208g: 장면 바로가기 F2 = S1 · F3 = S2 · F4 = S3 (오프닝은 끝난 상태로 맞추고 카운터 뒤에서 그 장면 손님 입장부터)
    /// 끄면(비활성화) 예전 흐름(planStart)으로 돌아감.
    /// </summary>
    public class StoryDirector : MonoBehaviour
    {
        public ShopFlow flow;
        public PlanTutorial tutorial;
        public OpeningSequence opening;
        public MessagePanel panel;
        [Tooltip("시작 자리: 가게 문 앞 (밖)")] public Transform outsideStart;
        [Tooltip("팻말 주위에서 깜박이는 표시")] public GameObject signMarker;
        [Tooltip("카운터 뒤 서는 자리 (바닥 표시)")] public GameObject counterMarker;
        public float counterRadius = 0.7f;
        [Tooltip("오프닝(문 열기 ~ 카운터 서기)에서 안내 글을 띄울지. 끄면 반짝이는 표시·소리로만 안내")] public bool showOpeningText = false;
        [Tooltip("1205i: 엔딩(라디오 끄기 ~ 팻말 CLOSE)에서 안내 글을 띄울지. 끄면 반짝이는 표시로만 안내")] public bool showEndingText = false;
        public float endFade = 2.5f;

        [Header("대사")]
        [TextArea] public string knobLine = "오늘도 가게 문을 열 시간이에요.\n문고리를 잡고 돌려 보세요.";
        [TextArea] public string lockedLine = "철컥! 문이 잠겨 있네요.";
        [TextArea] public string signLine = "문 팻말이 반짝여요.\n팻말을 눌러 CLOSE → OPEN 으로 바꾸세요.";
        [TextArea] public string openLine = "OPEN! 이제 문고리를 돌려\n문을 열어 보세요.";
        [TextArea] public string enterLine = "가게 안으로 들어가세요.";
        [TextArea] public string counterLine = "가게 오픈 준비 끝!\n카운터 뒤의 빛나는 자리에 서서\n손님을 맞을 준비를 해요.";
        [TextArea] public string waitLine = "손님이 오기를 기다리는 중…";
        [TextArea] public string endLine = "오늘 영업 끝!\n라디오를 꺼 주세요.";
        [TextArea] public string lightsOffLine = "가게 불을 꺼 주세요.";
        [TextArea] public string closeSignLine = "문 앞으로 가서 팻말을\nOPEN → CLOSE 로 바꿔 주세요.";
        [Header("1205 엔딩: 가게 밖으로 나가 문 닫고 팻말 CLOSE")]
        [TextArea] public string goOutsideLine = "오늘 영업 끝!\n문을 열고 가게 밖으로 나가세요.";
        [TextArea] public string closeDoorLine = "밖에서 문을 닫아 주세요.";
        [TextArea] public string outsideSignLine = "마지막으로 문 팻말을\nOPEN → CLOSE 로 바꿔 주세요.";
        [TextArea] public string theEnd = "톰의 이상한 미니어처 가게\n\n오늘도 수고했어요!";

        /// 지금 단계 (확인·자동 시연용)
        public string Phase { get; private set; } = "대기";
        public bool Done { get; private set; }

        ShopDoor Door => flow ? flow.door : null;
        DoorSign Sign => flow ? flow.doorSign : null;

        /// 화면이 밝아지기 전: 팻말 CLOSE · 문 잠김 · 가게 안 불 끄기 · 라디오 끄기 · 공구 가방 말기
        public void Prepare()
        {
            var s = Sign;
            if (s) { s.isOpen = false; if (s.pivot) s.pivot.localRotation = Quaternion.identity; s.allowFlip = false; }
            if (flow && flow.doorLock) { flow.doorLock.allowUnlock = true; }
            if (Door) Door.lockedMessage = "";
            if (opening) opening.showText = showOpeningText;
            if (opening && opening.isActiveAndEnabled) opening.Prepare();
            if (signMarker) signMarker.SetActive(false);
            if (counterMarker) counterMarker.SetActive(false);
            if (tutorial) tutorial.continueToTown = false;
            // 태신 완성 에셋의 테스트 실행(Play 하면 작업대에 성당 자동 배치 → 비행선 → 마을, F9 건너뛰기)은 스토리 모드에서만 끔. 태신 파일은 그대로
            var cat = Missions.CathedralRepairBoot.Instance;
            if (cat) Destroy(cat.gameObject);
            if (flow && flow.carrier) flow.carrier.gameObject.SetActive(true);   // 성당 테스트가 꺼 둔 작업대 마을 (내용은 상자 안에 숨겨진 상태)
            Missions.Village1Entry.Suspended = true;                              // S3 전까지 마을 입구 표시 숨김
            StartCoroutine(TakeOverTestKeys());
        }

        IEnumerator TakeOverTestKeys()
        {
            yield return null;
            foreach (var k in FindObjectsByType<Missions.SkipNextKey>(FindObjectsSortMode.None)) k.enabled = false;
            foreach (var d in FindObjectsByType<AutoDemo>(FindObjectsInactive.Include, FindObjectsSortMode.None)) d.enabled = true;
        }

        /// ShopFlow 가 부름. 1208g: 실제 흐름(Main)은 이 컴포넌트에서 따로 돌림 → 장면 바로가기 때 멈추고 다시 시작할 수 있게
        public IEnumerator Run()
        {
            if (main == null && !Jumping) main = StartCoroutine(Main(0));
            while (!Done) yield return null;
        }

        /// fromScene 0 = 오프닝부터, 1 · 2 · 3 = 그 장면 손님 입장부터 (오프닝은 건너뜀)
        IEnumerator Main(int fromScene)
        {
            var door = Door; var sign = Sign;
            if (fromScene <= 0)
            {
            // ===================== 오프닝 (가게 밖) =====================
            if (door)
            {
                Phase = "문고리";
                OSay(knobLine, door.transform, 1.7f, doorOutsideYaw);
                door.SetAttention(true);
                bool rattled = false;
                UnityAction h = () => rattled = true;
                door.onRattled.AddListener(h);
                while (!rattled && !door.IsOpen) yield return null;
                door.onRattled.RemoveListener(h);
                door.SetAttention(false);
                if (!door.IsOpen)
                {
                    OSay(lockedLine, door.transform, 1.7f, doorOutsideYaw);
                    yield return new WaitForSeconds(1.4f);

                    Phase = "팻말";
                    if (sign)
                    {
                        sign.allowFlip = true;
                        if (signMarker) signMarker.SetActive(true);
                        ShopSfx.Play(ShopSfx.PowerUp, 0.5f);
                        OSay(signLine, sign.transform, 0.3f, signOutsideYaw);
                        while (!sign.isOpen) yield return null;
                        if (signMarker) signMarker.SetActive(false);
                        sign.allowFlip = false;
                    }
                    if (flow.doorLock && flow.doorLock.Locked) flow.doorLock.Unlock();
                    yield return new WaitForSeconds(0.6f);

                    Phase = "문 열기";
                    OSay(openLine, door.transform, 1.7f, doorOutsideYaw);
                    door.SetAttention(true);
                    while (!door.IsOpen) yield return null;
                    door.SetAttention(false);
                }
                Phase = "입장";
                OSay(enterLine, door.transform, 1.7f, doorOutsideYaw);
                for (float t = 0f; t < 60f && Camera.main && !door.IsInside(Camera.main.transform.position); t += Time.deltaTime) yield return null;
            }
            Hide();

            // ===================== 가게 오픈 준비 =====================
            Phase = "오픈 준비";
            if (opening && opening.isActiveAndEnabled) yield return opening.Run();

            Phase = "카운터";
            if (counterMarker)
            {
                counterMarker.SetActive(true);
                OSay(counterLine, counterMarker.transform, 1.5f, counterMarkerYaw);
                var c = counterMarker.transform.position;
                while (Camera.main)
                {
                    var d = Camera.main.transform.position - c; d.y = 0f;
                    if (d.magnitude < counterRadius) break;
                    yield return null;
                }
                counterMarker.SetActive(false);
                ShopSfx.Play(ShopSfx.Accept, 0.5f);
            }
            OSay(waitLine, counterMarker ? counterMarker.transform : null, 1.5f, counterMarkerYaw);
            yield return new WaitForSeconds(2.5f);
            Hide();
            }

            // ===================== S1 ~ S3 =====================
            Phase = "영업";
            if (tutorial) yield return tutorial.RunStory(Mathf.Max(1, fromScene));

            // ===================== 엔딩 =====================
            Ending = true;
            yield return new WaitForSeconds(1.5f);
            var radio = opening ? opening.radio : null;
            var sw = opening ? opening.lightSwitch : null;
            if (radio && radio.IsOn)
            {
                Phase = "라디오 끄기";
                Mark(opening.radioMarker, true);
                ESay(endLine, radio.transform, 0.35f, radioYaw);
                while (radio.IsOn) yield return null;
                Mark(opening.radioMarker, false);
                yield return new WaitForSeconds(0.8f);
            }
            if (sw && sw.IsOn)
            {
                Phase = "불 끄기";
                sw.allowTurnOff = true;
                Mark(opening.switchMarker, true);
                ESay(lightsOffLine, sw.transform, 0.35f, switchYaw);
                while (sw.IsOn) yield return null;
                Mark(opening.switchMarker, false);
                yield return new WaitForSeconds(1f);
            }
            // 1205: 가게 안에서 끝내지 않고 → 밖으로 나가서 → 문 닫고 → 팻말 CLOSE
            if (door && Camera.main && door.IsInside(Camera.main.transform.position))
            {
                Phase = "가게 나가기";
                door.SetAttention(true);
                ESay(goOutsideLine, door.transform, 1.7f, doorInsideYaw);
                while (Camera.main && door.IsInside(Camera.main.transform.position)) yield return null;
                door.SetAttention(false);
                Hide();
                yield return new WaitForSeconds(0.6f);
            }
            if (door && door.IsOpen)
            {
                Phase = "문 닫기";
                door.SetAttention(true);
                ESay(closeDoorLine, door.transform, 1.7f, doorOutsideYaw);
                while (door.IsOpen || door.Busy) yield return null;
                door.SetAttention(false);
                Hide();
                yield return new WaitForSeconds(0.6f);
            }
            if (sign && sign.isOpen)
            {
                Phase = "팻말 닫기";
                sign.allowFlip = true;
                if (signMarker) signMarker.SetActive(true);
                ESay(outsideSignLine, sign.transform, 0.3f, signOutsideYaw);
                while (sign.isOpen) yield return null;
                if (signMarker) signMarker.SetActive(false);
                sign.allowFlip = false;
            }
            Phase = "끝";
            Hide();
            yield return new WaitForSeconds(1.2f);
            var tr = MiniatureTravel.Instance;
            if (tr) yield return tr.FadeTo(0f, 1f, endFade);
            GuideMessage.Show(theEnd, 600f, true);
            Done = true;
        }

        // ==================================================================
        // 1208g: 장면 바로가기 — F2 = S1 성당 · F3 = S2 비행선 · F4 = S3 마을
        //  · 오프닝(팻말 OPEN · 문 잠금 풀림 · 불 · 라디오 · 공구 가방)은 끝난 상태로 맞추고, 카운터 뒤에서 그 장면 손님 입장부터
        //  · 앞으로만 (이미 지난 장면·미니어처 안·엔딩 중에는 안 됨 → 짧은 안내). 자동 시연 중이면 멈췄다가 그 장면부터 이어서
        // ==================================================================
        [Header("1208g: 장면 바로가기 (F2 = S1 · F3 = S2 · F4 = S3)")]
        [Tooltip("키보드 F2 · F3 · F4 로 그 장면부터 바로 시작")] public bool sceneSkipKeys = true;
        public bool Jumping { get; private set; }
        public bool Ending { get; private set; }
        Coroutine main;

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if (!sceneSkipKeys) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f2Key.wasPressedThisFrame) JumpTo(1);
            else if (kb.f3Key.wasPressedThisFrame) JumpTo(2);
            else if (kb.f4Key.wasPressedThisFrame) JumpTo(3);
#endif
        }

        /// scene = 1 · 2 · 3. 바로가기를 시작했으면 true
        public bool JumpTo(int scene)
        {
            scene = Mathf.Clamp(scene, 1, 3);
            var tr = MiniatureTravel.Instance;
            int cur = tutorial ? PlanTutorial.SceneOf(tutorial.Step) : 0;
            string why = null;
            if (!flow || !tutorial) why = "장면 바로가기를 쓸 수 없어요";
            else if (Jumping) why = "장면 바로가기 중이에요";
            else if (main == null) why = "화면이 다 밝아진 뒤에 눌러 주세요";
            else if (Ending || Done) why = "엔딩 중에는 장면 바로가기를 쓸 수 없어요";
            else if (Missions.AirshipRepair.Inside || Missions.AirshipRepair.Busy || (tr && (tr.InMiniature || tr.Busy)))
                why = "미니어처 안에서는 쓸 수 없어요\n가게로 나온 뒤 눌러 주세요";
            else if (Phase == "영업" && scene <= cur) why = "이미 지난 장면이에요\n(처음부터 보려면 Play 를 다시 시작)";
            if (why != null)
            {
                Debug.Log("[StoryDirector] 장면 바로가기 S" + scene + " 안 됨: " + why.Replace("\n", " "));
                HintToast.Show(why, 2.5f);
                return false;
            }
            flow.StartCoroutine(JumpCo(scene));   // 이 컴포넌트의 코루틴을 모두 멈추므로 ShopFlow 에서 돌림
            return true;
        }

        IEnumerator JumpCo(int scene)
        {
            Jumping = true;
            Debug.Log("[StoryDirector] 장면 바로가기 → S" + scene + " (지금: " + Phase + " / " + (tutorial ? tutorial.Step : "-") + ")");
            var demo = FindAnyObjectByType<AutoDemo>();
            bool demoWas = demo && demo.Running;
            float demoSpeed = demoWas ? demo.Speed : 1f;
            if (demoWas) demo.Stop();
            var tr = MiniatureTravel.Instance;
            if (tr) yield return tr.FadeTo(0f, 1f, 0.3f);
            // 지금 흐름(오프닝 · 장면) 멈추고 정리
            StopAllCoroutines();
            main = null;
            tutorial.AbortForSkip();
            FinishOpening();
            Phase = "영업";
            PlaceAtCounter(tr);
            yield return null;
            main = StartCoroutine(Main(scene));
            if (tr) yield return tr.FadeTo(1f, 0f, 0.5f);
            Jumping = false;
            if (demoWas && demo)
            {
                yield return new WaitForSeconds(0.3f);
                demo.Begin();
                for (int i = 0; i < 4 && demo.Speed != demoSpeed; i++) demo.CycleSpeed();
            }
        }

        /// 오프닝이 끝난 상태: 팻말 OPEN · 문 잠금 풀림 · 불 켜짐 · 라디오 켜짐 · 공구 가방 챙김
        void FinishOpening()
        {
            var door = Door; var sign = Sign;
            if (sign) { sign.isOpen = true; if (sign.pivot) sign.pivot.localRotation = Quaternion.Euler(0f, 180f, 0f); sign.allowFlip = false; }
            if (flow && flow.doorLock) { flow.doorLock.allowUnlock = true; if (flow.doorLock.Locked) flow.doorLock.Unlock(); }
            if (door) { door.SetAttention(false); door.lockedMessage = ""; }
            if (signMarker) signMarker.SetActive(false);
            if (counterMarker) counterMarker.SetActive(false);
            if (opening && opening.isActiveAndEnabled) opening.FinishNow();
            else ToolBag.Unlocked = true;
            Hide();
        }

        /// 카운터 뒤 사장님 자리에서 손님 쪽(카운터)을 보고 섬
        void PlaceAtCounter(MiniatureTravel tr)
        {
            if (!tr) return;
            var at = counterMarker ? counterMarker.transform.position : new Vector3(-0.5f, 0f, -1.2f);
            float yaw = 90f;
            if (tutorial && tutorial.counter)
            {
                var dir = tutorial.counter.position - at; dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f) yaw = Quaternion.LookRotation(dir).eulerAngles.y;
            }
            tr.PlacePlayer(new Vector3(at.x, 0f, at.z), yaw);
        }

        // 1208b: 안내는 관련 오브젝트(문·팻말·카운터·라디오·스위치) 근처에 월드 고정
        [Header("1208d: 대화창 방향 (오브젝트 기준, 대상 forward 를 몇 도 돌린 쪽을 봄)")]
        [Tooltip("문 (forward=가게 안) → 가게 밖에서 읽는 안내 = 180")] public float doorOutsideYaw = 180f;
        [Tooltip("문 → 가게 안에서 읽는 안내 = 0")] public float doorInsideYaw = 0f;
        [Tooltip("문 팻말 (forward=가게 안) → 밖에서 읽음 = 180")] public float signOutsideYaw = 180f;
        [Tooltip("카운터 사장 자리 표시 (forward=+Z 가게 안쪽)")] public float counterMarkerYaw = 0f;
        [Tooltip("라디오 (forward=가게 안쪽)")] public float radioYaw = 0f;
        [Tooltip("조명 스위치 (forward=가게 안쪽)")] public float switchYaw = 0f;
        [Tooltip("오브젝트 정면 쪽으로 띄우는 거리 (m)")] public float panelToward = 0.3f;

        void OSay(string s, Transform near = null, float above = 0.35f, float yaw = 0f) { if (showOpeningText) Say(s, near, above, yaw); }
        void ESay(string s, Transform near = null, float above = 0.35f, float yaw = 0f) { if (showEndingText) Say(s, near, above, yaw); }
        void Say(string s, Transform near = null, float above = 0.35f, float yaw = 0f)
        {
            if (!panel) { GuideMessage.Show(s, 4f, true); return; }
            if (near) panel.PinTo(near, above, panelToward, yaw);   // 1208d: 자리·방향 모두 오브젝트 기준
            panel.Show(s);
        }
        void Hide() { if (panel) panel.Hide(); }
        static void Mark(GameObject g, bool on) { if (g) g.SetActive(on); }
    }
}
