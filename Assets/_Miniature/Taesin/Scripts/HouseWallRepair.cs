using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions
{
    /// <summary>
    /// 중세마을 1 다리 건너 집(House_21) 정면 벽 수리.
    /// 1) 벽 끼우기 (거인): Play 하면 정면 1층 벽(문 둘레, 들보 아래~땅)이 작업대 모형·실제 크기 마을 둘 다에서 사라지고
    ///    뚫린 자리는 검게 막힘 (집 콜라이더는 그대로라 소인은 못 들어감). 같은 모양 벽이 작업대 위에 누워 있음 →
    ///    거인이 들어서 모형 집 빈자리에 대면 끼워짐. 튜토리얼 아님: 들고 가까이 오면 흰색, 끼울 만큼 가까우면 하늘색
    /// 2) 못 박기 (소인만): 벽을 끼운 뒤 작은 몸으로 집 앞에 가서 잡는 키 → 손에 망치.
    ///    못 자리 가까이(또는 못 자리를 보고)에서 잡는 키를 꾹 누르면 못이 생기고 망치를 3번 휘둘러 박음. 네 모서리 4개
    /// 3) 다 박으면 부모의 RepairTask.Complete() → 체크리스트 "집 벽"
    /// 시험 키: F3 = 벽 자동으로 끼우기 / 그다음부터 못 하나씩 바로 박기, F2 = 못 자리 빛 표시 켜기·끄기
    /// </summary>
    public class HouseWallRepair : MonoBehaviour
    {
        public const string HousePath = "Village1 (태신)/Buildings (건물)/House_21";
        const string BenchPath = "--WORKSHOP (수리점)--/Workbench (작업대)";
        const string CarrierName = "DioramaCarrier (미니어처 운반)";
        /// 벽 조각 기준점 (집 기준 좌표) = 정면 1층 벽 가운데
        /// (12-08) 키트집 마을: 집_14 를 House_21 로 감쌈. 정면 1층 = 창문 벽 2장 + 문 벽 1장 (z -2.3, 높이 0~2.5)
        public static readonly Vector3 WallPivot = new Vector3(0f, 1.25f, -2.3f);
        /// 벽이 빠진 자리 검은 막 크기 (가로·세로) 와 벽 안쪽으로 미는 거리 (문짝과 겹치지 않게)
        public static readonly Vector2 HoleSize = new Vector2(4.64f, 2.5f);
        const float CoverInset = 0.12f;

        /// 떼어 내는 조각: 정면 1층의 벽·창문·덧문 (문짝 Door_ 는 집에 남김)
        public static bool IsWallPart(Transform c)
        {
            if (c.localPosition.y > 0.5f || Mathf.Abs(c.localPosition.z - WallPivot.z) > 0.15f) return false;
            return c.name.StartsWith("Wall_") || c.name.StartsWith("Window_") || c.name.StartsWith("WindowShutters_");
        }

        public HouseWallPiece piece;

        [Header("작업대 위 처음 자리 (작업대 기준 좌표, 높이는 자동)")]
        public Vector3 benchSpot = new Vector3(-0.2f, 0f, 1.12f);

        [Header("거리 (m, 작업대 모형 크기 기준)")]
        [Tooltip("자리에서 이 거리 안에서 놓으면 끼워짐 (자리가 하늘색)")] public float snapDistance = 0.05f;
        [Tooltip("벽을 들고 자리에서 이 거리 안에 오면 자리가 흰색으로 나타남 (미리 안 보여 줌)")] public float revealDistance = 0.2f;

        [Header("잃어버린 벽 되돌리기")]
        public float returnDelay = 1.5f;
        public float fallDistance = 0.3f;
        [Tooltip("처음 자리를 벗어난 채 이 시간(초) 동안 아무도 안 잡으면 되돌림 (0 = 끔)")] public float lostSeconds = 30f;

        [Header("못 (실제 크기 집 기준 좌표, 벽 바깥면)")]
        [Tooltip("왼쪽 위·왼쪽 아래·오른쪽 위·오른쪽 아래 (12-08: 양쪽 모서리 나무 기둥, 창문 위·가운데 높이)")]
        public Vector3[] nailPoints =
        {
            new Vector3(-2.4f, 1.85f, -2.47f), new Vector3(-2.4f, 1.1f, -2.47f),
            new Vector3(2.4f, 1.85f, -2.47f), new Vector3(2.4f, 1.1f, -2.47f),
        };
        [Tooltip("켜면 못 자리가 노랗게 빛남. 끄면 표시 없음 (Play 중 F2 로 바꿔 보기)")] public bool glowMarkers = true;
        [Tooltip("못 하나에 망치 몇 번")] public int hitsPerNail = 3;
        [Tooltip("손이 못 자리에서 이 거리(m) 안이면 박음")] public float handReach = 1.3f;
        [Tooltip("또는 머리가 이 거리 안에서 못 자리를 보고 있으면 박음")] public float lookReach = 3f;
        [Tooltip("보는 방향과 못 자리 사이 각도(도)")] public float lookAngle = 30f;
        [Tooltip("집 벽에서 이 거리 안에서만 잡는 키로 망치를 듦")] public float hammerRange = 6f;

        [Header("머티리얼")]
        [Tooltip("반투명 머티리얼 (URP Unlit Transparent) — 자리 표시·못 빛")] public Material ghostMaterial;
        [Tooltip("뚫린 자리를 막는 검은 머티리얼")] public Material darkMaterial;
        public Color nextColor = new Color(1f, 1f, 1f, 0.35f);
        public Color readyColor = new Color(0.45f, 0.85f, 1f, 0.55f);
        public Color nailGlow = new Color(1f, 0.85f, 0.25f, 0.9f);

        [Header("문구")]
        public string benchText = "떨어진 집 벽을 제자리에 끼워 주세요";
        public string blockedText = "집 앞 벽이 떨어져 있어요\n작업대에서(큰 몸으로) 벽을 먼저 끼워야 해요";
        public string placedText = "벽을 끼웠어요!\n이제 작은 몸으로 들어가 망치로 못 4개를 박아 주세요";
        public string hammerText = "잡는 키를 누르면 망치를 들어요\n벽 모서리 못 자리에서 꾹 누르고 있으면 못을 박아요";
        public string noTargetText = "못 자리(벽 모서리) 가까이에서 눌러 주세요";
        public string doneMessage = "집 벽 수리 완료!";

        public UnityEvent onCompleted;

        public bool WallPlaced => piece && piece.Placed;
        public int NailedCount { get; private set; }
        public int Hits(int i) => hits != null && i < hits.Length ? hits[i] : 0;
        public bool HammerShown => hammer && hammer.gameObject.activeSelf;
        public bool Done => WallPlaced && NailedCount >= nailPoints.Length;

        Transform miniHouse, bigHouse, holder, carrier;
        readonly List<Transform> miniWalls = new List<Transform>(), bigWalls = new List<Transform>();
        readonly List<GameObject> covers = new List<GameObject>();
        GameObject ghost; Material ghostMat;
        Vector3 homePos; Quaternion homeRot; float stuckTime, lostTime;
        bool ready, benchHinted, hammerHinted;
        float blockedCooldown, noTargetCooldown;

        // 못
        int[] hits; Transform[] nails; GameObject[] markers; Material markerMat, markerHaloMat;
        // 망치
        Transform hammer; ControllerHand[] hands; InputAction[] gripActions;
        int hammerHand = -1, nailing = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { TestGrip = false; }

        void Start()
        {
            var flow = ShopFlow.Instance;
            var w = flow ? flow.World : null;
            miniHouse = w && w.miniRoot ? w.miniRoot.Find(HousePath) : null;
            bigHouse = w && w.bigRoot ? w.bigRoot.Find(HousePath) : null;
            var benchGo = GameObject.Find(BenchPath);
            if (!miniHouse || !bigHouse || !benchGo || !piece)
            {
                Debug.LogWarning("[집 벽] 마을 집(House_21) 또는 작업대를 못 찾아서 집 벽 수리를 끕니다");
                if (piece) piece.gameObject.SetActive(false);
                enabled = false; return;
            }
            FindWalls(miniHouse, miniWalls);
            FindWalls(bigHouse, bigWalls);
            foreach (var t in miniWalls) SetShown(t, false);
            foreach (var t in bigWalls) SetShown(t, false);
            covers.Add(MakeCover(miniHouse));
            covers.Add(MakeCover(bigHouse));

            var bench = benchGo.transform;
            carrier = bench.Find(CarrierName);
            holder = new GameObject("HouseWallPiece (집 벽, 실행 중)").transform;
            holder.SetParent(bench, false);

            piece.owner = this;
            var target = new GameObject("Target_HouseWall").transform;
            target.SetParent(miniHouse, false);
            target.localPosition = WallPivot;
            piece.Target = target;

            // 작업대 위에 눕혀 둠 (바깥면이 위, 모형과 같은 크기)
            var t2 = piece.transform;
            t2.SetParent(holder, true);
            t2.localScale = Vector3.one;
            var ls = miniHouse.lossyScale; var hs = holder.lossyScale;
            t2.localScale = new Vector3(ls.x / hs.x, ls.y / hs.y, ls.z / hs.z);
            t2.rotation = bench.rotation * Quaternion.Euler(90f, 0f, 0f);
            t2.position = bench.TransformPoint(new Vector3(benchSpot.x, 0f, benchSpot.z));
            var rb = RendererBounds(t2);
            t2.position += Vector3.up * (BenchTopY(bench) + 0.003f - rb.min.y);
            if (piece.Body)
            {
                piece.Body.position = t2.position; piece.Body.rotation = t2.rotation;
                piece.Body.linearVelocity = Vector3.zero; piece.Body.angularVelocity = Vector3.zero;
            }
            homePos = t2.position; homeRot = t2.rotation;

            ghostMat = ghostMaterial ? new Material(ghostMaterial) : null;
            ghost = MakeGhost(piece.transform, target, ghostMat);

            int n = nailPoints.Length;
            hits = new int[n]; nails = new Transform[n]; markers = new GameObject[n];
            ready = true;
        }

        // ------------------------------------------------------------------
        static void FindWalls(Transform house, List<Transform> list)
        {
            foreach (Transform c in house)
                if (IsWallPart(c)) list.Add(c);
        }

        static float BenchTopY(Transform bench)
        {
            var top = bench.Find("Top");
            if (top && top.GetComponent<Collider>()) return top.GetComponent<Collider>().bounds.max.y;
            if (top && top.GetComponent<Renderer>()) return top.GetComponent<Renderer>().bounds.max.y;
            return bench.position.y + 0.9f;
        }

        static Bounds RendererBounds(Transform t)
        {
            Bounds b = new Bounds(t.position, Vector3.zero); bool has = false;
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        static void SetShown(Transform t, bool on)
        {
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = on;
            foreach (var c in t.GetComponentsInChildren<Collider>(true)) c.enabled = on;
        }

        /// 벽이 빠진 자리를 검게 막음 (보이기만, 집 콜라이더가 소인을 막음)
        GameObject MakeCover(Transform house)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
            g.name = "HouseWallHole (검은 막, 벽 수리 전)";
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(house, false);
            g.transform.localPosition = WallPivot + Vector3.forward * CoverInset;
            g.transform.localRotation = Quaternion.identity;   // Quad 앞면 = -Z = 집 바깥
            g.transform.localScale = new Vector3(HoleSize.x, HoleSize.y, 1f);
            var mr = g.GetComponent<MeshRenderer>();
            if (darkMaterial) mr.sharedMaterial = darkMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        static GameObject MakeGhost(Transform src, Transform target, Material mat)
        {
            var root = new GameObject("Ghost_HouseWall");
            root.transform.SetParent(target, false);
            foreach (var mf in src.GetComponentsInChildren<MeshFilter>())
            {
                var g = new GameObject(mf.name);
                g.transform.SetParent(root.transform, false);
                var m = src.worldToLocalMatrix * mf.transform.localToWorldMatrix;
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
            root.SetActive(false);
            return root;
        }

        static void SetColor(Material m, Color c)
        {
            if (!m) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            else m.color = c;
        }

        bool Near() => piece.Target && Vector3.Distance(piece.transform.position, piece.Target.position) < snapDistance;

        // ------------------------------------------------------------------
        void Update()
        {
            if (!ready) return;
            bool benchOn = BenchReady();
            if (holder.gameObject.activeSelf != benchOn) holder.gameObject.SetActive(benchOn);

            if (!WallPlaced)
            {
                bool show = piece.Held && Vector3.Distance(piece.transform.position, piece.Target.position) < revealDistance;
                if (ghost.activeSelf != show) ghost.SetActive(show);
                if (show)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);
                    bool near = Near();
                    var c = near ? readyColor : nextColor;
                    c.a *= near ? 1f : Mathf.Lerp(0.7f, 1f, pulse);
                    SetColor(ghostMat, c);
                }
                if (benchOn) ReturnLost();
            }
            Hints(benchOn);
            if (WallPlaced && !Done) NailUpdate();

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.f2Key.wasPressedThisFrame)
                {
                    glowMarkers = !glowMarkers;
                    GuideMessage.Show(glowMarkers ? "못 자리 표시: 켬 (빛남)" : "못 자리 표시: 끔", 1.5f);
                }
                if (kb.f3Key.wasPressedThisFrame && !Done)
                {
                    if (!WallPlaced) Place(true);
                    else for (int i = 0; i < nailPoints.Length; i++) if (hits[i] < hitsPerNail) { FinishNailNow(i); break; }
                }
            }
        }

        bool BenchReady()
        {
            var flow = ShopFlow.Instance;
            if (flow && flow.CurrentStage < ShopFlow.Stage.OnBench) return false;
            if (!carrier) return true;
            if (!carrier.gameObject.activeInHierarchy) return false;
            var d = carrier.position - holder.position; d.y = 0f;
            return d.magnitude < 1.2f;
        }

        Vector3 BigWallCenter => bigHouse.TransformPoint(WallPivot + Vector3.back * 0.3f);

        void Hints(bool benchOn)
        {
            if (Done) return;
            var cam = Camera.main;
            var tr = MiniatureTravel.Instance;
            if (!cam) return;
            bool inMini = tr && tr.InMiniature;
            var head = cam.transform.position;
            if (!WallPlaced)
            {
                if (!inMini && benchOn && !benchHinted && Vector3.Distance(head, miniHouse.position) < 0.8f)
                {
                    benchHinted = true;
                    GuideMessage.Show(benchText, 5f);
                }
                if (inMini && Time.time > blockedCooldown && Vector3.Distance(head, BigWallCenter) < 4f)
                {
                    blockedCooldown = Time.time + 15f;
                    GuideMessage.Show(blockedText, 4f);
                }
            }
            else if (inMini && !hammerHinted && Vector3.Distance(head, BigWallCenter) < hammerRange)
            {
                hammerHinted = true;
                GuideMessage.Show(hammerText, 5f);
            }
        }

        void ReturnLost()
        {
            if (piece.Held) { stuckTime = 0f; lostTime = 0f; return; }
            var pos = piece.transform.position;
            stuckTime = pos.y < homePos.y - fallDistance ? stuckTime + Time.deltaTime : 0f;
            lostTime = (pos - homePos).sqrMagnitude > 0.03f * 0.03f ? lostTime + Time.deltaTime : 0f;
            bool lost = lostSeconds > 0f && lostTime >= lostSeconds;
            if (stuckTime < returnDelay && !lost) return;
            stuckTime = 0f; lostTime = 0f;
            if (piece.Body)
            {
                if (!piece.Body.isKinematic) { piece.Body.linearVelocity = Vector3.zero; piece.Body.angularVelocity = Vector3.zero; }
                piece.Body.position = homePos; piece.Body.rotation = homeRot;
            }
            piece.transform.SetPositionAndRotation(homePos, homeRot);
            ShopSfx.Play(ShopSfx.Click, 0.5f);
            GuideMessage.Show(piece.label + "이 작업대로 돌아왔어요", 2f);
        }

        internal void OnGrabbed(HouseWallPiece p) => ShopSfx.Play(ShopSfx.Click, 0.4f);

        internal void OnReleased(HouseWallPiece p)
        {
            if (p.Placed || !Near()) return;
            StartCoroutine(PlaceNextFrame());
        }

        IEnumerator PlaceNextFrame()
        {
            yield return null; // XRI 가 놓을 때 Rigidbody 설정을 되돌린 다음에 고정
            Place(false);
        }

        public bool Place(bool glideFromCurrent)
        {
            if (piece.Placed || !piece.Target) return false;
            piece.Placed = true;
            if (piece.Held && piece.Grab.interactionManager)
                piece.Grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)piece.Grab);
            piece.Grab.enabled = false;
            if (piece.Body) { piece.Body.isKinematic = true; piece.Body.useGravity = false; }
            foreach (var c in piece.GetComponentsInChildren<Collider>()) c.enabled = false;
            if (!piece.gameObject.activeInHierarchy) { Snap(); return true; }
            StartCoroutine(Glide(glideFromCurrent ? 0.8f : 0.2f));
            return true;
        }

        IEnumerator Glide(float time)
        {
            var t = piece.transform; var target = piece.Target;
            Vector3 p0 = t.position; Quaternion r0 = t.rotation;
            for (float k = 0f; k < time; k += Time.deltaTime)
            {
                float s = Mathf.SmoothStep(0f, 1f, k / time);
                t.SetPositionAndRotation(Vector3.Lerp(p0, target.position, s), Quaternion.Slerp(r0, target.rotation, s));
                yield return null;
            }
            Snap();
        }

        void Snap()
        {
            piece.transform.SetPositionAndRotation(piece.Target.position, piece.Target.rotation);
            foreach (var t in miniWalls) SetShown(t, true);
            foreach (var t in bigWalls) SetShown(t, true);
            foreach (var c in covers) if (c) Destroy(c);
            covers.Clear();
            if (ghost) ghost.SetActive(false);
            piece.gameObject.SetActive(false);
            ShopSfx.Play(ShopSfx.Stone, 0.9f);
            XRFeedback.PulseBoth(0.6f, 0.12f);
            GuideMessage.Show(placedText, 5f, true);
            MakeMarkers();
        }

        // ------------------------------------------------------------------
        // 못 박기 (소인)
        // ------------------------------------------------------------------
        Vector3 NailWorld(int i) => bigHouse.TransformPoint(nailPoints[i]);
        Vector3 Out => bigHouse.TransformDirection(Vector3.back).normalized;

        void MakeMarkers()
        {
            if (ghostMaterial)
            {
                markerMat = new Material(ghostMaterial); SetColor(markerMat, nailGlow);
                markerHaloMat = new Material(ghostMaterial); SetColor(markerHaloMat, new Color(nailGlow.r, nailGlow.g, nailGlow.b, 0.25f));
            }
            for (int i = 0; i < nailPoints.Length; i++)
            {
                var root = new GameObject("NailMarker_" + (i + 1) + " (못 자리 빛)");
                root.transform.SetParent(transform, false);
                root.transform.SetPositionAndRotation(NailWorld(i) + Out * 0.02f, Quaternion.LookRotation(Out, Vector3.up));
                var core = Ball(root.transform, 0.06f, markerMat);
                core.name = "Core";
                var halo = Ball(root.transform, 0.18f, markerHaloMat);
                halo.name = "Halo";
                markers[i] = root;
            }
        }

        static GameObject Ball(Transform parent, float size, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localScale = Vector3.one * size;
            var mr = g.GetComponent<MeshRenderer>();
            if (m) mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return g;
        }

        void NailUpdate()
        {
            // 못 자리 빛 (켜기·끄기 비교용)
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f);
            for (int i = 0; i < markers.Length; i++)
            {
                if (!markers[i]) continue;
                bool on = glowMarkers && hits[i] < hitsPerNail && nailing != i;
                if (markers[i].activeSelf != on) markers[i].SetActive(on);
                if (on) markers[i].transform.GetChild(1).localScale = Vector3.one * Mathf.Lerp(0.14f, 0.22f, pulse);
            }
            if (markerHaloMat) SetColor(markerHaloMat, new Color(nailGlow.r, nailGlow.g, nailGlow.b, Mathf.Lerp(0.15f, 0.4f, pulse)));

            var tr = MiniatureTravel.Instance;
            var cam = Camera.main;
            bool inMini = tr && tr.InMiniature && !tr.Busy;
            bool nearHouse = cam && Vector3.Distance(cam.transform.position, BigWallCenter) < hammerRange;
            if (!inMini || !nearHouse) { DropHammer(); return; }

            EnsureHands();
            int pressed = -1;
            if (hammerHand >= 0 && GripDown(hammerHand)) pressed = hammerHand;
            else for (int h = 0; h < hands.Length; h++) if (GripDown(h)) { pressed = h; break; }

            if (pressed < 0) { if (nailing < 0) DropHammer(); return; }
            if (hammerHand != pressed && nailing < 0) TakeHammer(pressed);
            if (nailing >= 0) return;

            int target = PickNail(cam.transform, hands[pressed] ? hands[pressed].transform.position : cam.transform.position);
            if (target >= 0) StartCoroutine(NailRoutine(target));
            else if (Time.time > noTargetCooldown)
            {
                noTargetCooldown = Time.time + 6f;
                GuideMessage.Show(noTargetText, 2f);
            }
        }

        int PickNail(Transform cam, Vector3 hand)
        {
            int best = -1; float bestD = float.MaxValue;
            for (int i = 0; i < nailPoints.Length; i++)
            {
                if (hits[i] >= hitsPerNail) continue;
                var p = NailWorld(i);
                float dh = Vector3.Distance(hand, p);
                float dc = Vector3.Distance(cam.position, p);
                bool ok = dh < handReach || (dc < lookReach && Vector3.Angle(cam.forward, p - cam.position) < lookAngle);
                if (!ok) continue;
                float score = Mathf.Min(dh, Vector3.Angle(cam.forward, p - cam.position) * 0.05f);
                if (score < bestD) { bestD = score; best = i; }
            }
            return best;
        }

        void EnsureHands()
        {
            if (hands != null && hands.Length > 0 && hands[0]) return;
            hands = FindObjectsByType<ControllerHand>(FindObjectsSortMode.None);
            gripActions = new InputAction[hands.Length];
            var xr = MiniatureTravel.Instance ? MiniatureTravel.Instance.xrOrigin : null;
            var mgr = xr ? xr.GetComponent<UnityEngine.XR.Interaction.Toolkit.Inputs.InputActionManager>() : null;
            for (int h = 0; h < hands.Length; h++)
            {
                string side = hands[h].isLeft ? "Left" : "Right";
                if (mgr != null && mgr.actionAssets != null)
                    foreach (var a in mgr.actionAssets)
                        if (a && gripActions[h] == null) gripActions[h] = a.FindAction($"XRI {side} Interaction/Select Value");
            }
        }

        /// 시험용: 잡는 키를 누른 것처럼 (테스트 메뉴 12c)
        public static bool TestGrip;

        bool GripDown(int h)
        {
            if (TestGrip && h >= 0 && hands != null && h < hands.Length) return true;
            if (h < 0 || gripActions == null || h >= gripActions.Length || gripActions[h] == null) return false;
            return gripActions[h].ReadValue<float>() > 0.5f;
        }

        void TakeHammer(int h)
        {
            if (!hammer) hammer = BuildHammer();
            hammerHand = h;
            hammer.gameObject.SetActive(true);
            hammer.SetParent(hands[h].transform, false);
            hammer.localPosition = new Vector3(0f, -0.02f, 0.02f);
            hammer.localRotation = Quaternion.Euler(70f, 0f, 0f);
            if (!hammerHinted) { hammerHinted = true; GuideMessage.Show(hammerText, 5f); }
            ShopSfx.Play(ShopSfx.Click, 0.5f);
        }

        void DropHammer()
        {
            if (hammer && hammer.gameObject.activeSelf && nailing < 0) hammer.gameObject.SetActive(false);
            if (nailing < 0) hammerHand = -1;
        }

        /// 임시 망치 (손잡이 + 머리). 기준점 = 손잡이 아래 끝, 손잡이 = +Y, 머리 = +Z 쪽으로 긴 막대 (치는 면 = -Z 끝)
        Transform BuildHammer()
        {
            var root = new GameObject("Hammer (못 박기 망치, 실행 중)").transform;
            var wood = new Material(Shader.Find("Universal Render Pipeline/Lit")); wood.SetColor("_BaseColor", new Color(0.45f, 0.28f, 0.14f));
            var iron = new Material(Shader.Find("Universal Render Pipeline/Lit")); iron.SetColor("_BaseColor", new Color(0.35f, 0.36f, 0.38f)); iron.SetFloat("_Metallic", 0.7f);
            var handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(handle.GetComponent<Collider>());
            handle.transform.SetParent(root, false);
            handle.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            handle.transform.localScale = new Vector3(0.028f, 0.14f, 0.028f);
            handle.GetComponent<MeshRenderer>().sharedMaterial = wood;
            var head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(head.GetComponent<Collider>());
            head.transform.SetParent(root, false);
            head.transform.localPosition = new Vector3(0f, 0.28f, 0.0f);
            head.transform.localScale = new Vector3(0.045f, 0.045f, 0.12f);
            head.GetComponent<MeshRenderer>().sharedMaterial = iron;
            return root;
        }

        Transform BuildNail(int i)
        {
            var root = new GameObject("Nail_" + (i + 1) + " (못)").transform;
            root.SetParent(transform, false);
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", new Color(0.55f, 0.55f, 0.58f)); m.SetFloat("_Metallic", 0.8f);
            // 기준점 = 못 머리, +Z = 벽 바깥 → 몸통은 -Z 쪽
            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(shaft.GetComponent<Collider>());
            shaft.transform.SetParent(root, false);
            shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shaft.transform.localPosition = new Vector3(0f, 0f, -0.07f);
            shaft.transform.localScale = new Vector3(0.012f, 0.07f, 0.012f);
            shaft.GetComponent<MeshRenderer>().sharedMaterial = m;
            var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(root, false);
            cap.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            cap.transform.localScale = new Vector3(0.035f, 0.004f, 0.035f);
            cap.GetComponent<MeshRenderer>().sharedMaterial = m;
            return root;
        }

        Vector3 NailHeadPos(int i, int hitCount)
        {
            float outAmt = Mathf.Lerp(0.09f, 0.006f, hitCount / (float)Mathf.Max(1, hitsPerNail));
            return NailWorld(i) + Out * outAmt;
        }

        IEnumerator NailRoutine(int i)
        {
            nailing = i;
            if (!nails[i]) nails[i] = BuildNail(i);   // 못은 그 자리에 바로 생김 (임시)
            nails[i].SetPositionAndRotation(NailHeadPos(i, hits[i]), Quaternion.LookRotation(Out, Vector3.up));
            if (!hammer) hammer = BuildHammer();
            hammer.gameObject.SetActive(true);
            hammer.SetParent(transform, true);
            var baseRot = Quaternion.LookRotation(Out, Vector3.up);
            while (hits[i] < hitsPerNail && GripDown(hammerHand))
            {
                var headPos = NailHeadPos(i, hits[i]);
                var pivot = headPos + Out * 0.06f - Vector3.up * 0.28f;
                // 들어 올림 → 내려침
                for (float k = 0f; k < 0.2f; k += Time.deltaTime) { Swing(pivot, baseRot, Mathf.Lerp(0f, 60f, k / 0.2f)); yield return null; }
                if (!GripDown(hammerHand)) break;
                for (float k = 0f; k < 0.09f; k += Time.deltaTime) { Swing(pivot, baseRot, Mathf.Lerp(60f, 0f, k / 0.09f)); yield return null; }
                Swing(pivot, baseRot, 0f);
                hits[i]++;
                nails[i].position = NailHeadPos(i, hits[i]);
                ShopSfx.Play(ShopSfx.Hammer, 0.9f);
                if (hammerHand >= 0 && hands[hammerHand]) XRFeedback.PulseBoth(0.5f, 0.06f);
                yield return new WaitForSeconds(0.1f);
            }
            if (hits[i] >= hitsPerNail) NailDone(i);
            nailing = -1;
            if (hammerHand >= 0 && hands[hammerHand] && hammer)
            {
                hammer.SetParent(hands[hammerHand].transform, false);
                hammer.localPosition = new Vector3(0f, -0.02f, 0.02f);
                hammer.localRotation = Quaternion.Euler(70f, 0f, 0f);
            }
        }

        void Swing(Vector3 pivot, Quaternion baseRot, float angle)
        {
            hammer.SetPositionAndRotation(pivot, baseRot * Quaternion.Euler(angle, 0f, 0f));
        }

        void FinishNailNow(int i)
        {
            if (!nails[i]) nails[i] = BuildNail(i);
            hits[i] = hitsPerNail;
            nails[i].SetPositionAndRotation(NailHeadPos(i, hits[i]), Quaternion.LookRotation(Out, Vector3.up));
            ShopSfx.Play(ShopSfx.Hammer, 0.9f);
            NailDone(i);
        }

        void NailDone(int i)
        {
            NailedCount++;
            if (markers[i]) markers[i].SetActive(false);
            ShopSfx.Play(ShopSfx.Metal, 0.6f);
            if (NailedCount < nailPoints.Length) GuideMessage.Show($"못 박기 ({NailedCount}/{nailPoints.Length})", 2f, true);
            else StartCoroutine(Finish());
        }

        IEnumerator Finish()
        {
            yield return new WaitForSeconds(0.4f);
            if (hammer) hammer.gameObject.SetActive(false);
            hammerHand = -1;
            ShopSfx.Play(ShopSfx.Success, 0.8f);
            XRFeedback.PulseBoth(0.9f, 0.25f);
            if (!string.IsNullOrEmpty(doneMessage)) GuideMessage.Show(doneMessage, 4f, true);
            onCompleted?.Invoke();
            var task = GetComponentInParent<RepairTask>();
            if (task) task.Complete();
        }
    }
}
