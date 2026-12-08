using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 망치. 1208d: 조준해서 휘둘러야 박힘.
    ///  · 망치 머리 끝(치는 면)의 작은 구역(faceRadius)이 못 머리에 실제로 닿아야 함
    ///  · 그때 머리 속도가 swingSpeed 이상이고, 속도 방향이 못을 박는 방향(inDir)과 맞아야 함(approachDot)
    ///  · 한 번 맞으면 rearmDistance 만큼 뒤로 뺐다가 다시 휘둘러야 다음 타격
    ///  · 살짝 대거나 옆으로 스치면 약한 "틱" (빗맞음)
    ///  · 트리거(Activate)로 치는 기능은 자동 시연 중에만
    /// 맞을 대상 = Hammer.Target 목록 (NailStrike 의 못, Hammerable)
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Hammer : MonoBehaviour
    {
        public Transform head;
        [Tooltip("(예전) 자동 시연 StrikeAt 이 가장 가까운 대상을 찾는 반경")] public float hitRadius = 0.28f;
        [Tooltip("(예전 값, 안 씀)")] public float swingSpeed = 0.9f;

        [Header("1208d: 휘둘러 맞추기 판정")]
        [Tooltip("치는 면(머리 끝) 판정 구 반경 (m)")] public float faceRadius = 0.035f;
        [Tooltip("이 속도(m/s) 이상으로 휘둘러야 맞음")] public float strikeSpeed = 1.2f;
        [Tooltip("속도 방향과 박는 방향의 일치 정도 (0~1, cos). 0.5 = 60° 안")] public float approachDot = 0.5f;
        [Tooltip("한 번 맞은 뒤 이만큼(m) 뒤로 빼야 다음 타격")] public float rearmDistance = 0.08f;
        [Tooltip("못에서 이 거리(m) 안이면 조준 고리 표시")] public float aimShowDistance = 0.6f;

        /// 맞을 수 있는 대상
        public class Target
        {
            public Func<Vector3> pos;          // 맞는 점 (못 머리)
            public Func<Vector3> inDir;        // 박는 방향 (null 이면 머리 → 대상 방향)
            public Func<bool> active;
            public float radius = 0.018f;      // 대상 쪽 크기 (못 머리 반지름)
            public Action onHit;
        }
        public static readonly List<Target> Targets = new List<Target>();
        static readonly List<Target> scan = new List<Target>();   // 1208d: 맞은 대상이 목록에서 빠져도 안전하게 복사본으로 돎

        /// (치는 위치, 맞은 Hammerable 또는 null) — 예전 흐름(ShopFlow.OnHammer) 호환
        public static event Action<Vector3, Hammerable> Struck;
        /// 1208d: 새 판정으로 맞았을 때 (대상, 위치)
        public static event Action<Target, Vector3> Hit;

        public static bool AllowClickStrike;   // 자동 시연이 켬

        XRGrabInteractable grab;
        Transform holder;
        Vector3 faceA, faceB;                  // 머리 양쪽 면 (로컬)
        Vector3 lastA, lastB; bool hasLast;
        Vector3 velA, velB; float lastMoveA, lastMoveB;
        Target armedBlock; float cooldown, tickCooldown;
        AimRing ring;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Targets.Clear(); AllowClickStrike = false; Struck = null; Hit = null; }

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            grab.selectEntered.AddListener(a => { holder = a.interactorObject.transform; hasLast = false; });
            grab.selectExited.AddListener(_ => { holder = null; if (ring) ring.Hide(); });
            grab.activated.AddListener(_ => { if (AllowClickStrike) StrikeAt(HeadPos); });   // 1208d: 클릭 타격은 자동 시연만
            CacheFaces();
        }

        /// 머리 양쪽 면 위치 (Head 는 한쪽 면, 반대쪽은 메시 경계로 대칭)
        void CacheFaces()
        {
            if (!head) { faceA = faceB = Vector3.zero; return; }
            faceA = transform.InverseTransformPoint(head.position);
            var mf = GetComponent<MeshFilter>();
            int ax = 0; float best = -1f;
            for (int i = 0; i < 3; i++) { float v = Mathf.Abs(faceA[i]) * (i == 2 ? 0f : 1f); if (v > best) { best = v; ax = i; } }   // 머리 축 (자루 축 z 제외)
            faceB = faceA;
            if (mf && mf.sharedMesh) { var b = mf.sharedMesh.bounds; faceB[ax] = b.center[ax] * 2f - faceA[ax]; }
            else faceB[ax] = -faceA[ax];
        }

        public Vector3 HeadPos => head ? head.position : transform.position;
        public Vector3 FaceA => transform.TransformPoint(faceA);
        public Vector3 FaceB => transform.TransformPoint(faceB);
        /// 이 점에 더 가까운 치는 면 (자동 시연 조준용)
        public Vector3 FaceNear(Vector3 p) { var a = FaceA; var b = FaceB; return (a - p).sqrMagnitude <= (b - p).sqrMagnitude ? a : b; }

        bool Held => holder || (grab && grab.isSelected);

        void Update()
        {
            cooldown -= Time.deltaTime; tickCooldown -= Time.deltaTime;
            var a = FaceA; var b = FaceB;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (!hasLast || !Held) { lastA = a; lastB = b; hasLast = true; velA = velB = Vector3.zero; lastMoveA = lastMoveB = Time.time; UpdateRing(null, a, b); return; }
            // 망치는 물리 프레임마다 움직이기도 해서(렌더 프레임보다 띄엄띄엄) 실제로 움직인 시간으로 속도를 셈
            bool movedA = (a - lastA).sqrMagnitude > 1e-10f, movedB = (b - lastB).sqrMagnitude > 1e-10f;
            if (movedA) { velA = (a - lastA) / Mathf.Max(dt, Mathf.Min(0.05f, Time.time - lastMoveA)); lastMoveA = Time.time; }
            else if (Time.time - lastMoveA > 0.05f) velA = Vector3.zero;
            if (movedB) { velB = (b - lastB) / Mathf.Max(dt, Mathf.Min(0.05f, Time.time - lastMoveB)); lastMoveB = Time.time; }
            else if (Time.time - lastMoveB > 0.05f) velB = Vector3.zero;

            Target aim = null; float aimD = aimShowDistance;
            scan.Clear(); scan.AddRange(Targets);
            foreach (var t in scan)
            {
                if (t == null || t.active == null || !t.active()) continue;
                var tp = t.pos();
                float r = faceRadius + t.radius;
                // 이번 프레임 이동 구간(빠르게 휘두르면 한 프레임에 몇 cm)과 못 머리 사이 거리
                float dA = SegDist(lastA, a, tp), dB = SegDist(lastB, b, tp);
                bool useA = dA <= dB;
                float d = useA ? dA : dB;
                var v = useA ? velA : velB; var f = useA ? a : b;
                if (d < aimD) { aimD = d; aim = t; }

                if (armedBlock == t) { if (d > rearmDistance) armedBlock = null; else continue; }   // 뒤로 빼야 다시
                if (d > r || cooldown > 0f) continue;

                var inDir = t.inDir != null ? t.inDir() : (tp - f);
                inDir = inDir.sqrMagnitude > 1e-6f ? inDir.normalized : Vector3.down;
                float spd = v.magnitude;
                float along = spd > 1e-3f ? Vector3.Dot(v / spd, inDir) : 0f;
                if (spd >= strikeSpeed && along >= approachDot)
                {
                    armedBlock = t; cooldown = 0.12f;
                    ShopSfx.PlayAt(ShopSfx.Hammer, tp, 0.95f);
                    XRFeedback.Pulse(holder, 0.9f, 0.1f);
                    t.onHit?.Invoke();
                    Hit?.Invoke(t, tp);
                    Struck?.Invoke(tp, null);
                }
                else
                {
                    armedBlock = t;   // 빗맞음도 한 번만 (뒤로 뺐다가 다시)
                    if (tickCooldown <= 0f && spd > 0.15f)
                    {
                        tickCooldown = 0.25f;
                        ShopSfx.PlayAt(ShopSfx.Tick, tp, 0.5f);
                        XRFeedback.Pulse(holder, 0.25f, 0.04f);
                    }
                }
            }
            lastA = a; lastB = b;
            UpdateRing(aim, a, b);
        }

        void UpdateRing(Target aim, Vector3 a, Vector3 b)
        {
            if (aim == null || !Held) { if (ring) ring.Hide(); return; }
            if (!ring) ring = AimRing.Create();
            var tp = aim.pos();
            var n = aim.inDir != null ? -aim.inDir() : (Camera.main ? Camera.main.transform.position - tp : Vector3.up);
            float d = Mathf.Min(Vector3.Distance(a, tp), Vector3.Distance(b, tp));
            ring.Show(tp, n, d <= faceRadius + aim.radius + 0.06f);
        }

        static float SegDist(Vector3 p0, Vector3 p1, Vector3 q)
        {
            var s = p1 - p0; float l2 = s.sqrMagnitude;
            if (l2 < 1e-8f) return Vector3.Distance(p0, q);
            float t = Mathf.Clamp01(Vector3.Dot(q - p0, s) / l2);
            return Vector3.Distance(p0 + s * t, q);
        }

        /// 이 위치를 망치로 침 (자동 시연에서만 사용 — 판정 없이 가장 가까운 대상)
        public void StrikeAt(Vector3 p)
        {
            if (cooldown > 0f) return;
            cooldown = 0.22f;
            Target best = null; float bd = hitRadius;
            scan.Clear(); scan.AddRange(Targets);
            foreach (var t in scan)
            {
                if (t == null || t.active == null || !t.active()) continue;
                float d = Vector3.Distance(t.pos(), p);
                if (d < bd) { bd = d; best = t; }
            }
            ShopSfx.Play(ShopSfx.Hammer, 0.95f);
            XRFeedback.Pulse(holder, best != null ? 0.85f : 0.4f, 0.09f);
            var h = Hammerable.Nearest(p, hitRadius);
            if (best != null) { best.onHit?.Invoke(); Hit?.Invoke(best, p); }
            else if (h) h.Hit();
            Struck?.Invoke(p, h);
        }
    }

    /// 1208d: 못 머리 위 조준 고리 (노란 고리, 가까우면 하늘색)
    public class AimRing : MonoBehaviour
    {
        LineRenderer lr; Material mat;
        public static AimRing Create()
        {
            var g = new GameObject("HammerAimRing (조준 고리)");
            var r = g.AddComponent<AimRing>();
            r.lr = g.AddComponent<LineRenderer>();
            const int N = 32;
            r.lr.positionCount = N; r.lr.loop = true; r.lr.useWorldSpace = false;
            for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2f / N; r.lr.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.03f); }
            r.lr.widthMultiplier = 0.005f;
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            r.mat = new Material(sh);
            r.mat.SetFloat("_Surface", 1f);
            r.mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            r.mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            r.mat.SetInt("_ZWrite", 0);
            r.mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            r.mat.renderQueue = 3100;
            r.lr.sharedMaterial = r.mat;
            r.lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.lr.receiveShadows = false;
            g.SetActive(false);
            return r;
        }
        public void Show(Vector3 p, Vector3 normal, bool close)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (normal.sqrMagnitude < 1e-6f) normal = Vector3.up;
            transform.SetPositionAndRotation(p + normal.normalized * 0.004f, Quaternion.LookRotation(normal.normalized));
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
            transform.localScale = Vector3.one * Mathf.Lerp(0.9f, 1.15f, pulse);
            var c = close ? new Color(0.45f, 0.85f, 1f, 0.95f) : new Color(1f, 0.85f, 0.25f, 0.85f);
            mat.SetColor("_BaseColor", c); mat.color = c;
        }
        public void Hide() { if (gameObject.activeSelf) gameObject.SetActive(false); }
    }
}
