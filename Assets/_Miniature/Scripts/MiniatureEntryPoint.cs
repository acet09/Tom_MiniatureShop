using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 디오라마 위 진입 핀. 레이로 선택하면 이 지점으로 작아지며 들어간다.
    /// 이 오브젝트의 Y 회전 = 들어간 뒤 바라보는 방향.
    /// unlockStage 보다 진행 단계가 낮으면 잠김 (회색, 선택 불가).
    /// 새로 열린 핀은 작업실로 돌아왔을 때 눈에 띄게 통통 튄다 (호버하면 멈춤).
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class MiniatureEntryPoint : MonoBehaviour
    {
        [Tooltip("호버 시 커지고 천천히 도는 표시용 오브젝트")] public Transform visual;
        public float hoverScale = 1.5f;
        public float spinSpeed = 60f;

        [Header("잠금")]
        [Tooltip("이 단계 이상이 되어야 열림 (0 = 처음부터 열림)")] public int unlockStage = 0;
        [Tooltip("잠겼을 때 핀 머티리얼 (비우면 회색 자동 생성)")] public Material lockedMaterial;

        public bool Unlocked => QuestProgress.Current >= unlockStage;

        XRSimpleInteractable interactable;
        Collider col;
        Renderer[] renderers;
        Material[] openMats;
        Vector3 baseScale;
        bool hovered;
        bool highlight;      // 새로 열림 표시
        bool lastUnlocked;

        void Awake()
        {
            interactable = GetComponent<XRSimpleInteractable>();
            col = GetComponent<Collider>();
            if (!visual) visual = transform;
            baseScale = visual.localScale;
            renderers = visual.GetComponentsInChildren<Renderer>(true);
            openMats = new Material[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) openMats[i] = renderers[i].sharedMaterial;
            if (!lockedMaterial && renderers.Length > 0 && openMats[0])
            {
                lockedMaterial = new Material(openMats[0]) { name = "TravelPin_Locked (runtime)" };
                lockedMaterial.SetColor("_BaseColor", new Color(0.35f, 0.35f, 0.38f));
                lockedMaterial.SetColor("_EmissionColor", Color.black);
            }

            interactable.selectEntered.AddListener(_ =>
            {
                if (!Unlocked) return;
                highlight = false;
                if (MiniatureTravel.Instance) MiniatureTravel.Instance.EnterMiniature(transform);
            });
            interactable.hoverEntered.AddListener(_ => { hovered = true; highlight = false; });
            interactable.hoverExited.AddListener(_ => hovered = false);
        }

        void OnEnable()
        {
            QuestProgress.StageChanged += OnStageChanged;
        }

        void OnDisable()
        {
            QuestProgress.StageChanged -= OnStageChanged;
        }

        void Start()
        {
            lastUnlocked = Unlocked;
            ApplyLock(lastUnlocked);
        }

        void OnStageChanged(int prev, int now)
        {
            bool u = Unlocked;
            if (u && !lastUnlocked) highlight = true; // 미니어처 안에서 열려도, 돌아왔을 때 보이도록 유지
            lastUnlocked = u;
            ApplyLock(u);
        }

        void ApplyLock(bool unlocked)
        {
            interactable.enabled = unlocked;
            if (col) col.enabled = unlocked;
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i]) renderers[i].sharedMaterial = unlocked ? openMats[i] : lockedMaterial;
            if (!unlocked) { hovered = false; visual.localScale = baseScale * 0.75f; }
        }

        void Update()
        {
            if (visual == transform || !lastUnlocked) return;
            visual.Rotate(0f, spinSpeed * (highlight ? 3f : 1f) * Time.deltaTime, 0f, Space.Self);
            float s;
            if (hovered) s = hoverScale;
            else if (highlight) s = 1.35f + Mathf.Abs(Mathf.Sin(Time.time * 5f)) * 0.45f; // 새로 열림: 크게 통통
            else s = 1f + Mathf.Sin(Time.time * 4f) * 0.08f;
            visual.localScale = baseScale * s;
        }
    }
}
