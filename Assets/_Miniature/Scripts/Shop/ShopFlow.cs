using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Miniature
{
    /// <summary>
    /// 톰의 이상한 미니어처 가게 — 하루 흐름 (기획안 v3: 중세 마을 미니어처 1개 · 수리 3곳).
    ///  서론: OPEN 팻말 → 손님이 미니어처를 맡김·의뢰 수락 → 작업대로 옮김 → 주황 성벽 손 수리 → 노랑 다리 망치 실패 → 포탈
    ///  본론: (미니어처 안) #1 다리 → #2 촌장·골목 → #3 조각상 → #4 시계탑(저녁) → 포탈 귀환   ← 태신 영역 미션
    ///  결론: 카운터로 옮김 → 벨 → 손님이 천을 걷고 감상 → 인도 → CLOSED 팻말 → 문 잠금 → 불 끄고 끝
    /// 테스트 키: F1 다음 단계로 · F5 미니어처 수리 모두 완료 · F9 자동 시연
    /// </summary>
    public class ShopFlow : MonoBehaviour
    {
        public static ShopFlow Instance { get; private set; }

        public enum Stage { Closed, SignFlipped, Unlocked, Opened, Request, Accepted, OnBench, HandFixed, PortalOpen, Inside, Returned, OnCounter, Delivering, Delivered, SignClosed, End }

        [Header("미니어처")]
        public RepairWorld[] worlds;

        [Header("가게")]
        public Transform startPoint;
        public DoorSign doorSign;
        public DoorLock doorLock;
        [Tooltip("손님 출입문 (경첩으로 열림, 1130)")] public ShopDoor door;
        [Tooltip("화면 글자창(안내·목표·말풍선) 숨기기 (1130)")] public bool hideTextUi = true;
        public HoverGlow signGlow, lockGlow;
        public XRSimpleInteractable bell;
        public HoverGlow bellGlow;
        public TextMesh checklistBoard;
        public GameObject checklistBoardRoot;
        public Light[] shopLights;
        [Tooltip("1204 오프닝: 불 켜기 → 라디오 → 공구 가방 챙기기 (비우거나 끄면 생략)")] public OpeningSequence opening;
        [Tooltip("1204 스토리 v2 (가게 밖 오프닝 → S1 성당 · S2 비행선 · S3 중세마을 → 엔딩). 켜져 있으면 이것이 전체 흐름을 맡음")] public StoryDirector story;
        public bool StoryMode => story && story.isActiveAndEnabled;
        public TimeOfDay timeOfDay;

        [Header("손님")]
        public SimpleNPC customer;
        public Transform customerOutside, customerDoor, customerCounter;
        public Vector3 carryOffset = new Vector3(0f, 0.95f, 0.75f);
        public GameObject acceptPanel;
        public PressButton acceptButton;
        [TextArea] public string lineRequest = "간밤에 선반에서 떨어져 망가졌어요.\n다리, 조각상, 시계탑을\n오늘 저녁까지 고쳐 주세요.";
        [TextArea] public string lineThanks = "떨어지기 전보다 더 멋져졌어요!\n다음에도 꼭 다시 찾아올게요.";

        [Header("미니어처 옮기기")]
        public DioramaCarry carrier;
        [Tooltip("손님이 들고 오는 작은 소포 상자 (1130). 작업대에 놓으면 풀리며 미니어처가 나옴. 비우면 예전처럼 미니어처를 직접 들고 옴")]
        public ParcelBox parcel;
        public Vector3 parcelCarryOffset = new Vector3(0f, 0.92f, 0.32f);
        DioramaCarry ParcelCarry => parcel ? parcel.GetComponent<DioramaCarry>() : null;
        public GameObject benchSpotMarker, counterSpotMarker;
        public GameObject cloth;

        [Header("손 수리 (작업대)")]
        public RepairSocket merlonSocket;
        public RepairPart merlonPiece;
        public GameObject merlonMarker, bridgeMarker;
        public GameObject bigMerlon, bigFallenMerlon, miniFallenMerlon;
        public PortalGate benchPortal;

        [Header("연출")]
        [Tooltip("시작할 때 화면이 밝아지는 시간 (초)")] public float introFade = 3f;

        [Header("기획안 1201 · S1 시작")]
        [Tooltip("켜면 작업 부스 앞에서 시작: 환영 안내 → 모형 1 주황 표시 (끄면 예전 가게 밖 시작)")] public bool planStart = true;
        public MessagePanel messagePanel;
        [Tooltip("S2·S3 (손님 2명 · 상자 · 등대 · 비행선). 있으면 환영 안내 뒤에 이것이 이어받음")] public PlanTutorial tutorial;
        [Tooltip("안내가 끝나면 켜지는 모형 1(큰 등대) 주황 표시")] public GameObject model1Marker;
        [TextArea] public string[] welcomeLines =
        {
            "미니어처 수리점에 오신 것을\n환영합니다.",
            "이곳은 망가진 미니어처를 고치는\n작은 공방입니다.",
            "작업대 위에 수리를 기다리는\n물건이 있습니다. 시작해 볼까요?",
        };
        [Tooltip("손님이 나타난 자리(customerOutside)에서 문 앞까지 가게 밖으로 걷는 경유지 (창가를 지나감)")] public Transform[] customerApproach;
        /// <summary>S1 환영 안내가 끝났는지 (모형 1 주황 표시가 켜진 상태)</summary>
        public bool WelcomeDone { get; private set; }
        public float tourHold = 2.4f;

        public Stage CurrentStage { get; private set; }
        public RepairWorld Active { get; private set; }
        public RepairWorld World => worlds != null && worlds.Length > 0 ? worlds[0] : null;
        MiniatureTravel Travel => MiniatureTravel.Instance;

        void Awake()
        {
            Instance = this;
            GuideMessage.HideAll = hideTextUi;
            for (int i = 0; i < worlds.Length; i++) if (worlds[i]) worlds[i].Index = i;
            if (bell)
            {
                bell.selectEntered.AddListener(a => RingBell(a.interactorObject.transform));
                bell.activated.AddListener(a => RingBell(a.interactorObject.transform));
            }
            if (doorSign) doorSign.onFlipped.AddListener(OnSign);
            if (doorLock)
            {
                doorLock.onLocked.AddListener(OnLocked);
                doorLock.onUnlocked.AddListener(OnUnlocked);
                doorLock.canLock = () => !door || (!door.IsOpen && !door.Busy);
            }
            if (door) door.onOpened.AddListener(OnDoorOpened);
            if (door) door.onClosed.AddListener(OnDoorClosed);
            if (acceptButton) acceptButton.onPressed.AddListener(Accept);
            if (carrier) carrier.onPlaced.AddListener(OnCarrierPlaced);
            if (ParcelCarry) ParcelCarry.onPlaced.AddListener(OnParcelPlaced);
            if (merlonSocket) merlonSocket.onPlaced.AddListener(OnMerlon);
            if (benchPortal) benchPortal.onTouched.AddListener(OnBenchPortal);
            foreach (var g in new[] { acceptPanel, benchSpotMarker, counterSpotMarker, cloth, merlonMarker, bridgeMarker, bigMerlon, checklistBoardRoot })
                if (g) g.SetActive(false);
            if (merlonPiece) merlonPiece.gameObject.SetActive(false);
            if (benchPortal) benchPortal.gameObject.SetActive(false);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void OnEnable()
        {
            RepairWorld.TaskCompleted += OnTask;
            RepairWorld.WorldCompleted += OnWorld;
            MiniatureTravel.Blackout += OnBlackout;
            MiniatureTravel.Arrived += OnArrived;
            MiniatureTravel.Returned += OnReturned;
            Hammer.Struck += OnHammer;
        }

        void OnDisable()
        {
            RepairWorld.TaskCompleted -= OnTask;
            RepairWorld.WorldCompleted -= OnWorld;
            MiniatureTravel.Blackout -= OnBlackout;
            MiniatureTravel.Arrived -= OnArrived;
            MiniatureTravel.Returned -= OnReturned;
            Hammer.Struck -= OnHammer;
        }

        // ==================================================================
        // 서론
        // ==================================================================
        IEnumerator Start()
        {
            if (timeOfDay) timeOfDay.Apply(1); // 낮
            if (doorSign) doorSign.allowFlip = false; // 화면이 다 밝아진 뒤부터 뒤집을 수 있음
            if (carrier && parcel)
            {
                // 1130: 미니어처는 작업대 자리에 숨겨 두고, 손님은 작은 소포 상자를 들고 옴
                carrier.SetGrabbable(false);
                carrier.SnapTo("Bench");
                parcel.HideContents(carrier.transform);
                ParcelCarry.SetGrabbable(false);
                if (customer) customer.Carry(parcel.transform, parcelCarryOffset);
            }
            else if (carrier)
            {
                carrier.SetGrabbable(false);
                if (customer) customer.Carry(carrier.transform, carryOffset);
            }
            if (customer && customerOutside) customer.transform.SetPositionAndRotation(customerOutside.position, customerOutside.rotation);
            if (doorLock) { doorLock.allowLock = false; doorLock.allowUnlock = false; }
            if (door) door.lockedMessage = "문이 잠겨 있어요\n먼저 문 팻말을 뒤집으세요";
            if (StoryMode)
            {
                // 1204 스토리 v2: 가게 밖 문 앞에서 시작 (팻말 CLOSE · 손님 숨김)
                if (customer) customer.gameObject.SetActive(false);
                if (parcel) parcel.gameObject.SetActive(false);
                if (model1Marker) model1Marker.SetActive(false);
                story.Prepare();
                yield return null;
                var tr0 = Travel;
                var sp = story.outsideStart ? story.outsideStart : startPoint;
                if (tr0 && sp)
                {
                    tr0.SetFadeNow(1f);
                    tr0.PlacePlayer(sp.position, sp.eulerAngles.y);
                    yield return new WaitForSeconds(0.3f);
                    yield return tr0.FadeTo(1f, 0f, introFade);
                }
                SetStage(Stage.Closed);
                yield return story.Run();
                yield break;
            }
            if (planStart)
            {
                // 기획안: 시작할 때 팻말 단계 없음 → 처음부터 OPEN. 손님과 소포는 S2 가 시작될 때까지 숨김
                if (doorSign) { doorSign.isOpen = true; if (doorSign.pivot) doorSign.pivot.localRotation = Quaternion.Euler(0f, 180f, 0f); }
                if (customer) customer.gameObject.SetActive(false);
                if (parcel) parcel.gameObject.SetActive(false);
                if (opening && opening.isActiveAndEnabled) opening.Prepare();
            }
            yield return null;
            var tr = Travel;
            if (tr && startPoint)
            {
                tr.SetFadeNow(1f);
                tr.PlacePlayer(startPoint.position, startPoint.eulerAngles.y);
                yield return new WaitForSeconds(0.3f);
                yield return tr.FadeTo(1f, 0f, introFade);
            }
            SetStage(Stage.Closed);
            if (doorSign) doorSign.allowFlip = true;
            if (planStart)
            {
                // 기획안 S1: 작업 부스 앞에서 환영 안내 → [다음] 끝까지 누르면 모형 1에 주황 표시
                if (doorSign) doorSign.allowFlip = false;
                if (model1Marker) model1Marker.SetActive(false);
                if (opening && opening.isActiveAndEnabled) yield return opening.Run();
                if (messagePanel) messagePanel.ShowList(welcomeLines, OnWelcomeDone);
                else OnWelcomeDone();
                yield break;
            }
            GuideMessage.Show("톰의 이상한 미니어처 가게,\n오늘도 문을 열 시간이에요!", 3.5f, true);
        }

        void OnWelcomeDone()
        {
            WelcomeDone = true;
            if (model1Marker) model1Marker.SetActive(true);
            ShopSfx.Play(ShopSfx.Accept, 0.6f);
            if (tutorial) tutorial.Begin();
            else if (planStart && customer) StartCoroutine(PlanCustomerArrives());
        }

        /// 1204: 튜토리얼(S2~S5)이 끝나면 불림 → 손님이 마을 미니어처 상자를 들고 옴 (S6~ 기존 흐름)
        public void BeginTownRequest() { if (customer) StartCoroutine(PlanCustomerArrives()); }

        /// 1204 스토리 v2 S3: 손님 3 이 카운터에 둔 중세마을 1 상자부터 예전 흐름(작업대 언박싱 → 태신 마을 입구 진입 → 귀환 → 카운터)을 그대로 씀
        public void StoryBeginTown()
        {
            if (carrier)
            {
                carrier.gameObject.SetActive(true);
                foreach (var r in carrier.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false;
            }
            Missions.Village1Entry.Suspended = false;
            if (parcel) { ParcelCarry.allowedSpot = "Bench"; ParcelCarry.SetGrabbable(true); }
            if (benchSpotMarker) benchSpotMarker.SetActive(true);
            SetStage(Stage.Accepted);
        }

        /// 1201: 손님이 가게 밖에 나타나 창가를 지나 문으로 들어와 마을 미니어처 상자를 맡김
        IEnumerator PlanCustomerArrives()
        {
            var ct = customer.transform;
            if (customerOutside) ct.SetPositionAndRotation(customerOutside.position, customerOutside.rotation);
            var full = ct.localScale;
            ct.localScale = full * 0.01f;
            customer.gameObject.SetActive(true);
            if (parcel) { parcel.gameObject.SetActive(true); customer.Carry(parcel.transform, parcelCarryOffset); }
            for (float t = 0f; t < 0.4f; t += Time.deltaTime) { ct.localScale = full * Mathf.SmoothStep(0.01f, 1f, t / 0.4f); yield return null; }
            ct.localScale = full;
            yield return new WaitForSeconds(0.4f);
            if (customerApproach != null)
                foreach (var wp in customerApproach) if (wp) yield return customer.WalkTo(wp.position);
            yield return EnsureDoorOpen();
            ShopSfx.Play(ShopSfx.DoorBell, 0.9f);
            if (customerDoor) yield return customer.WalkTo(customerDoor.position);
            if (Camera.main) yield return customer.FacePoint(Camera.main.transform.position);
            yield return customer.Nod(1);
            if (customerCounter) yield return customer.WalkTo(customerCounter.position, customerCounter.eulerAngles.y);
            customer.HandOff();
            if (parcel) yield return ParcelCarry.MoveTo("Counter", 0.9f, false);
            else if (carrier) yield return carrier.MoveTo("Counter", 0.9f, false);
            customer.LetGo();
            customer.Say(lineRequest, 8f);
            if (acceptPanel) acceptPanel.SetActive(true);
            SetStage(Stage.Request);
        }

        // ---- 오프닝 (1130): 팻말 뒤집기 → 빗장 풀기 → 문 열기 → 손님 ----
        void OnSign(bool open)
        {
            if (StoryMode) return;
            if (open && CurrentStage == Stage.Closed)
            {
                if (doorSign) doorSign.allowFlip = false;
                if (doorLock) { doorLock.allowUnlock = true; SetStage(Stage.SignFlipped); } // 빗장이 있을 때만
                else SetStage(Stage.Unlocked);                                                // 1130: 팻말 OPEN = 문 열림
                GuideMessage.Show("OPEN!\n이제 문을 여세요", 3.5f, true);
            }
            else if (!open && CurrentStage == Stage.Delivered)
            {
                if (doorLock) doorLock.allowLock = true;
                SetStage(Stage.SignClosed);
                if (!doorLock && door && !door.IsOpen && !door.Busy) StartCoroutine(Closing()); // 빗장 없음: 문이 닫혀 있으면 바로 끝
            }
        }

        bool waitingEnter;

        void OnUnlocked()
        {
            if (StoryMode) return;
            if (CurrentStage != Stage.SignFlipped) return;
            SetStage(Stage.Unlocked);
        }

        void OnDoorClosed()
        {
            if (StoryMode) return;
            if (CurrentStage == Stage.SignClosed && !doorLock) StartCoroutine(Closing()); // 1130: 팻말 CLOSED + 문 닫기 = 영업 끝
            else SetStage(CurrentStage); // 빛나는 표시 갱신
        }

        void OnDoorOpened()
        {
            if (StoryMode) return;
            if (CurrentStage == Stage.Unlocked) StartCoroutine(CustomerArrives());
            else SetStage(CurrentStage);
        }

        /// 손님이 들어오기 전에 문이 닫혀 있으면 열어 줌 (플레이어가 중간에 닫았을 때)
        IEnumerator EnsureDoorOpen()
        {
            if (!door || door.IsOpen) yield break;
            if (doorLock && doorLock.Locked) yield break;
            var c = door.Open();
            if (c != null) yield return c;
        }

        IEnumerator CustomerArrives()
        {
            SetStage(Stage.Opened);
            if (doorSign) doorSign.allowFlip = false;
            // 플레이어가 가게 안으로 들어가면 손님이 옴 (최대 30초 기다림)
            waitingEnter = true;
            RefreshHud();
            GuideMessage.Show("문이 열렸어요!\n가게 안으로 들어가세요", 3f, true);
            for (float t = 0f; t < 30f && door && Camera.main && !door.IsInside(Camera.main.transform.position); t += Time.deltaTime) yield return null;
            waitingEnter = false;
            RefreshHud();
            GuideMessage.Show("오늘 영업 시작!\n첫 손님이 오고 있어요", 3f, true);
            ShopSfx.Play(ShopSfx.DoorBell, 0.9f);
            yield return new WaitForSeconds(1.2f);
            if (customer)
            {
                yield return EnsureDoorOpen();
                yield return customer.WalkTo(customerDoor.position);
                ShopSfx.Play(ShopSfx.DoorBell, 0.8f);
                yield return customer.WalkTo(customerCounter.position, customerCounter.eulerAngles.y);
                customer.Drop();
            }
            if (parcel) yield return ParcelCarry.MoveTo("Counter", 0.8f, false);
            else if (carrier) yield return carrier.MoveTo("Counter", 0.8f, false);
            if (customer) customer.Say(lineRequest, 8f);
            if (acceptPanel) acceptPanel.SetActive(true);
            SetStage(Stage.Request);
        }

        public void Accept()
        {
            if (CurrentStage != Stage.Request) return;
            if (acceptPanel) acceptPanel.SetActive(false);
            ShopSfx.Play(ShopSfx.Accept, 0.9f);
            if (checklistBoardRoot) checklistBoardRoot.SetActive(true);
            GuideMessage.Show("의뢰를 수락했어요!\n체크리스트가 생겼습니다", 3.5f, true);
            if (parcel) { ParcelCarry.allowedSpot = "Bench"; ParcelCarry.SetGrabbable(true); }
            else if (carrier) { carrier.allowedSpot = "Bench"; carrier.SetGrabbable(true); }
            if (benchSpotMarker) benchSpotMarker.SetActive(true);
            SetStage(Stage.Accepted);
            StartCoroutine(CustomerLeaves());
        }

        IEnumerator CustomerLeaves()
        {
            if (!customer) yield break;
            customer.Say("그럼 잘 부탁드려요!", 2.5f);
            yield return new WaitForSeconds(1.5f);
            yield return customer.WalkTo(customerDoor.position);
            ShopSfx.Play(ShopSfx.DoorBell, 0.7f);
            yield return customer.WalkTo(customerOutside.position);
            customer.gameObject.SetActive(false);
        }

        void OnParcelPlaced(string spot)
        {
            if (spot == "Bench" && CurrentStage == Stage.Accepted) StartCoroutine(UnpackParcel());
        }

        /// 소포 상자가 작업대에 놓이면: 끈·뚜껑이 풀리고 미니어처가 나와 자리에 앉음 → 손 수리 단계
        IEnumerator UnpackParcel()
        {
            ParcelCarry.SetGrabbable(false);
            if (benchSpotMarker) benchSpotMarker.SetActive(false);
            yield return parcel.Unpack(carrier.transform, carrier.Spot("Bench"));
            carrier.SnapTo("Bench");
            OnCarrierPlaced("Bench");
        }

        void OnCarrierPlaced(string spot)
        {
            if (spot == "Bench" && CurrentStage == Stage.Accepted)
            {
                carrier.SetGrabbable(false);
                if (benchSpotMarker) benchSpotMarker.SetActive(false);
                if (merlonMarker) merlonMarker.SetActive(true);
                if (bridgeMarker) bridgeMarker.SetActive(true);
                if (miniFallenMerlon) miniFallenMerlon.SetActive(false);
                if (merlonPiece) merlonPiece.gameObject.SetActive(true);
                ShopSfx.Play(ShopSfx.PowerUp, 0.6f);
                GuideMessage.Show("수리할 곳이 색으로 보여요!\n주황 = 손으로 고칠 수 있는 곳 · 노랑 = 안에 들어가야 하는 곳", 6f, true);
                SetStage(Stage.OnBench);
            }
            else if (spot == "Counter" && CurrentStage == Stage.Returned)
            {
                carrier.SetGrabbable(false);
                if (counterSpotMarker) counterSpotMarker.SetActive(false);
                if (cloth) StartCoroutine(Drape());
                SetStage(Stage.OnCounter);
            }
        }

        IEnumerator Drape()
        {
            cloth.SetActive(true);
            var t = cloth.transform;
            var p1 = t.position; var p0 = p1 + Vector3.up * 0.4f;
            for (float k = 0f; k < 0.6f; k += Time.deltaTime) { t.position = Vector3.Lerp(p0, p1, Mathf.SmoothStep(0f, 1f, k / 0.6f)); yield return null; }
            t.position = p1;
            ShopSfx.Play(ShopSfx.Paper, 0.8f);
        }

        void OnMerlon()
        {
            if (CurrentStage != Stage.OnBench) return;
            StartCoroutine(FixMerlonScale());
            if (merlonMarker) merlonMarker.SetActive(false);
            if (bigMerlon) bigMerlon.SetActive(true);
            if (bigFallenMerlon) bigFallenMerlon.SetActive(false);
            ShopSfx.Play(ShopSfx.Success, 0.8f);
            GuideMessage.Show("성벽 조각을 손으로 고쳤어요!\n이번엔 노란색 다리를 망치로 고쳐 볼까요? (왼손 Y 버튼 = 공구 가방)", 5f, true);
            SetStage(Stage.HandFixed);
        }

        IEnumerator FixMerlonScale()
        {
            yield return null; yield return null;
            if (merlonPiece && merlonPiece.transform.parent == merlonSocket.transform)
            {
                merlonPiece.transform.localPosition = Vector3.zero;
                merlonPiece.transform.localRotation = Quaternion.identity;
                merlonPiece.transform.localScale = Vector3.one;
            }
        }

        void OnHammer(Vector3 pos, Hammerable hit)
        {
            if (hit || !World || !World.miniRoot) return;
            var b = MiniBounds(World);
            b.Expand(new Vector3(0.1f, 0.2f, 0.1f));
            if (!b.Contains(pos)) return;
            if (CurrentStage == Stage.OnBench) { GuideMessage.Show("먼저 주황색 성벽 조각을 손으로 끼워 보세요", 3f); return; }
            if (CurrentStage != Stage.HandFixed) return;
            ShopSfx.Play(ShopSfx.Fail, 0.9f);
            XRFeedback.PulseBoth(0.8f, 0.25f);
            GuideMessage.Show("너무 작아서 망치로는 고칠 수 없어…\n직접 들어가 봐야겠다!", 4.5f);
            StartCoroutine(OpenPortal());
        }

        IEnumerator OpenPortal()
        {
            SetStage(Stage.PortalOpen);
            yield return new WaitForSeconds(1.4f);
            if (benchPortal) benchPortal.gameObject.SetActive(true);
            GuideMessage.Show("작업대 위에 포탈이 열렸어요!\n포탈에 손을 대 보세요", 4f, true);
        }

        /// 1205k: 자동 시연 '마을 수리부터'(Shift+F9) — 스토리를 건너뛰고 바로 실제 크기 마을로 (분석용)
        public void DemoEnterWorld()
        {
            if (!World || !Travel || Travel.InMiniature || Travel.Busy) return;
            Active = World;
            SetStage(Stage.Inside);
            Travel.EnterWorld(World.miniRoot, World.bigRoot, World.startPoint);
        }

        void OnBenchPortal()
        {
            if (CurrentStage != Stage.PortalOpen || !World) return;
            Active = World;
            SetStage(Stage.Inside);
            Travel.EnterWorld(World.miniRoot, World.bigRoot, World.startPoint);
        }

        // ==================================================================
        // 본론 (미니어처 안) — 미션은 태신 영역(MissionSet)
        // ==================================================================
        void OnBlackout(bool entering)
        {
            if (entering)
            {
                if (benchPortal) benchPortal.gameObject.SetActive(false);
                ToolBag.Instance?.Close();
                if (Active) Active.SetInside(true);
                if (timeOfDay) timeOfDay.SetOutdoor(true);
            }
            else if (Active)
            {
                ToolBag.Instance?.Close();
                Active.SetInside(false);
                if (timeOfDay) timeOfDay.SetOutdoor(false);
            }
        }

        void OnArrived()
        {
            if (!Active) return;
            RefreshHud();
            if (Active.DoneCount == 0)
                GuideMessage.Show(string.IsNullOrEmpty(Active.arrivalHint) ? $"{Active.worldName}에 들어왔어요!" : Active.arrivalHint, 7f, true);
        }

        void OnTask(RepairWorld w, RepairTask t) => RefreshHud();
        void OnWorld(RepairWorld w) => RefreshHud();

        void OnReturned()
        {
            var w = Active;
            Active = null;
            if (w && w.Completed)
            {
                if (bridgeMarker) bridgeMarker.SetActive(false);
                if (merlonMarker) merlonMarker.SetActive(false);
                ShopSfx.Play(ShopSfx.Success, 0.8f);
                GuideMessage.Show("원래 크기로 돌아왔어요!\n수리 표시가 모두 사라졌네요", 4.5f, true);
                if (carrier) { carrier.allowedSpot = "Counter"; carrier.SetGrabbable(true); }
                if (counterSpotMarker) counterSpotMarker.SetActive(true);
                SetStage(Stage.Returned);
            }
            else
            {
                GuideMessage.Show("아직 수리가 남았어요. 포탈로 다시 들어갈 수 있어요", 4f);
                if (benchPortal) benchPortal.gameObject.SetActive(true);
                SetStage(Stage.PortalOpen);
            }
        }

        // ==================================================================
        // 결론
        // ==================================================================
        public void RingBell(Transform hand)
        {
            ShopSfx.Play(ShopSfx.Bell, 0.9f);
            XRFeedback.Pulse(hand, 0.5f, 0.15f);
            if (CurrentStage == Stage.OnCounter) StartCoroutine(Delivery());
            else if (CurrentStage < Stage.Returned) GuideMessage.Show("아직 수리가 끝나지 않았어요", 2f);
            else if (CurrentStage == Stage.Returned) GuideMessage.Show("먼저 미니어처를 카운터에 올려 주세요", 2f);
        }

        IEnumerator Delivery()
        {
            SetStage(Stage.Delivering);
            var tr = Travel;
            if (customer)
            {
                customer.gameObject.SetActive(true);
                customer.Drop();
                customer.transform.SetPositionAndRotation(customerOutside.position, customerOutside.rotation);
                yield return new WaitForSeconds(0.8f);
                ShopSfx.Play(ShopSfx.DoorBell, 0.9f);
                yield return EnsureDoorOpen();
                yield return customer.WalkTo(customerDoor.position);
                yield return customer.WalkTo(customerCounter.position, customerCounter.eulerAngles.y);
                customer.Say("어머, 벌써 다 됐나요?", 2.5f);
                yield return new WaitForSeconds(2f);
            }
            // 천 걷기
            if (cloth && cloth.activeSelf)
            {
                var t = cloth.transform;
                var p0 = t.position; var s0 = t.localScale;
                ShopSfx.Play(ShopSfx.Paper, 0.9f);
                for (float k = 0f; k < 0.9f; k += Time.deltaTime)
                {
                    float e = k / 0.9f;
                    t.position = p0 + Vector3.up * e * 0.9f + (customer ? customer.transform.forward * -e * 0.3f : Vector3.zero);
                    t.localScale = Vector3.Lerp(s0, s0 * 0.2f, e);
                    yield return null;
                }
                cloth.SetActive(false);
            }
            // 고친 마을을 천천히 비춤 (페이드로 시점 이동)
            if (tr && World)
            {
                tr.LockLocomotion(true);
                yield return tr.FadeTo(0f, 1f, 0.8f);
                var c = MiniBounds(World).center;
                var ext = MiniBounds(World).extents;
                float[] yaws = { 200f, 250f, 300f };
                foreach (var ang in yaws)
                {
                    var dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                    float dist = Mathf.Max(ext.x, ext.z) + 0.45f;
                    var head = c + dir * dist + Vector3.up * (ext.y + 0.12f);
                    float h = tr.xrOrigin ? tr.xrOrigin.CameraInOriginSpaceHeight : 1.5f;
                    tr.PlacePlayer(new Vector3(head.x, head.y - h, head.z), Quaternion.LookRotation(-dir).eulerAngles.y);
                    yield return tr.FadeTo(1f, 0f, 0.7f);
                    yield return new WaitForSeconds(tourHold);
                    yield return tr.FadeTo(0f, 1f, 0.7f);
                }
                var stand = customerCounter.position + customerCounter.forward * 1.95f; // 카운터 건너편(손님 앞)
                tr.PlacePlayer(new Vector3(stand.x, 0f, stand.z), customerCounter.eulerAngles.y + 180f);
                tr.LockLocomotion(false);
                yield return tr.FadeTo(1f, 0f, 0.8f);
            }
            if (customer)
            {
                customer.Say(lineThanks, 5f);
                yield return new WaitForSeconds(5f);
                if (carrier) customer.Carry(carrier.transform, carryOffset);
                yield return customer.WalkTo(customerDoor.position);
                ShopSfx.Play(ShopSfx.DoorBell, 0.8f);
                yield return customer.WalkTo(customerOutside.position);
                customer.gameObject.SetActive(false);
                if (carrier) carrier.gameObject.SetActive(false);
            }
            if (doorSign) doorSign.allowFlip = true;
            SetStage(Stage.Delivered);
            GuideMessage.Show("오늘 영업 끝!\n가게 밖으로 나가 팻말을 뒤집고\n문을 닫으세요", 5f, true);
        }

        void OnLocked()
        {
            if (CurrentStage != Stage.SignClosed) return;
            StartCoroutine(Closing());
        }

        IEnumerator Closing()
        {
            SetStage(Stage.End);
            var tr = Travel;
            GoalHud.Instance?.Show(false);
            yield return new WaitForSeconds(0.8f);
            if (shopLights != null)
                foreach (var l in shopLights)
                {
                    if (!l) continue;
                    l.enabled = false;
                    ShopSfx.Play(ShopSfx.Click, 0.5f);
                    yield return new WaitForSeconds(0.08f);
                }
            yield return new WaitForSeconds(1.5f);
            ShopSfx.Play(ShopSfx.DoorBell, 0.7f);
            if (tr) yield return tr.FadeTo(0f, 1f, 2f);
            GuideMessage.Show("톰의 이상한 미니어처 가게\n\n오늘도 수고했어요!", 600f, true);
        }

        // ==================================================================
        // 목표창·체크리스트
        // ==================================================================
        void SetStage(Stage s)
        {
            CurrentStage = s;
            if (signGlow) signGlow.attention = s == Stage.Closed || s == Stage.Delivered;
            bool doorOpen = door && door.IsOpen;
            if (lockGlow) lockGlow.attention = s == Stage.SignFlipped || (s == Stage.SignClosed && !doorOpen);
            if (door) door.SetAttention(s == Stage.Unlocked || (s == Stage.SignClosed && doorOpen));
            if (bellGlow) bellGlow.attention = s == Stage.OnCounter;
            if (merlonPiece)
            {
                var hg = merlonPiece.GetComponent<HoverGlow>();
                if (hg) hg.attention = s == Stage.OnBench;
            }
            RefreshHud();
        }

        void RefreshHud()
        {
            string list = CurrentStage >= Stage.Accepted ? Checklist(true) : "";
            if (checklistBoard) checklistBoard.text = "오늘의 의뢰\n중세 마을 미니어처\n\n" + Checklist(false);
            GoalHud.Instance?.Set(Goal(), list);
        }

        string Goal()
        {
            if (Active && CurrentStage == Stage.Inside)
            {
                if (Active.Completed) return "시계탑 앞 포탈에 손을 대\n수리점으로 돌아가세요";
                foreach (var t in Active.tasks) if (t && !t.Done) return $"{t.title} 고치기  ({Active.DoneCount}/{Active.tasks.Length})";
            }
            switch (CurrentStage)
            {
                case Stage.Closed: return "문에 걸린 팻말을 뒤집어\nOPEN으로 바꾸세요";
                case Stage.SignFlipped: return "빗장을 풀어 주세요\n(손잡이 위 빛나는 빗장)";
                case Stage.Unlocked: return "손잡이를 잡아 문을 여세요";
                case Stage.Opened: return waitingEnter ? "가게 안으로 들어가세요" : "손님이 오고 있어요";
                case Stage.Request: return "손님의 이야기를 듣고\n의뢰를 수락하세요";
                case Stage.Accepted: return "미니어처를 잡아\n작업대의 빛나는 자리로 옮기세요";
                case Stage.OnBench: return "주황색 성벽 조각을 손으로\n빈자리에 끼우세요";
                case Stage.HandFixed: return "노란색 다리를 망치로 고쳐 보세요\n(왼손 Y 버튼 = 공구 가방)";
                case Stage.PortalOpen: return "작업대 위 포탈에 손을 대세요";
                case Stage.Returned: return "미니어처를 카운터의\n빛나는 자리로 옮기세요";
                case Stage.OnCounter: return "카운터의 벨을 눌러\n손님을 부르세요";
                case Stage.Delivering: return "손님에게 미니어처를 보여 주세요";
                case Stage.Delivered: return "문 팻말을 다시 뒤집으세요\n(바깥에 CLOSED가 보이게)";
                case Stage.SignClosed: return door && door.IsOpen ? "손잡이를 잡아 문을 닫으세요" : "문을 잠그세요";
                default: return "오늘도 수고했어요!";
            }
        }

        string Checklist(bool rich)
        {
            var w = World;
            if (!w || w.tasks == null) return "";
            var sb = new StringBuilder();
            foreach (var t in w.tasks)
            {
                if (!t) continue;
                string item = (t.Done ? "■ " : "□ ") + t.title;
                if (rich && t.Done) item = $"<color=#8BE08B>{item}</color>";
                sb.Append(item).Append('\n');
            }
            return sb.ToString().TrimEnd();
        }

        public static Bounds MiniBounds(RepairWorld w)
        {
            var rs = w.miniRoot.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(w.miniRoot.position, Vector3.one * 0.3f);
            var b = rs[0].bounds;
            foreach (var r in rs) if (!(r is LineRenderer) && !(r is ParticleSystemRenderer)) b.Encapsulate(r.bounds);
            return b;
        }

        // 예전 소품 호환 (편지·공구·소인화 장치 스크립트가 참조)
        public void OnToolUsed(Vector3 tipPos, Transform hand) { }
        public void OnDeviceActivated(ShrinkDevice d, Transform hand) { }

        // ==================================================================
        // 테스트 키
        // ==================================================================
        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f1Key.wasPressedThisFrame) StartCoroutine(SkipStep());
            // 1205k: F5 는 자동 시연 빨리 감기와 겹쳐서 → 시험용 '세계 수리 모두 완료'는 Shift+F5
            if (kb.f5Key.wasPressedThisFrame && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) && World) World.CompleteAll();
#endif
        }

        /// 테스트용: 지금 단계를 바로 통과
        public IEnumerator SkipStep()
        {
            switch (CurrentStage)
            {
                case Stage.Closed: doorSign?.Flip(); break;
                case Stage.SignFlipped: doorLock?.Unlock(); break;
                case Stage.Unlocked: door?.Open(); break;
                case Stage.Request: Accept(); break;
                case Stage.Accepted:
                    if (parcel) yield return ParcelCarry.MoveTo("Bench");
                    else yield return carrier.MoveTo("Bench");
                    break;
                case Stage.OnBench: merlonSocket.ForcePlace(merlonPiece); break;
                case Stage.HandFixed: OnHammer(MiniBounds(World).center, null); break;
                case Stage.PortalOpen: benchPortal?.Touch(); break;
                case Stage.Inside: World.CompleteAll(); break;
                case Stage.Returned: yield return carrier.MoveTo("Counter"); break;
                case Stage.OnCounter: RingBell(null); break;
                case Stage.Delivered: doorSign?.Flip(); break;
                case Stage.SignClosed:
                    if (door && door.IsOpen) { var c = door.Close(); if (c != null) yield return c; }
                    if (doorLock) doorLock.Lock(); break;
            }
        }
    }
}
