using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Miniature
{
    /// <summary>
    /// 미니어처 진입·귀환 연출 (VR 멀미 방지: 줄어들기·커지기·이동하는 모습은 보여주지 않음).
    ///  진입: 천천히 페이드 아웃 → 검은 화면에서 실제 크기 마을의 진입 지점으로 순간 이동(핀 방향) → 천천히 페이드 인
    ///  귀환: 천천히 페이드 아웃 → 검은 화면에서 작업대 옆 귀환 지점으로 순간 이동 → 천천히 페이드 인
    ///  방향 전환도 화면이 검을 때만 한다. 시간은 fadeOutTime / blackHoldTime / fadeInTime 으로 조절.
    /// 디오라마(miniRoot)와 실제 크기 마을(bigRoot)은 같은 프리팹이라 좌표를 그대로 변환할 수 있다.
    /// 이동 중에는 이동(Locomotion)과 CharacterController 를 잠시 끈다.
    /// 테스트 키(키보드): 1·2·3 = 진입 지점(잠긴 핀은 무시), 0 = 작업실로 귀환
    /// </summary>
    public class MiniatureTravel : MonoBehaviour
    {
        public static MiniatureTravel Instance { get; private set; }

        [Header("References")]
        public XROrigin xrOrigin;
        [Tooltip("작업대 위 디오라마 (1/40 크기 프리팹 인스턴스)")] public Transform miniRoot;
        [Tooltip("실제 크기 마을 (같은 프리팹 인스턴스)")] public Transform bigRoot;
        [Tooltip("귀환 후 서 있을 위치와 방향 (작업대 옆)")] public Transform workshopStandPoint;
        [Tooltip("화면 페이드용 머티리얼 (URP Unlit 반투명, 비우면 자동 생성)")] public Material fadeMaterial;

        [Header("진입 조건")]
        [Tooltip("드라이버(공구세트)를 집어야 미니어처에 들어갈 수 있음")] public bool requireTool = true;

        [Header("Timing (초) — 멀미 방지: 줄어들기·커지기 연출 없이 천천히 어두워졌다가 밝아짐")]
        [Tooltip("화면이 어두워지는 시간")] public float fadeOutTime = 1.0f;
        [Tooltip("검은 화면에서 머무는 시간 (이동은 이때 순간적으로)")] public float blackHoldTime = 0.6f;
        [Tooltip("화면이 다시 밝아지는 시간")] public float fadeInTime = 1.2f;

        [Header("Sound (비우면 자동 생성)")]
        public AudioClip shrinkClip;
        public AudioClip growClip;
        [Range(0f, 1f)] public float volume = 0.7f;

        public bool InMiniature { get; private set; }
        public bool Busy { get; private set; }

        /// 마을(실제 크기)에 도착해 페이드 인이 끝났을 때
        public static event System.Action Arrived;
        /// 작업실로 돌아와 연출이 끝났을 때
        public static event System.Action Returned;
        /// 화면이 완전히 검을 때 (true = 미니어처로 들어가는 중, false = 수리점으로 돌아오는 중)
        public static event System.Action<bool> Blackout;

        /// 플레이어(머리)의 바닥 위치
        public Vector3 PlayerFloor => CamFloor();

        Camera cam;
        Transform fadeQuad;
        MeshRenderer fadeRenderer;
        Material fadeMat;
        AudioSource sfx;
        float baseNear;
        readonly List<Behaviour> disabledProviders = new List<Behaviour>();
        CharacterController cc;
        bool ccWasEnabled;

        float MiniRatio => miniRoot.lossyScale.x / bigRoot.lossyScale.x; // 1/40

        void Awake()
        {
            Instance = this;
            if (!xrOrigin) xrOrigin = FindFirstObjectByType<XROrigin>();
            cam = xrOrigin && xrOrigin.Camera ? xrOrigin.Camera : Camera.main;
            baseNear = cam ? cam.nearClipPlane : 0.01f;

            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;
            if (!shrinkClip) shrinkClip = Whoosh("sfx_shrink", true);
            if (!growClip) growClip = Whoosh("sfx_grow", false);

            CreateFadeQuad();
            SetFade(0f);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------
        // Public API
        // ------------------------------------------------------------------
        public void EnterMiniature(Transform miniPoint)
        {
            if (Busy || InMiniature || !miniPoint || !Ready()) return;
            var ep = miniPoint.GetComponent<MiniatureEntryPoint>();
            if (ep && !ep.Unlocked) { Debug.Log($"[MiniatureTravel] 잠긴 진입 핀: {miniPoint.name}"); return; }
            if (requireTool && !ToolInventory.HasScrewdriver)
            {
                ToolInventory.Request();
                GuideMessage.Show("공구세트가 없어 미니어처에 들어갈 수 없습니다\n작업대의 공구세트를 눌러 드라이버를 집으세요", 5f);
                return;
            }
            StartCoroutine(EnterAt(MiniToBig(miniPoint.position), miniPoint.eulerAngles.y));
        }

        /// 지정한 세계(작업대 모형 ↔ 실제 크기 세계)의 시작 지점으로 들어감
        public void EnterWorld(Transform mini, Transform big, Transform bigStart)
        {
            if (Busy || InMiniature || !mini || !big || !bigStart) return;
            miniRoot = mini;
            bigRoot = big;
            if (!Ready()) return;
            StartCoroutine(EnterAt(bigStart.position, bigStart.eulerAngles.y));
        }

        /// 페이드 (from → to, 0 = 투명, 1 = 검정)
        public IEnumerator FadeTo(float from, float to, float time) => Fade(from, to, time);
        public void SetFadeNow(float a) => SetFade(a);
        /// 플레이어를 바닥 위치·방향으로 옮김 (크기 1)
        public void PlacePlayer(Vector3 floor, float yaw) => Place(floor, 1f, yaw);
        bool lockedByScript;
        /// 이동·회전·중력 잠금 (연출 중)
        public void LockLocomotion(bool lockIt)
        {
            if (lockIt == lockedByScript) return;
            lockedByScript = lockIt;
            SetLocomotion(!lockIt);
        }

        public void ExitToWorkshop()
        {
            if (Busy || !InMiniature || !Ready()) return;
            StartCoroutine(ExitRoutine());
        }

        bool Ready()
        {
            if (xrOrigin && cam && miniRoot && bigRoot && workshopStandPoint) return true;
            Debug.LogWarning("[MiniatureTravel] 참조가 비어 있습니다 (xrOrigin / miniRoot / bigRoot / workshopStandPoint)");
            return false;
        }

        // ------------------------------------------------------------------
        // 진입: 천천히 페이드 아웃 → (검은 화면) 실제 크기 마을의 진입 지점으로 순간 이동 → 천천히 페이드 인
        // 크기가 변하거나 움직이는 모습은 보여주지 않는다 (VR 멀미 방지)
        // ------------------------------------------------------------------
        IEnumerator EnterAt(Vector3 bigPos, float yaw)
        {
            Busy = true;
            SetLocomotion(false);
            sfx.PlayOneShot(shrinkClip, volume * 0.6f);

            yield return Fade(0f, 1f, fadeOutTime);

            Blackout?.Invoke(true);
            Place(bigPos, 1f, yaw);
            InMiniature = true;
            yield return new WaitForSeconds(blackHoldTime);

            yield return Fade(1f, 0f, fadeInTime);
            SetLocomotion(true);
            Busy = false;
            Arrived?.Invoke();
        }

        // ------------------------------------------------------------------
        // 귀환: 천천히 페이드 아웃 → (검은 화면) 작업대 옆으로 순간 이동 → 천천히 페이드 인
        // ------------------------------------------------------------------
        IEnumerator ExitRoutine()
        {
            Busy = true;
            SetLocomotion(false);
            sfx.PlayOneShot(growClip, volume * 0.6f);

            yield return Fade(0f, 1f, fadeOutTime);

            InMiniature = false;
            Blackout?.Invoke(false);
            Place(workshopStandPoint.position, 1f, workshopStandPoint.eulerAngles.y);
            yield return new WaitForSeconds(blackHoldTime);

            yield return Fade(1f, 0f, fadeInTime);
            SetLocomotion(true);
            Busy = false;
            Returned?.Invoke();
        }

        IEnumerator Fade(float from, float to, float time)
        {
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                SetFade(Mathf.Lerp(from, to, Smooth(t / time)));
                yield return null;
            }
            SetFade(to);
        }

        // ------------------------------------------------------------------
        // 위치·크기
        // ------------------------------------------------------------------
        /// 카메라(머리)의 바닥 투영점이 floor 에 오도록 XR Origin 의 크기·방향·위치를 맞춘다
        /// yaw 를 주면 그 방향으로 돌림 (화면이 검을 때만 사용)
        void Place(Vector3 floor, float scale, float? yaw = null)
        {
            var o = xrOrigin.transform;
            o.localScale = Vector3.one * scale;
            if (yaw.HasValue) o.RotateAround(cam.transform.position, Vector3.up, Mathf.DeltaAngle(CamYaw(), yaw.Value));
            Vector3 off = cam.transform.position - o.position;
            o.position = new Vector3(floor.x - off.x, floor.y, floor.z - off.z);
            cam.nearClipPlane = baseNear * Mathf.Min(1f, scale);
        }

        Vector3 CamFloor()
        {
            var p = cam.transform.position;
            p.y = xrOrigin.transform.position.y;
            return p;
        }

        float CamYaw()
        {
            return cam.transform.eulerAngles.y; // 위·아래를 보고 있어도 안정적인 좌우 방향
        }

        Vector3 MiniToBig(Vector3 w) => bigRoot.TransformPoint(miniRoot.InverseTransformPoint(w));
        Vector3 BigToMini(Vector3 w) => miniRoot.TransformPoint(bigRoot.InverseTransformPoint(w));

        static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        void SetLocomotion(bool on)
        {
            if (!on)
            {
                disabledProviders.Clear();
                foreach (var lp in xrOrigin.GetComponentsInChildren<LocomotionProvider>(true))
                    if (lp.enabled) { lp.enabled = false; disabledProviders.Add(lp); }
                cc = xrOrigin.GetComponent<CharacterController>();
                if (cc) { ccWasEnabled = cc.enabled; cc.enabled = false; }
            }
            else
            {
                foreach (var b in disabledProviders) if (b) b.enabled = true;
                disabledProviders.Clear();
                if (cc) cc.enabled = ccWasEnabled;
            }
        }

        // ------------------------------------------------------------------
        // 화면 페이드 (카메라 바로 앞의 검은 판, 항상 맨 앞에 그림)
        // ------------------------------------------------------------------
        void CreateFadeQuad()
        {
            if (!cam) return;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "ScreenFade";
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(cam.transform, false);
            fadeMat = fadeMaterial ? new Material(fadeMaterial) : CreateFadeMaterial();
            fadeRenderer = q.GetComponent<MeshRenderer>();
            fadeRenderer.sharedMaterial = fadeMat;
            fadeRenderer.shadowCastingMode = ShadowCastingMode.Off;
            fadeRenderer.receiveShadows = false;
            fadeQuad = q.transform;
            q.layer = 5; // UI: 관전 카메라엔 안 보임
        }

        void LateUpdate()
        {
            if (!fadeQuad || !cam) return;
            // 카메라 크기가 바뀌어도 near 평면 바로 앞에 오도록
            float s = Mathf.Max(1e-5f, cam.transform.lossyScale.z);
            float d = cam.nearClipPlane * 3f;
            fadeQuad.localPosition = new Vector3(0f, 0f, d / s);
            fadeQuad.localRotation = Quaternion.identity;
            fadeQuad.localScale = Vector3.one * (d * 10f / s);
        }

        /// URP Unlit 반투명 (검정). 에셋이 없을 때만 실행 중에 만듦
        public static Material CreateFadeMaterial()
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (!sh) return null;
            var m = new Material(sh) { name = "ScreenFade (runtime)" };
            ConfigureFadeMaterial(m);
            return m;
        }

        public static void ConfigureFadeMaterial(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
            m.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 4000; // 다른 반투명보다 나중에 (맨 앞)
            m.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0f));
        }

        /// 화면 페이드 정도 (0 투명 ~ 1 검정) — 3인칭 관전 카메라가 따라 그림
        public static float FadeAlpha { get; private set; }

        void SetFade(float a)
        {
            FadeAlpha = Mathf.Clamp01(a);
            if (!fadeMat) return;
            var c = new Color(0f, 0f, 0f, Mathf.Clamp01(a));
            fadeMat.SetColor("_BaseColor", c);
            fadeMat.SetColor("_Color", c);
            fadeRenderer.enabled = a > 0.001f;
        }

        // ------------------------------------------------------------------
        // 테스트 키
        // ------------------------------------------------------------------
        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null || Busy) return;
            if (kb.digit1Key.wasPressedThisFrame) EnterByIndex(0);
            else if (kb.digit2Key.wasPressedThisFrame) EnterByIndex(1);
            else if (kb.digit3Key.wasPressedThisFrame) EnterByIndex(2);
            else if (kb.digit0Key.wasPressedThisFrame) ExitToWorkshop();
