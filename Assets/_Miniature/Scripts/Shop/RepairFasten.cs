using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Miniature.Missions;

namespace Miniature
{
    /// <summary>
    /// 1205f: 구조물 장착 → 공구 들기 → 공구로 수리 → 수리 완료 (태신 파일은 안 고치고 바깥에서 붙임)
    ///  - S2 비행선 안: 레버 = 펜치, 조타 핸들 = 드라이버, 톱니 = 스패너
    ///  - S3 광장 석상: 투구 · 방패 · 팔 = 스패너
    ///  부품을 자리에 놓으면 '장착'(제자리에 고정, 아직 수리 전) → 볼트가 생김 → 맞는 공구 끝을 대고 있으면 조여짐
    ///  → 다 조이면 태신 스크립트에 끼움을 넘겨 원래대로 "수리 완료 (n/3)" · 완료 처리 · 자동 귀환
    /// </summary>
    public class RepairFasten : MonoBehaviour
    {
        static RepairFasten inst;
        public static RepairFasten Instance
        {
            get { if (!inst) inst = new GameObject("RepairFasten (공구로 조이기)").AddComponent<RepairFasten>(); return inst; }
        }

        readonly Dictionary<Transform, ToolFasten> points = new Dictionary<Transform, ToolFasten>();
        readonly HashSet<Object> hooked = new HashSet<Object>();

        /// 이 부품의 볼트 (장착됐고 아직 안 조였으면)
        public static ToolFasten PointFor(Transform piece)
        {
            if (!inst || !piece) return null;
            return inst.points.TryGetValue(piece, out var f) && f && !f.Finished ? f : null;
        }

        public static void ToolFor(string title, out string label, out string[] keys)
        {
            if (title.Contains("톱니")) { label = "스패너"; keys = new[] { "스패너" }; }
            else if (title.Contains("핸들") || title.Contains("조타")) { label = "드라이버"; keys = new[] { "드라이버" }; }
            else if (title.Contains("레버")) { label = "펜치"; keys = new[] { "펜치" }; }
            else { label = "스패너"; keys = new[] { "스패너" }; }
        }

        // ------------------------------------------------------------------ 비행선
        public void SetupAirship(AirshipInteriorRepair ir)
        {
            if (!ir || ir.slots == null || !hooked.Add(ir)) return;
            StandLeverUpright(ir);                      // 1208f: 앞(벽 쪽)으로 기운 레버 자리를 홈 가운데에 곧게
            StartCoroutine(SpinHelmWhenPlaced(ir));     // 1208f: 조타 핸들 수리 끝나면 한 바퀴 핑그르르
            foreach (var s in ir.slots)
            {
                if (s == null || !s.piece) continue;
                var slot = s;
                var g = slot.piece.GetComponent<XRGrabInteractable>();
                var tag = g ? g.GetComponent<ToolGateTag>() : null;
                if (tag) Destroy(tag);   // 예전 '공구 들어야 집기' 조건은 끔
                if (RepairActions.Enabled && slot.title.Contains("레버")) StartCoroutine(BendLater(slot.piece));   // 1208d Phase 1: 레버는 휘어 있음
                if (g) g.selectExited.AddListener(_ =>
                {
                    if (slot.piece.Placed || !slot.target) return;
                    if ((slot.piece.transform.position - slot.target.position).sqrMagnitude < slot.snapDistance * slot.snapDistance)
                        MountAirship(ir, slot);
                });
            }
        }

        // 1208f: 레버 자리(태신 프리팹)는 홈 앞쪽 끝에서 벽 쪽으로 약 19° 기울어 있어 손이 잘 안 닿음
        //        → 실행 중에만 '자리'를 곧게 세우고 홈 가운데로 옮김 (흰 자리 표시는 자리의 자식이라 같이 움직임). 태신 파일은 안 고침.
        [Header("1208f: 비행선 레버 자리")]
        [Tooltip("레버를 홈 안에서 사용자 쪽으로 미는 거리 (m). 홈 = 벽 쪽 끝 ~ 사용자 쪽 끝 약 37cm, 원래 레버는 벽 쪽 끝 → 0.155 면 홈 가운데")]
        public float leverSlide = 0.155f;

