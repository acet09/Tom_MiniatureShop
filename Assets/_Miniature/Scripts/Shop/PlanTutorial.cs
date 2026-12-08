using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 기획안(1201) S2~S5 — 손님이 상자에 담긴 미니어처를 맡기러 옴. 미니어처는 MiniatureSlot/MiniatureKit 규격(1204).
    ///  S2: 손님 1 → 상자 → 카운터 → 수락 → 작업 부스에서 언박싱 → 주황 조각을 손으로 끼움
    ///  S3: 손님 2 → 상자 → … → 언박싱 → 노란 곳에 손을 대면 막힘 → 포탈
    ///  S4: 미니어처 안(내부 공간)에서 수리 → 귀환 포탈
    ///  S5: 고친 미니어처 둘을 장식장 가운데 칸에 진열 → 마을 미니어처 의뢰(ShopFlow)로 넘김
    /// </summary>
    public class PlanTutorial : MonoBehaviour
    {
        public ShopFlow flow;
        public MessagePanel panel;

        [Header("손님 · 동선")]
        public SimpleNPC customerA;
        public SimpleNPC customerB;
        public Transform outside, door, counter;
        public Transform[] approach;
        public Vector3 carryOffset = new Vector3(0f, 0.92f, 0.32f);

        [Header("S2 손으로 고치는 미니어처 (큰 등대)")]
        public MiniatureSlot slotA;
        public ParcelBox parcelA;
        public Transform spotA;
        [TextArea] public string[] linesA =
        {
            "손님: 안녕하세요, 사장님.\n등대 모형이 떨어져서 망가졌어요.",
            "손님: 고쳐 주실 수 있을까요?\n이따 찾으러 올게요.",
        };

        [Header("S3·S4 작아져서 고치는 미니어처 (작은 비행선)")]
        public MiniatureSlot slotB;
        public ParcelBox parcelB;
        public Transform spotB;
        [Tooltip("작업 부스 위, 미니어처 옆에 열리는 포탈")] public PortalGate portal;
        [Tooltip("손이 노란 곳에 이만큼 가까이 오면 '막힘' (m)")] public float touchRadius = 0.1f;
        [Tooltip("귀환했을 때 서는 자리 (작업 부스 앞)")] public Transform standPoint;
        [TextArea] public string[] linesB =
        {
            "손님: 안녕하세요!\n제 비행선 모형이 움직이지 않아요.",
            "손님: 엔진실 안이 고장 난 것 같아요.\n잘 부탁드려요!",
        };

        [Header("S5 진열")]
        public Transform shelfSpotA;
        public Transform shelfSpotB;
        public GameObject shelfMarker;
        [Tooltip("진열이 끝나면 마을 미니어처 의뢰(S6~)로 넘김")] public bool continueToTown = true;

        [Header("1204 스토리 v2 — S3 손님 3 · 중세마을 c·d")]
        public SimpleNPC customerC;
        public ParcelBox parcelC;
        [Tooltip("c·d 슬롯을 담은 묶음 (상자 하나에서 같이 나옴)")] public Transform pairRoot;
        public Transform spotCD;
        public MiniatureSlot slotC, slotD;
        public Transform shelfSpotC, shelfSpotD;
        [TextArea] public string[] linesC =
        {
            "손님: 안녕하세요!\n중세 마을 모형 두 개를 가져왔어요.",
            "손님: 이사하다가 지붕이랑 성문이 떨어졌어요.\n잘 부탁드립니다!",
        };
        [Header("1204 태신 완성 에셋 (켜면 S1 성당 · S2 비행선 · S3 중세마을 1 을 태신 에셋으로, 태신 파일은 그대로 씀)")]
        public bool useTaesinAssets = true;
        [Tooltip("작업대 (태신 에셋의 기준 자리)")] public Transform bench;
        [Tooltip("장식장 A 윗면: 큰 모형 진열 자리 (성당 · 비행선)")] public Transform shelfTopA, shelfTopB;
        [TextArea] public string[] linesTown =
        {
            "손님: 안녕하세요!\n저희 중세 마을 모형을 가져왔어요.",
            "손님: 석상이랑 다리, 집 벽이 부서졌어요.\n잘 부탁드립니다!",
        };
        public Missions.AssemblyRepair Cathedral { get; private set; }
        public Transform AirshipModel { get; private set; }

        [Header("1204 스토리 v2 — 이름 (안내 문구용)")]
        public string nameA = "성당", nameB = "비행선", nameC = "중세마을 1", nameD = "중세마을 2";
        public MiniatureKit KitC => slotC ? slotC.Kit : null;
        public MiniatureKit KitD => slotD ? slotD.Kit : null;

        /// 지금 단계 (확인·테스트용)
        public string Step { get; private set; } = "대기";
        public bool Running { get; private set; }
        public MiniatureKit KitA => slotA ? slotA.Kit : null;
        public MiniatureKit KitB => slotB ? slotB.Kit : null;

        bool shrinkTouched;
        Transform[] hands;

        [Header("1208c: 수리 안내 최소화")]
        [Tooltip("켜면 수리 중 긴 안내 글 대신 시각 신호 + (실수할 때 / 막혔을 때만) 짧은 한 줄. 끄면 예전 긴 안내")] public bool minimalRepairText = true;
        [Tooltip("수리 단계에서 진행이 없으면 이 시간(초) 뒤 짧은 힌트")] public float stallRepairSeconds = 20f;
        [Tooltip("포털(노란 표시)로 들어가지 않으면 이 시간(초) 뒤 짧은 힌트")] public float stallPortalSeconds = 10f;
        [Tooltip("미니어처 안 수리를 마치면 띄우는 안내 ({0} = 초)")] public string returnSoonText = "수리 완료!\n{0}초 뒤에 나갑니다";

        void OnEnable() { RepairCue.Minimal = minimalRepairText; }
        void OnValidate() { if (Application.isPlaying) RepairCue.Minimal = minimalRepairText; }

        /// 1208c: 막힘 도움 — progress() 값이 seconds 동안 그대로면 hint() 한 줄 (눈앞 HintToast). 그 뒤로는 2배 간격으로 다시
        IEnumerator StallHint(System.Func<bool> active, System.Func<int> progress, System.Func<string> hint, float seconds)
        {
            if (!minimalRepairText) yield break;
            int last = progress(); float t = 0f, wait = seconds;
            while (active())
            {
                int p = progress();
                if (p != last) { last = p; t = 0f; wait = seconds; }
                t += Time.deltaTime;
                if (t >= wait)
                {
                    t = 0f; wait = seconds * 2f;
                    var h = hint();
                    if (!string.IsNullOrEmpty(h)) HintToast.Show(h, 3.5f);
                }
                yield return null;
            }
        }
        /// 1208c: 미니어처 안으로 실제로 들어간 뒤(이동 연출 끝) 시작
        IEnumerator AfterEnter(MiniatureTravel tr, IEnumerator then)
        {
            float until = Time.time + 15f;
            while (tr && !tr.InMiniature && Time.time < until) yield return null;
            yield return then;
        }
        static int ActiveFasteners() { int n = 0; foreach (var f in ToolFasten.Active) if (f && !f.Finished) n += 1 + (f.action ? Mathf.RoundToInt(f.action.Progress * 20f) * 100 : 0); return n; }   // 1208d: 단계형 수리 진척도 '진행'으로 봄
        static string FastenHint()
        {
            foreach (var f in ToolFasten.Active)
                if (f && !f.Finished && f.action && RepairActions.Enabled && f.action is LeverRepair lr)   // 1208d Phase 1
                    return !ToolBag.Holding(f.keys) ? RepairCue.NeedTool(f.label)
                         : lr.IsStraight ? "망치를 들었다가\n레버 머리를 세게 내리쳐요"
                         : "펜치로 레버 끝을 집고(트리거)\n반대로 당겨 초록 칸에서 놓아요";
            foreach (var f in ToolFasten.Active)
                if (f && !f.Finished)
                    return ToolBag.Holding(f.keys) ? (f.clickToFinish ? f.label + " 끝을 노란 표시에 대고\n트리거를 눌러요" : f.label + " 끝을 노란 볼트에 대요")
                                                   : (f.label == "핀셋" ? null : RepairCue.NeedTool(f.label));   // 1208d: 장미창 '핀셋 필요' 문구 없음
            return null;
        }

        void Start()
        {
            RepairCue.Minimal = minimalRepairText;
            foreach (var n in new[] { customerA, customerB }) if (n) n.gameObject.SetActive(false);
            foreach (var p in new[] { parcelA, parcelB }) if (p) p.gameObject.SetActive(false);
            if (KitA) KitA.gameObject.SetActive(false);
            if (KitB) KitB.gameObject.SetActive(false);
            if (portal) portal.gameObject.SetActive(false);
            if (shelfMarker) shelfMarker.SetActive(false);
            if (customerC) customerC.gameObject.SetActive(false);
            if (parcelC) parcelC.gameObject.SetActive(false);
            if (pairRoot) pairRoot.gameObject.SetActive(false);
        }

        public void Begin()
        {
            if (Running) return;
            Running = true;
            StartCoroutine(Run());
        }

        /// 테스트용: 노란 곳에 손을 댄 것으로 처리
        public void TouchShrinkTarget() => shrinkTouched = true;

        IEnumerator Run()
        {
            var a = KitA; var b = KitB;
            var tr = MiniatureTravel.Instance;

            // ================= S2 =================
            Step = "S2 손님 1 입장";
            yield return Deliver(customerA, parcelA, linesA);
            Step = "S2 상자를 작업 부스로";
            yield return CarryAndUnpack(parcelA, a.transform, spotA);
            Step = "S2 손 수리";
            a.BeginHand();
            Say("주황색은 손으로 고칠 수 있는 곳입니다.\n떨어진 조각을 손으로\n제자리에 끼우세요.");
            while (!a.HandDone) { a.RefreshMarkers(); yield return null; }
            yield return new WaitForSeconds(0.25f);
            a.MarkHandFixed();
            ShopSfx.Play(ShopSfx.PowerUp, 0.6f); ShopSfx.Play(ShopSfx.Success, 0.8f);
            XRFeedback.PulseBoth(0.6f, 0.15f);
            Say("완료: 등대 수리 완료!");
            Step = "S2 완료";
            yield return new WaitForSeconds(3f);

            // ================= S3 =================
            Step = "S3 손님 2 입장";
            if (panel) panel.Hide();
            yield return Deliver(customerB, parcelB, linesB);
            Step = "S3 상자를 작업 부스로";
            yield return CarryAndUnpack(parcelB, b.transform, spotB);
            Step = "S3 노란 곳에 손 대 보기";
            if (b.shrinkMarker) b.shrinkMarker.SetActive(true);
            Say("노란색은 너무 작아서\n손으로는 고칠 수 없는 곳입니다.\n손을 대 보세요.");
            while (!shrinkTouched) { if (HandNear(b.shrinkTarget, touchRadius)) shrinkTouched = true; yield return null; }
            ShopSfx.Play(ShopSfx.Fail, 0.7f);
            XRFeedback.PulseBoth(0.8f, 0.12f);
            yield return new WaitForSeconds(0.5f);
            Step = "S3 포탈";
            Say("포탈에 손을 대면 작아져서\n안으로 들어갈 수 있습니다.");
            yield return WaitPortal(portal);

            // ================= S4 미니어처 안 =================
            Step = "S4 진입";
            if (panel) panel.Hide();
            if (tr) yield return tr.FadeTo(0f, 1f, 0.7f);
            if (portal) portal.gameObject.SetActive(false);
            if (b.HasInside)
            {
                b.interiorRoot.gameObject.SetActive(true);
                var e = b.interiorEntry ? b.interiorEntry : b.interiorRoot;
                if (tr) tr.PlacePlayer(e.position, e.eulerAngles.y);
                yield return new WaitForSeconds(0.4f);
                if (tr) yield return tr.FadeTo(1f, 0f, 0.7f);
                Step = "S4 내부 수리";
                b.BeginInside();
                Say("빠진 톱니를 끼우고\n나사를 조이세요.");
                while (!b.InsideDone) { b.RefreshMarkers(true); yield return null; }
                yield return new WaitForSeconds(0.25f);
                b.MarkInsideFixed();
                ShopSfx.Play(ShopSfx.PowerUp, 0.6f); ShopSfx.Play(ShopSfx.Success, 0.8f);
                XRFeedback.PulseBoth(0.6f, 0.15f);
                Step = "S4 귀환 포탈";
                Say("완료: 비행선 수리 완료!\n포탈로 돌아가세요.");
                yield return WaitPortal(b.exitPortal);
                if (panel) panel.Hide();
                if (tr) yield return tr.FadeTo(0f, 1f, 0.7f);
                b.interiorRoot.gameObject.SetActive(false);
            }
            else b.MarkInsideFixed(); // 내부 공간이 없는 에셋이면 바로 완료 처리
            if (tr && standPoint) tr.PlacePlayer(standPoint.position, standPoint.eulerAngles.y);
            yield return new WaitForSeconds(0.4f);
            if (tr) yield return tr.FadeTo(1f, 0f, 0.7f);

            // ================= S5 진열 =================
            Step = "S5 진열";
            bool placedA = false, placedB = false;
            MakeCarriable(a.transform, shelfSpotA, () => placedA = true);
            MakeCarriable(b.transform, shelfSpotB, () => placedB = true);
            if (shelfMarker) shelfMarker.SetActive(true);
            Say("고친 모형을 장식장\n가운데 칸에 올려 두세요.");
            while (!(placedA && placedB)) yield return null;
            if (shelfMarker) shelfMarker.SetActive(false);
            if (panel) panel.Hide();
            ShopSfx.Play(ShopSfx.Success, 0.7f);
            Step = "S5 완료";
            yield return new WaitForSeconds(1.2f);
            Running = false;
            if (continueToTown && flow) { Step = "S6 마을 의뢰 (ShopFlow)"; flow.BeginTownRequest(); }
        }

        // ==================================================================
        // 1204 스토리 v2: S1 성당 · S2 비행선 · S3 중세마을 c·d — 수리 끝나면 바로 수리 완료 선반으로
        // ==================================================================
        public IEnumerator RunStory() => RunStory(1);

        /// 1208g: 단계 이름 → 장면 번호 (S1 · S2 · S3, 그 전은 0)
        public static int SceneOf(string step) => string.IsNullOrEmpty(step) ? 0 : step.StartsWith("S1") ? 1 : step.StartsWith("S2") ? 2 : step.StartsWith("S3") ? 3 : 0;

        /// 1208g: 장면 바로가기(F2 · F3 · F4) — 지금 흐름을 멈추고, 아직 안 끝난 장면의 손님 · 상자 · 모형을 치움.
        ///  끝난 장면(진열까지 마친 것)은 그대로 둠. 흐름 자체는 StoryDirector 가 다시 시작함
        public void AbortForSkip()
        {
            StopAllCoroutines();
            villageCountdown = null;
            Running = false;
            if (panel) panel.Hide();
            if (shelfMarker) shelfMarker.SetActive(false);
            if (flow && flow.benchSpotMarker) flow.benchSpotMarker.SetActive(false);
            foreach (var f in new System.Collections.Generic.List<ToolFasten>(ToolFasten.Active)) if (f && !f.Finished) Destroy(f.gameObject);   // 남은 볼트·표시
            foreach (var npc in new[] { customerA, customerB, customerC }) if (npc) npc.gameObject.SetActive(false);   // 걷던 손님 (다음 장면에서 밖에서 다시 나타남)
            int scene = SceneOf(Step);
            bool finished = Step != null && Step.EndsWith("완료");
            if (finished || scene == 0) return;
            if (PackedBox) Destroy(PackedBox.gameObject);   // 포장 중이던 상자 (진열 전)
            if (scene == 1)
            {
                if (parcelA) parcelA.gameObject.SetActive(false);
                if (Cathedral) Destroy(Cathedral.gameObject);
                var land = transform.Find("Land_Cathedral"); if (land) Destroy(land.gameObject);
                Cathedral = null;
            }
            else if (scene == 2)
            {
                if (parcelB) parcelB.gameObject.SetActive(false);
                var air = Missions.AirshipRepair.Instance;
                if (air) { air.StopAllCoroutines(); air.gameObject.SetActive(false); }   // 스토리가 S2 끝에 하는 것과 같음
            }
            Debug.Log("[PlanTutorial] 장면 바로가기: '" + Step + "' 진행 중이던 것 정리");
        }

        /// 1208g: fromScene = 1 · 2 · 3 → 그 장면(손님 입장)부터 (F2 · F3 · F4 장면 바로가기)
        public IEnumerator RunStory(int fromScene)
        {
            Running = true;
            var a = KitA; var b = KitB;
            if (useTaesinAssets && bench) { yield return RunTaesin(fromScene); yield break; }
            // ---------------- S1 손님 1 · a 성당 ----------------
            Step = "S1 손님 1 입장";
            yield return Deliver(customerA, parcelA, linesA);
            Step = "S1 상자를 작업 부스로";
            yield return CarryAndUnpack(parcelA, a.transform, spotA);
            if (a.HasHand) { Step = "S1 손 수리"; yield return HandRepair(a, nameA); }
            if (a.shrinkTarget || a.HasInside) yield return ShrinkRepair(a, "S1", nameA);
            Step = "S1 진열";
            yield return ShelveOne(a.transform, shelfSpotA, nameA);
            Step = "S1 완료";
            yield return BetweenCustomers();

            // ---------------- S2 손님 2 · b 비행선 ----------------
            Step = "S2 손님 2 입장";
            yield return Deliver(customerB, parcelB, linesB);
            Step = "S2 상자를 작업 부스로";
            yield return CarryAndUnpack(parcelB, b.transform, spotB);
            if (b.HasHand) { Step = "S2 손 수리"; yield return HandRepair(b, nameB); }
            if (b.shrinkTarget || b.HasInside) yield return ShrinkRepair(b, "S2", nameB);
            Step = "S2 진열";
            yield return ShelveOne(b.transform, shelfSpotB, nameB);
            Step = "S2 완료";
            yield return BetweenCustomers();

            // ---------------- S3 손님 3 · c·d 중세마을 ----------------
            Step = "S3 손님 3 입장";
            yield return Deliver(customerC ? customerC : customerA, parcelC, linesC);
            Step = "S3 상자를 작업 부스로";
            yield return CarryAndUnpack(parcelC, pairRoot, spotCD);
            var c = KitC; var d = KitD;
            Step = "S3 손 수리";
            bool cDone = !c || !c.HasHand, dDone = !d || !d.HasHand;
            if (c && c.HasHand) c.BeginHand();
            if (d && d.HasHand) d.BeginHand();
            Say("주황색은 손으로 고칠 수 있는 곳입니다.\n" + nameC + " · " + nameD + " 모형의\n떨어진 조각을 제자리에 끼우세요.");
            while (!(cDone && dDone))
            {
                if (!cDone) { c.RefreshMarkers(); if (c.HandDone) { cDone = true; Fixed(c, nameC); } }
                if (!dDone) { d.RefreshMarkers(); if (d.HandDone) { dDone = true; Fixed(d, nameD); } }
                yield return null;
            }
            yield return new WaitForSeconds(2f);
            if (c && (c.shrinkTarget || c.HasInside)) yield return ShrinkRepair(c, "S3", nameC);
            if (d && (d.shrinkTarget || d.HasInside)) yield return ShrinkRepair(d, "S3", nameD);
            Step = "S3 진열";
            bool pc = !c, pd = !d;
            if (c) MakeCarriable(c.transform, Seat(c.transform, shelfSpotC), () => pc = true);
            if (d) MakeCarriable(d.transform, Seat(d.transform, shelfSpotD), () => pd = true);
            ShelfMark(shelfSpotC, shelfSpotD);
            Say("고친 " + nameC + " · " + nameD + " 모형을\n카운터 밖 수리 완료 선반의\n빛나는 자리에 올려 두세요.");
            while (!(pc && pd)) yield return null;
            if (shelfMarker) shelfMarker.SetActive(false);
            if (panel) panel.Hide();
            ShopSfx.Play(ShopSfx.Success, 0.7f);
            Step = "S3 완료";
            yield return new WaitForSeconds(1.2f);
            Running = false;
        }

        // ==================================================================
        // 1204 태신 완성 에셋 — S1 성당(AssemblyRepair) · S2 비행선(AirshipRepair) · S3 중세마을 1(Village1, 예전 마을 흐름)
        // 태신 스크립트·프리팹은 고치지 않고 그대로 씀
        // ==================================================================
        // ==================================================================
        // 1205: 수리 완료 → 제품 크기에 맞는 작은 상자로 다시 포장 (앞면에 제품 사진) → 완료 진열장 가운데 칸
        // ==================================================================
        [Header("1205: 수리 완료 포장")]
        [Tooltip("완료 진열장 가운데 칸 높이에서 상자를 놓을 깊이 (z)")] public float packShelfZ = -2.66f;
        [Tooltip("상자 크기 범위 (m): 가로·깊이·높이 최소")] public Vector3 packMin = new Vector3(0.24f, 0.2f, 0.16f);
        [Tooltip("상자 크기 범위 (m): 가로·깊이·높이 최대 (진열장 칸 높이 0.42m 안)")] public Vector3 packMax = new Vector3(0.42f, 0.34f, 0.32f);
        /// 지금 막 포장한 상자 (자동 시연이 옮길 때 씀)
        public Transform PackedBox { get; private set; }
        static Material packCardboard, packFlap, packTape;

        IEnumerator RepackAndShelve(Transform model, Transform spot, string name, int variant, System.Action onReady = null)
        {
            PackedBox = null;
            if (!model) yield break;
            model.gameObject.SetActive(true);
            yield return null;
            if (!RendererBounds(model, out var mb)) mb = new Bounds(model.position, Vector3.one * 0.3f);
            Texture2D tex = null;
            yield return SnapshotCo(model, mb, t => tex = t);

            // 상자 크기: 제품 비율을 따르되 진열장 칸 안에 들어가게, 제품마다 조금씩 다르게
            var s = mb.size;
            float k = packMax.x / Mathf.Max(0.01f, Mathf.Max(s.x, s.z));
            float j = (variant % 3 == 0 ? -0.05f : variant % 3 == 1 ? 0f : 0.035f);
            var size = new Vector3(
                Mathf.Clamp(Mathf.Max(s.x, s.z) * k * 0.9f + j, packMin.x, packMax.x),
                Mathf.Min(packMax.z, Mathf.Clamp(s.y * k * 0.75f - j, packMin.z, packMax.z) + (variant % 3) * 0.035f),
                Mathf.Clamp(Mathf.Min(s.x, s.z) * k * 0.9f + j * 0.5f, packMin.y, packMax.y));

            var cam = Camera.main;
            var face = cam ? cam.transform.position - mb.center : Vector3.back; face.y = 0f;
            if (face.sqrMagnitude < 1e-4f) face = Vector3.back;
            var box = BuildPackBox(size, tex, "포장 상자 · " + name);
            box.SetPositionAndRotation(new Vector3(mb.center.x, mb.min.y + 0.002f, mb.center.z), Quaternion.LookRotation(face.normalized));

            // 상자 열린 채 등장 → 모형이 작아지며 쏙 → 뚜껑 닫힘 → 사진 라벨
            var flaps = new[] { box.Find("FlapL"), box.Find("FlapR") };
            var label = box.Find("Label");
            if (label) label.gameObject.SetActive(false);
            foreach (var f in flaps) if (f) f.localRotation = Quaternion.Euler(0f, 0f, f.name == "FlapL" ? 110f : -110f);
            var bs = box.localScale; box.localScale = bs * 0.01f;
            ShopSfx.Play(ShopSfx.Paper, 0.8f);
            for (float t = 0f; t < 0.3f; t += Time.deltaTime) { box.localScale = bs * Mathf.SmoothStep(0.01f, 1f, t / 0.3f); yield return null; }
            box.localScale = bs;
            Vector3 p0 = model.position, s0 = model.localScale;
            var into = box.position + Vector3.up * size.y * 0.5f;
            var off = mb.center - model.position;
            for (float t = 0f; t < 0.7f; t += Time.deltaTime)
            {
                float e = Mathf.SmoothStep(0f, 1f, t / 0.7f);
                float sc = Mathf.Lerp(1f, 0.03f, e);
                model.localScale = s0 * sc;
                model.position = Vector3.Lerp(p0, into - off * sc, e);
                yield return null;
            }
            model.gameObject.SetActive(false);
            model.localScale = s0; model.position = p0;
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                float e = Mathf.SmoothStep(0f, 1f, t / 0.3f);
                foreach (var f in flaps) if (f) f.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(f.name == "FlapL" ? 110f : -110f, 0f, e));
                yield return null;
            }
            foreach (var f in flaps) if (f) f.localRotation = Quaternion.identity;
            var tape = box.Find("Tape"); if (tape) tape.gameObject.SetActive(true);
            if (label) { label.gameObject.SetActive(true); var ls = label.localScale; for (float t = 0f; t < 0.2f; t += Time.deltaTime) { label.localScale = ls * Mathf.SmoothStep(0.2f, 1f, t / 0.2f); yield return null; } label.localScale = ls; }
            ShopSfx.Play(ShopSfx.Accept, 0.7f);
            PackedBox = box;
            yield return new WaitForSeconds(0.5f);

            // 진열장 가운데 칸 자리 (선반 윗면에 바닥이 닿게, 상자 앞면이 방 쪽)
            var seat = new GameObject("Seat_" + (spot ? spot.name : "Packed") + "_box").transform;
            seat.SetParent(transform, false);
            var sp = spot ? spot.position : BenchTop;
            var top = sp.y;
            var hits = Physics.RaycastAll(new Vector3(sp.x, sp.y + 0.3f, packShelfZ), Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits) if (!h.transform.IsChildOf(box) && h.distance < best) { best = h.distance; top = h.point.y; }
            seat.SetPositionAndRotation(new Vector3(sp.x, top + 0.003f, packShelfZ), Quaternion.identity);
            onReady?.Invoke();
            yield return ShelveBox(box, seat, size, name);
        }

        IEnumerator ShelveBox(Transform box, Transform seat, Vector3 size, string name)
        {
            bool placed = false;
            MakeCarriable(box, seat, () => placed = true);
            if (shelfMarker)
            {
                var mg = shelfMarker.GetComponent<MarkerGlow>();
                shelfMarker.transform.position = seat.position + Vector3.up * size.y * 0.5f;
                if (mg) mg.size = size + Vector3.one * 0.06f;
                shelfMarker.SetActive(true);
            }
            SayShelf("포장한 " + name + " 상자를\n수리 완료 진열장 가운데 칸의\n빛나는 자리에 올려 두세요.", seat.position);   // 1208b: 진열장 앞
            while (!placed) yield return null;
            var hg = box.GetComponent<HoverGlow>(); if (hg) { hg.attention = false; hg.enabled = false; }
            foreach (var r in box.GetComponentsInChildren<Renderer>()) foreach (var m in r.materials) if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            if (shelfMarker) shelfMarker.SetActive(false);
            if (panel) panel.Hide();
            ShopSfx.Play(ShopSfx.Success, 0.7f);
            yield return new WaitForSeconds(1.2f);
        }

        /// 골판지 상자: 바닥 가운데가 원점, +Z 가 앞면(사진 라벨)
        Transform BuildPackBox(Vector3 size, Texture2D photo, string name)
        {
            if (!packCardboard) packCardboard = UnlitOrLit(new Color(0.78f, 0.6f, 0.4f), 0.15f);
            if (!packFlap) packFlap = UnlitOrLit(new Color(0.72f, 0.54f, 0.35f), 0.15f);
            if (!packTape) packTape = UnlitOrLit(new Color(0.86f, 0.78f, 0.6f), 0.45f);
            var root = new GameObject(name).transform;
            root.SetParent(transform, false);
            var body = BoxPart(root, "Body", new Vector3(0f, size.y * 0.5f, 0f), size, packCardboard);
            var bc = root.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, size.y * 0.5f, 0f); bc.size = size;
            // 위 뚜껑 두 장 (가운데에서 만나게, 바깥 모서리가 경첩)
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                var hinge = new GameObject(left ? "FlapL" : "FlapR").transform;
                hinge.SetParent(root, false);
                hinge.localPosition = new Vector3((left ? -1f : 1f) * size.x * 0.5f, size.y, 0f);
                BoxPart(hinge, "Flap", new Vector3((left ? 1f : -1f) * size.x * 0.25f, 0.004f, 0f), new Vector3(size.x * 0.5f - 0.002f, 0.006f, size.z - 0.004f), packFlap);
            }
            var tape = BoxPart(root, "Tape", new Vector3(0f, size.y + 0.008f, 0f), new Vector3(0.05f, 0.003f, size.z + 0.01f), packTape);
            tape.gameObject.SetActive(false);
            // 앞면 사진 라벨 (흰 테두리 + 사진)
            var label = new GameObject("Label").transform;
            label.SetParent(root, false);
            float ph = Mathf.Min(size.y * 0.72f, size.x * 0.6f);
            label.localPosition = new Vector3(0f, size.y * 0.5f, size.z * 0.5f + 0.002f);
            var frame = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(frame.GetComponent<Collider>());
            frame.name = "Frame"; frame.transform.SetParent(label, false);
            frame.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            frame.transform.localScale = new Vector3(ph * 1.12f, ph * 1.12f, 1f);
            frame.GetComponent<MeshRenderer>().sharedMaterial = UnlitOrLit(new Color(0.97f, 0.96f, 0.92f), 0.1f);
            var pic = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(pic.GetComponent<Collider>());
            pic.name = "Photo"; pic.transform.SetParent(label, false);
            pic.transform.localPosition = new Vector3(0f, 0f, 0.001f);
            pic.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            pic.transform.localScale = new Vector3(ph, ph, 1f);
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            var pm = new Material(sh ? sh : Shader.Find("Unlit/Texture"));
            if (photo) { pm.SetTexture("_BaseMap", photo); pm.mainTexture = photo; }
            pic.GetComponent<MeshRenderer>().sharedMaterial = pm;
            return root;
        }

        static Transform BoxPart(Transform parent, string n, Vector3 pos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.name = n; g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = scale;
            g.GetComponent<MeshRenderer>().sharedMaterial = m;
            return g.transform;
        }

        static Material UnlitOrLit(Color c, float smooth)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth);
            return m;
        }

        /// 제품 사진: 모형을 잠시 하늘 위 빈 곳으로 옮겨(배경 없이) 비스듬히 앞에서 찍고 되돌림
        /// (Unity 6 GPU Resident Drawer 는 옮긴 위치를 다음 프레임에 반영 → 옮기고 두 프레임 기다린 뒤 찍음)
        IEnumerator SnapshotCo(Transform model, Bounds b, System.Action<Texture2D> done)
        {
            var away = new Vector3(0f, 500f, 0f);
            var homePos = model.position;
            model.position += away;
            yield return null; yield return null;
            b.center += away;
            var tex = Snapshot(model, b);
            model.position = homePos;
            done?.Invoke(tex);
        }

        Texture2D Snapshot(Transform model, Bounds b)
        {
            const int res = 256;
            var go = new GameObject("SnapCam (제품 사진)");
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.95f, 0.92f, 0.85f, 1f);
            cam.fieldOfView = 30f; cam.nearClipPlane = 0.01f; cam.farClipPlane = 20f; cam.useOcclusionCulling = false;
            var main = Camera.main;
            var dir = main ? main.transform.position - b.center : Vector3.back; dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.back;
            dir = Quaternion.AngleAxis(-25f, Vector3.up) * dir.normalized;
            dir = (dir + Vector3.up * 0.45f).normalized;
            float dist = b.extents.magnitude / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
            go.transform.position = b.center + dir * dist;
            go.transform.LookAt(b.center);
            // 사진용 조명 (하늘 위 빈 곳은 가게 조명이 안 닿음)
            var lgo = new GameObject("SnapLight");
            lgo.transform.SetParent(go.transform, false);
            lgo.transform.localPosition = new Vector3(0.4f, 0.6f, 0f) * dist * 0.3f;
            var li = lgo.AddComponent<Light>();
            li.type = LightType.Point; li.range = dist * 4f; li.intensity = 4f; li.color = new Color(1f, 0.96f, 0.88f);
            var rt = RenderTexture.GetTemporary(res, res, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            Texture2D tex = null;
            try
            {
                var req = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = rt };
                if (UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(cam, req)) UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, req);
                else cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, res, res), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
            }
            catch (System.Exception e) { Debug.LogWarning("[포장] 제품 사진 실패: " + e.Message); }
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(go);
            return tex;
        }

        /// 1205: 성당 완성 후 부품을 자리(Slot)에 단단히 고정 — 움직이는 모형을 따라가지 못하고 공중에 남던 문제
        static void FreezePlacedPieces(Transform dio)
        {
            if (!dio) return;
            foreach (var rb in dio.GetComponentsInChildren<Rigidbody>(true))
            {
                rb.interpolation = RigidbodyInterpolation.None;
                rb.isKinematic = true; rb.useGravity = false;
                var t = rb.transform;
                if (t.parent && t.parent.name.StartsWith("Slot_")) { t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; }
            }
            Physics.SyncTransforms();
        }

        [Header("1205: 미니어처 수리 마무리")]
        [Tooltip("다 고치면 몇 초 뒤 가게로 자동 귀환 (비행선 · 마을)")] public float autoReturnSeconds = 10f;
        [Tooltip("1205i: 미니어처 수리를 다 마쳤을 때 안내 ({0} = 남은 초)")][TextArea] public string doneReturnText = "수리가 완료되었습니다.\n{0}초 후 자동으로 나가집니다...";

        /// 1205: 마을 집 벽 못 박기 — 공구 가방에서 망치를 꺼내 들어야 태신 못 박기(잡는 키 꾹)가 켜짐.
        ///  망치를 들면 우리 망치는 가방으로 돌려보내고(손에 망치 두 개 안 되게) 태신 망치가 이어받음
        IEnumerator HammerGate(Missions.HouseWallRepair hw)
        {
            if (!hw) yield break;
            var tr = MiniatureTravel.Instance;
            var house = typeof(Missions.HouseWallRepair).GetField("bigHouse", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(hw) as Transform;
            bool ready = false, hinted = false;
            while (hw && !hw.Done && flow && flow.CurrentStage < ShopFlow.Stage.Returned)
            {
                bool active = tr && tr.InMiniature && hw.WallPlaced;
                if (active && !NailStrike.Instance) NailStrike.Begin(hw);   // 1208d: 가방 망치로 조준해서 휘둘러 박기
                if (active && !ready && ToolBag.Holding("망치", "Hammer")) ready = true;   // 1208d: 가방 망치는 손에 그대로 (예전: 놓게 하고 태신 자동 망치로)
                hw.enabled = !active || !NailStrike.Instance;   // 1208d: 태신 그립 자동 망치는 끔 (NailStrike 가 대신)
                if (active && !ready && !hinted && house && Camera.main && Vector3.Distance(Camera.main.transform.position, house.position) < 6f)
                {
                    hinted = true;
                    ToolGate.Hint("망치");
                }
                yield return null;
            }
            if (hw) hw.enabled = true;
        }

        [Header("1205: 성당(미니어처 1) 작업 자리")]
        [Tooltip("성당 받침 가운데가 올 자리 (x·z, 작업대 앞 가장자리에서 약 40cm 안쪽 · 사장님 서는 자리 정면)")] public Vector2 cathedralSpotXZ = new Vector2(-1.62f, 1.05f);
        [Tooltip("성당 정면(문)이 향할 방향 (도) — 270 = 사장님 쪽")] public float cathedralFacingYaw = 270f;
        [Tooltip("흩어진 부품을 성당 양옆에 두 줄로 정리")] public bool tidyCathedralPieces = true;

        /// 1205: 태신 프리팹(수정 안 함)을 놓은 뒤 통째로 돌리고 옮겨, 성당이 반듯하게 사장님을 보게 함 + 부품을 양옆에 가지런히
        void SquareCathedral(Transform root, Transform dio, Transform pieces)
        {
            if (!root || !dio) return;
            // 성당 정면 = 디오라마 -Z. 그 방향이 cathedralFacingYaw 를 보게 회전 (월드 Y 축, 성당 가운데 기준)
            float cur = dio.eulerAngles.y + 180f;
            root.RotateAround(dio.position, Vector3.up, Mathf.DeltaAngle(cur, cathedralFacingYaw + 180f));
            if (RendererBounds(dio, out var b))
                root.position += new Vector3(cathedralSpotXZ.x - b.center.x, 0f, cathedralSpotXZ.y - b.center.z);
            if (!pieces || !tidyCathedralPieces) return;
            var list = new System.Collections.Generic.List<Transform>();
            foreach (Transform p in pieces) list.Add(p);
            list.Sort((x, y) => string.CompareOrdinal(x.name, y.name));
            // 사장님 기준 왼쪽(-Z)·오른쪽(+Z)에 두 줄씩. 앞줄은 작업대 가장자리 가까이
            var face = Quaternion.Euler(0f, cathedralFacingYaw + 180f, 0f);  // 성당 정면(-Z)이 향하는 방향 = 사장님 쪽
            Vector3 toUser = face * Vector3.forward, side = face * Vector3.right;
            float halfW = RendererBounds(dio, out var db) ? Mathf.Max(Mathf.Abs(Vector3.Dot(db.extents, side)), 0.25f) : 0.3f;
            var center = new Vector3(cathedralSpotXZ.x, 0f, cathedralSpotXZ.y);
            int half = (list.Count + 1) / 2;
            for (int i = 0; i < list.Count; i++)
            {
                bool left = i < half; int k = left ? i : i - half;
                int col = k / 2, row = k % 2;
                float s = (halfW + 0.1f + col * 0.14f) * (left ? -1f : 1f);
                var pos = center + side * s + toUser * (0.16f - row * 0.18f);
                var t = list[i];
                t.position = new Vector3(pos.x, t.position.y, pos.z);
            }
        }

        static bool RendererBounds(Transform t, out Bounds b)
        {
            b = default; bool any = false;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any;
        }

        IEnumerator RunTaesin(int fromScene = 1)
        {
            // ---------------- S1 손님 1 · a 성당 ----------------
            var catPf = Resources.Load<GameObject>(Missions.CathedralRepairBoot.PrefabPath);
            if (catPf && fromScene <= 1)
            {
                Step = "S1 손님 1 입장";
                yield return Deliver(customerA, parcelA, linesA);
                Step = "S1 상자를 작업 부스로";
                yield return CarryToBench(parcelA);
                // 성당은 작업대 기준 자리에 놓임. 수리 스크립트는 언박싱이 끝난 뒤에 시작 (흩어진 부품 자리를 그때 기억함)
                var go = Instantiate(catPf, bench.position, bench.rotation);
                go.name = catPf.name + " (스토리 v2)";
                var rep = go.GetComponent<Missions.AssemblyRepair>();
                rep.enabled = false;
                Cathedral = rep;
                var dio = go.transform.Find("Diorama (성당)"); if (!dio) dio = go.transform;
                var pieces = go.transform.Find("Pieces (흩어진 부품)");
                SquareCathedral(go.transform, dio, pieces);   // 1205: 반듯하게, 손 닿는 작업 자리로
                if (pieces) pieces.gameObject.SetActive(false);
                if (pieces) yield return null;
                var land = new GameObject("Land_Cathedral").transform;
                land.SetParent(transform, false); land.SetPositionAndRotation(dio.position, dio.rotation);
                parcelA.HideContents(dio);
                yield return parcelA.Unpack(dio, land);
                if (pieces) yield return PopInPieces(pieces);
                bool done = false;
                rep.onCompleted.AddListener(() => done = true);
                Step = "S1 성당 수리";
                rep.enabled = true;
                // 1205: 장미창(작은 유리 부품)은 핀셋으로 — 공구 가방 연계
                foreach (var ap in go.GetComponentsInChildren<Missions.AssemblyPiece>(true))
                    if (ap.name.Contains("장미창")) ToolGate.Require(ap.GetComponent<XRGrabInteractable>(), "핀셋", "핀셋", "Tweezers");
                RepairFasten.Instance.SetupCathedral(rep);   // 1208: 장미창 = 핀셋 들고 집기 → 끼움 → 핀셋 끝 대고 트리거로 고정 → 다음 장미창
                if (minimalRepairText)
                {
                    // 1208c: 한 줄만 — 나머지는 흰 자리·하늘색/금색 발광·레이저 색으로, 실수·막힘 때만 짧게
                    SayAt("흩어진 부품을\n흰 자리에 끼우세요", dio.position, 0.85f);
                    StartCoroutine(StallHint(() => !done && !rep.Done && Cathedral == rep,
                        () => rep.Next * 10 + ActiveFasteners(),
                        () =>
                        {
                            var fh = FastenHint(); if (fh != null) return fh;
                            return "금색으로 빛나는 부품을\n흰 자리에 끼워요";
                        }, stallRepairSeconds));
                }
                else SayAt("흰색으로 보이는 자리에\n흩어진 성당 부품을 차례로 끼우세요.\n맞는 부품을 가까이 들면 하늘색,\n헷갈리면 끼울 부품이 금색으로 빛나요.\n(장미창: 핀셋을 든 채로 집어 끼운 뒤\n핀셋 끝을 대고 트리거로 고정)", dio.position, 0.85f);   // 1205c: README_A_건물 튜토리얼 표시
                while (!done && !rep.Done) yield return null;
                yield return new WaitForSeconds(0.6f);
                FreezePlacedPieces(dio);   // 1205: 끼운 부품이 공중에 남지 않게
                if (minimalRepairText) { if (panel) panel.Hide(); RepairCue.Burst(dio.position + Vector3.up * 0.35f, 1.6f); }   // 1208c: 완료 = 반짝임·소리
                else SayAt("완료: " + nameA + " 수리 완료!", dio.position, 0.85f);
                yield return new WaitForSeconds(2.5f);
                if (panel) panel.Hide();
                Step = "S1 포장";
                yield return RepackAndShelve(dio, shelfSpotA, nameA, 0, () => Step = "S1 진열");
                Step = "S1 완료";
                yield return BetweenCustomers();
            }

            // ---------------- S2 손님 2 · b 비행선 ----------------
            if (Resources.Load<GameObject>(Missions.AirshipRepair.PrefabPath) && fromScene <= 2)
            {
                Step = "S2 손님 2 입장";
                yield return Deliver(customerB, parcelB, linesB);
                Step = "S2 상자를 작업 부스로";
                yield return CarryToBench(parcelB);
                yield return parcelB.Unpack(null, null);
                Missions.AirshipRepair.Begin(bench, flow ? flow.carrier.transform : null);
                var air = Missions.AirshipRepair.Instance;
                if (air)
                {
                    AirshipModel = air.model ? air.model : air.transform;
                    Step = "S2 비행선 안으로";
                    // 1205c (README 모형 B): 곤돌라 옆 노란 표시 → 바로 안으로 (오프닝에서 공구 가방을 챙겼으므로 드라이버 조건 없음)
                    ToolInventory.GiveScrewdriver();
                    air.autoReturnDelay = autoReturnSeconds;   // 1205: 다 고치면 10초 뒤 자동 귀환 (안내 문구에 숫자가 들어감)
                    air.waitText = doneReturnText; air.countText = doneReturnText;   // 1205i: "수리가 완료되었습니다. 10초 후 자동으로 나가집니다..."
                    if (minimalRepairText)   // 1208c: 글 없이 노란 표시만 — 안 들어가면 그때 한 줄
                        StartCoroutine(StallHint(() => !Missions.AirshipRepair.Inside && air, () => 0, () => "곤돌라 옆 노란 표시에\n손을 대요", stallPortalSeconds));
                    else SayAt("곤돌라 옆 노란 표시에 손을 대면\n작아져서 비행선 안으로 들어가요.", BenchTop, 0.8f);
                    while (!Missions.AirshipRepair.Inside) yield return null;
                    if (panel) panel.Hide();
                    Step = "S2 내부 수리";
                    // 1205f: 장착 → 공구 들기 → 공구로 조이기 → 수리 완료 (레버 = 펜치, 조타 핸들 = 드라이버, 톱니 = 스패너)
                    if (air.InteriorRepair) RepairFasten.Instance.SetupAirship(air.InteriorRepair);
                    yield return new WaitForSeconds(5.5f);   // 태신 "비행선 안에 들어왔어요!" 안내 뒤에
                    if (minimalRepairText)
                    {
                        // 1208c: 글 없음 — 볼트 위에 공구 이름이 뜸. 막히면 상황에 맞는 한 줄
                        var ir = air.InteriorRepair;
                        StartCoroutine(StallHint(() => air && !air.Done && Missions.AirshipRepair.Inside,
                            () => (ir ? ir.PlacedCount : 0) * 10 + ActiveFasteners(),
                            () => FastenHint() ?? "빠진 부품을 흰 자리에 끼워요", stallRepairSeconds));
                    }
                    else if (!air.Done) Say("빠진 레버 · 조타 핸들 · 톱니를 흰색 자리에 끼운 뒤\n노란 볼트를 공구로 조여 주세요 (순서 상관없음).\n휜 레버 = 펜치로 펴고 망치로 박기 · 조타 핸들 = 드라이버 · 톱니 = 스패너\n(공구 가방 = 왼손 Y)");
                    while (!air.Done) yield return null;
                    yield return ReturnCountdown(() => Missions.AirshipRepair.Inside);   // 1205i: "수리가 완료되었습니다. 10초 후 자동으로 나가집니다..."
                    if (panel) panel.Hide();
                    Step = "S2 귀환";
                    while (Missions.AirshipRepair.Inside || Missions.AirshipRepair.Busy) yield return null;
                    // README: 가게로 돌아오면 작업대 모형 프로펠러가 도는 걸 4초 보여 줌 → 그 장면은 살리고,
                    // 태신 흐름이 비행선을 치우고 중세마을 1 로 넘어가기 직전에만 멈춤 (비행선은 포장해서 진열)
                    if (!minimalRepairText) SayAt("고친 비행선의 프로펠러가 돌아요!", AirshipModel ? AirshipModel.position : BenchTop, 0.6f);   // 1208c: 최소 안내면 글 없음 (프로펠러가 도는 게 보임)
                    yield return new WaitForSeconds(Mathf.Max(1.5f, air.showSpinSeconds) - 0.4f);
                    if (panel) panel.Hide();
                    air.StopAllCoroutines();
                    air.enabled = false;
                    if (AirshipModel) AirshipModel.localScale = Vector3.one * Mathf.Max(AirshipModel.localScale.x, 0.01f);
                    yield return new WaitForSeconds(0.6f);
                    Step = "S2 포장";
                    yield return RepackAndShelve(AirshipModel, shelfSpotB, nameB, 1, () =>
                    {
                        Step = "S2 진열";
                        // 1205d: 비행선 받침 스탠드(기둥·받침판)는 모형 밖에 있어 작업대에 남았음 → 비행선 전체를 치움
                        if (air) air.gameObject.SetActive(false);
                    });
                }
                Step = "S2 완료";
                yield return BetweenCustomers();
            }

            // ---------------- S3 손님 3 · 중세마을 1 (작업대 마을) ----------------
            if (flow && flow.parcel && flow.carrier && fromScene <= 3)
            {
                Step = "S3 손님 3 입장";
                yield return Deliver(customerC ? customerC : customerA, flow.parcel, linesTown);
                Step = "S3 상자를 작업 부스로";
                flow.StoryBeginTown();
                SayAt("상자를 작업 부스의\n빛나는 자리로 옮기세요.", BenchTop, 0.6f);   // 1208b: 작업대 위
                while (flow.CurrentStage < ShopFlow.Stage.OnBench) yield return null;
                // 1205c (태신 README): ① 거인 수리 — 큰 몸으로 작업대 모형을 고쳐야 작은 몸이 지나갈 수 있음
                var sbr = FindAnyObjectByType<Missions.StoneBridgeRepair>();
                var hw = FindAnyObjectByType<Missions.HouseWallRepair>();
                if ((sbr && !sbr.Done) || (hw && !hw.WallPlaced))
                {
                    Step = "S3 거인 수리";
                    yield return new WaitForSeconds(1.2f);
                    if (minimalRepairText)
                    {
                        SayAt("다리 조각과 집 벽을\n제자리에 끼우세요", BenchTop, 0.8f);   // 1208c: 한 줄
                        StartCoroutine(StallHint(() => ((sbr && !sbr.Done) || (hw && !hw.WallPlaced)) && flow.CurrentStage < ShopFlow.Stage.Inside,
                            () => (sbr ? sbr.PlacedCount : 0) * 10 + (hw && hw.WallPlaced ? 1 : 0),
                            () => sbr && !sbr.Done ? (sbr.PlacedCount < 2 ? "다리는 양쪽 조각을 먼저 끼우고\n가운데를 끼워요" : "가운데 다리 조각을 끼워요")
                                                   : "떨어진 집 벽을 제자리에 끼워요", stallRepairSeconds));
                    }
                    else SayAt("마을 다리가 끊기고 집 벽이 떨어졌어요.\n작업대 앞쪽의 다리 조각 3개와 집 벽을\n모형 제자리에 끼우세요. (가운데 다리는 양쪽 먼저)", BenchTop, 0.8f);
                    bool saidBridge = false, saidWall = false;
                    while (((sbr && !sbr.Done) || (hw && !hw.WallPlaced)) && flow.CurrentStage < ShopFlow.Stage.Inside)
                    {
                        if (sbr && sbr.Done && !saidBridge) { saidBridge = true; ShopSfx.Play(ShopSfx.Success, 0.5f); }
                        if (hw && hw.WallPlaced && !saidWall) { saidWall = true; ShopSfx.Play(ShopSfx.Success, 0.5f); }
                        yield return null;
                    }
                    if (panel) panel.Hide();
                    yield return new WaitForSeconds(1f);
                }
                // ② 소인 수리 — 작아져서 마을 안으로
                Step = "S3 마을 안으로";
                if (minimalRepairText)   // 1208c: 글 없이 노란 표시만 — 안 들어가면 그때 한 줄
                    StartCoroutine(StallHint(() => flow.CurrentStage < ShopFlow.Stage.Inside, () => 0, () => "성문 앞 노란 표시에\n손을 대요", stallPortalSeconds));
                else SayAt("이제 작아져서 마을 안을 고쳐요.\n성문 앞 노란 표시에 손을 대면 들어가요.\n(광장 석상 · 집 벽 못 4개)", BenchTop, 0.8f);
                while (flow.CurrentStage < ShopFlow.Stage.Inside) yield return null;
                if (panel) panel.Hide();
                Step = "S3 마을 수리";
                ArmVillageReturn();                        // 1205·1205i·1208g: 다 고치면 "수리 완료! 10초 뒤에 나갑니다" → 10초 뒤 자동 귀환
                StartCoroutine(HammerGate(hw));            // 1205: 못 박기는 공구 가방의 망치를 꺼내 들어야
                RepairFasten.Instance.SetupStatue(FindAnyObjectByType<Missions.StatueRepair>());   // 1205f: 석상 부품은 끼운 뒤 스패너로 조이기
                if (minimalRepairText)
                {
                    // 1208c: 마을 안 막힘 도움 (석상 → 스패너 볼트, 집 벽 → 망치 못)
                    var st = FindAnyObjectByType<Missions.StatueRepair>();
                    var trv = MiniatureTravel.Instance;
                    StartCoroutine(AfterEnter(trv, StallHint(() => flow.CurrentStage < ShopFlow.Stage.Returned && trv && (trv.InMiniature || trv.Busy) && !((!st || st.Done) && (!hw || hw.Done)),
                        () => (st ? st.PlacedCount : 0) * 100 + (hw ? hw.NailedCount : 0) * 10 + ActiveFasteners(),
                        () =>
                        {
                            var fh = FastenHint(); if (fh != null) return fh;
                            if (st && !st.Done) return "광장 석상의 떨어진 조각을\n제자리에 끼워요";
                            if (hw && !hw.Done) return ToolBag.Holding("망치", "Hammer") ? "튀어나온 못 머리를\n망치로 힘껏 내리쳐요" : RepairCue.NeedTool("망치");
                            return null;
                        }, stallRepairSeconds)));
                }
                while (flow.CurrentStage < ShopFlow.Stage.Returned) yield return null;
                // 1205: 카운터의 큰 상자 대신, 다른 제품처럼 작은 상자로 포장해서 완료 진열장 가운데 칸으로
                yield return new WaitForSeconds(1.5f);
                if (flow.counterSpotMarker) flow.counterSpotMarker.SetActive(false);
                var town = flow.carrier.GetComponent<DioramaCarry>();
                if (town) town.SetGrabbable(false);
                Step = "S3 포장";
                yield return RepackAndShelve(flow.carrier.transform, shelfSpotC ? shelfSpotC : shelfSpotA, "중세마을", 2, () => Step = "S3 진열");
            }
            Step = "S3 완료";
            yield return new WaitForSeconds(1.2f);
            Running = false;
        }

        /// 1204b: 태신 성당 부품 등장. 부품은 중력 받는 Rigidbody 라서 작게 시작해 커지면 얇은 작업대 상판을 뚫고
        /// 바닥으로 떨어졌음 (AssemblyRepair 는 켜질 때 그 자리를 '처음 자리'로 기억 → 영영 작업대에 안 돌아옴).
        /// → 커지는 동안 물리를 멈추고, 프리팹에 놓인 자리 그대로 되돌린 뒤 물리를 다시 켬
        IEnumerator PopInPieces(Transform root)
        {
            var bodies = root.GetComponentsInChildren<Rigidbody>(true);
            var kin = new bool[bodies.Length];
            var pos = new Vector3[bodies.Length]; var rot = new Quaternion[bodies.Length];
            for (int i = 0; i < bodies.Length; i++)
            {
                kin[i] = bodies[i].isKinematic;
                pos[i] = bodies[i].transform.localPosition; rot[i] = bodies[i].transform.localRotation;
                bodies[i].isKinematic = true;
            }
            yield return PopIn(root);
            for (int i = 0; i < bodies.Length; i++)
            {
                var b = bodies[i]; if (!b) continue;
                b.transform.localPosition = pos[i]; b.transform.localRotation = rot[i];
                b.isKinematic = kin[i];
                if (!b.isKinematic) { b.linearVelocity = Vector3.zero; b.angularVelocity = Vector3.zero; }
            }
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
        }

        IEnumerator PopIn(Transform t)
        {
            var s = t.localScale;
            t.localScale = s * 0.01f;
            t.gameObject.SetActive(true);
            ShopSfx.Play(ShopSfx.PowerUp, 0.5f);
            for (float k = 0f; k < 0.35f; k += Time.deltaTime) { t.localScale = s * Mathf.SmoothStep(0.01f, 1f, k / 0.35f); yield return null; }
            t.localScale = s;
        }

        /// 진열 자리: 모형 바닥이 선반 위에 닿고, 모형 가운데가 자리 가운데에 오도록 맞춘 자리 (모형의 피벗이 어디에 있든)
        Transform Seat(Transform t, Transform spot)
        {
            if (!t || !spot) return spot;
            var rs = t.GetComponentsInChildren<Renderer>();
            bool any = false; Bounds b = new Bounds(t.position, Vector3.zero);
            foreach (var r in rs) { if (!r.enabled || r is ParticleSystemRenderer) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            if (!any) return spot;
            var c = t.InverseTransformPoint(b.center);
            var lowY = t.InverseTransformPoint(b.min).y;
            var ls = t.lossyScale;
            var seat = new GameObject("Seat_" + spot.name).transform;
            seat.SetParent(transform, false);
            seat.rotation = spot.rotation;
            seat.position = spot.position - spot.rotation * Vector3.Scale(new Vector3(c.x, lowY, c.z), ls) + Vector3.up * 0.005f;
            return seat;
        }

        IEnumerator CarryToBench(ParcelBox parcel)
        {
            var carry = parcel.GetComponent<DioramaCarry>();
            carry.allowedSpot = "Bench";
            carry.SetGrabbable(true);
            if (flow && flow.benchSpotMarker) flow.benchSpotMarker.SetActive(true);
            SayAt("상자를 작업 부스의\n빛나는 자리로 옮기세요.", BenchTop, 0.6f);
            bool placed = false;
            UnityAction<string> h = s => { if (s == "Bench") placed = true; };
            carry.onPlaced.AddListener(h);
            while (!placed) yield return null;
            carry.onPlaced.RemoveListener(h);
            carry.SetGrabbable(false);
            if (flow && flow.benchSpotMarker) flow.benchSpotMarker.SetActive(false);
            if (panel) panel.Hide();
        }

        IEnumerator HandRepair(MiniatureKit k, string name)
        {
            k.BeginHand();
            SayAt("주황색은 손으로 고칠 수 있는 곳입니다.\n" + name + " 모형의 떨어진 조각을\n제자리에 끼우세요.", k.transform.position, 0.7f);
            while (!k.HandDone) { k.RefreshMarkers(); yield return null; }
            yield return new WaitForSeconds(0.25f);
            Fixed(k, name);
            yield return new WaitForSeconds(2.5f);
        }

        void Fixed(MiniatureKit k, string name)
        {
            k.MarkHandFixed();
            ShopSfx.Play(ShopSfx.PowerUp, 0.6f); ShopSfx.Play(ShopSfx.Success, 0.8f);
            XRFeedback.PulseBoth(0.6f, 0.15f);
            if (panel) panel.PinFacing(k.transform.position + Vector3.up * 0.7f, BenchFace);   // 1208d
            Say("완료: " + name + " 수리 완료!");
        }

        /// 노란 곳(손으로 못 고치는 곳) → 포탈 → 미니어처 안 수리 → 귀환
        IEnumerator ShrinkRepair(MiniatureKit b, string s, string name)
        {
            var tr = MiniatureTravel.Instance;
            if (b.shrinkTarget)
            {
                Step = s + " 노란 곳에 손 대 보기";
                shrinkTouched = false;
                if (b.shrinkMarker) b.shrinkMarker.SetActive(true);
                Say("노란색은 너무 작아서\n손으로는 고칠 수 없는 곳입니다.\n손을 대 보세요.");
                while (!shrinkTouched) { if (HandNear(b.shrinkTarget, touchRadius)) shrinkTouched = true; yield return null; }
                ShopSfx.Play(ShopSfx.Fail, 0.7f);
                XRFeedback.PulseBoth(0.8f, 0.12f);
                yield return new WaitForSeconds(0.5f);
            }
            if (!b.HasInside) { b.MarkInsideFixed(); yield break; }
            Step = s + " 포탈";
            Say("포탈에 손을 대면 작아져서\n안으로 들어갈 수 있습니다.");
            yield return WaitPortal(portal);
            Step = s + " 진입";
            if (panel) panel.Hide();
            if (tr) yield return tr.FadeTo(0f, 1f, 0.7f);
            if (portal) portal.gameObject.SetActive(false);
            b.interiorRoot.gameObject.SetActive(true);
            var e = b.interiorEntry ? b.interiorEntry : b.interiorRoot;
            if (tr) tr.PlacePlayer(e.position, e.eulerAngles.y);
            yield return new WaitForSeconds(0.4f);
            if (tr) yield return tr.FadeTo(1f, 0f, 0.7f);
            Step = s + " 내부 수리";
            b.BeginInside();
            Say("안쪽의 빠진 부품을 끼우세요.");
            while (!b.InsideDone) { b.RefreshMarkers(true); yield return null; }
            yield return new WaitForSeconds(0.25f);
            b.MarkInsideFixed();
            ShopSfx.Play(ShopSfx.PowerUp, 0.6f); ShopSfx.Play(ShopSfx.Success, 0.8f);
            XRFeedback.PulseBoth(0.6f, 0.15f);
            Step = s + " 귀환 포탈";
            Say("완료: " + name + " 수리 완료!\n포탈로 돌아가세요.");
            yield return WaitPortal(b.exitPortal);
            if (panel) panel.Hide();
            if (tr) yield return tr.FadeTo(0f, 1f, 0.7f);
            b.interiorRoot.gameObject.SetActive(false);
            if (tr && standPoint) tr.PlacePlayer(standPoint.position, standPoint.eulerAngles.y);
            yield return new WaitForSeconds(0.4f);
            if (tr) yield return tr.FadeTo(1f, 0f, 0.7f);
        }

        IEnumerator ShelveOne(Transform k, Transform spot, string name)
        {
            bool placed = false;
            MakeCarriable(k, Seat(k, spot), () => placed = true);
            ShelfMark(spot, null);
            if (shelfMarker)
            {
                // 큰 모형(태신 성당·비행선)은 표시도 모형 크기로
                var rs = k.GetComponentsInChildren<Renderer>(); bool any = false; Bounds b = default;
                foreach (var r in rs) { if (!r.enabled) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
                var mg = shelfMarker.GetComponent<MarkerGlow>();
                if (any && mg && b.size.y > 0.38f)
                {
                    mg.size = new Vector3(Mathf.Max(b.size.x, b.size.z) + 0.1f, b.size.y + 0.05f, Mathf.Min(b.size.x, b.size.z) + 0.1f);
                    shelfMarker.transform.position = spot.position + Vector3.up * (b.size.y * 0.5f);
                }
            }
            SayShelf("고친 " + name + " 모형을\n카운터 밖 수리 완료 선반의\n빛나는 자리에 올려 두세요.", spot.position);   // 1208b: 진열장 앞
            while (!placed) yield return null;
            if (shelfMarker) shelfMarker.SetActive(false);
            if (panel) panel.Hide();
            ShopSfx.Play(ShopSfx.Success, 0.7f);
            yield return new WaitForSeconds(1.2f);
        }

        void ShelfMark(Transform s1, Transform s2)
        {
            if (!shelfMarker || !s1) return;
            var mg = shelfMarker.GetComponent<MarkerGlow>();
            var p = s2 ? (s1.position + s2.position) * 0.5f : s1.position;
            float w = s2 ? Mathf.Abs(s1.position.x - s2.position.x) + 0.6f : 0.62f;
            shelfMarker.transform.position = p + Vector3.up * 0.2f;
            if (mg) mg.size = new Vector3(w, 0.4f, 0.45f);
            shelfMarker.SetActive(true);
        }

        IEnumerator BetweenCustomers()
        {
            if (counter) SayAt("잠시 후 다음 손님이 와요.\n카운터 쪽으로 돌아가 볼까요?", counter.position, 1.2f, CounterFace);   // 1208b: 카운터 위
            else Say("잠시 후 다음 손님이 와요.\n카운터 쪽으로 돌아가 볼까요?");
            yield return new WaitForSeconds(3.5f);
            if (panel) panel.Hide();
            yield return new WaitForSeconds(1f);
        }

        void Say(string s) { if (panel) panel.Show(s); }

        /// 1205i: 미니어처 수리를 다 마치면 안내창으로 "수리가 완료되었습니다. N초 후 자동으로 나가집니다..." (1초마다 숫자 줄어듦)
        ///  (태신 스크립트의 같은 안내는 화면 글자창이 꺼져 있어(hideTextUi) 안 보였음 → 안내창으로 띄움)
        IEnumerator ReturnCountdown(System.Func<bool> stillInside)
        {
            if (minimalRepairText)
            {
                // 1208c: 모든 미니어처 안 수리 완료 → "수리 완료! 10초 뒤에 나갑니다" 한 번 띄워 나갈 때까지 유지 (숫자 갱신 없음)
                //  1208g: 다른 안내가 떠 있던 자리(멀리)에 그대로 바뀌지 않게, 닫았다가 지금 눈앞에 새로 띄움
                if (panel) { panel.Hide(); panel.ShowFor(string.Format(returnSoonText, Mathf.RoundToInt(autoReturnSeconds)), autoReturnSeconds + 2f); }
                while (stillInside()) yield return null;
                if (panel) panel.Hide();
                yield break;
            }
            float end = Time.time + autoReturnSeconds;
            int shown = -1;
            while (stillInside() && Time.time < end + 0.5f)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(end - Time.time));
                if (n != shown) { shown = n; Say(string.Format(doneReturnText, n)); }
                yield return null;
            }
            if (panel) panel.Hide();
        }

        /// 1208g: 마을(S3) 자동 귀환 준비 — 태신 Village1AutoReturn 의 시간·문구를 맞추고, 다 고치면 안내창에
        ///  "수리 완료! 10초 뒤에 나갑니다" (S2 비행선과 같은 창·문구). 스토리 S3 · Shift+F9 마을 시연 둘 다 부름
        public void ArmVillageReturn()
        {
            var ret = FindAnyObjectByType<Missions.Village1AutoReturn>(FindObjectsInactive.Include);
            //  태신 Village1AutoReturn 은 완료 후 6.5초 쉬고 delay 를 셈 → 안내("10초 뒤")와 실제 귀환 시각을 맞춤
            if (ret) { ret.delay = Mathf.Max(1f, autoReturnSeconds - villageReturnLead); ret.waitText = doneReturnText; ret.countText = doneReturnText; }
            if (villageCountdown != null) StopCoroutine(villageCountdown);
            villageCountdown = StartCoroutine(VillageDoneCountdown());
        }
        Coroutine villageCountdown;

        IEnumerator VillageDoneCountdown()
        {
            var tr = MiniatureTravel.Instance;
            // 1208c: 단계가 Inside 가 된 직후엔 아직 이동 연출 중(InMiniature=false) → 실제로 들어갈 때까지 기다림 (예전엔 여기서 바로 끝나 마을 귀환 안내가 안 떴음)
            float waitIn = Time.time + 15f;
            while (tr && !tr.InMiniature && Time.time < waitIn) yield return null;
            var w = flow ? (flow.Active ? flow.Active : flow.World) : null;
            // 1208g: 태신 자동 귀환(Village1AutoReturn)과 같은 신호(세계 수리 완료 이벤트)도 같이 봄
            bool fired = false;
            System.Action<RepairWorld> h = x => { if (!w || x == w) fired = true; };
            RepairWorld.WorldCompleted += h;
            while (tr && tr.InMiniature && !fired && !(w && w.Completed)) yield return null;
            RepairWorld.WorldCompleted -= h;
            if (tr && tr.InMiniature)
            {
                Debug.Log("[PlanTutorial] S3 마을 수리 완료 → 귀환 안내 (" + Mathf.RoundToInt(autoReturnSeconds) + "초)");
                yield return ReturnCountdown(() => tr.InMiniature);
            }
        }
        [Tooltip("1208g: 태신 마을 자동 귀환이 완료 후 먼저 쉬는 시간(초). 귀환까지 = 이 값 + delay")] public float villageReturnLead = 6.5f;
        /// 안내를 이 자리 위에 고정해서 띄움 (높이는 읽기 편한 1.3~2.3m 로 맞춤)
        ///  1208d: 방향도 오브젝트 기준 — face 를 안 주면 작업대 정면(사장님 서는 쪽). 사용자가 어디 있든 같은 자리·같은 각도
        void SayAt(string s, Vector3 near, float above = 0.5f, Vector3? face = null)
        {
            if (!panel) return;
            var p = near + Vector3.up * above; p.y = Mathf.Clamp(p.y, 1.3f, 2.3f);
            panel.PinFacing(p, face ?? BenchFace); panel.Show(s);
        }

        [Header("1208d: 대화창 방향 (오브젝트 기준, 대상 forward 를 몇 도 돌린 쪽을 봄)")]
        [Tooltip("작업대 (forward=+Z → 90 = +X, 사장님 서는 쪽). 작업대·미니어처 안내")] public float benchFaceYaw = 90f;
        [Tooltip("카운터 (forward 가 사장님 쪽 → 0)")] public float counterFaceYaw = 0f;
        [Tooltip("진열장 (Shelf_A forward=-Z 벽 쪽 → 180 = 가게 안쪽)")] public float shelfFaceYaw = 180f;
        [Tooltip("손님 (손님이 바라보는 방향 = 0)")] public float customerFaceYaw = 0f;
        Vector3 BenchFace => bench ? MessagePanel.FaceOf(bench, benchFaceYaw) : Vector3.right;
        Vector3 CounterFace => counter ? MessagePanel.FaceOf(counter, counterFaceYaw) : Vector3.left;
        Vector3 ShelfFace => shelfSpotA ? MessagePanel.FaceOf(shelfSpotA, shelfFaceYaw) : Vector3.forward;
        Vector3 CustomerFace(SimpleNPC npc)
        {
            var f = npc ? MessagePanel.FaceOf(npc.transform, customerFaceYaw) : CounterFace;
            return Vector3.Dot(f, CounterFace) < -0.3f ? CounterFace : f;   // 손님이 등을 돌린 순간(나가는 중 등)엔 카운터 기준
        }
        Vector3 BenchTop => flow && flow.benchSpotMarker ? flow.benchSpotMarker.transform.position : (bench ? bench.position + Vector3.up * 0.9f : transform.position);

        // ------------------------------------------------------------------
        IEnumerator WaitPortal(PortalGate p)
        {
            if (!p) yield break;
            bool hit = false;
            if (p.onTouched == null) p.onTouched = new UnityEvent();
            UnityAction h = () => hit = true;
            p.onTouched.AddListener(h);
            p.gameObject.SetActive(true);
            while (!hit) yield return null;
            p.onTouched.RemoveListener(h);
        }

        IEnumerator Deliver(SimpleNPC npc, ParcelBox parcel, string[] lines)
        {
            if (!npc || !parcel) yield break;
            var carry = parcel.GetComponent<DioramaCarry>();
            var ct = npc.transform;
            if (outside) ct.SetPositionAndRotation(outside.position, outside.rotation);
            var full = ct.localScale;
            ct.localScale = full * 0.01f;
            npc.gameObject.SetActive(true);
            parcel.gameObject.SetActive(true);
            carry.SetGrabbable(false);
            npc.Carry(parcel.transform, carryOffset);
            for (float t = 0f; t < 0.4f; t += Time.deltaTime) { ct.localScale = full * Mathf.SmoothStep(0.01f, 1f, t / 0.4f); yield return null; }
            ct.localScale = full;
            yield return new WaitForSeconds(0.4f);
            // 1204b: 밖 → 문 앞 → 문 → 카운터 앞까지 멈추지 않고 둥글게 이어 걷기 (문은 다가오면 미리 열림)
            var path = new System.Collections.Generic.List<Vector3>();
            if (approach != null) foreach (var wp in approach) if (wp) path.Add(wp.position);
            if (door) path.Add(door.position);
            if (counter) path.Add(counter.position);
            StartCoroutine(DoorForCustomer(npc));   // 1205l: 다가오면 문 열고(종) → 들어와 지나가면 문 닫음
            yield return npc.WalkPath(path, counter ? counter.eulerAngles.y : (float?)null);
            // 1204l: 인사 생략 → 카운터를 보고 바로 상자를 내려놓음
            if (counter) yield return npc.FacePoint(npc.transform.position + Quaternion.Euler(0f, counter.eulerAngles.y, 0f) * Vector3.forward);
            // 카운터에 내려놓기: 몸을 숙이고 두 손으로 상자를 밀어 놓은 뒤 손을 뗌
            npc.HandOff();
            yield return carry.MoveTo("Counter", 0.9f, false);
            yield return new WaitForSeconds(0.15f);
            npc.LetGo();
            yield return new WaitForSeconds(0.4f);
            bool ok = false;
            if (panel) { panel.PinFacing(DialogPoint(npc), CustomerFace(npc)); panel.ShowList(lines, () => ok = true); } else ok = true;
            while (!ok) yield return null;
            ShopSfx.Play(ShopSfx.Accept, 0.8f);
            StartCoroutine(Leave(npc));
        }

        /// 1204b: 손님이 문 가까이(2.6m) 오면 걸음을 멈추지 않게 문을 미리 열고 종을 울림
        /// 1205l: 손님이 문을 지나갈 때 — 2.6m 안으로 오면 문을 열고(문 소리·종), 문을 지나 1.8m 넘게 멀어지면 문을 닫음
        ///  (사장님이 문 가까이 서 있으면 닫지 않고 기다림, 20초 넘게 못 지나가면 그만둠)
        IEnumerator DoorForCustomer(SimpleNPC npc)
        {
            var d = flow ? flow.door : null;
            if (!door || !d || !npc) yield break;
            System.Func<float> dist = () => npc ? Vector3.Distance(Flat(npc.transform.position), Flat(door.position)) : 99f;
            float t0 = Time.time;
            while (npc && npc.gameObject.activeInHierarchy && dist() > 2.6f && Time.time - t0 < 30f) yield return null;
            if (!npc || !npc.gameObject.activeInHierarchy) yield break;
            if (!d.IsOpen) { while (d.Busy) yield return null; d.Open(); }
            else ShopSfx.PlayAt(ShopSfx.DoorBell, door.position + Vector3.up * 2f, 0.8f);
            t0 = Time.time;
            while (npc && npc.gameObject.activeInHierarchy && dist() > 0.9f && Time.time - t0 < 20f) yield return null;   // 문턱까지
            while (npc && npc.gameObject.activeInHierarchy && dist() < 1.8f && Time.time - t0 < 20f) yield return null;   // 지나감
            var cam = Camera.main;
            float wait = 0f;
            while (cam && Vector3.Distance(Flat(cam.transform.position), Flat(door.position)) < 1.2f && wait < 10f) { wait += Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(0.3f);
            while (d.Busy) yield return null;
            if (d.IsOpen) d.Close();
        }

        IEnumerator OpenDoorWhenNear(SimpleNPC npc)
        {
            if (!door) yield break;
            while (npc && Vector3.Distance(Flat(npc.transform.position), Flat(door.position)) > 2.6f) yield return null;
            if (flow && flow.door && !flow.door.IsOpen) flow.door.Open();   // 1205: 종소리는 문이 열리면서 문 자리에서 남 (ShopDoor)
            else ShopSfx.Play(ShopSfx.DoorBell, 0.9f);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        [Header("1208b: 대화창 자리 (오브젝트 기준 고정)")]
        [Tooltip("손님 머리 위 높이 (m)")] public float dialogAboveHead = 0.35f;
        [Tooltip("진열장 앞으로 떨어진 거리 (m)")] public float shelfPanelFront = 0.4f;

        /// 1208b: 손님 대사창 자리 = 손님 머리 위 약 0.35m (월드 고정, 사용자 쪽으로 yaw 만 맞춤 — MessagePanel)
        Vector3 DialogPoint(SimpleNPC npc)
        {
            float top = npc.transform.position.y + 1.75f;
            bool any = false;
            foreach (var r in npc.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (!any) { top = r.bounds.max.y; any = true; } else top = Mathf.Max(top, r.bounds.max.y);
            }
            // 들고 있는 상자 등은 머리보다 낮으니 최댓값 = 머리끝. 너무 낮거나 높게 잡히면 보정
            top = Mathf.Clamp(top, npc.transform.position.y + 1.2f, npc.transform.position.y + 2.1f);
            var p = npc.transform.position; p.y = top + dialogAboveHead;
            return p;
        }

        /// 1208b: 진열 안내 자리 = 진열 자리 앞(사용자 쪽) 0.4m · 눈높이
        Vector3 ShelfFront(Vector3 spot)
        {
            // 1208d: 진열장 정면 쪽 0.4m, 높이는 칸 위 눈높이 쯤 (사용자 위치 안 봄)
            var p = spot + ShelfFace * shelfPanelFront;
            p.y = Mathf.Clamp(spot.y + 0.5f, 1.3f, 1.9f);
            return p;
        }
        void SayShelf(string s, Vector3 spot) { if (!panel) return; panel.PinFacing(ShelfFront(spot), ShelfFace); panel.Show(s); }   // 1208d: 진열장 정면

        IEnumerator Leave(SimpleNPC npc)
        {
            yield return new WaitForSeconds(0.3f);
            // 1204l: 나갈 때 인사도 생략
            var back = new System.Collections.Generic.List<Vector3>();
            if (door) back.Add(door.position);
            if (approach != null) for (int i = approach.Length - 1; i >= 0; i--) if (approach[i]) back.Add(approach[i].position);
            if (outside) back.Add(outside.position);
            StartCoroutine(DoorForCustomer(npc));   // 1205l: 나갈 때도 문 열고 → 나가서 지나가면 문 닫음
            yield return npc.WalkPath(back);
            npc.gameObject.SetActive(false);
        }

        /// 1203: 수리가 끝난 물건을 손님이 찾으러 와서 확인하고 기뻐함. 아직 스토리에 연결하지 않음 (구현만).
        public IEnumerator ReturnAndRejoice(SimpleNPC npc, Transform item)
        {
            if (!npc) yield break;
            var ct = npc.transform;
            if (outside) ct.SetPositionAndRotation(outside.position, outside.rotation);
            var full = ct.localScale;
            ct.localScale = full * 0.01f;
            npc.gameObject.SetActive(true);
            for (float t = 0f; t < 0.4f; t += Time.deltaTime) { ct.localScale = full * Mathf.SmoothStep(0.01f, 1f, t / 0.4f); yield return null; }
            ct.localScale = full;
            if (approach != null) foreach (var wp in approach) if (wp) yield return npc.WalkTo(wp.position);
            if (flow && flow.door && !flow.door.IsOpen) { var c = flow.door.Open(); if (c != null) yield return c; }   // 1205: 종소리는 ShopDoor 가 냄
            if (door) yield return npc.WalkTo(door.position);
            if (Camera.main) yield return npc.FacePoint(Camera.main.transform.position);
            yield return npc.Greet(1.4f);
            if (counter) yield return npc.WalkTo(counter.position, counter.eulerAngles.y);
            if (item) yield return npc.FacePoint(item.position);
            yield return npc.Nod(1);
            yield return npc.Rejoice();
            yield return Leave(npc);
        }

        /// 테스트용: 0 = 손님 1 이 미니어처 A 를 확인, 1 = 손님 2 가 미니어처 B 를 확인
        public void TestReturn(int which) => StartCoroutine(ReturnAndRejoice(which == 0 ? customerA : customerB, which == 0 ? (KitA ? KitA.transform : null) : (KitB ? KitB.transform : null)));

        IEnumerator CarryAndUnpack(ParcelBox parcel, Transform contents, Transform spot)
        {
            var carry = parcel.GetComponent<DioramaCarry>();
            carry.allowedSpot = "Bench";
            carry.SetGrabbable(true);
            if (flow && flow.benchSpotMarker) flow.benchSpotMarker.SetActive(true);
            SayAt("상자를 작업 부스의\n빛나는 자리로 옮기세요.", BenchTop, 0.6f);
            bool placed = false;
            UnityAction<string> h = s => { if (s == "Bench") placed = true; };
            carry.onPlaced.AddListener(h);
            while (!placed) yield return null;
            carry.onPlaced.RemoveListener(h);
            carry.SetGrabbable(false);
            if (flow && flow.benchSpotMarker) flow.benchSpotMarker.SetActive(false);
            if (panel) panel.Hide();
            contents.gameObject.SetActive(true);
            parcel.HideContents(contents);
            yield return parcel.Unpack(contents, spot);
        }

        /// 고친 미니어처를 통째로 들어 진열 자리에 놓을 수 있게 만듦 (다른 곳에 놓으면 제자리로 돌아감)
        void MakeCarriable(Transform t, Transform shelf, System.Action onShelf)
        {
            if (!t || !shelf) { onShelf(); return; }
            var go = t.gameObject;
            if (!go.GetComponent<Collider>())
            {
                var rs = go.GetComponentsInChildren<Renderer>();
                var b = new Bounds(t.position, Vector3.zero); bool first = true;
                foreach (var r in rs) { if (r is ParticleSystemRenderer) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
                var bc = go.AddComponent<BoxCollider>();
                bc.center = t.InverseTransformPoint(b.center);
                var ls = t.lossyScale; bc.size = new Vector3(b.size.x / ls.x, b.size.y / ls.y, b.size.z / ls.z);
            }
            var rb = go.GetComponent<Rigidbody>(); if (!rb) rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = false;
            var g = go.GetComponent<XRGrabInteractable>(); if (!g) g = go.AddComponent<XRGrabInteractable>();
            g.movementType = XRBaseInteractable.MovementType.Kinematic; g.throwOnDetach = false; g.useDynamicAttach = true; g.enabled = true;
            var home = new GameObject("Home_" + go.name).transform;
            home.SetParent(transform, false); home.SetPositionAndRotation(t.position, t.rotation);
            var dc = go.GetComponent<DioramaCarry>(); if (!dc) dc = go.AddComponent<DioramaCarry>();
            dc.spots = new[] { home, shelf };
            dc.snapRadius = 0.9f;
            dc.allowedSpot = shelf.name;
            if (dc.onPlaced == null) dc.onPlaced = new UnityEvent<string>();
            dc.SnapTo(home.name);
            string shelfName = shelf.name;
            dc.onPlaced.AddListener(s => { if (s == shelfName) { dc.SetGrabbable(false); onShelf(); } });
            if (!go.GetComponent<HoverGlow>()) go.AddComponent<HoverGlow>().attention = true;
        }

        /// 테스트용: 미니어처를 진열 자리로 옮김 (0 = A, 1 = B)
        public void TestShelve(int which)
        {
            var k = which == 0 ? KitA : KitB; var shelf = which == 0 ? shelfSpotA : shelfSpotB;
            var dc = k ? k.GetComponent<DioramaCarry>() : null;
            if (dc && shelf) StartCoroutine(dc.MoveTo(string.IsNullOrEmpty(dc.allowedSpot) ? shelf.name : dc.allowedSpot, 1f, true));
        }

        bool HandNear(Transform target, float r)
        {
            if (!target) return false;
            if (hands == null || hands.Length == 0)
            {
                var hs = FindObjectsByType<ControllerHand>(FindObjectsSortMode.None);
                hands = new Transform[hs.Length];
                for (int i = 0; i < hs.Length; i++) hands[i] = hs[i].transform;
            }
            foreach (var hnd in hands) if (hnd && (hnd.position - target.position).sqrMagnitude < r * r) return true;
            return false;
        }
    }
}