#endif
        }

        void EnterByIndex(int i)
        {
            var list = new List<MiniatureEntryPoint>(FindObjectsByType<MiniatureEntryPoint>(FindObjectsSortMode.None));
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            if (i < list.Count) EnterMiniature(list[i].transform);
        }

        // ------------------------------------------------------------------
        // 효과음: 바람 소리 + 음높이 미끄러짐 (줄어들 때 내려가고, 커질 때 올라감)
        // ------------------------------------------------------------------
        static AudioClip Whoosh(string name, bool shrink)
        {
            const int rate = 22050;
            const float sec = 1.8f;
            int n = (int)(sec * rate);
            var d = new float[n];
            var rnd = new System.Random(name.GetHashCode());
            float y = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n;
                float low = shrink ? Mathf.Lerp(0.3f, 0.96f, k) : Mathf.Lerp(0.96f, 0.3f, k);
                y = Mathf.Lerp((float)(rnd.NextDouble() * 2.0 - 1.0), y, low);
                float f = shrink ? Mathf.Lerp(900f, 140f, k * k) : Mathf.Lerp(140f, 900f, k * k);
                phase += 2f * Mathf.PI * f / rate;
                float env = Mathf.Sin(Mathf.PI * k);
                d[i] = (y * 0.55f + Mathf.Sin(phase) * 0.18f) * env;
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}