        void StandLeverUpright(AirshipInteriorRepair ir)
        {
            foreach (var s in ir.slots)
            {
                if (s == null || !s.piece || !s.target || !s.title.Contains("레버")) continue;
                var mf = s.piece.GetComponent<MeshFilter>();
                var m = mf ? mf.sharedMesh : null;
                if (!m || !m.isReadable) return;
                // 레버 아래 끝·위 끝 (삼각형이 쓰는 정점만 — 이 메시엔 안 쓰는 정점이 섞여 있음)
                var v = m.vertices; var used = new bool[v.Length];
                foreach (var ti in m.triangles) used[ti] = true;
                float ymin = float.MaxValue, ymax = float.MinValue;
                for (int i = 0; i < v.Length; i++) if (used[i]) { ymin = Mathf.Min(ymin, v[i].y); ymax = Mathf.Max(ymax, v[i].y); }
                float band = (ymax - ymin) * 0.08f;
                Vector3 bot = Vector3.zero, top = Vector3.zero; int nb = 0, nt = 0;
                for (int i = 0; i < v.Length; i++)
                {
                    if (!used[i]) continue;
                    if (v[i].y <= ymin + band) { bot += v[i]; nb++; }
                    if (v[i].y >= ymax - band) { top += v[i]; nt++; }
                }
                if (nb == 0 || nt == 0) return;
                bot /= nb; top /= nt;
                var sc = s.piece.transform.lossyScale;
                bot = Vector3.Scale(bot, sc); top = Vector3.Scale(top, sc);

                var t = s.target;   // 끼우면 부품 위치·회전 = 자리 위치·회전
                Vector3 botW = t.position + t.rotation * bot;
                Vector3 topW = t.position + t.rotation * top;
                var axisW = (topW - botW).normalized;
                var rot = Quaternion.FromToRotation(axisW, Vector3.up) * t.rotation;   // 곧게 세움 (좌우 방향은 그대로)
                var toUser = botW - topW; toUser.y = 0f;                              // 레버가 기운 반대쪽 = 사용자 쪽 (홈 방향)
                toUser = toUser.sqrMagnitude > 1e-6f ? toUser.normalized : Vector3.zero;
                var foot = botW + toUser * leverSlide;                                 // 홈 가운데, 높이는 원래 바닥 그대로
                t.SetPositionAndRotation(foot - rot * bot, rot);
                return;
            }
        }

        // 1208f: 조타 핸들이 기둥에 끼워져 수리 완료되면 한 바퀴 핑그르르 (빨리 돌다가 천천히 멈춤)
        [Header("1208f: 조타 핸들 완료 회전")]
        [Tooltip("돌아가는 바퀴 수")] public float helmSpinTurns = 1f;
        [Tooltip("도는 시간 (초)")] public float helmSpinTime = 1.6f;

        IEnumerator SpinHelmWhenPlaced(AirshipInteriorRepair ir)
        {
            AirshipInteriorRepair.Slot helm = null;
            foreach (var s in ir.slots) if (s != null && s.piece && s.target && (s.title.Contains("핸들") || s.title.Contains("조타"))) helm = s;
            if (helm == null) yield break;
            var t = helm.piece.transform;
            // 태신 Glide 가 끝나면 핸들이 '자리'의 자식이 됨 = 수리 완료
            while (ir && t && t.parent != helm.target) yield return null;
            if (!ir || !t) yield break;
            yield return new WaitForSeconds(0.15f);
            var mf = t.GetComponent<MeshFilter>();
            var b = mf && mf.sharedMesh ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one);
            // 바퀴 축 = 메시에서 가장 얇은 방향
            var e = b.size; Vector3 axisL = e.x <= e.y && e.x <= e.z ? Vector3.right : (e.y <= e.z ? Vector3.up : Vector3.forward);
            Vector3 hubL = b.center;
            ShopSfx.PlayAt(ShopSfx.PowerUp, t.TransformPoint(hubL), 0.6f);
            // 물리 보간(Rigidbody Interpolate)이 켜져 있으면 프레임마다 돌린 각도가 물리 자세로 되돌려져 중간에 멈춤 → 끔 (끼운 뒤엔 물리로 안 움직임)
            var rb = t.GetComponent<Rigidbody>();
            if (rb) rb.interpolation = RigidbodyInterpolation.None;
            float total = 360f * helmSpinTurns;
            for (float k = 0f; k < helmSpinTime && t; k += Time.deltaTime)
            {
                float u = Mathf.Clamp01(k / helmSpinTime);
                float want = total * (1f - (1f - u) * (1f - u) * (1f - u));   // 빨리 시작 → 천천히 멈춤
                var r = Quaternion.AngleAxis(want, axisL);                    // 제자리(자리의 자식, 로컬 0) 기준 절대 각도
                t.localRotation = r; t.localPosition = hubL - r * hubL;
                yield return null;
            }
            if (t) { t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; }   // 정확히 제자리로
        }

