using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Miniature
{
    /// <summary>
    /// 자동 시연 (영상 녹화·발표 백업). F9 = 시작 / 다시 누르면 멈춤.
    /// 기획안 v3 흐름 전체를 스스로 진행: 팻말 → 손님 의뢰 → 작업대로 운반 → 성벽 손 수리 → 망치 실패 → 포탈
    /// → #1 판자 3장·망치·밧줄 → #2 촌장 → #3 조각 3개·망치 → #4 톱니·태엽 → 귀환 → 카운터·벨 → 인도 → CLOSED·잠금
    /// </summary>
    public class AutoDemo : MonoBehaviour
    {
        public ShopFlow flow;
        [Tooltip("Play 하자마자 자동 시연 시작")] public bool playOnStart;
        [Tooltip("걷는 속도 (m/s)")] public float walkSpeed = 3f;
        [Tooltip("전체 대기 시간 배율")] public float pace = 1f;
        [Tooltip("자동 시연 시작할 때 모니터 화면 시점 (녹화용: 3인칭 뒤 추천)")] public SpectatorCamera.Mode cameraMode = SpectatorCamera.Mode.Behind;

        public bool Running { get; private set; }
        Coroutine co;
        Transform carried;
        MiniatureTravel Tr => MiniatureTravel.Instance;
        Camera Cam => Tr && Tr.xrOrigin && Tr.xrOrigin.Camera ? Tr.xrOrigin.Camera : Camera.main;
        ShopFlow.Stage S => flow.CurrentStage;

        IEnumerator Start()
        {
            if (!flow) flow = ShopFlow.Instance;
            if (!playOnStart) yield break;
            yield return new WaitForSeconds(0.5f);
            Begin();
        }

        void Update()
        {
            Hammer.AllowClickStrike = Running;   // 1208d: 망치 트리거 타격은 자동 시연 중에만
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.f9Key.wasPressedThisFrame)
            {
                bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                if (Running) Stop(); else if (shift) BeginVillage(); else Begin();   // 1205k: Shift+F9 = 마을 수리부터
            }
            // 1205: F8·F10 은 태신 시험 키(석상 자동 끼우기·비행선 완료)와 겹쳐서 F5·F6 으로
            if (kb != null && kb.f6Key.wasPressedThisFrame) TogglePause();   // 일시정지 / 다시 진행
            if (kb != null && kb.f5Key.wasPressedThisFrame) CycleSpeed();    // 빨리 감기 1x → 2x → 4x → 1x
#endif
        }

        public void Begin()
        {
            if (Running || !flow || !Tr) return;
            Running = true;
            Mode = "처음부터 / 이어서";
            demoStart = Time.time; DemoSeconds = 0f;
            var sc = FindFirstObjectByType<SpectatorCamera>();
            if (sc) sc.SetMode(cameraMode);
            PuppetOn();
            TakeHead();   // 1205g: 시연 동안 머리(시선)는 시연이 잡음 → 마우스가 움직여도 천장/바닥으로 안 꺾임
            co = StartCoroutine(Run());
        }

        /// 지금 시연 방식 (시연 안내판 표시용)
        public string Mode { get; private set; } = "";
        /// 시연 경과 시간 (게임 시간)
        public float Elapsed => Running ? Time.time - demoStart : DemoSeconds;

        /// 1205k: Shift+F9 — 스토리를 건너뛰고 바로 마을 안에서 수리 시연 (석상 → 집 벽 못 → 귀환). 분석·확인용
        public void BeginVillage()
        {
            if (Running || !flow || !Tr || Tr.Busy) return;
            Running = true;
            Mode = "마을 수리부터 (분석용)";
            demoStart = Time.time; DemoSeconds = 0f;
            PuppetOn();
            TakeHead();
            co = StartCoroutine(RunVillage());
        }

        IEnumerator RunVillage()
        {
            ToolBag.Unlocked = true;
            // 1205k: 거인 수리(다리·집 벽)는 원래 작업대에서 하는 일 → 들어가기 전에 끝내 둠
            //        (안에 들어가서 끼우면 실제 크기 돌덩이가 플레이어를 뚫고 날아옴)
            var sbr = FindAnyObjectByType<Missions.StoneBridgeRepair>();
            if (sbr && !sbr.Done && sbr.pieces != null)
                for (int pass = 0; pass < 2 && !sbr.Done; pass++)
                    foreach (var p in sbr.pieces) if (p && !p.Placed && !(pass == 0 && p.needsOthersFirst)) { sbr.Place(p, false); yield return Wait(0.3f); }
            var hw = FindAnyObjectByType<Missions.HouseWallRepair>();
            if (hw && hw.piece && !hw.WallPlaced) { hw.Place(false); yield return Wait(0.6f); }
            if (flow.tutorial) flow.tutorial.ArmVillageReturn();   // 1208g: 다 고치면 "수리 완료! 10초 뒤에 나갑니다" → 자동 귀환 (S2 와 같게)
            if (!Tr.InMiniature) flow.DemoEnterWorld();
            yield return Until(() => Tr.InMiniature && !Tr.Busy, 20f);
            if (Tr.InMiniature)
            {
                yield return VillageRepair();
                yield return ExitVillage();
            }
            DemoSeconds = Time.time - demoStart;
            Debug.Log("[AutoDemo] 마을 수리 시연 끝: " + DemoSeconds.ToString("F0") + "초");
            FinalRelease(); UnequipTools(); PuppetOff();
            Running = false; co = null;
        }

        /// 1205: F10 일시정지 — 시간만 멈춤(화면·머리·손은 그대로 움직여 장면을 둘러보고 캡처 가능), 다시 누르면 이어서
        public bool Paused { get; private set; }
        float scaleBeforePause = 1f;
        public void TogglePause()
        {
            Paused = !Paused;
            if (Paused)
            {
                scaleBeforePause = Time.timeScale > 0f ? Time.timeScale : 1f;
                Time.timeScale = 0f;
                AudioListener.pause = true;
                Debug.Log("[AutoDemo] 일시정지 (F6 = 다시 진행, F11 = 장면 저장)");
            }
            else
            {
                Time.timeScale = scaleBeforePause;
                AudioListener.pause = false;
                Debug.Log("[AutoDemo] 다시 진행");
            }
        }

        void OnDisable() { if (Paused) TogglePause(); }

        /// 1205g: Play 중에 스크립트가 다시 불러와지면(도메인 리로드) 시연 코루틴이 사라지고
        ///        머리 추적이 꺼진 채 천장/바닥만 보게 됨 → 머리·손 추적을 되살리고 시연을 멈춤
        void OnEnable()
        {
            if (!Running || co != null) return;
            Running = false;
            Time.timeScale = 1f;
            foreach (var b in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
                if (b && !b.enabled && b.GetType().Name == "TrackedPoseDriver") b.enabled = true;
            foreach (var h in FindObjectsByType<ControllerHand>(FindObjectsSortMode.None)) h.SetGripOverride(false);
            aimOwned = false; puppet = false;
            SimEye(v => new Vector3(0f, v.y, 0f));
            Debug.LogWarning("[AutoDemo] Play 중에 스크립트가 다시 불러와져 자동 시연이 끊겼어요 → 시선·손을 되돌렸어요. Play 를 다시 시작한 뒤 F9");
        }

        /// 1205: F8 빨리 감기 (시연 전체 시간 배속). 일시정지 중이면 풀린 뒤 이 배속으로 이어짐
        public static readonly float[] Speeds = { 1f, 2f, 4f };
        public float Speed { get; private set; } = 1f;
        public void CycleSpeed()
        {
            int i = System.Array.IndexOf(Speeds, Speed);
            Speed = Speeds[(i + 1) % Speeds.Length];
            if (Paused) scaleBeforePause = Speed; else Time.timeScale = Speed;
            GuideMessage.Show(Speed > 1f ? "빨리 감기 " + Speed + "배" : "보통 속도", 1.2f);
            Debug.Log("[AutoDemo] 속도 " + Speed + "x");
        }

        public void Stop()
        {
            FinalRelease();
            PuppetOff();
            if (Paused) TogglePause();
            if (Speed != 1f) { Speed = 1f; Time.timeScale = 1f; }
            if (co != null) StopCoroutine(co);
            co = null;
            Running = false;
            Hold(null);
            GuideMessage.Show("자동 시연 중지", 2f);
        }

        IEnumerator Wait(float s) { yield return new WaitForSeconds(s * pace); }
        IEnumerator Until(System.Func<bool> c, float timeout = 60f) { float t = 0f; while (!c() && t < timeout) { t += Time.deltaTime; yield return null; } }

        /// 자동 시연이 옮기는 동안엔 소켓이 낚아채지 못하게 잡기 기능을 잠시 끔
        static void Lockout(Transform t, bool off)
        {
            if (!t || t.GetComponent<DioramaCarry>()) return;
            var g = t.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (g) g.enabled = !off;
        }

        IEnumerator Place(Transform part, RepairSocket socket, float time = 0.6f)
        {
            yield return Fly(part, socket.transform.position, socket.transform.rotation, time);
            Lockout(part, false);
            socket.ForcePlace(part.GetComponent<RepairPart>());
        }

        void Hold(Transform t)
        {
            Lockout(t, true);
            carried = t;
            TomAvatar.Instance?.SetHandOverride(true, t);
            if (!t) { HandRest(true); HandRest(false); SetFist(true, false); SetFist(false, false); }
        }

        void LateUpdate()
        {
            if (carried && Cam)
            {
                carried.position = InFront(carried.GetComponent<DioramaCarry>() ? 0.75f : 0.45f, carried.GetComponent<DioramaCarry>() ? -0.55f : -0.25f);
                var f = Cam.transform.forward; f.y = 0f;
                if (carried.GetComponent<DioramaCarry>() && f.sqrMagnitude > 1e-4f) carried.rotation = Quaternion.LookRotation(f) * Quaternion.Euler(0f, 90f, 0f);
            }
            UpdateHands();
            RelaxHead();
            // 1205g: 시연 중 시뮬레이터 머리가 천장/바닥 끝까지 꺾이지 않게 (위 30° · 아래 60°)
            if (Running && !aimOwned) SimEye(v => new Vector3(Mathf.Clamp(v.x > 180f ? v.x - 360f : v.x, -30f, 60f), v.y, v.z));
        }

        Behaviour simComp; System.Reflection.FieldInfo simEyeField; bool simLooked;
        /// XR Device Simulator 의 머리 방향(m_CenterEyeEuler, x = 위아래 · 음수 = 위) 읽고 고치기
        void SimEye(System.Func<Vector3, Vector3> f)
        {
            if (!simLooked || (!simComp && simEyeField != null))
            {
                simLooked = true;
                foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                    if (mb && mb.GetType().Name == "XRDeviceSimulator") { simComp = mb; simEyeField = mb.GetType().GetField("m_CenterEyeEuler", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); break; }
            }
            if (!simComp || simEyeField == null || simEyeField.FieldType != typeof(Vector3)) return;
            var v = (Vector3)simEyeField.GetValue(simComp);
            var n = f(v);
            if (n != v) simEyeField.SetValue(simComp, n);
        }

        // ==================================================================
        // 1205e: 시연 손 — 자동 시연 동안 컨트롤러(손 모델)를 직접 움직여 실제로 하는 것처럼
        //  · 쉬는 자세: 눈앞 아래 양쪽 · 집기: 대상까지 손을 뻗고 주먹 · 옮기기: 부품을 따라감 · 들기: 상자 양옆
        // ==================================================================
        [Header("1205e: 시연 손")]
        [Tooltip("자동 시연 동안 손(컨트롤러)도 직접 움직임")] public bool puppetHands = true;
        [Tooltip("손이 따라가는 빠르기")] public float handSpeed = 9f;
        [Tooltip("손 모델 회전 보정 (오른손 기준, 왼손은 좌우 반전)")] public Vector3 handRotFix = Vector3.zero;
        class HandGoal { public Transform follow; public Vector3 offset; public Vector3 pos; public bool active; }
        readonly HandGoal[] goals = { new HandGoal(), new HandGoal() };   // 0 = 왼손, 1 = 오른손
        readonly Transform[] ctrls = new Transform[2];
        readonly ControllerHand[] models = new ControllerHand[2];
        readonly List<Behaviour> handDrivers = new List<Behaviour>();
        bool puppet;

        void PuppetOn()
        {
            if (!puppetHands || puppet) return;
            foreach (var h in FindObjectsByType<ControllerHand>(FindObjectsSortMode.None))
            {
                int i = h.isLeft ? 0 : 1;
                models[i] = h;
                Transform c = h.transform;
                for (var p = h.transform; p; p = p.parent) if (p.name.Contains("Controller")) { c = p; break; }
                ctrls[i] = c;
                foreach (var b in c.GetComponents<Behaviour>())
                    if (b && b.enabled && (b.GetType().Name == "TrackedPoseDriver" || b.GetType().Name.Contains("ActionBasedController"))) { b.enabled = false; handDrivers.Add(b); }
            }
            puppet = ctrls[0] || ctrls[1];
            HandRest(true); HandRest(false);
        }

        void PuppetOff()
        {
            foreach (var b in handDrivers) if (b) b.enabled = true;
            handDrivers.Clear();
            for (int i = 0; i < 2; i++) if (models[i]) models[i].SetGripOverride(false);
            puppet = false;
        }

        void HandTo(bool right, Transform follow, Vector3 offset) { var g = goals[right ? 1 : 0]; g.follow = follow; g.offset = offset; g.active = true; }
        void HandToPoint(bool right, Vector3 p) { var g = goals[right ? 1 : 0]; g.follow = null; g.pos = p; g.active = true; }
        void HandRest(bool right) { goals[right ? 1 : 0].active = false; }
        void SetFist(bool right, bool on) { var m = models[right ? 1 : 0]; if (m) m.SetGripOverride(on || HandHasTool(right ? 1 : 0)); }

        /// 1205f: 이 손이 공구 가방 공구를 쥐고 있으면 손을 펴지 않음 (드라이버가 손 옆에 떠 보이던 문제)
        bool HandHasTool(int i)
        {
            var bag = ToolBag.Instance; var c = ctrls[i];
            if (!bag || !c) return false;
            foreach (var g in bag.AllTools())
                if (g && g.isSelected)
                    foreach (var it in g.interactorsSelecting)
                        if (it != null && it.transform && it.transform.IsChildOf(c)) return true;
            return false;
        }

        void UpdateHands()
        {
            if (!puppet || !Cam) return;
            var cam = Cam.transform;
            var fwd = cam.forward; var flat = fwd; flat.y = 0f; if (flat.sqrMagnitude < 1e-4f) flat = cam.up; flat.Normalize();
            var rightV = Vector3.Cross(Vector3.up, flat);
            float dt = Time.deltaTime; if (dt <= 0f) return;
            for (int i = 0; i < 2; i++)
            {
                var c = ctrls[i]; if (!c) continue;
                float side = i == 1 ? 1f : -1f;
                Vector3 shoulder = cam.position + rightV * (0.17f * side) + Vector3.down * 0.22f;
                Vector3 p;
                if (carried)
                {
                    var b = BoundsOf(carried);
                    p = b.center + rightV * side * (Mathf.Abs(Vector3.Dot(b.extents, rightV)) + 0.03f);
                    if (models[i]) models[i].SetGripOverride(true);
                }
                else if (goals[i].active)
                {
                    var g = goals[i];
                    p = g.follow ? g.follow.position + g.offset : g.pos;
                    // 팔 길이(0.75m)보다 멀면 그쪽으로 뻗기만
                    var d = p - shoulder; if (d.magnitude > 0.75f) p = shoulder + d.normalized * 0.75f;
                }
                else p = cam.TransformPoint(new Vector3(0.15f * side, -0.15f, 0.32f));   // 쉬는 자세 = 평소 시뮬레이터 손 위치
                // 1205f: 손 방향은 항상 평소처럼 머리 방향 기준 (손바닥이 얼굴 쪽으로 뒤집히지 않게) + 대상 쪽으로 살짝만 꺾음
                Quaternion rot = cam.rotation;
                if (carried || goals[i].active)
                {
                    var dir = p - (cam.position + rightV * (0.1f * side) + Vector3.down * 0.1f);
                    if (dir.sqrMagnitude > 1e-4f) rot = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(dir.normalized, cam.up), 0.35f);
                }
                rot *= Quaternion.Euler(handRotFix.x, handRotFix.y * side, handRotFix.z * side + twist[i]);
                if (models[i] && HandHasTool(i)) models[i].SetGripOverride(true);
                float k = 1f - Mathf.Exp(-handSpeed * dt);
                c.position = Vector3.Lerp(c.position, p, k);
                c.rotation = Quaternion.Slerp(c.rotation, rot, k);
            }
        }

        static Bounds BoundsOf(Transform t)
        {
            bool any = false; var b = new Bounds(t.position, Vector3.one * 0.1f);
            foreach (var r in t.GetComponentsInChildren<Renderer>()) { if (!r.enabled || r is ParticleSystemRenderer) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            return b;
        }

        /// 부품에 손을 뻗어 한 번 쥐어 봄 (집는 동작)
        IEnumerator ReachTouch(Transform t, bool right)
        {
            if (!t) yield break;
            yield return AimAt(t.position, 0.35f);
            HandTo(right, t, Vector3.up * 0.03f);
            yield return Wait(0.55f);
            SetFist(right, true);
            yield return Wait(0.35f);
            SetFist(right, false);
            HandRest(right);
        }

        /// 손으로 부품을 쥐고 → 끼울 자리를 보며 → 부품이 자리로 가는 동안 손이 함께 따라가 끼우고 → 손을 뗌
        IEnumerator GrabPlace(Transform piece, Vector3? target, System.Action place, float glide, bool right = true, bool twoHands = false)
        {
            if (!piece) { place(); yield return Wait(glide); yield break; }
            TomAvatar.Instance?.SetHandOverride(true, piece);
            bool far = Cam && Vector3.Distance(piece.position, Cam.transform.position) > 1.3f && target.HasValue;
            yield return AimAt(far ? target.Value : piece.position, 0.35f);
            if (far) HandToPoint(right, target.Value);       // 멀리 있는 부품: 자리 쪽으로 손을 뻗고 부품이 날아와 끼워짐
            else
            {
                HandTo(right, piece, Vector3.up * 0.03f);
                if (twoHands) HandTo(!right, piece, -Vector3.up * 0.02f);
            }
            yield return Wait(0.5f);
            SetFist(right, true); if (twoHands) SetFist(!right, true);
            yield return Wait(0.2f);
            if (target.HasValue && !far) StartCoroutine(AimAt(target.Value, Mathf.Max(0.25f, glide * 0.8f)));
            place();
            if (far) { HandTo(right, piece, Vector3.zero); }
            yield return Wait(glide + 0.15f);
            SetFist(right, false); if (twoHands) SetFist(!right, false);
            yield return Wait(0.15f);
            HandRest(right); if (twoHands) HandRest(!right);
            TomAvatar.Instance?.SetHandOverride(true, null);
        }

        /// 1205f: 장착된 부품의 볼트를 공구로 조임 — 공구 가방에서 공구를 꺼내 → 공구 끝을 볼트에 대고 → 손목을 비틀며 조임
        IEnumerator FastenWith(Transform piece)
        {
            var f = RepairFasten.PointFor(piece);
            if (!f) yield break;
            if (f.action && RepairActions.Enabled) { yield return ActionDemo(f.action); yield break; }   // 1208d: 단계형 수리
            if (!ToolBag.Holding(f.keys)) { UnequipTools(); yield return EquipTool(f.keys); }
            if (!f) yield break;
            yield return Approach(f.Position, 0.55f);
            yield return AimAt(f.Position, 0.4f);
            var tool = ToolBag.Instance ? ToolBag.Instance.FindTool(f.keys) : null;
            float t0 = Time.time;
            float clickAt = -1f;
            while (f && !f.Finished && Time.time - t0 < 6f)
            {
                var c = ctrls[1];
                if (c && tool && tool.isSelected)
                {
                    var b = BoundsOf(tool.transform);
                    var dir = b.center - c.position; if (dir.sqrMagnitude < 1e-6f) dir = Cam.transform.forward;
                    var tip = b.center + dir.normalized * b.extents.magnitude * 0.8f;
                    HandToPoint(true, f.Position - (tip - c.position) * 0.95f);
                }
                else HandToPoint(true, f.Position);
                twist[1] = f.Engaged && !f.clickToFinish ? Mathf.Sin((Time.time - t0) * 9f) * 40f : 0f;   // 조이는 손목 비틀기
                if (f.clickToFinish && f.Engaged)
                {
                    // 1208: 핀셋 끝이 닿으면 잠깐 뒤 트리거(클릭)로 고정
                    if (clickAt < 0f) clickAt = Time.time + 0.35f;
                    else if (Time.time >= clickAt) { f.Finish(); break; }
                }
                lastAim = Time.time;
                yield return null;
            }
            twist[1] = 0f;
            if (f && !f.Finished) f.Finish();   // 공구가 끝까지 안 닿았으면 마무리만
            HandRest(true);
        }
        readonly float[] twist = new float[2];

        /// 1208d: 단계형 수리 시연 — 실제 손 동작으로 진행시키고, 안 되면 AutoComplete 로 마무리
        public int LastRealActions { get; private set; }   // 검증용: 손 동작만으로 넘어간 단계 수
        IEnumerator ActionDemo(RepairAction a)
        {
            for (int guard = 0; a && !a.Done && guard < 4; guard++)
            {
                if (!ToolBag.Holding(a.Keys)) { UnequipTools(); yield return EquipTool(a.Keys); }
                if (!a || a.Done) break;
                yield return Approach(a.Point, 0.55f);
                yield return AimAt(a.Point, 0.4f);
                var tool = ToolBag.Instance ? ToolBag.Instance.FindTool(a.Keys) : null;
                System.Func<Vector3, Vector3> handFor = target =>
                {
                    var c = ctrls[1];
                    if (!c || !tool || !tool.isSelected) return target;
                    var b = BoundsOf(tool.transform);
                    var dir = b.center - c.position; if (dir.sqrMagnitude < 1e-6f) return target;
                    var tip = b.center + dir.normalized * b.extents.magnitude * 0.8f;
                    return target - (tip - c.position) * 0.95f;
                };
                SetFist(true, true);
                if (a is LeverRepair lr && !lr.IsStraight)
                {
                    // ① 펜치 끝을 레버 끝에 대고 → 트리거 → 펴지는 쪽으로 당김 → 초록 칸에서 놓음
                    var hp = handFor(a.Point);
                    HandToPoint(true, hp); yield return Wait(0.6f);
                    lastAim = Time.time;
                    a.DemoTrigger = true; yield return Wait(0.25f);
                    var start = ctrls[1] ? ctrls[1].position : hp;
                    var pull = (lr.bend.TipAt(0f) - lr.bend.TipAt(lr.bend.Angle));
                    float t0 = Time.time;
                    while (a && !lr.ReadyToRelease && Time.time - t0 < 3f)
                    {
                        float k = Mathf.Clamp01((Time.time - t0) / 1.6f);
                        HandToPoint(true, start + pull * (1.25f * k));   // 손은 목표로 서서히 따라오므로 조금 더 겨눔
                        lastAim = Time.time;
                        yield return null;
                    }
                    bool ok = a && lr.ReadyToRelease;
                    a.DemoTrigger = false; yield return null;
                    if (ok && lr.IsStraight) LastRealActions++;
                    yield return Wait(0.5f);
                }
                else if (a is LeverRepair lh && lh.IsStraight && lh.HammerTarget != null)
                {
                    // ② 망치로 레버 머리를 내리침
                    var t = lh.HammerTarget;
                    var g = ToolBag.Instance ? ToolBag.Instance.FindTool("망치", "Hammer") : null;
                    var hm = g ? g.GetComponent<Hammer>() : null;
                    System.Func<Vector3, Vector3> hFor = target =>
                    {
                        var c = ctrls[1];
                        if (!c || !hm || !g.isSelected) return target;
                        return target - (hm.FaceNear(t.pos()) - c.position);
                    };
                    int before = lh.Hits;
                    for (int tries = 0; !a.Done && tries < 8; tries++)
                    {
                        var tp = t.pos(); var dn = t.inDir();
                        HandToPoint(true, hFor(tp - dn * 0.24f)); yield return Wait(0.45f);
                        lastAim = Time.time;
                        HandToPoint(true, hFor(tp + dn * 0.14f)); yield return Wait(0.3f);
                    }
                    if (lh.Hits > before) LastRealActions++;
                }
                else break;
            }
            if (a && !a.Done) { Debug.Log("[AutoDemo] 단계형 수리 — 손 동작으로 다 못 해서 자동 완료: " + a.name); yield return a.AutoComplete(); }
            HandRest(true);
        }

        /// 망치 든 오른손으로 못을 내리침 (위로 들었다가 → 탁, n번)
        /// 1208d: 새 망치 판정으로 못 하나를 박음 — 뒤로 당겼다가(0.22m) 못을 향해 빠르게 휘두름
        public int LastRealHits { get; private set; }   // 검증용: 실제 휘둘러 맞힌 횟수
        IEnumerator HammerNail(NailStrike ns, int i)
        {
            var g = ToolBag.Instance ? ToolBag.Instance.FindTool("망치", "Hammer") : null;
            var hm = g ? g.GetComponent<Hammer>() : null;
            SetFist(true, true);
            System.Func<Vector3, Vector3> handFor = target =>
            {
                var c = ctrls[1];
                if (!c || !hm || !g.isSelected) return target - ns.InDir * 0.08f;
                var f = hm.FaceNear(ns.HeadPos(i));
                return target - (f - c.position);
            };
            int tries = 0;
            while (!ns.IsDone(i) && tries < 9)
            {
                var tp = ns.HeadPos(i);
                HandToPoint(true, handFor(tp - ns.InDir * 0.24f + Vector3.up * 0.02f)); yield return Wait(0.45f);
                lastAim = Time.time;
                int before = ns.Hits(i);
                HandToPoint(true, handFor(tp + ns.InDir * 0.14f)); yield return Wait(0.3f);   // 못을 지나치게 겨눠야 손이 못까지 확실히 옴(손은 목표로 서서히 다가감)
                if (ns.Hits(i) > before || ns.IsDone(i)) LastRealHits++;
                tries++;
            }
            HandToPoint(true, handFor(ns.HeadPos(i) - ns.InDir * 0.25f)); yield return Wait(0.3f);
            // 손이 안 닿는 못(아래쪽)은 시연용 클릭 타격으로
            for (int k = 0; k < 6 && !ns.IsDone(i) && hm; k++) { hm.StrikeAt(ns.HeadPos(i)); yield return Wait(0.35f); }
            if (!ns.IsDone(i)) { Debug.Log("[AutoDemo] 못 " + (i + 1) + " — 휘둘러 박지 못해 바로 완료 처리"); ns.Finish(i); }
            HandRest(true);
        }

        IEnumerator HammerAt(Vector3 nail, int hits)
        {
            var cam = Cam.transform;
            var back = (cam.position - nail); back.y = 0f; back = back.sqrMagnitude > 1e-4f ? back.normalized : -cam.forward;
            // 1205h: 손이 아니라 망치 머리가 못에 닿게 — 손에서 망치 머리까지 거리만큼 손을 비켜 둠
            var ham = ToolBag.Instance ? ToolBag.Instance.FindTool("망치", "Hammer") : null;
            System.Func<Vector3, Vector3> handFor = target =>
            {
                var c = ctrls[1];
                if (!c || !ham || !ham.isSelected) return target + back * 0.08f;
                var b = BoundsOf(ham.transform);
                var dir = b.center - c.position; if (dir.sqrMagnitude < 1e-6f) return target;
                var head = b.center + dir.normalized * b.extents.magnitude * 0.75f;   // 자루 반대쪽 끝 = 머리
                return target - (head - c.position);
            };
            SetFist(true, true);
            // 1205i: 망치 머리가 앞을 보므로 뒤로 당겼다가 → 앞으로 휘둘러 못을 침
            HandToPoint(true, handFor(nail + back * 0.22f + Vector3.up * 0.06f));
            yield return Wait(0.45f);
            for (int h = 0; h < hits; h++)
            {
                lastAim = Time.time;
                HandToPoint(true, handFor(nail + back * 0.02f)); yield return Wait(0.13f);
                ShopSfx.PlayAt(ShopSfx.Hammer, nail, 0.8f);
                HandToPoint(true, handFor(nail + back * 0.22f + Vector3.up * 0.06f)); yield return Wait(0.3f);
            }
            HandRest(true);
        }

        // ==================================================================
        IEnumerator Run()
        {
            // 1205: 스토리 모드는 중간에 F9 를 눌러도 지금 단계부터 이어서 진행 (처음 상태를 기다리지 않음)
            if (flow.StoryMode) { yield return Until(() => !Tr.Busy, 10f); yield return Wait(0.5f); }
            else { yield return Until(() => S == ShopFlow.Stage.Closed && !Tr.Busy, 20f); yield return Wait(1.5f); }

            // 1204 스토리 v2: 가게 밖 오프닝 → S1 성당 · S2 비행선 · S3 중세마을 → 엔딩
            if (flow.StoryMode)
            {
                yield return StoryDemo();
                FinalRelease(); UnequipTools(); PuppetOff();
                DemoSeconds = Time.time - demoStart;
                Debug.Log("[AutoDemo] 스토리 v2 자동 시연 끝: " + DemoSeconds.ToString("F0") + "초 · 마지막 단계 " + flow.story.Phase);
                Running = false; co = null;
                if (Speed != 1f) { Speed = 1f; if (!Paused) Time.timeScale = 1f; }   // 끝나면 보통 속도로
                yield break;
            }
            // ---------- 서론 ----------
            var sign = flow.doorSign.transform;
            if (flow.planStart && flow.tutorial) yield return PlanIntro(); // 1204: 기획안 S1~S5 (손님 2명·등대·비행선·진열)
            else
            {
            yield return WalkTo(new Vector3(5.95f, 0f, -1.9f), 270f);  // 1130: 가게 밖 문 앞에서 시작
            yield return Touch(sign, () => flow.doorSign.Flip());
            yield return Until(() => S == ShopFlow.Stage.SignFlipped, 5f);
            yield return Wait(0.6f);
            if (flow.doorLock) yield return Touch(flow.doorLock.transform, () => flow.doorLock.Unlock());
            yield return Wait(0.5f);
            if (flow.door)
            {
                var knob = flow.door.transform.Find("Hinge/Door_Knob");
                yield return Touch(knob ? knob : flow.door.transform, () => flow.door.Open());
                yield return Until(() => S == ShopFlow.Stage.Opened, 5f);
            }
            yield return Wait(0.6f);
            yield return WalkTo(new Vector3(4.35f, 0f, -1.9f), 270f);  // 문 지나 가게 안으로
            yield return WalkTo(new Vector3(1.3f, 0f, 0.9f), null);   // 계산대 끝을 돌아서
            yield return WalkTo(new Vector3(-0.3f, 0f, 0.9f), null);
            yield return WalkTo(new Vector3(-0.5f, 0f, -1.2f), 90f);
            }
            yield return Until(() => S == ShopFlow.Stage.Request);
            yield return Wait(5f);
            yield return Touch(flow.acceptButton.transform, () => flow.acceptButton.Press(null));
            yield return Wait(2.5f);

            // 미니어처를 작업대로
            var box = flow.parcel ? flow.parcel.GetComponent<DioramaCarry>() : flow.carrier; // 1130: 소포 상자
            Hold(box.transform);
            yield return WalkTo(new Vector3(-0.65f, 0f, 1.05f), 270f);
            Hold(null);
            yield return box.MoveTo("Bench");
            yield return Until(() => S == ShopFlow.Stage.OnBench, 10f); // 상자 풀리는 연출
            yield return Wait(1.5f);

            // 주황 성벽 조각 → 손으로 끼움
            var piece = flow.merlonPiece.transform;
            Hold(piece);
            yield return Wait(1.2f);
            Hold(null);
            yield return Place(piece, flow.merlonSocket, 0.8f);
            yield return Wait(4f);

            // 노랑 다리 → 망치 실패
            var ham = OpenHammer();
            yield return Wait(1f);
            var bridgeP = flow.bridgeMarker.transform.position;
            yield return Swing(ham, bridgeP, 2);
            ToolBag.Instance?.Close();
            yield return Until(() => flow.benchPortal && flow.benchPortal.gameObject.activeSelf && flow.benchPortal.transform.localScale.x > 0.6f, 10f);
            yield return Wait(1.5f);
            yield return Touch(flow.benchPortal.transform, () => flow.benchPortal.Touch());

            // ---------- 본론 ----------
            yield return Until(() => Tr.InMiniature && !Tr.Busy, 20f);
            yield return Wait(4f);
            var w = flow.World;
            var bm = w.missions.GetComponentInChildren<Missions.BridgeMission>();
            if (bm) yield return Bridge(bm);
            yield return Until(() => w.tasks[0].Done, 20f);
            yield return Wait(3f);

            // #2 촌장
            yield return WalkTo(Big(w, new Vector3(-5.6f, 0f, 0.3f)), 270f);
            yield return Wait(8f);
            yield return WalkTo(Big(w, new Vector3(-13.8f, 0f, -0.9f)), 260f);

            // #3 조각상
            var sm = w.missions.GetComponentInChildren<Missions.StatueMission>();
            if (sm) yield return Statue(sm);
            yield return Until(() => w.tasks[1].Done, 20f);

            // #4 시계탑 (촌장이 톱니를 줌)
            var story = w.missions.GetComponent<Missions.VillageStory>();
            yield return Until(() => story && story.gear && story.gear.activeSelf, 30f);
            yield return Wait(2f);
            var cm = w.missions.GetComponentInChildren<Missions.ClockTowerMission>();
            var gear = story.gear.transform;
            Hold(gear);
            yield return WalkTo(Big(w, new Vector3(-18.5f, 0f, -9.4f)), 180f);
            Hold(null);
            yield return Place(gear, cm.gearSocket, 0.7f);
            yield return Wait(2.5f);
            yield return WalkTo(Big(w, new Vector3(-17.3f, 0f, -8.4f)), 180f);
            TomAvatar.Instance?.SetHandOverride(true, cm.crank.pivot);
            while (!cm.crank.Done) { cm.crank.AddRotation(240f * Time.deltaTime); yield return null; }
            TomAvatar.Instance?.SetHandOverride(true, null);
            yield return Wait(4f);
            yield return WalkTo(Big(w, new Vector3(-17.6f, 0f, -6.4f)), 200f);

            // 포탈로 귀환
            yield return Until(() => story.portal && story.portal.activeSelf, 30f);
            yield return Wait(2.5f);
            var portal = story.portal.GetComponent<PortalGate>();
            yield return WalkTo(Big(w, new Vector3(-18.6f, 0f, -6.9f)), 180f);
            yield return Touch(portal.transform, () => portal.Touch());
            yield return Until(() => !Tr.InMiniature && !Tr.Busy, 20f);
            yield return Wait(4f);

            // ---------- 결론 ----------
            Hold(flow.carrier.transform);
            yield return WalkTo(new Vector3(-0.5f, 0f, -1.4f), 90f);
            Hold(null);
            yield return flow.carrier.MoveTo("Counter");
            yield return Wait(2f);
            yield return Touch(flow.bell.transform, () => flow.RingBell(null));
            yield return Until(() => S == ShopFlow.Stage.Delivered, 90f);
            yield return Wait(2f);
            yield return WalkTo(new Vector3(-0.3f, 0f, 0.9f), null);   // 계산대 끝을 돌아서
            yield return WalkTo(new Vector3(1.3f, 0f, 0.9f), null);
            yield return WalkTo(new Vector3(4.35f, 0f, -1.9f), 90f);   // 문 안쪽
            yield return WalkTo(new Vector3(5.95f, 0f, -1.9f), 90f);   // 가게 밖으로 나가서
            yield return WalkTo(new Vector3(5.95f, 0f, -1.9f), 270f);  // 문을 봄
            yield return Touch(sign, () => flow.doorSign.Flip());
            yield return Until(() => S == ShopFlow.Stage.SignClosed, 5f);
            yield return Wait(1f);
            if (flow.door && flow.door.IsOpen)
            {
                var knob = flow.door.transform.Find("Hinge/Door_Knob");
                yield return Touch(knob ? knob : flow.door.transform, () => flow.door.Close());
                yield return Until(() => !flow.door.IsOpen && !flow.door.Busy, 5f);
            }
            if (flow.doorLock) yield return Touch(flow.doorLock.transform, () => flow.doorLock.Lock());
            yield return Until(() => S == ShopFlow.Stage.End, 5f);
            DemoSeconds = Time.time - demoStart;
            Debug.Log("[AutoDemo] 자동 시연 끝: " + DemoSeconds.ToString("F0") + "초 · 마지막 단계 " + S);
            Running = false;
            co = null;
        }

        // ---------- #1 다리 ----------
        // ==================================================================
        // 1204: 기획안 S1~S5 자동 진행 (PlanTutorial)
        // ==================================================================
        public float DemoSeconds { get; private set; }
        float demoStart;

        /// 메시지 창의 [다음]을 눌러 가며 조건이 될 때까지 기다림
        IEnumerator StoryDemo()
        {
            var st = flow.story; var tut = flow.tutorial; var op = flow.opening;
            var counterBack = new Vector3(-0.5f, 0f, -1.2f);
            var door = flow.door;
            var knob = door ? door.transform.Find("Hinge/Door_Knob_Out") : null;
            var knobIn = door ? door.transform.Find("Hinge/Door_Knob") : null;
            if (!knob && door) knob = door.transform.Find("Hinge/Door_Knob");
            Debug.Log("[AutoDemo] 시작 지점: 단계 " + st.Phase + " / " + (tut ? tut.Step : "-"));
            // ---- 오프닝: 문고리(잠김) → 팻말 → 문 열기 → 입장 (1205: 이미 지난 단계는 건너뜀)
            if (PhaseRank(st.Phase) <= PhaseRank("문고리"))
            {
                yield return Until(() => st.Phase == "문고리", 15f);
                yield return Wait(1.5f);
                if (door) yield return Touch(knob ? knob : door.transform, () => door.Toggle());
            }
            if (PhaseRank(st.Phase) <= PhaseRank("팻말"))
            {
                yield return Until(() => st.Phase == "팻말", 10f);
                yield return Wait(1.5f);
                yield return Touch(flow.doorSign.transform, () => flow.doorSign.Flip());
            }
            if (PhaseRank(st.Phase) <= PhaseRank("문 열기"))
            {
                yield return Until(() => st.Phase == "문 열기", 10f);
                yield return Wait(1f);
                if (door && !door.IsOpen) yield return Touch(knob ? knob : door.transform, () => door.Toggle());
                yield return Until(() => door == null || door.IsOpen, 5f);
                yield return Wait(0.5f);
            }
            if (PlayerOutside())
            {
                if (door && !door.IsOpen) { yield return Touch(knob ? knob : door.transform, () => door.Open()); yield return Until(() => door.IsOpen, 5f); }
                yield return WalkTo(new Vector3(4.35f, 0f, -1.9f), 270f);
                yield return WalkTo(new Vector3(1.3f, 0f, 0.9f), null);
                yield return WalkTo(new Vector3(-0.3f, 0f, 0.9f), null);
            }
            // ---- 오픈 준비: 불 → 라디오 → 공구 가방
            if (op && op.isActiveAndEnabled)
            {
                if (PhaseRank(st.Phase) <= PhaseRank("오픈 준비")) yield return Until(() => op.Running || op.Done, 10f);
                if (op.Running && !op.Done)
                {
                    if (op.StepIndex < 1)
                    {
                        yield return WalkTo(new Vector3(-0.3f, 0f, -2.3f), 180f);
                        if (op.lightSwitch) yield return Touch(op.lightSwitch.transform, op.lightSwitch.Press);
                        yield return Until(() => op.StepIndex >= 1, 10f);
                    }
                    if (op.StepIndex < 2)
                    {
                        yield return WalkTo(new Vector3(-3.6f, 0f, -1.95f), 270f);
                        if (op.radio) yield return Touch(op.radio.transform, op.radio.Press);
                        yield return Until(() => op.StepIndex >= 2, 10f);
                    }
                    yield return WalkTo(new Vector3(-0.9f, 0f, -0.15f), 270f);
                    if (op.toolRoll) yield return Touch(op.toolRoll.transform, op.toolRoll.Pick);
                    yield return Until(() => op.Done, 15f);
                }
            }
            // ---- 카운터 뒤에 서기 (1205: 엔딩 단계면 영업 부분은 건너뜀)
            if (PhaseRank(st.Phase) <= PhaseRank("영업"))
            {
            yield return Until(() => st.Phase == "카운터" || st.Phase == "영업", 10f);
            if (StepRank(tut.Step) < StepRank("S1 상자를 작업 부스로")) yield return WalkTo(counterBack, 90f);
            }
            if (PhaseRank(st.Phase) > PhaseRank("영업")) { }
            else if (tut.useTaesinAssets && tut.bench) yield return TaesinDemo(counterBack);
            else
            {
            // ---- S1 성당
            yield return PanelUntil(() => tut.Step == "S1 상자를 작업 부스로", 90f);
            yield return Wait(1f);
            yield return CarryParcelToBench(tut.parcelA);
            yield return Until(() => tut.Step == "S1 손 수리", 15f);
            yield return Wait(2f);
            yield return PlaceAll(tut.KitA.handSockets, tut.KitA.handPieces);
            yield return Until(() => tut.Step == "S1 진열", 15f);
            yield return Wait(1.5f);
            yield return Shelve(tut.KitA, tut.shelfSpotA);
            yield return BackToCounter(counterBack);
            // ---- S2 비행선
            yield return PanelUntil(() => tut.Step == "S2 상자를 작업 부스로", 90f);
            yield return Wait(1f);
            yield return CarryParcelToBench(tut.parcelB);
            var kb = tut.KitB;
            if (kb.HasHand) { yield return Until(() => tut.Step == "S2 손 수리", 15f); yield return Wait(2f); yield return PlaceAll(kb.handSockets, kb.handPieces); }
            if (kb.shrinkTarget)
            {
                yield return Until(() => tut.Step == "S2 노란 곳에 손 대 보기", 15f);
                yield return Wait(2.5f);
                yield return Touch(kb.shrinkTarget, tut.TouchShrinkTarget);
            }
            if (kb.HasInside)
            {
                yield return Until(() => tut.Step == "S2 포탈", 10f);
                yield return Wait(2.5f);
                yield return Touch(tut.portal.transform, tut.portal.Touch);
                yield return Until(() => tut.Step == "S2 내부 수리", 15f);
                yield return Wait(2.5f);
                yield return PlaceAll(kb.insideSockets, kb.insidePieces);
                yield return Until(() => tut.Step == "S2 귀환 포탈", 5f);
                yield return Wait(3f);
                yield return Touch(kb.exitPortal.transform, kb.exitPortal.Touch);
            }
            yield return Until(() => tut.Step == "S2 진열", 15f);
            yield return Wait(1.5f);
            yield return WalkTo(new Vector3(-0.65f, 0f, 1.05f), 270f);
            yield return Shelve(kb, tut.shelfSpotB);
            yield return BackToCounter(counterBack);
            // ---- S3 중세마을 c·d
            yield return PanelUntil(() => tut.Step == "S3 상자를 작업 부스로", 90f);
            yield return Wait(1f);
            yield return CarryParcelToBench(tut.parcelC);
            yield return Until(() => tut.Step == "S3 손 수리", 15f);
            yield return Wait(2f);
            if (tut.KitC) yield return PlaceAll(tut.KitC.handSockets, tut.KitC.handPieces);
            if (tut.KitD) yield return PlaceAll(tut.KitD.handSockets, tut.KitD.handPieces);
            yield return Until(() => tut.Step == "S3 진열", 15f);
            yield return Wait(1.5f);
            if (tut.KitC) yield return Shelve(tut.KitC, tut.shelfSpotC);
            yield return WalkTo(new Vector3(1.3f, 0f, 0.9f), null);
            yield return WalkTo(new Vector3(-0.3f, 0f, 0.9f), null);
            yield return WalkTo(new Vector3(-0.65f, 0f, 1.05f), 270f);
            if (tut.KitD) yield return Shelve(tut.KitD, tut.shelfSpotD);
            }
            // ---- 엔딩: 라디오 → 불 → 팻말
            yield return WalkTo(new Vector3(1.3f, 0f, 0.9f), null);
            yield return WalkTo(new Vector3(-0.3f, 0f, 0.9f), null);
            yield return Until(() => st.Phase == "라디오 끄기" || st.Phase == "불 끄기" || st.Phase == "팻말 닫기", 20f);
            if (st.Phase == "라디오 끄기" && op && op.radio)
            {
                yield return WalkTo(new Vector3(-0.3f, 0f, -1.95f), null);
                yield return WalkTo(new Vector3(-3.6f, 0f, -1.95f), 270f);
                yield return Touch(op.radio.transform, op.radio.Press);
                yield return Until(() => st.Phase != "라디오 끄기", 10f);
            }
            if (st.Phase == "불 끄기" && op && op.lightSwitch)
            {
                yield return WalkTo(new Vector3(-0.3f, 0f, -2.3f), 180f);
                yield return Touch(op.lightSwitch.transform, op.lightSwitch.Press);
                yield return Until(() => st.Phase != "불 끄기", 10f);
            }
            // 1205: 엔딩 — 가게 밖으로 나가서 → 문 닫고 → 팻말 CLOSE
            yield return Until(() => PhaseRank(st.Phase) >= PhaseRank("가게 나가기") || st.Done, 6f);
            if (st.Phase == "가게 나가기" || (PlayerInsideShop() && !st.Done))
            {
                yield return WalkTo(new Vector3(-0.3f, 0f, 0.9f), null);
                yield return WalkTo(new Vector3(1.3f, 0f, 0.9f), null);
                yield return WalkTo(new Vector3(4.35f, 0f, -1.9f), 90f);
                if (door && !door.IsOpen) { yield return Touch(knobIn ? knobIn : door.transform, () => door.Open()); yield return Until(() => door.IsOpen, 5f); }
                yield return WalkTo(new Vector3(5.95f, 0f, -1.9f), 90f);    // 문을 지나 밖으로
                yield return WalkTo(new Vector3(6.25f, 0f, -1.9f), 270f);   // 돌아서 문을 봄
            }
            yield return Until(() => st.Phase == "문 닫기" || st.Phase == "팻말 닫기" || st.Phase == "끝" || st.Done, 6f);
            if (st.Phase == "문 닫기" && door)
            {
                yield return Wait(0.6f);
                yield return Touch(knob ? knob : door.transform, () => door.Close());
                yield return Until(() => !door.IsOpen && !door.Busy, 5f);
            }
            yield return Until(() => st.Phase == "팻말 닫기" || st.Phase == "끝" || st.Done, 6f);
            if (st.Phase == "팻말 닫기")
            {
                yield return Wait(0.8f);
                yield return Touch(flow.doorSign.transform, () => flow.doorSign.Flip());
            }
            yield return Until(() => st.Done, 20f);
        }

        /// 1204 태신 완성 에셋: 성당 부품 끼우기 · 비행선 안 수리 · 중세마을 1 (마을 안 수리는 한 번에 완료 처리)
        // ---------------- 1205: 중간 시작용 단계 순서 ----------------
        static readonly string[] PhaseOrder = { "대기", "문고리", "팻말", "문 열기", "입장", "오픈 준비", "카운터", "영업", "라디오 끄기", "불 끄기", "가게 나가기", "문 닫기", "팻말 닫기", "끝" };
        bool PlayerInsideShop() { var c = Cam; var d = flow ? flow.door : null; return c && d && d.IsInside(c.transform.position) && !Missions.AirshipRepair.Inside && !(Tr && Tr.InMiniature); }
        static readonly string[] StepOrder =
        {
            "대기", "S1 손님 1 입장", "S1 상자를 작업 부스로", "S1 성당 수리", "S1 포장", "S1 진열", "S1 완료",
            "S2 손님 2 입장", "S2 상자를 작업 부스로", "S2 비행선 안으로", "S2 내부 수리", "S2 귀환", "S2 포장", "S2 진열", "S2 완료",
            "S3 손님 3 입장", "S3 상자를 작업 부스로", "S3 거인 수리", "S3 마을 안으로", "S3 마을 수리", "S3 포장", "S3 진열", "S3 완료",
        };
        static int PhaseRank(string p) { int i = System.Array.IndexOf(PhaseOrder, p); return i < 0 ? 0 : i; }
        static int StepRank(string p) { int i = System.Array.IndexOf(StepOrder, p); return i < 0 ? 0 : i; }
        bool StepAtMost(string step) => StepRank(flow.tutorial.Step) <= StepRank(step);
        /// 가게 밖 길(문 바깥)에 서 있는지 — 비행선 안(260,0,260)·마을 안처럼 멀리 떨어진 곳은 '밖'이 아님 (1205d)
        bool PlayerOutside()
        {
            var c = Cam;
            if (!c || Missions.AirshipRepair.Inside || (Tr && Tr.InMiniature)) return false;
            var p = c.transform.position;
            return p.x > 4.6f && p.x < 40f && Mathf.Abs(p.z) < 40f;
        }

        /// 1204 태신 완성 에셋: 성당 부품 끼우기 · 비행선 안 수리 · 중세마을 1
        /// 1205: 지금 단계를 보고 이미 끝난 부분은 건너뜀 → 시연 중간에 F9 를 눌러도 그 자리부터 이어서 진행
        IEnumerator TaesinDemo(Vector3 counterBack)
        {
            var tut = flow.tutorial;
            // ---------------- S1 성당 ----------------
            if (StepAtMost("S1 완료"))
            {
                if (StepAtMost("S1 상자를 작업 부스로"))
                {
                    yield return PanelUntil(() => tut.Step == "S1 상자를 작업 부스로", 90f);
                    yield return Wait(1f);
                    yield return CarryParcelToBench(tut.parcelA);
                }
                var rep = tut.Cathedral;
                if (StepAtMost("S1 성당 수리"))
                {
                    yield return Until(() => tut.Step == "S1 성당 수리", 20f);
                    yield return Wait(2f);
                    rep = tut.Cathedral;
                    for (int guard = 0; rep && !rep.Done && guard < 30; guard++)
                    {
                        var stp = rep.steps[rep.Next];
                        var pc = stp.piece;
                        if (pc && pc.name.Contains("장미창") && !ToolBag.Holding("핀셋", "Tweezers")) yield return EquipTool("핀셋", "Tweezers");   // 1205: 작은 장미창은 핀셋
                        // 1205e: 손을 뻗어 부품을 쥐고 → 끼울 자리를 보며 부품과 함께 손이 따라가 끼움
                        if (pc && RepairFasten.IsRose(pc))
                        {
                            // 1208: 핀셋은 오른손 → 왼손으로 장미창을 집어 끼움(장착) → 핀셋 끝을 대고 트리거로 고정
                            var rp = pc;
                            yield return GrabPlace(rp.transform, stp.target ? stp.target.position : (Vector3?)null, () => { if (!RepairFasten.Instance.MountCathedral(rep, rp)) rep.Place(rp, true); }, 0.6f, false);
                            yield return Wait(0.5f);
                            yield return FastenWith(rp.transform);
                            yield return Wait(0.4f);
                            continue;
                        }
                        yield return GrabPlace(pc ? pc.transform : null, stp.target ? stp.target.position : (Vector3?)null, () => rep.Place(pc, true), 0.6f);
                    }
                    TomAvatar.Instance?.SetHandOverride(true, null);
                    UnequipTools();
                    if (rep) yield return AimAt(rep.transform.position + Vector3.up * 0.15f);
                }
                if (StepAtMost("S1 진열"))
                {
                    // 1205: 수리 끝 → 작은 상자로 포장 → 완료 진열장 가운데 칸
                    yield return Until(() => tut.Step == "S1 진열" && tut.PackedBox, 25f);
                    ReleaseAim();
                    yield return Wait(1f);
                    yield return ShelveT(tut.PackedBox, null);
                    yield return BackToCounter(counterBack);
                }
            }
            // ---------------- S2 비행선 ----------------
            if (StepAtMost("S2 완료"))
            {
                if (StepAtMost("S2 상자를 작업 부스로"))
                {
                    yield return PanelUntil(() => tut.Step == "S2 상자를 작업 부스로", 90f);
                    yield return Wait(1f);
                    yield return CarryParcelToBench(tut.parcelB);
                }
                if (StepAtMost("S2 귀환"))
                {
                    yield return Until(() => StepRank(tut.Step) >= StepRank("S2 비행선 안으로"), 20f);
                    var air = Missions.AirshipRepair.Instance;
                    if (air)
                    {
                        if (!Missions.AirshipRepair.Inside && tut.Step == "S2 비행선 안으로")
                        {
                            yield return Wait(2f);
                            ToolInventory.GiveScrewdriver();
                            yield return Touch(air.portalPoint ? air.portalPoint : air.transform, air.Enter);
                        }
                        yield return Until(() => (Missions.AirshipRepair.Inside && !Missions.AirshipRepair.Busy) || air.Done, 15f);
                        if (Missions.AirshipRepair.Inside)
                        {
                            yield return Wait(2.5f);
                            // 1205d: 비행선 안 수리를 눈에 보이게 — 부품 앞으로 가서 보고 → 자리 앞으로 가서 끼움 (레버 · 조타 핸들 · 톱니)
                            var ir = air.InteriorRepair;
                            if (ir && ir.slots != null)
                                foreach (var sl in ir.slots)
                                {
                                    if (air.Done || sl == null || !sl.piece) continue;
                                    if (sl.piece.Placed) { if (RepairFasten.PointFor(sl.piece.transform)) yield return FastenWith(sl.piece.transform); continue; }   // 1208d: 장착만 되고 수리 전이면 이어서
                                    // 1205f: ① 부품을 손으로 집어 → ② 자리에 장착 → ③ 공구 가방에서 공구 → ④ 볼트를 조여 수리 완료
                                    UnequipTools();
                                    yield return Approach(sl.piece.transform.position, 1.0f);
                                    yield return ReachTouch(sl.piece.transform, true);
                                    if (sl.target) yield return Approach(sl.target.position, 0.75f);
                                    var slot = sl;
                                    yield return GrabPlace(sl.piece.transform, sl.target ? sl.target.position : (Vector3?)null, () => RepairFasten.Instance.MountAirship(ir, slot), 0.45f, true);
                                    yield return Wait(0.5f);
                                    yield return FastenWith(sl.piece.transform);
                                    yield return Until(() => air.Done || ir.PlacedCount > 0 && sl.piece.transform.parent == sl.target, 3f);
                                    yield return Wait(1f);
                                }
                            TomAvatar.Instance?.SetHandOverride(true, null);
                            for (int guard = 0; !air.Done && guard < 20; guard++)
                            {
                                if (!air.InteriorRepair || !air.InteriorRepair.AutoPlaceNext()) air.Complete();
                                yield return Wait(1.4f);
                            }
                            UnequipTools();
                            ReleaseAim();
                            // 1205: 다 고치면 "10초 뒤 가게로 돌아가요" 안내 → 그대로 기다려 자동 귀환
                            yield return Until(() => !Missions.AirshipRepair.Inside, 25f);
                            if (Missions.AirshipRepair.Inside) air.Exit();
                        }
                        // 1205: 비행선 밖(작업대 앞)으로 완전히 나온 뒤에 다음 동작 (안 기다리면 비행선 안 좌표에서 걸어감)
                        yield return Until(() => !Missions.AirshipRepair.Inside && !Missions.AirshipRepair.Busy, 20f);
                        yield return Until(() => Cam && Mathf.Abs(Cam.transform.position.x) < 50f, 10f);
                    }
                }
                if (StepAtMost("S2 진열"))
                {
                    yield return Until(() => !Missions.AirshipRepair.Inside && !Missions.AirshipRepair.Busy && Cam && Mathf.Abs(Cam.transform.position.x) < 50f, 20f);
                    yield return WalkTo(new Vector3(-0.65f, 0f, 1.05f), 270f);
                    if (tut.AirshipModel) yield return AimAt(tut.AirshipModel.position);
                    yield return Until(() => tut.Step == "S2 진열" && tut.PackedBox, 30f);
                    ReleaseAim();
                    yield return Wait(1f);
                    yield return ShelveT(tut.PackedBox, null);
                    yield return BackToCounter(counterBack);
                }
            }
            // ---------------- S3 중세마을 1 ----------------
            if (StepAtMost("S3 상자를 작업 부스로"))
            {
                yield return PanelUntil(() => tut.Step == "S3 상자를 작업 부스로", 90f);
                yield return Wait(1f);
                if (S < ShopFlow.Stage.OnBench) yield return CarryParcelToBench(flow.parcel);
                yield return Until(() => S >= ShopFlow.Stage.OnBench, 20f);
                yield return Wait(3f);
            }
            // 1205c (태신 README): ① 거인(큰 몸) — 작업대 모형의 끊긴 돌다리 3조각 + 빠진 집 벽을 끼움
            if (S < ShopFlow.Stage.Inside && StepAtMost("S3 거인 수리")) yield return GiantRepair();
            if (S < ShopFlow.Stage.Inside && StepAtMost("S3 마을 안으로"))
            {
                yield return Until(() => tut.Step == "S3 마을 안으로" || S >= ShopFlow.Stage.Inside, 10f);
                yield return Wait(1.5f);
                var entry = FindFirstObjectByType<Missions.Village1Entry>();
                if (entry) entry.Enter();
            }
            if (S < ShopFlow.Stage.Returned)
            {
                yield return Until(() => S >= ShopFlow.Stage.Inside, 20f);
                yield return VillageRepair();   // 1205: 마을 안 수리(다리·조각상·시계탑)를 실제로 진행
                yield return Until(() => S >= ShopFlow.Stage.Returned, 25f);
                yield return Wait(2f);
            }
            // 1205: 카운터의 큰 상자 대신 작은 상자로 포장 → 완료 진열장 가운데 칸
            if (StepAtMost("S3 진열"))
            {
                yield return Until(() => !Tr.InMiniature && !Tr.Busy && Cam && Mathf.Abs(Cam.transform.position.x) < 50f, 20f);
                yield return WalkTo(new Vector3(-0.65f, 0f, 1.05f), 270f);
                if (flow.carrier) yield return AimAt(flow.carrier.transform.position);
                yield return Until(() => tut.Step == "S3 진열" && tut.PackedBox, 30f);
                ReleaseAim();
                yield return Wait(1f);
                yield return ShelveT(tut.PackedBox, null);
            }
            yield return Until(() => tut.Step == "S3 완료", 15f);
            yield return Wait(1.5f);
        }

        /// 1205c: 태신 README 의 중세마을 1 흐름 — ① 거인(작업대): 돌다리 3조각(가운데는 양쪽 먼저) · 집 벽
        IEnumerator GiantRepair()
        {
            var tut = flow.tutorial;
            yield return Until(() => tut.Step == "S3 거인 수리" || S >= ShopFlow.Stage.Inside, 10f);
            var sbr = FindAnyObjectByType<Missions.StoneBridgeRepair>();
            var hw = FindAnyObjectByType<Missions.HouseWallRepair>();
            yield return WalkTo(new Vector3(-0.65f, 0f, 1.05f), 270f);
            yield return Wait(2f);
            if (sbr && sbr.pieces != null)
                for (int pass = 0; pass < 2 && !sbr.Done; pass++)
                    foreach (var p in sbr.pieces)
                    {
                        if (!p || p.Placed || (pass == 0 && p.needsOthersFirst)) continue;
                        bool ok = false;
                        yield return GrabPlace(p.transform, p.Target ? p.Target.position : (Vector3?)null, () => ok = sbr.Place(p, true), 0.6f);
                        if (ok) yield return Wait(0.6f);
                    }
            if (hw && hw.piece && !hw.WallPlaced)
            {
                yield return GrabPlace(hw.piece.transform, hw.piece.Target ? hw.piece.Target.position : (Vector3?)null, () => hw.Place(true), 0.8f, true, true);
                yield return Wait(0.8f);
            }
            TomAvatar.Instance?.SetHandOverride(true, null);
            ReleaseAim();
            yield return Wait(1.5f);
        }

        /// 1205c: ② 소인(마을 안): 광장 석상(투구·팔·방패) → 다리 건너 집 앞에서 못 4개 → 가게로
        ///  · 마을 안 동작은 태신 수리 스크립트의 공개 함수(석상 Place)와 시험 키와 같은 동작(못 하나 박기)을 그대로 씀
        ///  · 시연 중에는 중력을 잠시 꺼서 다리 틈·물 위에서 떨어지지 않게
        IEnumerator VillageRepair()
        {
            yield return Until(() => Tr.InMiniature && !Tr.Busy, 20f);
            yield return Wait(3f);
            var w = flow.World;
            var gravity = new System.Collections.Generic.List<Behaviour>();
            foreach (var b in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
                if (b && b.enabled && b.GetType().Name == "GravityProvider") { b.enabled = false; gravity.Add(b); }

            // 석상
            var st = FindAnyObjectByType<Missions.StatueRepair>();
            if (st && !st.Done && st.pieces != null)
            {
                yield return Approach(BoundsCenter(st.transform), 2.4f);
                yield return Wait(2f);
                foreach (var p in st.pieces)
                {
                    if (!p || p.Placed) continue;
                    // 1205d: 부품을 눈앞으로 끌고 다니면 태신 '잃어버린 부품 되돌리기'가 처음 자리로 돌려보내
                    //        팔이 사라진 것처럼 보였음 → 부품 앞에서 보고, 석상 앞으로 가서 바닥에서 제자리로 날아가 끼워지게
                    yield return Approach(p.transform.position, 1.0f);
                    yield return ReachTouch(p.transform, true);
                    yield return Approach(BoundsCenter(st.transform), 2.1f);   // 1205k: 석상 몸에 시야가 묻히지 않게 조금 떨어져서
                    var piece = p;
                    yield return GrabPlace(p.transform, p.target ? p.target.position : (Vector3?)null, () => { if (!RepairFasten.Instance.MountStatue(st, piece)) st.Place(piece, true); }, 0.5f, true, true);
                    yield return Wait(0.5f);
                    yield return FastenWith(p.transform);   // 1205f: 스패너로 조이기
                    yield return Wait(1f);
                }
                yield return Wait(2f);
            }
            // 거인 수리를 안 하고 들어온 경우(중간 시작 등): 다리·벽은 작업대 일이라 여기서 마저 끼움
            var sbr = FindAnyObjectByType<Missions.StoneBridgeRepair>();
            if (sbr && !sbr.Done && sbr.pieces != null)
                for (int pass = 0; pass < 2 && !sbr.Done; pass++)
                    foreach (var p in sbr.pieces) if (p && !p.Placed && !(pass == 0 && p.needsOthersFirst)) { sbr.Place(p, false); yield return Wait(0.6f); }
            var hw = FindAnyObjectByType<Missions.HouseWallRepair>();
            if (hw && hw.piece && !hw.WallPlaced) { hw.Place(false); yield return Wait(1f); }
            // 집 벽 못 4개 (다리 건너 집 앞)
            if (hw && hw.WallPlaced && !hw.Done)
            {
                var house = typeof(Missions.HouseWallRepair).GetField("bigHouse", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(hw) as Transform;
                var nailNow = typeof(Missions.HouseWallRepair).GetMethod("FinishNailNow", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                ReleaseAim();
                if (house)
                {
                    var wallFront = house.TransformPoint(Missions.HouseWallRepair.WallPivot + Vector3.back * 1.6f);
                    yield return Approach(wallFront, 0.4f);
                    yield return Wait(1f);
                }
                yield return EquipTool("망치", "Hammer");   // 1205: 공구 가방에서 망치를 꺼내 들어야 못 박기가 켜짐
                yield return Wait(1.5f);
                yield return Until(() => NailStrike.Instance, 3f);
                var ns = NailStrike.Instance ? NailStrike.Instance : NailStrike.Begin(hw);   // 1208d: 마을부터 시연(Shift+F9)이면 직접 켬
                for (int i = 0; i < hw.nailPoints.Length && !hw.Done; i++)
                {
                    if (hw.Hits(i) >= hw.hitsPerNail || (ns && ns.IsDone(i))) continue;
                    var nail = house ? house.TransformPoint(hw.nailPoints[i]) : Cam.transform.position + Cam.transform.forward;
                    if (ns)
                    {
                        // 1208d: 못 앞에 서서 실제로 휘둘러 박음 (새 판정). 손이 안 닿으면(아래쪽 못) 시연용 클릭 타격 → 그래도 안 되면 바로 완료
                        var stand = nail + ns.InDir * -0.35f; stand.y = Cam.transform.position.y;
                        yield return Approach(stand, 0.25f);
                        yield return AimAt(ns.HeadPos(i));
                        yield return HammerNail(ns, i);
                    }
                    else
                    {
                        yield return AimAt(nail);                                   // 1205: 박는 못을 봄
                        yield return HammerAt(nail, hw.hitsPerNail);                // 1205e: 망치 든 오른손으로 실제로 내리침
                        if (nailNow != null) nailNow.Invoke(hw, new object[] { i });
                    }
                    yield return Wait(0.8f);
                }
                if (house) yield return AimAt(house.TransformPoint(Missions.HouseWallRepair.WallPivot));
                yield return Wait(1.5f);
                ReleaseAim();
                yield return Wait(2f);
            }
            // 그래도 남은 수리가 있으면 그 자리로 가서 그것만 완료 처리
            if (w && w.tasks != null)
                foreach (var t in w.tasks)
                {
                    if (!t || t.Done) continue;
                    yield return Approach(BoundsCenter(t.transform), 2.0f);
                    yield return Wait(1.5f);
                    Debug.Log("[AutoDemo] " + t.name + " — 자동으로 못 한 수리라 이것만 완료 처리");
                    try { t.Complete(); } catch (System.Exception e) { Debug.LogWarning("[AutoDemo] " + t.name + " 완료 처리 중 경고: " + e.Message); }
                    yield return Wait(2f);
                }
            // 1205: 다 고치면 "10초 뒤 가게로 돌아가요" 안내 → 그대로 기다려 자동 귀환 (안 되면 직접 나감)
            yield return Until(() => !Tr.InMiniature, 25f);
            if (Tr.InMiniature) { Tr.ExitToWorkshop(); yield return Until(() => !Tr.InMiniature && !Tr.Busy, 20f); }
            foreach (var b in gravity) if (b) b.enabled = true;
        }

        static RepairTask FindTask(RepairWorld w, string key)
        {
            foreach (var t in w.tasks) if (t && t.name.Contains(key)) return t;
            return null;
        }

        /// 수리 한 곳: 걸어가서 → 끼울 수 있는 부품은 끼우고 → 그래도 안 끝나면 그 수리만 완료 처리
        IEnumerator FixTask(RepairTask task)
        {
            if (!task || task.Done) yield break;
            var focus = task.transform;
            var sbr = task.GetComponentInChildren<Missions.StoneBridgeRepair>(true);
            if (sbr) focus = sbr.transform;
            yield return Approach(BoundsCenter(focus), 2.0f);
            yield return Wait(1.5f);
            if (sbr && sbr.pieces != null)
            {
                for (int pass = 0; pass < 2 && !sbr.Done; pass++)
                    foreach (var p in sbr.pieces)
                    {
                        if (!p || p.Placed || (pass == 0 && p.needsOthersFirst)) continue;
                        TomAvatar.Instance?.SetHandOverride(true, p.transform);
                        if (sbr.Place(p, true)) yield return Wait(1.3f);
                    }
                TomAvatar.Instance?.SetHandOverride(true, null);
            }
            // 일반 부품 끼우기 (조각상 조각 등)
            var parts = task.GetComponentsInChildren<RepairPart>(true);
            foreach (var s in task.GetComponentsInChildren<RepairSocket>(true))
            {
                if (task.Done) break;
                if (!s || s.Filled || !s.isActiveAndEnabled) continue;
                foreach (var p in parts)
                    if (p && p.isActiveAndEnabled && p.partId == s.acceptId && !p.GetComponentInParent<RepairSocket>())
                    {
                        yield return Approach(p.transform.position, 0.9f);
                        Hold(p.transform);
                        yield return Approach(s.transform.position, 1.1f);
                        Hold(null);
                        yield return Place(p.transform, s, 0.6f);
                        yield return Wait(1.0f);
                        break;
                    }
            }
            // 망치 자리
            var hams = task.GetComponentsInChildren<Hammerable>(true);
            if (hams.Length > 0 && !task.Done)
            {
                var ham = OpenHammer();
                foreach (var h in hams) if (h && h.isActiveAndEnabled) yield return Swing(ham, h.transform.position, 2);
                ToolBag.Instance?.Close();
                yield return Wait(1.5f);
            }
            yield return Until(() => task.Done, 4f);
            if (!task.Done)
            {
                Debug.Log("[AutoDemo] " + task.name + " — 자동으로 끼울 수 없는 방식이라 이 수리만 완료 처리");
                try { task.Complete(); } catch (System.Exception e) { Debug.LogWarning("[AutoDemo] " + task.name + " 완료 처리 중 경고: " + e.Message); }
            }
            ShopSfx.Play(ShopSfx.Success, 0.6f);
            yield return Wait(2.5f);
        }

        static Vector3 BoundsCenter(Transform t)
        {
            bool any = false; Bounds b = new Bounds(t.position, Vector3.zero);
            foreach (var r in t.GetComponentsInChildren<Renderer>()) { if (r is ParticleSystemRenderer || r is LineRenderer) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            var c = any ? b.center : t.position; c.y = any ? b.min.y : t.position.y;
            return c;
        }

        // ---------------- 1205: 시선 · 공구 ----------------
        Behaviour aimTpd; bool aimOwned;
        /// 수리하는 곳으로 시선 이동 (자동 시연 화면이 그 장면을 보게). 머리 추적을 잠시 끄고 카메라를 돌림 → ReleaseAim 으로 복귀
        IEnumerator AimAt(Vector3 p, float time = 0.45f)
        {
            var cam = Cam ? Cam.transform : null;
            if (!cam) yield break;
            if (releaseCo != null) { StopCoroutine(releaseCo); releaseCo = null; }   // 되돌리는 중이면 취소하고 계속 조종
            if (!aimOwned)
                foreach (var b in cam.GetComponents<Behaviour>())
                    if (b && b.GetType().Name == "TrackedPoseDriver") { aimTpd = b; if (b.enabled) { b.enabled = false; aimOwned = true; } }
            var dir = p - cam.position;
            if (dir.sqrMagnitude < 1e-4f) yield break;
            // 1205g: 너무 위(천장)나 바로 아래로 꺾이지 않게 고개 각도 제한 (위 35° · 아래 65°)
            var e = Quaternion.LookRotation(dir, Vector3.up).eulerAngles;
            float pitch = e.x > 180f ? e.x - 360f : e.x;
            var r0 = cam.rotation; var r1 = Quaternion.Euler(Mathf.Clamp(pitch, -30f, maxLookDown), e.y, 0f);
            for (float t = 0f; t < time; t += Time.deltaTime) { cam.rotation = Quaternion.Slerp(r0, r1, Mathf.SmoothStep(0f, 1f, t / time)); lastAim = Time.time; yield return null; }
            cam.rotation = r1; lastAim = Time.time;
        }
        [Tooltip("1205i: 시연 중 고개를 숙이는 최대 각도 (도)")] public float maxLookDown = 40f;
        [Tooltip("1205i: 이 시간(초) 동안 새로 볼 곳이 없으면 고개를 천천히 들어 앞을 봄")] public float relaxAfter = 2.5f;
        [Tooltip("1205i: 쉬는 동안 시선 (살짝 아래, 도)")] public float restPitch = 8f;
        float lastAim;
        /// 1205i: 한동안 볼 곳이 없으면 숙인 고개를 천천히 듦 (바닥만 보고 멈춰 있지 않게)
        void RelaxHead()
        {
            if (!Running || !aimOwned || releaseCo != null || Paused || Time.time - lastAim < relaxAfter) return;
            var cam = Cam ? Cam.transform : null; if (!cam) return;
            var e = cam.localEulerAngles; float p = e.x > 180f ? e.x - 360f : e.x;
            if (Mathf.Abs(p - restPitch) < 0.3f && Mathf.Abs(e.z) < 0.3f) return;
            cam.localRotation = Quaternion.Slerp(cam.localRotation, Quaternion.Euler(restPitch, e.y, 0f), 1f - Mathf.Exp(-2.5f * Time.deltaTime));
        }
        Coroutine releaseCo;
        void TakeHead()
        {
            var cam = Cam ? Cam.transform : null; if (!cam) return;
            foreach (var b in cam.GetComponents<Behaviour>())
                if (b && b.GetType().Name == "TrackedPoseDriver") { aimTpd = b; if (b.enabled) { b.enabled = false; aimOwned = true; } }
            var e = cam.localEulerAngles;   // 시작할 때 고개가 꺾여 있었으면 수평으로
            cam.localRotation = Quaternion.Euler(0f, e.y, 0f);
        }
        /// 시연 끝·중지: 수평으로 돌리고 시뮬레이터 머리 방향을 맞춘 뒤 머리 추적을 돌려줌
        void FinalRelease()
        {
            if (releaseCo != null) { StopCoroutine(releaseCo); releaseCo = null; }
            var cam = Cam ? Cam.transform : null;
            if (cam && aimOwned) cam.localRotation = Quaternion.Euler(0f, cam.localEulerAngles.y, 0f);
            if (cam) SimEye(v => new Vector3(0f, cam.localEulerAngles.y, 0f));
            if (aimTpd) aimTpd.enabled = true;
            aimOwned = false;
        }
        void ReleaseAim()
        {
            if (!aimOwned) return;
            if (releaseCo != null) StopCoroutine(releaseCo);
            if (isActiveAndEnabled && Cam) releaseCo = StartCoroutine(LevelThenRelease());
            else { if (aimTpd) aimTpd.enabled = true; aimOwned = false; }
        }
        /// 1205e: 내려다보던 시선을 0.35초 동안 정면으로 되돌린 뒤 머리 추적을 켬 (툭 튀지 않게)
        IEnumerator LevelThenRelease()
        {
            var cam = Cam.transform;
            var r0 = cam.localRotation;
            var e = r0.eulerAngles; var r1 = Quaternion.Euler(0f, e.y, 0f);
            for (float t = 0f; t < 0.35f; t += Time.deltaTime) { cam.localRotation = Quaternion.Slerp(r0, r1, Mathf.SmoothStep(0f, 1f, t / 0.35f)); yield return null; }
            releaseCo = null;
            if (Running) yield break;   // 1205g: 시연 중에는 수평으로만 돌려 두고 머리는 계속 시연이 잡고 있음
            SimEye(v => new Vector3(0f, cam.localEulerAngles.y, 0f));   // 시뮬레이터 머리 방향도 지금 보던 방향(수평)으로 맞춘 뒤 켬 → 천장으로 튀지 않음
            if (aimTpd) aimTpd.enabled = true;
            aimOwned = false; releaseCo = null;
        }

        static UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor Hand(bool right)
        {
            foreach (var n in FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>(FindObjectsSortMode.None))
                if (n.transform.parent && n.transform.parent.name.Contains(right ? "Right" : "Left")) return n;
            return null;
        }

        /// 공구 가방(왼손 Y)을 열어 그 공구를 오른손에 장착하고 닫음 — 사람이 하는 것과 같은 순서
        IEnumerator EquipTool(params string[] keys)
        {
            var bag = ToolBag.Instance;
            if (!bag || ToolBag.Holding(keys)) yield break;
            ToolBag.Unlocked = true;
            bag.Open();
            yield return Wait(1.4f);
            var g = bag.FindTool(keys);
            var nf = Hand(true);
            if (g && nf && g.interactionManager && g.gameObject.activeInHierarchy)
            {
                yield return AimAt(g.transform.position, 0.3f);
                HandTo(true, g.transform, Vector3.zero);       // 1205e: 가방 속 공구로 오른손을 뻗음
                yield return Wait(0.5f);
                HandRest(true);
                g.interactionManager.HoverEnter((UnityEngine.XR.Interaction.Toolkit.Interactors.IXRHoverInteractor)nf, (UnityEngine.XR.Interaction.Toolkit.Interactables.IXRHoverInteractable)g);
                g.interactionManager.SelectEnter((UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)nf, (UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)g);
            }
            yield return Wait(0.9f);
            bag.Close();
            yield return Wait(0.9f);
        }

        /// 손에 든 가방 공구를 내려놓음 (가방으로 돌아감)
        static void UnequipTools()
        {
            foreach (var n in FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>(FindObjectsSortMode.None))
                foreach (var it in n.interactablesSelected.ToArray())
                    if (it is Component c && (c.GetComponentInParent<ToolBag>() || c.name.Contains("망치") || c.name.Contains("핀셋") || (ToolBag.Instance && ToolBag.Instance.FindTool(c.name) == it)))
                        n.interactionManager.SelectExit((UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)n, it);
        }

        /// 대상 옆, 발밑에 땅이 있는 곳으로 걸어가 대상을 봄 (지금 서 있는 쪽부터 좌우로 돌려 가며 찾음)
        IEnumerator Approach(Vector3 target, float dist)
        {
            var me = Tr.PlayerFloor;
            var d = me - target; d.y = 0f;
            if (d.sqrMagnitude < 1e-4f) d = Vector3.back;
            d.Normalize();
            var best = target + d * dist;
            foreach (var a in new[] { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 135f, -135f, 180f })
            {
                var p = target + Quaternion.Euler(0f, a, 0f) * d * dist;
                if (HasGround(p, target.y)) { best = p; break; }
            }
            var look = target - best; look.y = 0f;
            float yaw = look.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(look).eulerAngles.y : Cam.transform.eulerAngles.y;
            yield return WalkTo(best, yaw, false);
        }

        bool HasGround(Vector3 p, float nearY)
        {
            var origin = Tr.xrOrigin ? Tr.xrOrigin.transform : null;
            foreach (var h in Physics.RaycastAll(new Vector3(p.x, nearY + 2f, p.z), Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (origin && h.collider.transform.IsChildOf(origin)) continue;
                if (carried && h.collider.transform.IsChildOf(carried)) continue;
                if (Mathf.Abs(h.point.y - nearY) < 1.2f) return true;
            }
            return false;
        }

        IEnumerator ExitVillage()
        {
            var w = flow.World;
            var story = w && w.missions ? w.missions.GetComponent<Missions.VillageStory>() : null;
            // 1208g: S2(비행선)처럼 "수리 완료! 10초 뒤에 나갑니다" 안내를 보여 주고 자동 귀환을 기다림
            //        (예전: 완료 1.5초 뒤 바로 출구 포탈로 걸어가서 안내가 잠깐 떴다 사라짐)
            if (flow.tutorial)
            {
                ReleaseAim();
                yield return Until(() => !Tr.InMiniature && !Tr.Busy, flow.tutorial.autoReturnSeconds + 15f);
                if (!Tr.InMiniature) yield break;
            }
            yield return Until(() => (story && story.portal && story.portal.activeSelf) || !Tr.InMiniature, 15f);
            if (Tr.InMiniature && story && story.portal && story.portal.activeSelf)
            {
                yield return Wait(1.5f);
                var portal = story.portal.GetComponent<PortalGate>();
                yield return Approach(story.portal.transform.position, 1.2f);
                if (portal) yield return Touch(portal.transform, () => portal.Touch());
                yield return Until(() => !Tr.InMiniature && !Tr.Busy, 20f);
            }
            if (Tr.InMiniature) { Tr.ExitToWorkshop(); yield return Until(() => !Tr.InMiniature && !Tr.Busy, 20f); }
        }

        IEnumerator ShelveT(Transform t, Transform shelf)
        {
            var dc = t ? t.GetComponent<DioramaCarry>() : null;
            if (!dc) yield break;
            Hold(t);
            yield return WalkTo(new Vector3(-0.3f, 0f, 0.9f), null);
            yield return WalkTo(new Vector3(1.3f, 0f, 0.9f), null);
            yield return WalkTo(new Vector3(2.6f, 0f, -1.7f), 180f);
            Hold(null);
            yield return dc.MoveTo(dc.allowedSpot, 0.9f, true);
            yield return Wait(0.6f);
        }

        IEnumerator BackToCounter(Vector3 counterBack)
        {
            yield return WalkTo(new Vector3(1.3f, 0f, 0.9f), null);
            yield return WalkTo(new Vector3(-0.3f, 0f, 0.9f), null);
            yield return WalkTo(counterBack, 90f);
        }

        IEnumerator PanelUntil(System.Func<bool> done, float timeout = 60f)
        {
            var mp = flow.messagePanel; float t = 0f, since = 0f;
            while (!done() && t < timeout)
            {
                t += Time.deltaTime; since += Time.deltaTime;
                if (mp && mp.IsOpen && since > 2.4f * pace) { since = 0f; mp.Next(); }
                yield return null;
            }
        }

        IEnumerator CarryParcelToBench(ParcelBox parcel)
        {
            var box = parcel.GetComponent<DioramaCarry>();
            Hold(box.transform);
            yield return WalkTo(new Vector3(-0.65f, 0f, 1.05f), 270f);
            Hold(null);
            yield return box.MoveTo("Bench");
        }

        IEnumerator PlaceAll(RepairSocket[] sockets, RepairPart[] pieces)
        {
            foreach (var s in sockets)
                foreach (var p in pieces)
                    if (s && p && p.partId == s.acceptId && !s.Filled) { yield return Place(p.transform, s, 0.9f); yield return Wait(0.7f); }
        }

        IEnumerator Shelve(MiniatureKit kit, Transform shelf)
        {
            var dc = kit.GetComponent<DioramaCarry>();
            if (!dc || !shelf) yield break;
            Hold(kit.transform);
            yield return WalkTo(new Vector3(-0.3f, 0f, 0.9f), null);
            yield return WalkTo(new Vector3(1.3f, 0f, 0.9f), null);
            yield return WalkTo(new Vector3(2.7f, 0f, -1.75f), 180f);
            Hold(null);
            yield return dc.MoveTo(string.IsNullOrEmpty(dc.allowedSpot) ? shelf.name : dc.allowedSpot, 0.9f, true);
            yield return Wait(0.6f);
        }

        IEnumerator PlanIntro()
        {
            var tut = flow.tutorial; var counterBack = new Vector3(-0.5f, 0f, -1.2f);
            // 1204 오프닝: 불 → 라디오 → 공구 가방
            var op = flow.opening;
            if (op && op.isActiveAndEnabled)
            {
                yield return Until(() => op.Running || op.Done, 10f);
                if (op.Running)
                {
                    yield return WalkTo(new Vector3(-0.3f, 0f, -2.3f), 180f);
                    if (op.lightSwitch) yield return Touch(op.lightSwitch.transform, op.lightSwitch.Press);
                    yield return Until(() => op.StepIndex >= 1, 10f);
                    yield return WalkTo(new Vector3(-3.6f, 0f, -1.95f), 270f);
                    if (op.radio) yield return Touch(op.radio.transform, op.radio.Press);
                    yield return Until(() => op.StepIndex >= 2, 10f);
                    yield return WalkTo(new Vector3(-0.9f, 0f, -0.15f), 270f);
                    if (op.toolRoll) yield return Touch(op.toolRoll.transform, op.toolRoll.Pick);
                    yield return Until(() => op.Done, 15f);
                }
            }
            // S1 환영 안내
            yield return PanelUntil(() => flow.WelcomeDone, 30f);
            // S2 손님 1 · 큰 등대
            yield return WalkTo(counterBack, 90f);
            yield return PanelUntil(() => tut.Step == "S2 상자를 작업 부스로", 60f);
            yield return Wait(1f);
            yield return CarryParcelToBench(tut.parcelA);
            yield return Until(() => tut.Step == "S2 손 수리", 15f);
            yield return Wait(2f);
            yield return PlaceAll(tut.KitA.handSockets, tut.KitA.handPieces);
            // S3 손님 2 · 작은 비행선
            yield return Until(() => tut.Step == "S3 손님 2 입장", 15f);
            yield return WalkTo(counterBack, 90f);
            yield return PanelUntil(() => tut.Step == "S3 상자를 작업 부스로", 60f);
            yield return Wait(1f);
            yield return CarryParcelToBench(tut.parcelB);
            yield return Until(() => tut.Step == "S3 노란 곳에 손 대 보기", 15f);
            yield return Wait(2.5f);
            yield return Touch(tut.KitB.shrinkTarget, tut.TouchShrinkTarget);
            yield return Until(() => tut.Step == "S3 포탈", 5f);
            yield return Wait(2.5f);
            yield return Touch(tut.portal.transform, tut.portal.Touch);
            // S4 미니어처 안
            if (tut.KitB.HasInside)
            {
                yield return Until(() => tut.Step == "S4 내부 수리", 15f);
                yield return Wait(2.5f);
                yield return PlaceAll(tut.KitB.insideSockets, tut.KitB.insidePieces);
                yield return Until(() => tut.Step == "S4 귀환 포탈", 5f);
                yield return Wait(3f);
                yield return Touch(tut.KitB.exitPortal.transform, tut.KitB.exitPortal.Touch);
            }
            // S5 진열
            yield return Until(() => tut.Step == "S5 진열", 15f);
            yield return Wait(2f);
            yield return Shelve(tut.KitA, tut.shelfSpotA);
            yield return WalkTo(new Vector3(1.3f, 0f, 0.9f), null);
            yield return WalkTo(new Vector3(-0.3f, 0f, 0.9f), null);
            yield return WalkTo(new Vector3(-0.65f, 0f, 1.05f), 270f);
            yield return Shelve(tut.KitB, tut.shelfSpotB);
            // S6 손님 맞이: 계산대 끝을 돌아 카운터 뒤로
            yield return WalkTo(new Vector3(1.3f, 0f, 0.9f), null);
            yield return WalkTo(new Vector3(-0.3f, 0f, 0.9f), null);
            yield return WalkTo(counterBack, 90f);
        }

        IEnumerator Bridge(Missions.BridgeMission bm)
        {
            var w = flow.World;
            for (int i = 0; i < bm.slots.Length; i++)
            {
                var plank = bm.transform.Find($"Plank_{i + 1} (판자)");
                var slot = bm.slots[i];
                if (!plank || slot.Filled) continue;
                yield return Approach(plank.position, 1.1f);
                Hold(plank);
                yield return Approach(slot.transform.position, 1.2f);
                Hold(null);
                yield return Place(plank, slot, 0.6f);
                yield return Wait(1.2f);
                var ham = OpenHammer();
                yield return Swing(ham, bm.nails[i].transform.position, 3);
                ToolBag.Instance?.Close();
                yield return Wait(1.5f);
            }
            // 밧줄 난간
            var rope = bm.ropeEnd;
            yield return Approach(rope.position, 1.0f);
            Hold(rope);
            yield return Approach(bm.ropeSocket.transform.position, 1.1f);
            Hold(null);
            yield return Place(rope, bm.ropeSocket, 0.5f);
            yield return Wait(2f);
        }

        // ---------- #3 조각상 ----------
        IEnumerator Statue(Missions.StatueMission sm)
        {
            var w = flow.World;
            foreach (var s in sm.sockets)
            {
                var piece = sm.transform.Find("Piece_" + s.acceptId);
                if (!piece || s.Filled) continue;
                yield return Approach(piece.position, 0.9f);
                Hold(piece);
                yield return Approach(sm.transform.position, 1.8f);
                Hold(null);
                yield return Place(piece, s, 0.6f);
                yield return Wait(1.4f);
            }
            yield return Wait(1.5f);
            var ham = OpenHammer();
            foreach (var h in sm.seams) yield return Swing(ham, h.transform.position, 2);
            ToolBag.Instance?.Close();
            yield return Wait(3f);
        }

        // ==================================================================
        Transform OpenHammer()
        {
            var bag = ToolBag.Instance;
            if (!bag) return null;
            bag.Open();
            var g = bag.Tool<Hammer>();
            return g ? g.transform : null;
        }

        IEnumerator Swing(Transform ham, Vector3 target, int times)
        {
            if (!ham) yield break;
            var hammer = ham.GetComponent<Hammer>();
            Hold(null);
            TomAvatar.Instance?.SetHandOverride(true, ham);
            var up = target + Vector3.up * 0.25f;
            yield return Fly(ham, up, Quaternion.LookRotation(Vector3.down, Cam.transform.forward), 0.5f);
            for (int i = 0; i < times; i++)
            {
                yield return Fly(ham, target + Vector3.up * 0.04f, ham.rotation, 0.12f);
                hammer.StrikeAt(target);
                yield return Fly(ham, up, ham.rotation, 0.22f);
                yield return Wait(0.2f);
            }
            TomAvatar.Instance?.SetHandOverride(true, null);
        }

        /// 손을 뻗어 누르기·돌리기 (문고리 · 팻말 · 스위치 · 라디오 · 포탈) — 시선도 그쪽으로
        IEnumerator Touch(Transform target, System.Action act)
        {
            if (!target) { act(); yield break; }
            TomAvatar.Instance?.SetHandOverride(true, target);
            yield return AimAt(TouchPoint(target), 0.35f);
            HandTo(true, target, TouchPoint(target) - target.position);
            yield return Wait(0.55f);
            SetFist(true, true);
            yield return Wait(0.12f);
            act();
            yield return Wait(0.35f);
            SetFist(true, false);
            HandRest(true);
            yield return Wait(0.2f);
            TomAvatar.Instance?.SetHandOverride(true, null);
        }

        static Vector3 TouchPoint(Transform t)
        {
            var r = t.GetComponentInChildren<Renderer>();
            return r ? r.bounds.center : t.position;
        }

        static Vector3 Big(RepairWorld w, Vector3 local) => w.bigRoot.TransformPoint(local);

        // ==================================================================
        // 이동
        // ==================================================================
        // ==================================================================
        // 1205g: 벽 뚫고 걷기 방지 — 가는 길(가슴 높이)에 벽·가구가 있으면 비켜 가는 길로 두 번 꺾어 걷고,
        //        비켜 갈 길이 없으면 VR 순간이동처럼 잠깐 어두워졌다가 도착
        // ==================================================================
        // ------------------------------------------------------------------
        // 1205j: 미니어처 세계(실제 크기 마을 등) 길 찾기 — 들어간 세계의 콜라이더로 NavMesh 를 한 번 굽고
        //        계단·골목을 따라가는 경로(꺾이는 점들)를 만듦. 사람 키·계단 높이 기준이라 담·석상 위로는 안 감
        // ------------------------------------------------------------------
        Transform navRoot; UnityEngine.AI.NavMeshDataInstance navInst; int navAgent = -1;
        bool EnsureNav()
        {
            Transform root = null;
            var air = Missions.AirshipRepair.Instance;
            if (Missions.AirshipRepair.Inside && air && air.Interior) root = air.Interior;   // 비행선 안
            else if (Tr && Tr.InMiniature)
            {
                var w = flow ? (flow.Active ? flow.Active : flow.World) : null;
                root = Tr.bigRoot ? Tr.bigRoot : (w ? w.bigRoot : null);   // 실제 크기 세계 (마을 지형·집·계단)
            }
            if (!root) return false;
            if (navRoot == root && navInst.valid) return true;
            if (navInst.valid) navInst.Remove();
            navRoot = root;
            var st = UnityEngine.AI.NavMesh.CreateSettings();
            st.agentRadius = 0.35f;   // 1205k: 벽에 바짝 붙어 시야가 벽을 뚫지 않게 st.agentHeight = 1.6f; st.agentClimb = 0.3f; st.agentSlope = 42f;
            var src = new List<UnityEngine.AI.NavMeshBuildSource>();
            UnityEngine.AI.NavMeshBuilder.CollectSources(root, ~0, UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders, 0, new List<UnityEngine.AI.NavMeshBuildMarkup>(), src);
            bool any = false; var bb = new Bounds();
            foreach (var c in root.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled || c.isTrigger) continue;
                if (!any) { bb = c.bounds; any = true; } else bb.Encapsulate(c.bounds);
            }
            if (!any || src.Count == 0) return false;
            bb.Expand(2f);
            var data = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(st, src, bb, Vector3.zero, Quaternion.identity);
            if (data == null) return false;
            navInst = UnityEngine.AI.NavMesh.AddNavMeshData(data);
            navAgent = st.agentTypeID;
            return navInst.valid;
        }

        /// 1205j: 길(NavMesh)이 있으면 그 높이를 기준으로 — 계단 모서리를 지날 때 한 번에 올라가는 높이를 놓쳐 땅속으로 파고들지 않게
        float NavFloor(Vector3 p, float fallback)
        {
            if (!navInst.valid || navAgent < 0) return fallback;
            var f = new UnityEngine.AI.NavMeshQueryFilter { agentTypeID = navAgent, areaMask = UnityEngine.AI.NavMesh.AllAreas };
            if (UnityEngine.AI.NavMesh.SamplePosition(new Vector3(p.x, fallback + 0.5f, p.z), out var h, 1.2f, f)) return Mathf.Max(fallback, h.position.y - 0.05f);
            return fallback;
        }

        /// 길이 있으면 꺾이는 점 목록 (마지막은 목적지), 없으면 null
        List<Vector3> NavRoute(Vector3 from, Vector3 dest)
        {
            if (!EnsureNav()) return null;
            var f = new UnityEngine.AI.NavMeshQueryFilter { agentTypeID = navAgent, areaMask = UnityEngine.AI.NavMesh.AllAreas };
            if (!UnityEngine.AI.NavMesh.SamplePosition(from, out var a, 1.5f, f)) return null;
            if (!UnityEngine.AI.NavMesh.SamplePosition(dest, out var b, 4f, f)) return null;
            var path = new UnityEngine.AI.NavMeshPath();
            if (!UnityEngine.AI.NavMesh.CalculatePath(a.position, b.position, f, path) || path.status == UnityEngine.AI.NavMeshPathStatus.PathInvalid || path.corners.Length < 2) return null;
            var list = new List<Vector3>();
            for (int i = 1; i < path.corners.Length; i++) list.Add(path.corners[i]);
            var fd = dest - list[list.Count - 1]; fd.y = 0f;
            if (fd.magnitude > 0.1f && fd.magnitude < 1.5f) list.Add(dest);   // 길 끝에서 목적지가 가까우면 마저 걸어감
            return list;
        }

        bool PathClear(Vector3 a, Vector3 b)
        {
            var origin = Tr.xrOrigin ? Tr.xrOrigin.transform : null;
            foreach (var h0 in new[] { 0.55f, 1.25f })
            {
                var p0 = a + Vector3.up * h0; var p1 = b + Vector3.up * h0;
                var d = p1 - p0; float len = d.magnitude - 0.2f; if (len < 0.05f) continue;   // 도착 자리 바로 앞 가구(작업대 등)는 제외
                foreach (var h in Physics.SphereCastAll(p0, 0.16f, d.normalized, len, ~0, QueryTriggerInteraction.Ignore))
                {
                    var t = h.collider.transform;
                    if (origin && t.IsChildOf(origin)) continue;
                    if (carried && t.IsChildOf(carried)) continue;
                    if (h.collider.GetComponentInParent<SimpleNPC>()) continue;
                    if (h.collider.attachedRigidbody && !h.collider.attachedRigidbody.isKinematic && h.collider.bounds.size.magnitude < 0.6f) continue;   // 작은 소품은 무시
                    if (h.distance <= 0f) continue;   // 이미 겹쳐 있는 것(서 있는 자리)
                    return false;
                }
            }
            return true;
        }

        Vector3? Detour(Vector3 a, Vector3 b)
        {
            var flat = b - a; flat.y = 0f; if (flat.sqrMagnitude < 1e-4f) return null;
            float len = flat.magnitude; var dir = flat / len;
            foreach (var ang in new[] { 25f, -25f, 45f, -45f, 70f, -70f, 90f, -90f })
                foreach (var k in new[] { 0.5f, 0.8f, 0.35f })
                {
                    var off = Quaternion.Euler(0f, ang, 0f) * dir * (len * k / Mathf.Max(0.3f, Mathf.Cos(ang * Mathf.Deg2Rad)) * 0.9f);
                    var via = a + off; via.y = FloorAt(via, a.y, 0.35f);
                    if (!HasGround(via, a.y)) continue;
                    if (PathClear(a, via) && PathClear(via, b)) return via;
                }
            return null;
        }

        IEnumerator Blink(Vector3 dest, float yaw)
        {
            Debug.Log("[AutoDemo] 길이 막혀 순간이동 → " + dest.ToString("F1"));
            if (Tr) yield return Tr.FadeTo(0f, 1f, 0.15f);
            var end = dest; end.y = FloorAt(dest, Tr.PlayerFloor.y, 0.35f);   // 1205i: 물건 위로 순간이동하지 않게
            Tr.PlacePlayer(end, yaw);
            yield return null;
            if (Tr) yield return Tr.FadeTo(1f, 0f, 0.2f);
        }

        IEnumerator WalkTo(Vector3 dest, float? endYaw, bool face = true)
        {
            var from = Tr.PlayerFloor;
            // 1205j: 미니어처(마을) 안에서는 길 찾기 — 계단·골목을 따라 걸어감 (순간이동 안 함)
            var route = (dest - from).sqrMagnitude > 0.25f ? NavRoute(from, dest) : null;
            if (route != null)
            {
                foreach (var c in route) yield return WalkLeg(c);
                // 1205k: 길 끝에서 목적지까지 막혀 있으면(집·다리 안쪽 등) 길 끝에서 멈춤 — 구조물을 뚫고 가지 않음
                if (!PathClear(Tr.PlayerFloor, dest)) dest = Tr.PlayerFloor;
            }
            else if (Cam && (dest - from).sqrMagnitude > 0.04f && !PathClear(from, dest))
            {
                var via = Detour(from, dest);
                if (via.HasValue) yield return WalkLeg(via.Value);
                else
                {
                    var fl = dest - from; fl.y = 0f;
                    yield return Blink(dest, fl.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(fl).eulerAngles.y : Cam.transform.eulerAngles.y);
                }
            }
            yield return WalkLeg(dest);
            if (endYaw.HasValue)
            {
                float yaw = Cam.transform.eulerAngles.y;
                while (Mathf.Abs(Mathf.DeltaAngle(yaw, endYaw.Value)) > 0.5f)
                {
                    yaw = Mathf.MoveTowardsAngle(yaw, endYaw.Value, 140f * Time.deltaTime);
                    Tr.PlacePlayer(Tr.PlayerFloor, yaw);
                    yield return null;
                }
            }
        }

        IEnumerator WalkLeg(Vector3 dest)
        {
            float? endYaw = null;
            var start = Tr.PlayerFloor;
            var flat = dest - start; flat.y = 0f;
            float yaw = Cam.transform.eulerAngles.y;
            float len = flat.magnitude;
            if (len > 0.05f)
            {
                float dur = len / walkSpeed;
                float moveYaw = Quaternion.LookRotation(flat).eulerAngles.y;
                float lastY = start.y;
                for (float t = 0f; t < dur; t += Time.deltaTime)
                {
                    var pos = Vector3.Lerp(start, dest, Mathf.SmoothStep(0f, 1f, t / dur));
                    pos.y = lastY = FloorAt(pos, NavFloor(pos, lastY), stepUpMax);   // 1205i/j: 계단은 오르고, 크게 높은 곳(작업대·석상·집)은 밟지 않음
                    yaw = Mathf.MoveTowardsAngle(yaw, moveYaw, 160f * Time.deltaTime);
                    Tr.PlacePlayer(pos, yaw);
                    yield return null;
                }
                var end = dest; end.y = FloorAt(dest, NavFloor(dest, lastY), stepUpMax);
                Tr.PlacePlayer(end, yaw);
            }
            if (endYaw.HasValue)
            {
                while (Mathf.Abs(Mathf.DeltaAngle(yaw, endYaw.Value)) > 0.5f)
                {
                    yaw = Mathf.MoveTowardsAngle(yaw, endYaw.Value, 140f * Time.deltaTime);
                    Tr.PlacePlayer(Tr.PlayerFloor, yaw);
                    yield return null;
                }
            }
        }

        [Tooltip("1205j: 걸을 때 한 번에 올라설 수 있는 높이 (m) — 계단 한 칸(~0.3)은 오르고, 이보다 높은 물건 위로는 안 올라탐")] public float stepUpMax = 0.38f;

        /// 바닥 높이 — 지금 발 높이(fallback)보다 maxRise 넘게 높은 곳(물건 윗면)은 무시
        float FloorAt(Vector3 p, float fallback, float maxRise)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 2.5f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            var origin = Tr.xrOrigin ? Tr.xrOrigin.transform : null;
            foreach (var h in hits)
            {
                if (origin && h.collider.transform.IsChildOf(origin)) continue;
                if (carried && h.collider.transform.IsChildOf(carried)) continue;
                if (h.collider.GetComponentInParent<SimpleNPC>()) continue;
                if (h.collider.attachedRigidbody && !h.collider.attachedRigidbody.isKinematic) continue;   // 굴러다니는 부품
                if (h.point.y > fallback + maxRise) continue;
                if (h.point.y > best) best = h.point.y;
            }
            return float.IsNegativeInfinity(best) ? fallback : best;
        }

        float FloorAt(Vector3 p, float fallback)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 2.5f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            var origin = Tr.xrOrigin ? Tr.xrOrigin.transform : null;
            foreach (var h in hits)
            {
                if (origin && h.collider.transform.IsChildOf(origin)) continue;
                if (carried && h.collider.transform.IsChildOf(carried)) continue;
                if (h.collider.GetComponentInParent<SimpleNPC>()) continue;
                if (h.point.y > p.y + 0.6f) continue;
                if (h.point.y > best) best = h.point.y;
            }
            return float.IsNegativeInfinity(best) ? fallback : best;
        }

        Vector3 InFront(float dist, float down)
        {
            var c = Cam.transform;
            var f = c.forward; f.y = 0f; f.Normalize();
            return c.position + f * dist + Vector3.up * down + c.right * 0.08f;
        }

        IEnumerator Fly(Transform t, Vector3 pos, Quaternion rot, float time)
        {
            var p0 = t.position; var r0 = t.rotation;
            for (float k = 0f; k < time; k += Time.deltaTime)
            {
                float e = Mathf.SmoothStep(0f, 1f, k / time);
                t.SetPositionAndRotation(Vector3.Lerp(p0, pos, e), Quaternion.Slerp(r0, rot, e));
                yield return null;
            }
            t.SetPositionAndRotation(pos, rot);
        }
    }
}
