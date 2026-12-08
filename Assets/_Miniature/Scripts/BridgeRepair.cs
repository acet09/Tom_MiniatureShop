using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Miniature
{
    /// <summary>
    /// 미션: 끊어진 다리 수리 (파손 B) — 수리 시연 구역.
    /// 다리 끝의 수리 지점(볼트)을 드라이버를 든 손으로 클릭하면
    ///  → 볼트가 돌아가며 조이는 소리 → 판자가 하나씩 내려앉아 상판이 조립됨 → 난간
    ///  → 파손 잔해가 사라지고 벨소리, 진행 단계가 올라가 진입 핀 2가 열린다.
    /// 드라이버가 없으면 안내 문구만 보여준다.
    /// 테스트 키(키보드): R = 바로 수리 (드라이버 없이)
    /// </summary>
    public class BridgeRepair : MonoBehaviour
    {
        [Header("수리 지점")]
        [Tooltip("클릭할 수리 지점 (볼트)")] public XRSimpleInteractable repairSpot;
        [Tooltip("조일 때 돌아가는 볼트 머리")] public Transform spotScrew;
        [Tooltip("볼트 주변의 깜박이는 고리")] public Renderer spotGlow;
        [Tooltip("드라이버가 있어야 수리 가능")] public bool requireScrewdriver = true;
        [Tooltip("볼트 조이기 연출 생략 (도르래 손잡이로 고칠 때)")] public bool skipScrew;

        [Header("수리 결과")]
        [Tooltip("수리 후 나타날 다리 상판 (실제 크기 마을)")] public GameObject repairedDeck;
        [Tooltip("하나씩 내려앉을 판자들 (동쪽 → 서쪽 순서)")] public Transform[] deckPlanks;
        [Tooltip("판자 다음에 나타날 난간·기둥")] public GameObject deckRails;
        [Tooltip("다 끝나면 켜질 걸을 수 있는 바닥 (콜라이더 + 텔레포트)")] public GameObject deckWalk;
        [Tooltip("수리 후 나타날 다리 상판 (디오라마)")] public GameObject miniRepairedDeck;
        [Tooltip("수리 후 사라질 것들 (파손 잔해, 수리 구역 표시 등)")] public GameObject[] damageObjects;
        [Tooltip("끊어진 자리를 알려주는 반투명 안내판")] public Renderer ghost;
        [Tooltip("수리 완료 메시지 (처음엔 꺼둠)")] public GameObject completeMessage;

        [Tooltip("수리하면서 사라질 빨간 파편 (비우면 damageObjects[0] 의 자식들)")] public Transform[] debris;

        [Tooltip("완료 보고할 수리 지점 (ShopFlow 체크리스트)")] public RepairTask task;
        [Tooltip("도착했을 때 안내 문구 (비우면 안 띄움)")] [TextArea] public string arrivalHint = "끊어진 다리 끝의 수리 지점(볼트)을\n드라이버로 클릭해 다리를 고치세요";

        [Header("진행")]
        [Tooltip("수리하면 이 단계로 올라감 (1 = 진입 핀 2 열림)")] public int unlockStage = 1;

        [Header("연출")]
        public float screwTime = 1.4f;
        public float plankInterval = 0.22f;
        public float plankDrop = 0.9f;

        [Header("Sound (비우면 자동 생성)")]
        public AudioClip bellClip;
        [Range(0f, 1f)] public float volume = 0.9f;

        public bool Repaired { get; private set; }
        public bool Repairing { get; private set; }

        AudioSource sfx;
        AudioClip clickClip, thunkClip;
        Material ghostMat, glowMat;
        Color ghostBase, glowBase;

        void Awake()
        {
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;
            if (!bellClip) bellClip = Bell("sfx_bell");
            clickClip = Click("sfx_ratchet");
            thunkClip = Thunk("sfx_thunk");

            if (ghost) { ghostMat = ghost.material; ghostBase = ghostMat.GetColor("_BaseColor"); }
            if (spotGlow)
            {
                glowMat = spotGlow.material;
                glowMat.EnableKeyword("_EMISSION");
                glowBase = glowMat.GetColor("_EmissionColor");
            }
            if (repairSpot) repairSpot.selectEntered.AddListener(_ => TryRepair(false));
            if ((debris == null || debris.Length == 0) && damageObjects != null && damageObjects.Length > 0 && damageObjects[0])
            {
                var list = new System.Collections.Generic.List<Transform>();
                foreach (Transform c in damageObjects[0].transform) list.Add(c);
                debris = list.ToArray();
            }
            if (repairedDeck) repairedDeck.SetActive(false);
            if (miniRepairedDeck) miniRepairedDeck.SetActive(false);
            if (completeMessage) completeMessage.SetActive(false);
        }

        void OnEnable() { MiniatureTravel.Arrived += OnArrived; }
        void OnDisable() { MiniatureTravel.Arrived -= OnArrived; }

        void OnArrived()
        {
            if (!Repaired && !string.IsNullOrEmpty(arrivalHint) && MiniatureTravel.Instance && MiniatureTravel.Instance.bigRoot && transform.IsChildOf(MiniatureTravel.Instance.bigRoot))
                GuideMessage.Show(arrivalHint, 5f, true);
        }

        /// 수리 시도. force = 드라이버 없이 (테스트)
        public void TryRepair(bool force)
        {
            if (Repaired || Repairing) return;
            if (!force && requireScrewdriver && !ToolInventory.HasScrewdriver)
            {
                GuideMessage.Show("드라이버가 필요합니다\n작업실 공구세트에서 드라이버를 집어 오세요", 4f);
                return;
            }
            StartCoroutine(RepairRoutine());
        }

        IEnumerator RepairRoutine()
        {
            Repairing = true;
            if (repairSpot) repairSpot.enabled = false;
            GuideMessage.Show("수리 중...", screwTime + 0.5f, true);

            // 1) 볼트 조이기: 드라이버 쥔 손이 볼트로 가서 비틀어 돌림 (딸깍딸깍)
            if (!skipScrew) yield return ScrewWithHand();
            if (ghost) ghost.gameObject.SetActive(false);

            // 2) 빨간 파편이 흔들리다 떠오르며 사라짐
            if (debris != null && debris.Length > 0)
            {
                foreach (var d in debris)
                {
                    if (!d || !d.gameObject.activeInHierarchy) continue;
                    StartCoroutine(Vanish(d));
                    yield return new WaitForSeconds(0.18f);
                }
                yield return new WaitForSeconds(0.75f);
            }

            // 2) 판자가 하나씩 내려앉음
            if (repairedDeck) repairedDeck.SetActive(true);
            if (deckRails) deckRails.SetActive(false);
            if (deckWalk) deckWalk.SetActive(false);
            if (deckPlanks != null)
            {
                foreach (var p in deckPlanks) if (p) p.gameObject.SetActive(false);
                foreach (var p in deckPlanks)
                {
                    if (!p) continue;
                    StartCoroutine(Drop(p));
                    yield return new WaitForSeconds(plankInterval);
                }
                yield return new WaitForSeconds(0.25f);
            }

            // 3) 난간 + 마무리
            if (deckRails) deckRails.SetActive(true);
            sfx.PlayOneShot(thunkClip, volume);
            Complete();
        }

        ControllerHand ToolHand()
        {
            foreach (var h in FindObjectsByType<ControllerHand>(FindObjectsSortMode.None))
                if (h.HoldingTool) return h;
            return null;
        }

        IEnumerator ScrewWithHand()
        {
            var hand = ToolHand();
            Vector3 top = spotScrew ? spotScrew.TransformPoint(0f, 0.04f, 0f) : transform.position;
            var cam = Camera.main;
            float yaw = cam ? cam.transform.eulerAngles.y : 0f;
            const int turns = 3;
            const float approach = 0.4f, twist = 0.5f, back = 0.18f;
            float nextClick = 0f;

            // 손이 볼트 위로 다가감
            for (float t = 0f; t < approach; t += Time.deltaTime)
            {
                float e = Mathf.SmoothStep(0f, 1f, t / approach);
                if (hand) hand.ToolPose(top + Vector3.up * 0.12f * (1f - e), 0f, e, yaw);
                yield return null;
            }
            for (int k = 0; k < turns; k++)
            {
                // 비틀기 (볼트도 같이 돎)
                float prev = 0f;
                for (float t = 0f; t < twist; t += Time.deltaTime)
                {
                    float a = Mathf.SmoothStep(0f, 1f, t / twist) * 90f;
                    if (spotScrew) spotScrew.Rotate(0f, a - prev, 0f, Space.Self);
                    prev = a;
                    if (hand) hand.ToolPose(top, a, 1f, yaw);
                    if (t >= nextClick) { sfx.PlayOneShot(clickClip, volume * 0.7f); nextClick += 0.12f; }
                    yield return null;
                }
                if (spotScrew) spotScrew.Rotate(0f, 90f - prev, 0f, Space.Self);
                nextClick = 0f;
                // 손목만 되돌리기 (볼트는 그대로)
                for (float t = 0f; t < back; t += Time.deltaTime)
                {
                    float a = (1f - t / back) * 90f;
                    if (hand) hand.ToolPose(top + Vector3.up * 0.015f, a, 1f, yaw);
                    yield return null;
                }
            }
            // 손이 돌아감
            for (float t = 0f; t < approach; t += Time.deltaTime)
            {
                float e = 1f - Mathf.SmoothStep(0f, 1f, t / approach);
                if (hand) hand.ToolPose(top + Vector3.up * 0.12f * (1f - e), 0f, e, yaw);
                yield return null;
            }
            if (hand) hand.EndToolPose();
        }

        /// 파편: 부르르 떨다가 위로 떠오르며 돌고 작아져 사라짐
        IEnumerator Vanish(Transform d)
        {
            foreach (var c in d.GetComponentsInChildren<Collider>()) c.enabled = false;
            Vector3 p0 = d.position;
            Quaternion r0 = d.rotation;
            Vector3 s0 = d.localScale;
            sfx.PlayOneShot(clickClip, volume * 0.5f);
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                d.position = p0 + Random.insideUnitSphere * 0.05f;
                yield return null;
            }
            for (float t = 0f; t < 0.55f; t += Time.deltaTime)
            {
                float e = t / 0.55f;
                d.position = p0 + Vector3.up * (1.2f * e);
                d.rotation = Quaternion.AngleAxis(540f * e, Vector3.up) * r0;
                d.localScale = s0 * (1f - e * e);
                yield return null;
            }
            d.gameObject.SetActive(false);
            sfx.PlayOneShot(thunkClip, volume * 0.35f);
        }

        IEnumerator Drop(Transform p)
        {
            Vector3 end = p.localPosition;
            p.localPosition = end + Vector3.up * plankDrop / Mathf.Max(1e-4f, p.parent.lossyScale.y);
            p.gameObject.SetActive(true);
            Vector3 start = p.localPosition;
            for (float t = 0f; t < 0.2f; t += Time.deltaTime)
            {
                float e = t / 0.2f;
                p.localPosition = Vector3.Lerp(start, end, e * e);
                yield return null;
            }
            p.localPosition = end;
            sfx.PlayOneShot(thunkClip, volume * 0.6f);
        }

        void Complete()
        {
            Repairing = false;
            Repaired = true;
            if (deckWalk) deckWalk.SetActive(true);
            if (miniRepairedDeck) miniRepairedDeck.SetActive(true);
            if (damageObjects != null) foreach (var d in damageObjects) if (d) d.SetActive(false);
            if (ghost) ghost.gameObject.SetActive(false);
            if (glowMat) glowMat.SetColor("_EmissionColor", new Color(0.3f, 1f, 0.4f) * 1.2f); // 초록 = 완료

            sfx.PlayOneShot(bellClip, volume);
            if (completeMessage) StartCoroutine(ShowMessage());
            if (QuestProgress.Instance) QuestProgress.Instance.Advance(unlockStage);
            if (task) task.Complete();
            Debug.Log("[BridgeRepair] 다리 수리 완료");
        }

        IEnumerator ShowMessage()
        {
            completeMessage.SetActive(true);
            yield return new WaitForSeconds(7f);
            completeMessage.SetActive(false);
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame) TryRepair(true);
#endif
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 3f);
            if (ghostMat && !Repaired)
            {
                var c = ghostBase;
                c.a = ghostBase.a * pulse;
                ghostMat.SetColor("_BaseColor", c);
            }
            if (glowMat && !Repaired && !Repairing)
            {
                bool ready = !requireScrewdriver || ToolInventory.HasScrewdriver;
                glowMat.SetColor("_EmissionColor", glowBase * (ready ? 0.6f + 1.2f * pulse : 0.25f));
            }
            if (completeMessage && completeMessage.activeSelf)
            {
                var cam = Camera.main;
                if (cam)
                {
                    var d = completeMessage.transform.position - cam.transform.position;
                    d.y = 0f;
                    if (d.sqrMagnitude > 1e-4f) completeMessage.transform.rotation = Quaternion.LookRotation(d);
                }
            }
        }

        // ------------------------------------------------------------------
        // 효과음 (코드로 생성)
        // ------------------------------------------------------------------
        /// 벨소리: 가게 문 종처럼 "딩-딩"
        public static AudioClip Bell(string name)
        {
            const int rate = 44100;
            const float sec = 2.6f;
            int n = (int)(sec * rate);
            var d = new float[n];
            float[] ratio = { 1f, 2.0f, 2.76f, 3.9f, 5.4f };
            float[] amp = { 0.5f, 0.28f, 0.2f, 0.12f, 0.07f };
            float[] strikes = { 0f, 0.32f };
            const float baseHz = 1046.5f;
            for (int s = 0; s < strikes.Length; s++)
            {
                int i0 = (int)(strikes[s] * rate);
                float g = s == 0 ? 1f : 0.8f;
                for (int i = i0; i < n; i++)
                {
                    float t = (i - i0) / (float)rate;
                    float v = 0f;
                    for (int k = 0; k < ratio.Length; k++)
                        v += amp[k] * Mathf.Sin(2f * Mathf.PI * baseHz * ratio[k] * t) * Mathf.Exp(-t * (1.6f + k * 1.3f));
                    d[i] += v * Mathf.Clamp01(t * 400f) * g;
                }
            }
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(d[i] * 0.7f, -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        /// 라쳇 딸깍 (짧은 금속 잡음)
        static AudioClip Click(string name)
        {
            const int rate = 22050;
            int n = rate / 25;
            var d = new float[n];
            var rnd = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 180f);
                d[i] = ((float)rnd.NextDouble() * 2f - 1f) * env * 0.6f + Mathf.Sin(2f * Mathf.PI * 3200f * t) * env * 0.3f;
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        /// 판자가 놓이는 "퉁" (낮은 나무 소리)
        static AudioClip Thunk(string name)
        {
            const int rate = 22050;
            int n = rate / 4;
            var d = new float[n];
            var rnd = new System.Random(3);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 28f);
                d[i] = (Mathf.Sin(2f * Mathf.PI * 140f * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * 310f * t) * 0.25f
                        + ((float)rnd.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 120f) * 0.3f) * env;
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}
