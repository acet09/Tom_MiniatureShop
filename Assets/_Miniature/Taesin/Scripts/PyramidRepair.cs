using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Miniature.Missions
{
    /// <summary>
    /// 피라미드 층 쌓기 수리 (테스트).
    /// - 층(PyramidLayer)은 작업대 위에 흩어져 있고, 플레이어가 잡아서 제자리에 놓으면 고정된다.
    /// - 반드시 맨 아래층부터 차례대로. 다음 차례가 아닌 층은 끼워지지 않는다.
    /// - 다음 차례 층의 자리는 설치 전까지 항상 흰색 반투명으로 보인다.
    /// - 맞는 층을 들고 끼울 수 있는 거리까지 오면 자리가 하늘색으로 바뀐다.
    /// - 틀린 층을 들고 끼우려 하면, 지금 끼워야 할 층이 금색으로 빛난다.
    /// - 목표창(왼쪽 위 체크리스트)에 "피라미드 (n/6)" 표시. 모두 끼우면 onCompleted.
    /// 키보드 F6 = 다음 층 자동으로 끼우기 (시험용).
    /// </summary>
    public class PyramidRepair : MonoBehaviour
    {
        [Header("층 (0 = 맨 아래)")]
        public PyramidLayer[] layers;
        [Tooltip("층이 들어갈 자리의 기준 (피라미드 바닥 중앙). 층 i 의 자리 = targets[i]")]
        public Transform[] targets;

        [Header("거리 (m)")]
        [Tooltip("이 거리 안에서 놓으면 딱 끼워짐 (자리가 하늘색)")] public float snapDistance = 0.12f;
        [Tooltip("틀린 층을 들고 자리에서 이 거리 안으로 오면 맞는 층을 금색으로 표시")] public float wrongDistance = 0.3f;

        [Header("표시 색")]
        [Tooltip("반투명 머티리얼 (URP Unlit Transparent)")] public Material ghostMaterial;
        public Color nextColor = new Color(1f, 1f, 1f, 0.35f);          // 흰색: 다음에 끼울 자리
        public Color readyColor = new Color(0.45f, 0.85f, 1f, 0.55f);   // 하늘색: 지금 놓으면 끼워짐
        public Color hintColor = new Color(1f, 0.78f, 0.15f, 0.6f);     // 금색: 지금 끼워야 할 층
        [Tooltip("틀린 층을 놓은 뒤 금색 표시를 몇 초 더 보여 줄지")] public float hintHold = 2f;

        [Header("테스트 실행 (Play 시 자동 배치)")]
        [Tooltip("켜 두면 Play 할 때 이 프리팹이 작업대에 놓이고 기존 미니어처는 잠깐 꺼짐 (씬은 안 바뀜)")]
        public bool testOnPlay = true;
        public bool hideOldMiniature = true;
        [Tooltip("작업대 포탈(작아지기)도 끌지. 기본은 끄지 않음")] public bool hideBenchPortal = false;

        [Header("문구")]
        public string tutorialText = "흰색 자리에 맞게 설치하세요";
        public float tutorialSeconds = 4f;
        public string taskTitle = "피라미드";
        public string goalText = "맨 아래층부터 흰색 자리에\n피라미드 층을 끼우세요";
        public string doneGoalText = "피라미드 수리 완료!";

        public UnityEvent onCompleted;

        public int Next { get; private set; }
        public bool Done => Next >= layers.Length;

        GameObject[] ghosts;
        GameObject[] shells;   // 금색 테두리
        Material ghostMat, goldMat;
        float hintTimer;
        string hudGoal, hudList;
        float hudCheck;

        void Start()
        {
            ghosts = new GameObject[layers.Length];
            shells = new GameObject[layers.Length];
            if (ghostMaterial)
            {
                ghostMat = new Material(ghostMaterial);
                goldMat = new Material(ghostMaterial);
                SetColor(goldMat, hintColor);
                goldMat.renderQueue = ghostMaterial.renderQueue + 1;
            }
            for (int i = 0; i < layers.Length; i++)
            {
                var l = layers[i];
                l.index = i;
                l.owner = this;
                var mesh = l.GetComponent<MeshFilter>().sharedMesh;
                ghosts[i] = Overlay("Ghost_" + (i + 1), targets[i], mesh, ghostMat, Vector3.one);
                // 금색 테두리: 층보다 살짝 크게 (피벗이 바닥 중앙이라 아래로 조금 내림)
                var sh = Overlay("GoldHint", l.transform, mesh, goldMat, new Vector3(1.08f, 1.15f, 1.08f));
                sh.transform.localPosition = new Vector3(0f, -mesh.bounds.size.y * 0.05f, 0f);
                shells[i] = sh;
            }
            GuideMessage.Show(tutorialText, tutorialSeconds);
            RefreshHud();
        }

        static GameObject Overlay(string name, Transform parent, Mesh mesh, Material mat, Vector3 scale)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            g.SetActive(false);
            return g;
        }

        static void SetColor(Material m, Color c)
        {
            if (!m) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            else m.color = c;
        }

        void Update()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);

            // 1) 다음 자리: 항상 흰색, 맞는 층이 끼울 거리 안이면 하늘색
            for (int i = 0; i < ghosts.Length; i++)
                if (ghosts[i] && ghosts[i].activeSelf != (i == Next)) ghosts[i].SetActive(i == Next);
            if (!Done && ghostMat)
            {
                var l = layers[Next];
                bool ready = l.Held && Vector3.Distance(l.transform.position, targets[Next].position) < snapDistance;
                var c = ready ? readyColor : nextColor;
                c.a *= ready ? 1f : Mathf.Lerp(0.7f, 1f, pulse);
                SetColor(ghostMat, c);
            }

            // 2) 틀린 층을 들고 자리로 가져가면 → 끼워야 할 층을 금색으로
            if (!Done)
                for (int i = Next + 1; i < layers.Length; i++)
                    if (layers[i].Held && Vector3.Distance(layers[i].transform.position, targets[Next].position) < wrongDistance)
                    { hintTimer = hintHold; break; }
            hintTimer -= Time.deltaTime;
            bool showGold = !Done && hintTimer > 0f;
            for (int i = 0; i < shells.Length; i++)
            {
                bool on = showGold && i == Next;
                if (shells[i] && shells[i].activeSelf != on) shells[i].SetActive(on);
            }
            if (showGold && goldMat) { var g = hintColor; g.a *= Mathf.Lerp(0.5f, 1f, pulse); SetColor(goldMat, g); }

            // 3) 목표창이 다른 내용으로 바뀌면 다시 피라미드 내용으로
            hudCheck -= Time.deltaTime;
            if (hudCheck <= 0f)
            {
                hudCheck = 1f;
                var hud = GoalHud.Instance;
                if (hud && hudList != null && !hud.CurrentText.Contains(hudList)) PushHud();
            }