        // 1208d Phase 1: 태신 '끼울 자리' 표시가 곧은 레버로 만들어진 다음에 구부림
        IEnumerator BendLater(AirshipPiece p)
        {
            yield return null; yield return null;
            if (p && !p.Placed) LeverBend.Make(p.gameObject, RepairActions.S.leverBendAngle, RepairActions.S.leverBendAt);
        }

        /// 비행선 부품을 제자리에 장착 (손으로 놓았을 때 · 자동 시연)
        public bool MountAirship(AirshipInteriorRepair ir, AirshipInteriorRepair.Slot s)
        {
            if (!ir || s == null || !s.piece || s.piece.Placed || !s.target) return false;
            s.piece.Placed = true;   // 태신 '다음 프레임 끼움'을 막음 → 조인 다음에 넘김
            ToolFor(s.title, out var label, out var keys);
            // 1208d Phase 1: 휜 레버 → 2cm 튀어나온 채 장착 → 펜치로 펴기 → 망치로 박기
            var lb = RepairActions.Enabled ? s.piece.GetComponent<LeverBend>() : null;
            System.Action<ToolFasten> setup = null; Vector3 extra = Vector3.zero;
            if (lb)
            {
                var seat = s.target.position;
                var axis = s.target.rotation * Quaternion.Inverse(s.piece.transform.rotation) * lb.AxisWorld;
                extra = axis.normalized * RepairActions.S.leverProud;
                setup = f => { f.HideBolt(); LeverRepair.Attach(f, s.piece.transform, lb, seat); f.obsolete = () => AirshipRepair.Instance && AirshipRepair.Instance.Done; };
            }
            Mount(s.piece.transform, s.piece.Grab, s.piece.Body, s.target, s.title, label, keys, () =>
            {
                // 다 조임 → 태신 스크립트로 끼움 처리 (아직 안 끝난 다른 부품은 잠깐 건너뛰게 표시했다가 바로 되돌림)
                s.piece.Placed = false;
                var skip = new List<AirshipPiece>();
                foreach (var o in ir.slots) if (o != null && o != s && o.piece && !o.piece.Placed) { o.piece.Placed = true; skip.Add(o.piece); }
                ir.AutoPlaceNext();
                foreach (var p in skip) p.Placed = false;
            }, false, true, extra, setup);
            return true;
        }

        // ------------------------------------------------------------------ 석상
        public void SetupStatue(StatueRepair st)
        {
            if (!st || st.pieces == null || !hooked.Add(st)) return;
            foreach (var pc in st.pieces)
            {
                if (!pc) continue;
                var p = pc;
                if (p.Grab) p.Grab.selectExited.AddListener(_ =>
                {
                    if (p.Placed || st.Done || !p.target) return;
                    if ((p.transform.position - p.target.position).sqrMagnitude < st.snapDistance * st.snapDistance)
                        MountStatue(st, p);
                });
            }
        }

        public bool MountStatue(StatueRepair st, StatuePiece p)
        {
            if (!st || !p || p.Placed || !p.target) return false;
            p.Placed = true;
            Mount(p.transform, p.Grab, p.Body, p.target, p.label, "스패너", new[] { "스패너" }, () =>
            {
                p.Placed = false;
                st.Place(p, true);
            });
            return true;
        }

        // ------------------------------------------------------------------ S1 성당 장미창 (1208)
        // 핀셋 들기 → 장미창 집기 → 흰 자리에 끼움(장착) → 핀셋 끝을 대고 트리거 → 고정(수리) → 다음 장미창
        static readonly string[] TweezerKeys = { "핀셋", "Tweezers" };
        public static bool IsRose(Object o) => o && o.name.Contains("장미창");
        AssemblyRepair cathedral;

        /// 장착됐지만 아직 핀셋으로 고정하지 않은 장미창이 있는지
        public static bool RosePending
        {
            get
            {
                if (!inst) return false;
                foreach (var kv in inst.points) if (kv.Key && kv.Value && !kv.Value.Finished && IsRose(kv.Key)) return true;
                return false;
            }
        }

