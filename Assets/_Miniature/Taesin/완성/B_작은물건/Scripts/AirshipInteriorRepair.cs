// 태신 영역: 모형 B 비행선 내부 수리 (소인 튜토리얼, 순서 상관없음)
//  수리_1 레버: 패널의 레버 3개 중 하나가 뽑혀 바닥에 → 패널 홈에 다시 꽂기
//  수리_2 조타 핸들: 기둥에서 빠져 객실 탁자 위에 → 기둥에 다시 끼우기
//  수리_3 톱니: 엔진 앞 톱니 3개 중 왼쪽 위 큰 톱니가 바닥에 → 끼우면 톱니·엔진 바퀴·바깥 프로펠러가 돎
//  - 끼울 자리는 처음부터 흰색 반투명, 맞는 부품을 들고 가까이 가면 하늘색, 놓으면 끼워짐
//  - 다른 부품을 엉뚱한 자리에 대면 그 자리에 맞는 부품이 노랗게 빛남
//  - 떨어지거나 끼여 1.5초, 처음 자리를 벗어나 30초 방치되면 처음 자리로
//  - 셋 다 끼우면 AirshipRepair.Complete() (30초 뒤 자동 귀환). 시험 키 F10 = 하나씩 자동 끼우기
using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions
{
    public class AirshipInteriorRepair : MonoBehaviour
    {
        [System.Serializable]
        public class Slot
        {
            public string title = "레버";
            public AirshipPiece piece;
            [Tooltip("부품이 들어갈 자리 (위치·방향)")] public Transform target;
            [Tooltip("이 거리(m) 안에서 놓으면 끼워짐")] public float snapDistance = 0.25f;
            [Tooltip("끼우면 돌기 시작하는 것 (톱니·엔진 바퀴). 바깥 프로펠러는 작업대 모형에서 자동으로 찾음")]
            public AirshipSpinner[] spinOnPlaced;
            public bool spinShipPropellers;
        }

        public Slot[] slots;
        [Tooltip("다른 부품을 이 거리 안에 대면 맞는 부품을 노랗게")] public float wrongDistance = 0.45f;

        [Header("되돌리기")]
        [Tooltip("끼였거나 떨어진 채 이 시간(초)이 지나면 처음 자리로")] public float returnDelay = 1.5f;
        [Tooltip("처음 자리보다 이만큼(m) 아래로 떨어지면 되돌림")] public float fallDistance = 0.6f;
        [Tooltip("처음 자리를 벗어난 채 이 시간(초) 동안 아무도 안 잡으면 되돌림 (0 = 끔)")] public float lostSeconds = 30f;
        [Tooltip("이 렌더러들 범위 안(엔진·기둥 속)에 끼이면 되돌림")] public Renderer[] stuckAreas;

        [Header("표시")]
        [Tooltip("반투명 머티리얼 (A 성당과 같은 M_A_Ghost)")] public Material ghostMaterial;
        public Color nextColor = new Color(1f, 1f, 1f, 0.35f);
        public Color readyColor = new Color(0.45f, 0.85f, 1f, 0.55f);
        public Color hintColor = new Color(1f, 0.85f, 0.15f, 0.6f);
        public float hintHold = 2f;

        [Header("문구")]
        public string taskTitle = "비행선";
        public string tutorialText = "흰색 자리에 맞게 설치하세요";
        public string goalText = "흰색 자리에 레버·조타 핸들·톱니를 끼워 주세요";

        public int PlacedCount { get; private set; }
        public bool Done => slots == null || PlacedCount >= slots.Length;

        GameObject[] ghosts;
        Vector3[] homePos; Quaternion[] homeRot; float[] stuckTime, lostTime, hintTime;
        Material[] ghostMats; Material hintMat;   // 자리마다 따로 (맞는 자리만 하늘색)
        bool wasInside;
        float hudCheck;

        void Start()
        {
            int n = slots.Length;
            ghosts = new GameObject[n];
            homePos = new Vector3[n]; homeRot = new Quaternion[n];
            stuckTime = new float[n]; lostTime = new float[n]; hintTime = new float[n];
            if (ghostMaterial)
            {
                hintMat = new Material(ghostMaterial);
                SetColor(hintMat, hintColor);
                hintMat.renderQueue = ghostMaterial.renderQueue + 1;
            }
            ghostMats = new Material[n];
            for (int i = 0; i < n; i++)
            {
                if (ghostMaterial) ghostMats[i] = new Material(ghostMaterial);
                var p = slots[i].piece;
                p.owner = this;
                homePos[i] = p.transform.position; homeRot[i] = p.transform.rotation;
                var mesh = p.GetComponent<MeshFilter>().sharedMesh;
                ghosts[i] = Overlay("Ghost (끼울 자리)", slots[i].target, mesh, ghostMats[i], Vector3.one);
                ghosts[i].SetActive(true);
                if (!p.hintShell) p.hintShell = Overlay("Hint (노랑)", p.transform, mesh, hintMat, Vector3.one * 1.08f);
            }
        }

        static GameObject Overlay(string name, Transform parent, Mesh mesh, Material mat, Vector3 scale)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>();
            var ms = new Material[Mathf.Max(1, mesh ? mesh.subMeshCount : 1)];
            for (int i = 0; i < ms.Length; i++) ms[i] = mat;
            mr.sharedMaterials = ms;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            g.SetActive(false);
            return g;
        }

        static void SetColor(Material m, Color c)
        {
            if (!m) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); else m.color = c;
        }

        static bool Near(AirshipPiece p, Transform t, float d) => (p.transform.position - t.position).sqrMagnitude < d * d;

        void Update()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);

            // 1) 자리 색: 흰색, 맞는 부품을 들고 가까이 오면 하늘색
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i];
                if (s.piece.Placed || ghostMats[i] == null) continue;
                bool ready = s.piece.Held && Near(s.piece, s.target, s.snapDistance);
                var c = ready ? readyColor : nextColor;
                c.a *= ready ? 1f : Mathf.Lerp(0.7f, 1f, pulse);
                SetColor(ghostMats[i], c);
            }

            // 2) 다른 부품을 엉뚱한 자리에 대면 → 그 자리의 부품을 노랗게
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].piece.Placed) { hintTime[i] = 0f; continue; }
                foreach (var o in slots)
                    if (o != slots[i] && o.piece.Held && !o.piece.Placed && Near(o.piece, slots[i].target, wrongDistance)) hintTime[i] = hintHold;
                hintTime[i] -= Time.deltaTime;
                var sh = slots[i].piece.hintShell;
                bool on = hintTime[i] > 0f;
                if (sh && sh.activeSelf != on) sh.SetActive(on);
            }
            if (hintMat) { var g = hintColor; g.a *= Mathf.Lerp(0.5f, 1f, pulse); SetColor(hintMat, g); }

            ReturnStuckPieces();

            // 3) 안에 들어왔을 때 안내·목표창
            bool inside = AirshipRepair.Inside && !AirshipRepair.Busy;
            if (inside && !wasInside && !Done) GuideMessage.Show(tutorialText, 4f);
            wasInside = inside;
            if (AirshipRepair.Inside)
            {
                hudCheck -= Time.deltaTime;
                if (hudCheck <= 0f) { hudCheck = 1f; PushHud(false); }
            }
        }

        void ReturnStuckPieces()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                var p = slots[i].piece;
                if (!p || p.Placed || p.Held) { stuckTime[i] = 0f; lostTime[i] = 0f; continue; }
                var pos = p.transform.position;
                bool stuck = pos.y < homePos[i].y - fallDistance;
                if (!stuck && stuckAreas != null)
                    foreach (var r in stuckAreas) if (r && r.bounds.Contains(pos)) { stuck = true; break; }
                stuckTime[i] = stuck ? stuckTime[i] + Time.deltaTime : 0f;
                bool away = (pos - homePos[i]).sqrMagnitude > 0.15f * 0.15f;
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
                GuideMessage.Show($"{slots[i].title}이(가) 처음 자리로 돌아왔어요", 2f);
            }
        }

        // ------------------------------------------------------------------
        string ListText()
        {
            string head = $"{taskTitle} ({PlacedCount}/{slots.Length})";
            var sb = new System.Text.StringBuilder(Done ? $"<color=#8BE08B>■ {head}</color>" : "□ " + head);
            foreach (var s in slots)
                sb.Append(s.piece.Placed ? $"\n   <color=#8BE08B>■ {s.title}</color>" : $"\n   □ {s.title}");
            return sb.ToString();
        }

        void PushHud(bool force)
        {
            var hud = GoalHud.Instance;
            if (!hud) return;
            string list = ListText();
            if (!force && hud.CurrentText.Contains(list)) return;
            hud.Show(true);
            hud.Set(Done ? "비행선 수리 완료!" : goalText, list);
        }

        internal void OnGrabbed(AirshipPiece p) => ShopSfx.Play(ShopSfx.Click, 0.4f);

        internal void OnReleased(AirshipPiece p)
        {
            if (p.Placed) return;
            foreach (var s in slots)
            {
                if (s.piece == p && Near(p, s.target, s.snapDistance)) { StartCoroutine(PlaceNextFrame(s)); return; }
                if (s.piece != p && !s.piece.Placed && Near(p, s.target, wrongDistance))
                {
                    ShopSfx.Play(ShopSfx.Fail, 0.5f);
                    GuideMessage.Show($"여기는 {s.title} 자리예요", 2f);
                    return;
                }
            }
        }

        IEnumerator PlaceNextFrame(Slot s)
        {
            yield return null;   // XRI 가 놓을 때 Rigidbody 설정을 되돌린 다음에 고정
            Place(s, false);
        }

        /// 시험용(F10): 아직 안 끼운 부품 하나를 자동으로 끼움
        public bool AutoPlaceNext()
        {
            foreach (var s in slots) if (!s.piece.Placed) { Place(s, true); return true; }
            return false;
        }

        void Place(Slot s, bool glide)
        {
            var p = s.piece;
            if (p.Placed) return;
            p.Placed = true;
            if (p.Held && p.Grab.interactionManager)
                p.Grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)p.Grab);
            p.Grab.enabled = false;
            if (p.Body) { p.Body.isKinematic = true; p.Body.useGravity = false; }
            foreach (var c in p.GetComponents<Collider>()) c.enabled = false;
            if (p.hintShell) p.hintShell.SetActive(false);
            StartCoroutine(Glide(s, glide ? 0.6f : 0.2f));
        }

        IEnumerator Glide(Slot s, float time)
        {
            var t = s.piece.transform;
            Vector3 p0 = t.position; Quaternion r0 = t.rotation;
            for (float k = 0f; k < time; k += Time.deltaTime)
            {
                float e = Mathf.SmoothStep(0f, 1f, k / time);
                t.SetPositionAndRotation(Vector3.Lerp(p0, s.target.position, e), Quaternion.Slerp(r0, s.target.rotation, e));
                yield return null;
            }
            t.SetPositionAndRotation(s.target.position, s.target.rotation);
            t.SetParent(s.target, true);
            int i = System.Array.IndexOf(slots, s);
            if (i >= 0 && ghosts[i]) ghosts[i].SetActive(false);
            PlacedCount++;

            ShopSfx.Play(ShopSfx.Stone, 0.9f);
            XRFeedback.PulseBoth(0.6f, 0.12f);
            if (s.spinOnPlaced != null) foreach (var sp in s.spinOnPlaced) if (sp) sp.Run();
            if (s.spinShipPropellers && AirshipRepair.Instance && AirshipRepair.Instance.model)
                foreach (var sp in AirshipRepair.Instance.model.GetComponentsInChildren<AirshipSpinner>(true)) sp.Run();
            if (!Done) GuideMessage.Show($"{s.title} 수리 완료! ({PlacedCount}/{slots.Length})", 2.5f);
            PushHud(true);
            if (Done)
            {
                yield return new WaitForSeconds(0.4f);
                if (AirshipRepair.Instance) AirshipRepair.Instance.Complete();
            }
        }
    }
}
