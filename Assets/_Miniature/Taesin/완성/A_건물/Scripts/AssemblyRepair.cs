using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions
{
    /// <summary>
    /// 순서대로 부품 끼우기 수리 (피라미드 층 쌓기 방식을 일반화한 것. 모형 A: 성당).
    /// - 부품(AssemblyPiece)은 작업대 위에 흩어져 있고, 잡아서 제자리에 놓으면 고정된다.
    /// - 위에서부터 차례대로. 지금 차례가 아닌 부품은 끼워지지 않는다.
    /// - 다음에 끼울 자리는 항상 흰색 반투명으로 보인다.
    /// - 맞는 부품을 들고 끼울 수 있는 거리까지 오면 자리가 하늘색으로 바뀐다.
    /// - 틀린 부품을 들고 끼우려 하면, 지금 끼워야 할 부품이 금색으로 빛난다.
    /// - 왼쪽 위 체크리스트에 "성당 (n/N)" 표시. 모두 끼우면 onCompleted.
    /// 키보드 F7 = 다음 부품 자동으로 끼우기 (시험용).
    /// </summary>
    public class AssemblyRepair : MonoBehaviour
    {
        [System.Serializable]
        public class Step
        {
            [Tooltip("이 단계에서 끼울 부품")] public AssemblyPiece piece;
            [Tooltip("부품이 들어갈 자리 (위치·방향)")] public Transform target;
            [Tooltip("이 단계 동안 목표창에 보일 안내")] [TextArea(1, 3)] public string goal;
        }

        [Header("단계 (위에서부터 차례대로)")]
        public Step[] steps;

        [Header("거리 (m)")]
        [Tooltip("이 거리 안에서 놓으면 딱 끼워짐 (자리가 하늘색)")] public float snapDistance = 0.08f;
        [Tooltip("틀린 부품을 들고 자리에서 이 거리 안으로 오면 맞는 부품을 금색으로 표시")] public float wrongDistance = 0.2f;

        [Header("끼인 부품 되돌리기")]
        [Tooltip("이 렌더러(건물 본체) 범위 안에 부품이 떨어져 있으면 잡기 어려우니 처음 자리로 되돌림")] public Renderer stuckArea;
        [Tooltip("범위 안 또는 작업대 아래로 떨어진 채 이 시간(초)이 지나면 되돌림")] public float returnDelay = 1.5f;
        [Tooltip("처음 자리보다 이만큼(m) 아래로 떨어지면 (바닥 등) 되돌림")] public float fallDistance = 0.25f;
        [Tooltip("안전장치: 처음 자리를 벗어난 채 이 시간(초) 동안 아무도 안 잡으면 처음 자리로 되돌림 (0 = 끔)")] public float lostSeconds = 30f;

        [Header("표시 색")]
        [Tooltip("반투명 머티리얼 (URP Unlit Transparent)")] public Material ghostMaterial;
        public Color nextColor = new Color(1f, 1f, 1f, 0.35f);          // 흰색: 다음에 끼울 자리
        public Color readyColor = new Color(0.45f, 0.85f, 1f, 0.55f);   // 하늘색: 지금 놓으면 끼워짐
        public Color hintColor = new Color(1f, 0.78f, 0.15f, 0.6f);     // 금색: 지금 끼워야 할 부품
        [Tooltip("틀린 부품을 놓은 뒤 금색 표시를 몇 초 더 보여 줄지")] public float hintHold = 2f;

        [Header("작업대에 놓기 (Play 시 자동 배치)")]
        [Tooltip("켜 두면 Play 할 때 이 프리팹이 작업대에 놓이고, 작업대의 마을 모형은 Play 동안만 꺼짐 (씬은 안 바뀜)")]
        public bool testOnPlay = true;
        public bool hideOldMiniature = true;
        [Tooltip("테스트용: 다 고치면 몇 초 뒤 이 모형을 치우고 다음 수리(작업대 마을 모형 = 중세마을 1)를 다시 보여 줌")]
        public bool testNextOnComplete = true;
        public float testNextDelay = 3f;

        [Header("문구")]
        public string tutorialText = "흰색 자리에 맞게 설치하세요";
        public float tutorialSeconds = 4f;
        public string taskTitle = "성당";
        public string doneGoalText = "성당 수리 완료!";
        public string doneMessage = "성당 수리 완료!";

        public UnityEvent onCompleted;

        public int Next { get; private set; }
        public bool Done => steps == null || Next >= steps.Length;

        GameObject[] ghosts;
        AssemblyPiece[] allPieces;
        Vector3[] homePos; Quaternion[] homeRot; float[] stuckTime, lostTime;
        Material ghostMat, goldMat;
        float hintTimer;
        string hudGoal, hudList;
        float hudCheck;

        void Start()
        {
            int n = steps.Length;
            ghosts = new GameObject[n];
            if (ghostMaterial)
            {
                ghostMat = new Material(ghostMaterial);
                goldMat = new Material(ghostMaterial);
                SetColor(goldMat, hintColor);
                goldMat.renderQueue = ghostMaterial.renderQueue + 1;
            }
            allPieces = new AssemblyPiece[n];
            homePos = new Vector3[n]; homeRot = new Quaternion[n]; stuckTime = new float[n]; lostTime = new float[n];
            for (int i = 0; i < n; i++)
            {
                var p = steps[i].piece;
                allPieces[i] = p;
                homePos[i] = p.transform.position; homeRot[i] = p.transform.rotation;
                p.owner = this;
                var mesh = p.GetComponent<MeshFilter>().sharedMesh;
                ghosts[i] = Overlay("Ghost_" + (i + 1), steps[i].target, mesh, ghostMat, Vector3.one);
                // 금색 테두리: 부품보다 살짝 크게 (피벗 = 부품 가운데)
                if (!p.goldShell) p.goldShell = Overlay("GoldHint", p.transform, mesh, goldMat, Vector3.one * 1.12f);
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

        bool Near(AssemblyPiece p, Transform target, float dist) =>
            Vector3.Distance(p.transform.position, target.position) < dist;

        /// 지금 차례 자리에 맞는 부품인지 (같은 group 이면 OK)
        bool Fits(AssemblyPiece p) => !Done && !p.Placed && steps[Next].piece.SameKind(p);

        void Update()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);

            // 1) 다음 자리: 항상 흰색, 맞는 부품이 끼울 거리 안이면 하늘색
            for (int i = 0; i < ghosts.Length; i++)
                if (ghosts[i] && ghosts[i].activeSelf != (i == Next)) ghosts[i].SetActive(i == Next);
            if (!Done && ghostMat)
            {
                bool ready = false;
                foreach (var s in steps)
                    if (s.piece.Held && Fits(s.piece) && Near(s.piece, steps[Next].target, snapDistance)) { ready = true; break; }
                var c = ready ? readyColor : nextColor;
                c.a *= ready ? 1f : Mathf.Lerp(0.7f, 1f, pulse);
                SetColor(ghostMat, c);
            }

            // 2) 틀린 부품을 들고 자리로 가져가면 → 끼워야 할 부품을 금색으로
            if (!Done)
                foreach (var s in steps)
                    if (s.piece.Held && !s.piece.Placed && !Fits(s.piece) && Near(s.piece, steps[Next].target, wrongDistance))
                    { hintTimer = hintHold; break; }
            hintTimer -= Time.deltaTime;
            bool showGold = !Done && hintTimer > 0f;
            for (int i = 0; i < steps.Length; i++)
            {
                var sh = steps[i].piece.goldShell;
                bool on = showGold && i == Next;
                if (sh && sh.activeSelf != on) sh.SetActive(on);
            }
            if (showGold && goldMat) { var g = hintColor; g.a *= Mathf.Lerp(0.5f, 1f, pulse); SetColor(goldMat, g); }

            // 3) 건물 안쪽에 끼였거나 바닥으로 떨어진 부품은 잠시 뒤 처음 자리(작업대 위)로 되돌림
            ReturnStuckPieces();

            // 4) 목표창이 다른 내용으로 바뀌면 다시 이 수리 내용으로
            hudCheck -= Time.deltaTime;
            if (hudCheck <= 0f)
            {
                hudCheck = 1f;
                var hud = GoalHud.Instance;
                if (hud && hudList != null && !hud.CurrentText.Contains(hudList)) PushHud();
            }

#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f7Key.wasPressedThisFrame && !Done) Place(steps[Next].piece, true);
#endif
        }

        void ReturnStuckPieces()
        {
            Bounds area = default;
            bool hasArea = stuckArea;
            if (hasArea) { area = stuckArea.bounds; area.Expand(new Vector3(0.02f, 0.05f, 0.02f)); }
            for (int i = 0; i < allPieces.Length; i++)
            {
                var p = allPieces[i];
                if (!p || p.Placed || p.Held) { stuckTime[i] = 0f; lostTime[i] = 0f; continue; }
                var pos = p.transform.position;
                // 건물 안쪽에 끼임 / 작업대 아래로 떨어짐 → 잠깐 뒤 되돌림
                bool stuck = (hasArea && area.Contains(pos)) || pos.y < homePos[i].y - fallDistance;
                stuckTime[i] = stuck ? stuckTime[i] + Time.deltaTime : 0f;
                // 안전장치: 처음 자리를 벗어난 채 오래 방치됨 → 되돌림
                bool away = (pos - homePos[i]).sqrMagnitude > 0.08f * 0.08f;
                lostTime[i] = away ? lostTime[i] + Time.deltaTime : 0f;
                bool lost = lostSeconds > 0f && lostTime[i] >= lostSeconds;
                if (stuckTime[i] < returnDelay && !lost) continue;
                stuckTime[i] = 0f; lostTime[i] = 0f;
                if (p.Body)
                {
                    if (!p.Body.isKinematic) { p.Body.linearVelocity = Vector3.zero; p.Body.angularVelocity = Vector3.zero; }
                    p.Body.position = homePos[i]; p.Body.rotation = homeRot[i];
                }
                p.transform.SetPositionAndRotation(homePos[i], homeRot[i]);
                ShopSfx.Play(ShopSfx.Click, 0.5f);
                GuideMessage.Show("부품이 작업대 위로 돌아왔어요", 2f);
            }
        }

        void RefreshHud()
        {
            string item = $"{taskTitle} ({Next}/{steps.Length})";
            hudList = Done ? $"<color=#8BE08B>■ {item}</color>" : "□ " + item;
            hudGoal = Done ? doneGoalText : steps[Next].goal;
            PushHud();
        }

        void PushHud()
        {
            var hud = GoalHud.Instance;
            if (!hud) return;
            hud.Show(true);
            hud.Set(hudGoal, hudList);
        }

        internal void OnGrabbed(AssemblyPiece p)
        {
            ShopSfx.Play(ShopSfx.Click, 0.4f);
        }

        internal void OnReleased(AssemblyPiece p)
        {
            if (p.Placed || Done) return;
            var target = steps[Next].target;
            if (Fits(p))
            {
                if (Near(p, target, snapDistance)) StartCoroutine(PlaceNextFrame(p));
                return;
            }
            if (Near(p, target, wrongDistance))
            {
                ShopSfx.Play(ShopSfx.Fail, 0.5f);
                hintTimer = hintHold;
            }
        }

        IEnumerator PlaceNextFrame(AssemblyPiece p)
        {
            yield return null; // XRI 가 놓을 때 Rigidbody 설정을 되돌린 다음에 고정
            Place(p, false);
        }

        /// 부품을 지금 차례 자리에 고정 (맞는 부품일 때만)
        public bool Place(AssemblyPiece p, bool glideFromCurrent)
        {
            if (!Fits(p)) return false;
            // 모양이 같은 다른 부품이면 단계끼리 부품을 맞바꿔서 이 부품을 지금 단계에 씀
            int own = System.Array.FindIndex(steps, s => s.piece == p);
            if (own > Next) { steps[own].piece = steps[Next].piece; steps[Next].piece = p; }

            var target = steps[Next].target;
            p.Placed = true;
            Next++;
            hintTimer = 0f;
            if (p.Held && p.Grab.interactionManager)
                p.Grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)p.Grab);
            p.Grab.enabled = false;
            if (p.Body) { p.Body.isKinematic = true; p.Body.useGravity = false; }
            foreach (var c in p.GetComponents<Collider>()) c.enabled = false;
            StartCoroutine(Glide(p, target, glideFromCurrent ? 0.6f : 0.2f));
            return true;
        }

        IEnumerator Glide(AssemblyPiece p, Transform target, float time)
        {
            var t = p.transform;
            Vector3 p0 = t.position; Quaternion r0 = t.rotation;
            for (float k = 0f; k < time; k += Time.deltaTime)
            {
                float s = Mathf.SmoothStep(0f, 1f, k / time);
                t.SetPositionAndRotation(Vector3.Lerp(p0, target.position, s), Quaternion.Slerp(r0, target.rotation, s));
                yield return null;
            }
            t.SetPositionAndRotation(target.position, target.rotation);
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
            if (!string.IsNullOrEmpty(doneMessage)) GuideMessage.Show(doneMessage, 4f, true);
            onCompleted?.Invoke();
        }
    }
}