#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f6Key.wasPressedThisFrame && !Done) Place(layers[Next], true);
#endif
        }

        void RefreshHud()
        {
            string item = $"{taskTitle} ({Next}/{layers.Length})";
            hudList = Done ? $"<color=#8BE08B>■ {item}</color>" : "□ " + item;
            hudGoal = Done ? doneGoalText : goalText;
            PushHud();
        }

        void PushHud()
        {
            var hud = GoalHud.Instance;
            if (!hud) return;
            hud.Show(true);
            hud.Set(hudGoal, hudList);
        }

        internal void OnGrabbed(PyramidLayer l, IXRSelectInteractor who)
        {
            ShopSfx.Play(ShopSfx.Click, 0.4f);
        }

        internal void OnReleased(PyramidLayer l)
        {
            if (l.Placed || Done) return;
            if (l.index == Next)
            {
                if (Vector3.Distance(l.transform.position, targets[l.index].position) < snapDistance) StartCoroutine(PlaceNextFrame(l));
                return;
            }
            if (l.index > Next && Vector3.Distance(l.transform.position, targets[Next].position) < wrongDistance)
            {
                ShopSfx.Play(ShopSfx.Fail, 0.5f);
                hintTimer = hintHold;
            }
        }

        IEnumerator PlaceNextFrame(PyramidLayer l)
        {
            yield return null; // XRI 가 놓을 때 Rigidbody 설정을 되돌린 다음에 고정
            Place(l, false);
        }

        /// 층을 제자리에 고정 (순서가 맞을 때만)
        public bool Place(PyramidLayer l, bool glideFromCurrent)
        {
            if (l.Placed || l.index != Next) return false;
            l.Placed = true;
            Next++;
            hintTimer = 0f;
            if (l.Held && l.Grab.interactionManager)
                l.Grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)l.Grab);
            l.Grab.enabled = false;
            if (l.Body) { l.Body.isKinematic = true; l.Body.useGravity = false; }
            StartCoroutine(Glide(l, targets[l.index], glideFromCurrent ? 0.6f : 0.2f));
            return true;
        }

        IEnumerator Glide(PyramidLayer l, Transform target, float time)
        {
            var t = l.transform;
            Vector3 p0 = t.position; Quaternion r0 = t.rotation;
            // 4방향 대칭이라 가장 가까운 90도 방향으로 맞춤
            Quaternion best = target.rotation; float bestAng = 999f;
            for (int k = 0; k < 4; k++)
            {
                var q = target.rotation * Quaternion.Euler(0f, 90f * k, 0f);
                float a = Quaternion.Angle(r0, q);
                if (a < bestAng) { bestAng = a; best = q; }
            }
            for (float k = 0f; k < time; k += Time.deltaTime)
            {
                float s = Mathf.SmoothStep(0f, 1f, k / time);
                t.SetPositionAndRotation(Vector3.Lerp(p0, target.position, s), Quaternion.Slerp(r0, best, s));
                yield return null;
            }
            t.SetPositionAndRotation(target.position, best);
            t.SetParent(target, true);

            ShopSfx.Play(ShopSfx.Stone, 0.9f);
            XRFeedback.PulseBoth(0.6f, 0.12f);
            RefreshHud();
            if (Done) StartCoroutine(Finish());
        }

        IEnumerator Finish()
        {
            yield return new WaitForSeconds(0.3f);
            ShopSfx.Play(ShopSfx.Success, 0.8f);
            XRFeedback.PulseBoth(0.9f, 0.25f);
            onCompleted?.Invoke();
        }
    }
}