        /// 이 부품을 지금 잡으면 안 되는지 (다른 장미창 고정이 먼저) — 레이저 표시도 이걸 씀
        public static bool BlockedByPending(Object piece)
        {
            if (!inst || !piece || !IsRose(piece)) return false;
            foreach (var kv in inst.points)
                if (kv.Key && kv.Value && !kv.Value.Finished && IsRose(kv.Key) && kv.Key.gameObject != ((Component)piece).gameObject) return true;
            return false;
        }

        public void SetupCathedral(AssemblyRepair rep)
        {
            if (!rep || rep.steps == null || !hooked.Add(rep)) return;
            cathedral = rep;
            foreach (var ap in rep.GetComponentsInChildren<AssemblyPiece>(true))
            {
                if (!IsRose(ap)) continue;
                var p = ap;
                var g = p.GetComponent<XRGrabInteractable>();
                if (!g) continue;
                // 다른 장미창을 고정하기 전에는 다음 장미창을 못 집음
                g.selectEntered.AddListener(_ =>
                {
                    if (!BlockedByPending(p)) return;
                    StartCoroutine(CancelNextFrame(g));
                    if (RepairCue.Minimal) HintToast.Show("먼저 끼운 장미창을 고정하세요", 2.5f);   // 1208c
                    else HintToast.Show("먼저 끼운 장미창을\n핀셋 끝을 대고 트리거로 고정하세요", 3f);
                });
                // 놓았을 때 제자리 근처면 → 태신 '다음 프레임 끼움' 대신 장착(고정 전)
                g.selectExited.AddListener(_ =>
                {
                    if (p.Placed || rep.Done || RosePending) return;
                    var stp = rep.steps[rep.Next];
                    if (!stp.piece || !stp.target || !stp.piece.SameKind(p)) return;
                    if ((p.transform.position - stp.target.position).sqrMagnitude < rep.snapDistance * rep.snapDistance)
                        MountCathedral(rep, p);
                });
            }
        }

        IEnumerator CancelNextFrame(XRGrabInteractable g)
        {
            yield return null;
            if (g && g.isSelected && g.interactionManager)
                g.interactionManager.CancelInteractableSelection((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)g);
        }

        /// 장미창을 지금 차례 자리에 장착 (손으로 놓았을 때 · 자동 시연). 핀셋으로 고정하면 태신 스크립트에 끼움을 넘김
        public bool MountCathedral(AssemblyRepair rep, AssemblyPiece p)
        {
            if (!rep || !p || p.Placed || rep.Done || RosePending) return false;
            var stp = rep.steps[rep.Next];
            if (!stp.target || !stp.piece || !stp.piece.SameKind(p)) return false;
            p.Placed = true;   // 태신 '다음 프레임 끼움'을 막음 → 고정한 다음에 넘김
            int left = 0; foreach (var s in rep.steps) if (s.piece && !s.piece.Placed && IsRose(s.piece)) left++;
            bool last = left == 0;
            Mount(p.transform, p.Grab, p.Body, stp.target, "장미창", "핀셋", TweezerKeys, () =>
            {
                p.Placed = false;
                rep.Place(p, true);
                if (!RepairCue.Minimal) HintToast.Show(last ? "장미창 수리 완료!" : "장미창 고정 완료!\n다음 장미창을 핀셋을 든 채로 집으세요", 2.5f);   // 1208c: 최소 안내면 글 없이 반짝임·소리만
            }, true, last);
            return true;
        }

