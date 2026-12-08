using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions
{
    /// <summary>
    /// 중세마을 1 석상 수리: 땅에 떨어진 투구·방패·팔을 들고 가서 석상 제자리에 대면 끼워진다 (순서 상관없음).
    /// 튜토리얼 아님: 자리는 미리 안 보여 줌. 부품을 들고 자리 가까이(revealDistance) 오면 흰색 반투명, 끼울 만큼 가까우면 하늘색.
    /// 잃어버린 부품: 석상 몸 안에 끼였거나 바닥 아래로 떨어지면 1.5초 뒤, 처음 자리를 벗어나 30초 방치되면 처음 자리로.
    /// 다 끼우면 같은 오브젝트(또는 부모)의 RepairTask.Complete() → 체크리스트·귀환은 자동.
    /// 키보드 F8 = 남은 부품 하나 자동으로 끼우기 (시험용).
    /// </summary>
    public class StatueRepair : MonoBehaviour
    {
        public StatuePiece[] pieces;

        [Header("거리 (m)")]
        [Tooltip("자리에서 이 거리 안에서 놓으면 끼워짐 (자리가 하늘색)")] public float snapDistance = 0.35f;
        [Tooltip("부품을 들고 자리에서 이 거리 안에 오면 자리가 흰색으로 나타남 (미리 안 보여 줌)")] public float revealDistance = 1.2f;

        [Header("잃어버린 부품 되돌리기")]
        [Tooltip("이 콜라이더(석상 몸) 안에 부품이 끼여 있으면 처음 자리로")] public Collider stuckArea;
        public float returnDelay = 1.5f;
        [Tooltip("처음 자리보다 이만큼(m) 아래로 떨어지면 되돌림")] public float fallDistance = 1.5f;
        [Tooltip("처음 자리를 벗어난 채 이 시간(초) 동안 아무도 안 잡으면 되돌림 (0 = 끔)")] public float lostSeconds = 30f;

        [Header("표시 색")]
        [Tooltip("반투명 머티리얼 (URP Unlit Transparent)")] public Material ghostMaterial;
        public Color nextColor = new Color(1f, 1f, 1f, 0.35f);
        public Color readyColor = new Color(0.45f, 0.85f, 1f, 0.55f);

        [Header("문구")]
        public string startText = "석상의 투구·방패·팔을 찾아 제자리에 끼워 주세요";
        [Tooltip("석상에서 이 거리 안에 처음 들어오면 시작 안내")] public float startDistance = 6f;
        public string doneMessage = "석상 수리 완료!";

        public UnityEvent onCompleted;

        public int PlacedCount { get; private set; }
        public bool Done => PlacedCount >= pieces.Length;

        readonly List<GameObject> ghosts = new List<GameObject>();
        readonly List<Material> ghostMats = new List<Material>();
        Vector3[] homePos; Quaternion[] homeRot; float[] stuckTime, lostTime;
        bool started;

        void Start()
        {
            int n = pieces.Length;
            homePos = new Vector3[n]; homeRot = new Quaternion[n]; stuckTime = new float[n]; lostTime = new float[n];
            for (int i = 0; i < n; i++)
            {
                var p = pieces[i];
                p.owner = this;
                homePos[i] = p.transform.position; homeRot[i] = p.transform.rotation;
                Material m = ghostMaterial ? new Material(ghostMaterial) : null;
                ghostMats.Add(m);
                ghosts.Add(MakeGhost(p, m));
            }
        }

        /// 부품 모양 그대로 자리(target)에 반투명 복사본
        GameObject MakeGhost(StatuePiece p, Material mat)
        {
            var root = new GameObject("Ghost_" + p.name);
            root.transform.SetParent(p.target, false);
            foreach (var mf in p.GetComponentsInChildren<MeshFilter>())
            {
                var g = new GameObject(mf.name);
                g.transform.SetParent(root.transform, false);
                var m = p.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                g.transform.localPosition = m.GetColumn(3);
                g.transform.localRotation = m.rotation;
                g.transform.localScale = m.lossyScale;
                g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var mr = g.AddComponent<MeshRenderer>();
                var mats = new Material[mf.sharedMesh ? mf.sharedMesh.subMeshCount : 1];
                for (int k = 0; k < mats.Length; k++) mats[k] = mat;
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            root.SetActive(false);   // 들고 가까이 올 때만 켬
            return root;
        }

        static void SetColor(Material m, Color c)
        {
            if (!m) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            else m.color = c;
        }

        bool Near(StatuePiece p) => Vector3.Distance(p.transform.position, p.target.position) < snapDistance;

        void Update()
        {
            if (!started)
            {
                var cam = Camera.main;
                if (cam && Vector3.Distance(cam.transform.position, transform.position) < startDistance)
                {
                    started = true;
                    GuideMessage.Show(startText, 5f);
                }
            }

            // 튜토리얼 아님: 자리는 미리 안 보여 줌. 부품을 들고 가까이 왔을 때만 흰색, 끼울 만큼 가까우면 하늘색
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);
            for (int i = 0; i < pieces.Length; i++)
            {
                var p = pieces[i];
                bool show = !p.Placed && p.Held && Vector3.Distance(p.transform.position, p.target.position) < revealDistance;
                if (ghosts[i].activeSelf != show) ghosts[i].SetActive(show);
                if (!show) continue;
                bool ready = Near(p);
                var c = ready ? readyColor : nextColor;
                c.a *= ready ? 1f : Mathf.Lerp(0.7f, 1f, pulse);
                SetColor(ghostMats[i], c);
            }

            ReturnLostPieces();

#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f8Key.wasPressedThisFrame && !Done)
                foreach (var p in pieces) if (!p.Placed) { Place(p, true); break; }
#endif
        }

        void ReturnLostPieces()
        {
            bool hasArea = stuckArea && stuckArea.enabled;
            for (int i = 0; i < pieces.Length; i++)
            {
                var p = pieces[i];
                if (!p || p.Placed || p.Held) { stuckTime[i] = 0f; lostTime[i] = 0f; continue; }
                var pos = p.transform.position;
                bool stuck = (hasArea && (stuckArea.ClosestPoint(pos) - pos).sqrMagnitude < 1e-6f) || pos.y < homePos[i].y - fallDistance;
                stuckTime[i] = stuck ? stuckTime[i] + Time.deltaTime : 0f;
                bool away = (pos - homePos[i]).sqrMagnitude > 0.3f * 0.3f;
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
                GuideMessage.Show(p.label + "이(가) 석상 근처로 돌아왔어요", 2f);
            }
        }

        internal void OnGrabbed(StatuePiece p) => ShopSfx.Play(ShopSfx.Click, 0.4f);

        internal void OnReleased(StatuePiece p)
        {
            if (p.Placed || Done) return;
            if (Near(p)) StartCoroutine(PlaceNextFrame(p));
        }

        IEnumerator PlaceNextFrame(StatuePiece p)
        {
            yield return null; // XRI 가 놓을 때 Rigidbody 설정을 되돌린 다음에 고정
            Place(p, false);
        }

        public bool Place(StatuePiece p, bool glideFromCurrent)
        {
            if (p.Placed) return false;
            p.Placed = true;
            PlacedCount++;
            if (p.Held && p.Grab.interactionManager)
                p.Grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)p.Grab);
            p.Grab.enabled = false;
            if (p.Body) { p.Body.isKinematic = true; p.Body.useGravity = false; }
            foreach (var c in p.GetComponentsInChildren<Collider>()) c.enabled = false;
            StartCoroutine(Glide(p, glideFromCurrent ? 0.8f : 0.2f));
            return true;
        }

        IEnumerator Glide(StatuePiece p, float time)
        {
            var t = p.transform; var target = p.target;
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
            if (!Done) GuideMessage.Show($"{p.label} 끼움 ({PlacedCount}/{pieces.Length})", 2.5f, true);
            else StartCoroutine(Finish());
        }

        IEnumerator Finish()
        {
            yield return new WaitForSeconds(0.3f);
            ShopSfx.Play(ShopSfx.Success, 0.8f);
            XRFeedback.PulseBoth(0.9f, 0.25f);
            if (!string.IsNullOrEmpty(doneMessage)) GuideMessage.Show(doneMessage, 4f, true);
            onCompleted?.Invoke();
            var task = GetComponentInParent<RepairTask>();
            if (task) task.Complete();
        }
    }
}
