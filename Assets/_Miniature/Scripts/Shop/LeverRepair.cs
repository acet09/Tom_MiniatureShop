using System.Collections;
using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 1208d Phase 1: 휜 레버 표현. 태신 레버 메시는 그대로 두고 실행 중 복사본만 구부림 (꺾이는 곳 위쪽을 회전).
    /// </summary>
    public class LeverBend : MonoBehaviour
    {
        Mesh orig, work;
        Vector3[] v0, n0, v1, n1;
        Vector3 baseL, tipL, axisL, rotAxisL, pivotL;
        float len, pivotT, topExtra;
        float angle = float.NaN;
        MeshFilter mf;

        public float Length => len * transform.lossyScale.y;
        public Vector3 AxisWorld => transform.TransformDirection(axisL).normalized;

        public static LeverBend Make(GameObject g, float angle, float at)
        {
            var b = g.GetComponent<LeverBend>();
            if (!b) b = g.AddComponent<LeverBend>();
            if (!b.Init(at)) { Destroy(b); return null; }
            b.Angle = angle;
            return b;
        }

        bool Init(float at)
        {
            mf = GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) return false;
            if (orig == null) orig = mf.sharedMesh;
            v0 = orig.vertices; n0 = orig.normals;
            // 삼각형이 실제로 쓰는 정점만 (이 메시는 안 쓰는 정점 — 다른 레버 2개 — 이 같이 들어 있음)
            var used = new bool[v0.Length];
            var tris = orig.triangles;
            foreach (var ti in tris) used[ti] = true;
            var bb = new Bounds(); bool any = false;
            for (int i = 0; i < v0.Length; i++) if (used[i]) { if (!any) { bb = new Bounds(v0[i], Vector3.zero); any = true; } else bb.Encapsulate(v0[i]); }
            if (!any) return false;
            float lo = bb.min.y + bb.size.y * 0.12f, hi = bb.max.y - bb.size.y * 0.2f;
            Vector3 sb = Vector3.zero, st = Vector3.zero; int cb = 0, ct = 0;
            for (int i = 0; i < v0.Length; i++) { if (!used[i]) continue; var v = v0[i]; if (v.y < lo) { sb += v; cb++; } else if (v.y > hi) { st += v; ct++; } }
            if (cb == 0 || ct == 0) return false;
            baseL = sb / cb; tipL = st / ct;
            axisL = (tipL - baseL).normalized; len = (tipL - baseL).magnitude;
            topExtra = 0f; for (int i = 0; i < v0.Length; i++) if (used[i]) topExtra = Mathf.Max(topExtra, Vector3.Dot(v0[i] - tipL, axisL));
            pivotT = len * at; pivotL = baseL + axisL * pivotT;
            // 기울어진 면 안에서 축에 수직인 방향을 축으로 회전 → 옆으로 꺾여 보임
            var horiz = Vector3.Cross(axisL, Vector3.up);
            if (horiz.sqrMagnitude < 1e-4f) horiz = Vector3.right;
            rotAxisL = Vector3.Cross(horiz.normalized, axisL).normalized;
            work = Instantiate(orig); work.name = orig.name + " (휜 레버)";
            v1 = new Vector3[v0.Length]; n1 = new Vector3[n0.Length];
            mf.sharedMesh = work;
            return true;
        }

        public float Angle
        {
            get => angle;
            set { if (value == angle) return; angle = value; Apply(); }
        }

        Quaternion Rot(float t)
        {
            float blend = len * 0.06f;
            float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(pivotT - blend, pivotT + blend, t));
            return Quaternion.AngleAxis(angle * w, rotAxisL);
        }

        void Apply()
        {
            if (work == null) return;
            for (int i = 0; i < v0.Length; i++)
            {
                var q = Rot(Vector3.Dot(v0[i] - baseL, axisL));
                v1[i] = pivotL + q * (v0[i] - pivotL);
                if (i < n0.Length) n1[i] = q * n0[i];
            }
            work.vertices = v1; if (n1.Length == v1.Length) work.normals = n1;
            work.RecalculateBounds();
        }

        /// 손잡이(빨간 공) 가운데
        public Vector3 TipWorld => transform.TransformPoint(pivotL + Rot(len) * (tipL - pivotL));
        /// 손잡이 맨 위 (망치로 치는 곳)
        public Vector3 TopWorld => transform.TransformPoint(pivotL + Rot(len) * (tipL + axisL * topExtra - pivotL));
        /// 이 각도에서 손잡이 위치
        public Vector3 TipAt(float a)
        {
            float keep = angle; angle = a;
            var p = TipWorld; angle = keep;
            return p;
        }

        public void Restore()
        {
            if (mf && orig) mf.sharedMesh = orig;
            if (work) Destroy(work);
            work = null;
        }
    }

    /// <summary>
    /// 1208d Phase 1: S2 레버 — ① 펜치로 휜 끝을 집고(트리거) 반대로 당겨 펴기 (초록 ±5° 안에서 놓으면 성공, 너무 당기면 반대로 휨)
    ///                       ② 2cm 튀어나온 레버 머리를 망치로 2~3번 → 끝까지 박힘 → 태신 스크립트에 끼움을 넘김
    /// </summary>
    public class LeverRepair : RepairAction
    {
        static readonly string[] Pliers = { "펜치" };
        static readonly string[] HammerKeys = { "망치", "Hammer" };

        public LeverBend bend;
        Transform piece;
        Vector3 seatPos, axisW;
        bool straight;
        int hits;
        Hammer.Target target;
        Vector3 hand0, pullDir; float angle0, arm;
        bool overHinted, hammerHinted;
        Transform gauge, gaugeMark, gaugeZone;
        Material markMat;

        public static LeverRepair Attach(ToolFasten host, Transform piece, LeverBend bend, Vector3 seatPos)
        {
            var a = host.gameObject.AddComponent<LeverRepair>();
            a.host = host; a.piece = piece; a.bend = bend; a.seatPos = seatPos;
            a.axisW = bend.AxisWorld;
            host.action = a;
            a.BuildGauge();
            return a;
        }

        int NeedHits => Mathf.Max(1, Easy ? Mathf.CeilToInt(RepairActions.S.leverHits * RepairActions.S.easyFactor) : RepairActions.S.leverHits);
        float OkZone => RepairActions.S.leverOkZone * (Easy ? 2f : 1f);

        public override string[] Keys => straight ? HammerKeys : Pliers;
        public override string Label => straight ? "망치" : "펜치";
        public override Vector3 Point => bend ? (straight ? bend.TopWorld : bend.TipWorld) : transform.position;
        public override bool NeedsEngage => !straight;
        protected override string HowTo => "펜치로 레버 끝을 집고(트리거)\n반대쪽으로 당겨 펴요";
        protected override string StuckHint => straight ? "망치를 들어 올렸다가\n레버 머리를 세게 내리쳐요"
                                                        : "트리거를 누른 채 반대쪽으로 당겨\n초록 칸에서 트리거를 놓아요";
        public bool IsStraight => straight;
        public Hammer.Target HammerTarget => target;
        public int Hits => hits;

        // ------------------------------------------------------------------ ① 펜치로 펴기
        protected override void OnEngage()
        {
            hand0 = Hand ? Hand.position : Vector3.zero;
            angle0 = bend.Angle;
            arm = Mathf.Max(0.05f, bend.Length * (1f - RepairActions.S.leverBendAt));
            var d = bend.TipAt(angle0 - 1f) - bend.TipAt(angle0);   // 펴지는 쪽(각도 줄어드는 쪽)
            pullDir = d.sqrMagnitude > 1e-10f ? d.normalized : -host.transform.forward;
        }

        protected override void Motion(float dt)
        {
            if (!Hand) return;   // 디버그 물리기(공구 없음)는 [ ] 키로만
            float moved = Vector3.Dot(Hand.position - hand0, pullDir);
            float a = angle0 - moved / arm * Mathf.Rad2Deg * RepairActions.S.leverPullGain * (Easy ? 1f / Mathf.Max(0.1f, RepairActions.S.easyFactor) : 1f);
            SetAngle(a);
        }

        protected override void DebugNudge(float amount)
        {
            if (straight) return;
            angle0 -= amount * 4f;
            if (!Hand) SetAngle(bend.Angle - amount * 4f);
        }

        void SetAngle(float a)
        {
            float b0 = RepairActions.S.leverBendAngle;
            a = Mathf.Clamp(a, -b0 * 1.4f, b0 * 1.6f);
            bend.Angle = a;
            Progress = 0.6f * Mathf.Clamp01(1f - Mathf.Abs(a) / Mathf.Max(1f, b0));
            if (a < -OkZone && !overHinted) { overHinted = true; Slip(); HintToast.Show("너무 당겼어요!\n살짝 되돌려요", 2.5f); }
            if (a > -OkZone * 0.5f) overHinted = false;
        }

        protected override void OnRelease()
        {
            if (straight || !bend) return;
            if (Mathf.Abs(bend.Angle) <= OkZone) Straighten();
            else if (bend.Angle < 0f) { Slip(); HintToast.Show("반대로 휘었어요\n다시 집어 살짝 밀어요", 2.5f); }
        }

        public bool ReadyToRelease => !straight && bend && Mathf.Abs(bend.Angle) <= OkZone * 0.6f;

        void Straighten()
        {
            straight = true;
            bend.Angle = 0f;
            Progress = 0.6f;
            ShopSfx.PlayAt(ShopSfx.Metal, Point, 0.7f);
            Pulse(0.5f, 0.1f);
            RepairCue.Burst(Point, 0.5f, false);
            if (gauge) gauge.gameObject.SetActive(false);
            host.label = Label; host.keys = Keys;
            target = new Hammer.Target
            {
                pos = () => bend ? bend.TopWorld : transform.position,
                inDir = () => -axisW,
                active = () => !Done && straight,
                radius = 0.035f,
                onHit = OnHammer
            };
            Hammer.Targets.Add(target);
            if (!hammerHinted)
            {
                hammerHinted = true;
                HintToast.Show(ToolBag.Holding(HammerKeys) ? "레버가 펴졌어요!\n망치로 머리를 내리쳐 박아요" : "레버가 펴졌어요!\n이제 망치로 박아요", 3f);
            }
        }

        // ------------------------------------------------------------------ ② 망치로 박기
        void OnHammer()
        {
            if (Done || !straight) return;
            hits++;
            Progress = 0.6f + 0.4f * Mathf.Clamp01(hits / (float)NeedHits);
            StartCoroutine(Sink());
        }

        IEnumerator Sink()
        {
            if (!piece) yield break;
            float proud = RepairActions.S.leverProud;
            var from = piece.position;
            var to = seatPos + axisW * proud * (1f - Mathf.Clamp01(hits / (float)NeedHits));
            for (float t = 0f; t < 0.06f; t += Time.deltaTime) { piece.position = Vector3.Lerp(from, to, t / 0.06f); yield return null; }
            piece.position = to;
            if (hits >= NeedHits) { yield return new WaitForSeconds(0.08f); Finish(); }
        }

        void Finish()
        {
            if (target != null) { Hammer.Targets.Remove(target); target = null; }
            if (bend) bend.Restore();
            Complete();
        }

        protected override void DebugHit() { if (straight && target != null) { ShopSfx.PlayAt(ShopSfx.Hammer, Point, 0.8f); target.onHit(); } }

        public override IEnumerator AutoComplete()
        {
            if (!straight && bend)
            {
                float a0 = bend.Angle;
                for (float t = 0f; t < 0.8f; t += Time.deltaTime) { SetAngle(Mathf.Lerp(a0, 0f, Mathf.SmoothStep(0f, 1f, t / 0.8f))); yield return null; }
                Straighten();
                yield return new WaitForSeconds(0.4f);
            }
            while (!Done && target != null)
            {
                ShopSfx.PlayAt(ShopSfx.Hammer, Point, 0.8f);
                target.onHit();
                yield return new WaitForSeconds(0.35f);
            }
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (target != null) Hammer.Targets.Remove(target);
            if (gauge) Destroy(gauge.gameObject);
            if (bend) bend.Restore();
        }

        // ------------------------------------------------------------------ 각도 게이지 (회색 막대 + 초록 칸 + 지금 각도 표시)
        void BuildGauge()
        {
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            System.Func<Color, Material> M = c => { var m = new Material(unlit); m.SetColor("_BaseColor", c); return m; };
            gauge = new GameObject("LeverGauge (펴기 게이지)").transform;
            float w = Mathf.Max(0.12f, bend.Length * 0.6f);
            gauge.localScale = Vector3.one * w;
            System.Func<string, Vector3, Vector3, Material, Transform> Box = (n, lp, ls, m) =>
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                Destroy(b.GetComponent<Collider>());
                b.name = n; b.SetParent(gauge, false); b.localPosition = lp; b.localScale = ls;
                var r = b.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return b;
            };
            Box("bar", Vector3.zero, new Vector3(1f, 0.06f, 0.01f), M(new Color(0.25f, 0.25f, 0.28f)));
            float range = RepairActions.S.leverBendAngle * 1.4f;
            gaugeZone = Box("ok", new Vector3(0f, 0f, -0.006f), new Vector3(RepairActions.S.leverOkZone * 2f / (range * 2f), 0.09f, 0.01f), M(new Color(0.3f, 0.95f, 0.4f)));
            markMat = M(new Color(1f, 0.85f, 0.2f));
            gaugeMark = Box("now", new Vector3(0f, 0f, -0.012f), new Vector3(0.025f, 0.16f, 0.01f), markMat);
        }

        void LateUpdate()
        {
            if (!gauge || !gauge.gameObject.activeSelf || !bend) return;
            var cam = Camera.main;
            var p = bend.TipAt(0f) + Vector3.up * (bend.Length * 0.25f);
            gauge.position = p;
            if (cam) { var d = p - cam.transform.position; d.y = 0f; if (d.sqrMagnitude > 1e-6f) gauge.rotation = Quaternion.LookRotation(d.normalized, Vector3.up); }
            float range = RepairActions.S.leverBendAngle * 1.4f;
            gaugeZone.localScale = new Vector3(OkZone * 2f / (range * 2f), 0.09f, 0.01f);
            gaugeMark.localPosition = new Vector3(Mathf.Clamp(bend.Angle / range, -1f, 1f) * 0.5f, 0f, -0.012f);
            markMat.SetColor("_BaseColor", Mathf.Abs(bend.Angle) <= OkZone ? new Color(0.3f, 1f, 0.4f) : Engaged ? new Color(1f, 0.85f, 0.2f) : new Color(1f, 0.6f, 0.2f));
        }
    }
}