        // ------------------------------------------------------------------ 공통
        void Mount(Transform piece, XRGrabInteractable grab, Rigidbody body, Transform target, string title, string label, string[] keys, System.Action done, bool click = false, bool stow = true, Vector3 extra = default, System.Action<ToolFasten> setup = null)
        {
            if (grab)
            {
                if (grab.isSelected && grab.interactionManager)
                    grab.interactionManager.CancelInteractableSelection((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)grab);
                grab.enabled = false;
            }
            if (body) { if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; } body.isKinematic = true; body.useGravity = false; }
            foreach (var c in piece.GetComponentsInChildren<Collider>()) c.enabled = false;
            StartCoroutine(MountCo(piece, target, title, label, keys, done, click, stow, extra, setup));
        }

        IEnumerator MountCo(Transform piece, Transform target, string title, string label, string[] keys, System.Action done, bool click, bool stow, Vector3 extra = default, System.Action<ToolFasten> setup = null)
        {
            var goal = target.position + extra;   // 1208d: 레버는 조금 튀어나온 채
            Vector3 p0 = piece.position; Quaternion r0 = piece.rotation;
            for (float k = 0f; k < 0.3f; k += Time.deltaTime)
            {
                float e = Mathf.SmoothStep(0f, 1f, k / 0.3f);
                piece.SetPositionAndRotation(Vector3.Lerp(p0, goal, e), Quaternion.Slerp(r0, target.rotation, e));
                yield return null;
            }
            piece.SetPositionAndRotation(goal, target.rotation);
            ShopSfx.PlayAt(ShopSfx.Stone, target.position, 0.7f);
            XRFeedback.PulseBoth(0.4f, 0.08f);

            // 볼트 자리: 부품에서 눈(카메라) 쪽 겉면
            var b = BoundsOf(piece);
            var cam = Camera.main ? Camera.main.transform.position : b.center + Vector3.back;
            var outward = cam - b.center;
            var at = b.ClosestPoint(cam);
            if ((at - b.center).sqrMagnitude < 1e-6f) at = b.center + outward.normalized * b.extents.magnitude * 0.5f;
            // 1208g: 조타 핸들·톱니는 가장자리가 아니라 바퀴 가운데 연결부(축)의 눈 쪽 면에
            if (IsWheel(title) && HubPoint(piece, cam, out var hubAt, out var hubOut)) { at = hubAt; outward = hubOut; }
            var f = ToolFasten.Create(at, outward, label, keys, () => { points.Remove(piece); done(); });
            f.clickToFinish = click; f.stowOnDone = stow;
            setup?.Invoke(f);
            if (click) f.reach = 0.06f;
            points[piece] = f;
            bool has = ToolBag.Holding(keys);
            // 1208c: 최소 안내 — 맞는 공구를 들고 있으면 글 없음(노란 표시 + 볼트 위 공구 이름), 없으면 "○○이 필요해요" 한 줄
            if (RepairCue.Minimal) { if (!has && label != "핀셋") HintToast.Show(RepairCue.NeedTool(label), 2.5f); }   // 1208d: 장미창 '핀셋 필요' 문구 없음
            else if (click)
                HintToast.Show(has ? $"{title} 장착!\n{label} 끝을 노란 표시에 대고 트리거를 눌러 고정하세요"
                                   : $"{title} 장착!\n공구 가방(왼손 Y)에서 {label}을 꺼내\n노란 표시에 대고 트리거를 누르세요", 4f);
            else HintToast.Show(has ? $"{title} 장착!\n{label} 끝을 노란 볼트에 대고 조여 주세요"
                                  : $"{title} 장착!\n공구 가방(왼손 Y)에서 {label}를 꺼내\n노란 볼트에 대고 조여 주세요", 4f);
        }

        /// 1208g: 바퀴 모양 부품 (가운데 축에 볼트)
        static bool IsWheel(string title) => !string.IsNullOrEmpty(title) && (title.Contains("핸들") || title.Contains("조타") || title.Contains("톱니"));

        /// 1208g: 바퀴 가운데(허브) 위, 눈 쪽 면. 바퀴 축 = 메시에서 가장 얇은 방향 (SpinHelmWhenPlaced 와 같은 방식)
        static bool HubPoint(Transform piece, Vector3 eye, out Vector3 at, out Vector3 outward)
        {
            at = outward = Vector3.zero;
            var mf = piece.GetComponent<MeshFilter>();
            if (!mf) mf = piece.GetComponentInChildren<MeshFilter>();
            var m = mf ? mf.sharedMesh : null;
            if (!m) return false;
            var t = mf.transform;
            var mb = m.bounds;
            var e = mb.size;
            int ax = e.x <= e.y && e.x <= e.z ? 0 : (e.y <= e.z ? 1 : 2);
            var axisL = ax == 0 ? Vector3.right : ax == 1 ? Vector3.up : Vector3.forward;
            var hub = t.TransformPoint(mb.center);
            var axisW = t.TransformDirection(axisL).normalized;
            float half = Mathf.Abs(mb.extents[ax] * t.lossyScale[ax]);   // 바퀴 두께의 절반
            if (Vector3.Dot(axisW, eye - hub) < 0f) axisW = -axisW;   // 사용자 쪽 면
            at = hub + axisW * half;
            outward = axisW;
            return true;
        }

        static Bounds BoundsOf(Transform t)
        {
            bool any = false; var b = new Bounds(t.position, Vector3.one * 0.05f);
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }
    }
}
