using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions
{
    /// <summary>
    /// 중세마을 1 돌다리 수리 (거인 수리).
    /// - 마을(P_TownA)의 다리 가운데 3조각(Bridge_Split 아래 BridgePiece_*)을 Play 동안 숨김 (작업대 모형·실제 크기 마을 둘 다)
    /// - 같은 모양의 잡을 수 있는 조각 3개를 작업대 위에 놓음 → 거인이 들어서 모형 다리 빈자리에 대면 끼워짐
    /// - 가운데 조각은 양쪽 조각을 먼저 끼워야 들어감
    /// - 튜토리얼 아님: 빈자리는 미리 안 보여 줌. 조각을 들고 가까이 오면 흰색, 끼울 만큼 가까우면 하늘색
    /// - 다 끼우기 전에는 실제 크기 마을의 끊긴 구간 양쪽 끝에 보이지 않는 벽 → 소인은 못 건넘
    /// - 잃어버린 조각: 작업대 아래로 떨어지면 1.5초 뒤, 처음 자리를 벗어나 30초 방치되면 처음 자리로
    /// - 다 끼우면 부모의 RepairTask.Complete() → 체크리스트 자동
    /// 키보드 F4 = 다음 조각 자동으로 끼우기 (시험용)
    /// </summary>
    public class StoneBridgeRepair : MonoBehaviour
    {
        public const string SplitPath = "Village1 (태신)/Walkable (텔레포트 바닥)/Bridge_Split (다리 3조각)";
        const string BenchPath = "--WORKSHOP (수리점)--/Workbench (작업대)";
        const string CarrierName = "DioramaCarrier (미니어처 운반)";

        [Tooltip("왼쪽·가운데·오른쪽 순서와 상관없음. 가운데는 needsOthersFirst")] public StoneBridgePiece[] pieces;

        [Header("작업대 위 처음 자리 (작업대 기준 좌표, 높이는 자동)")]
        [Tooltip("pieces 순서대로. 기본값 = 작업대 앞쪽 모서리, 모형 다리(작업대 왼쪽 끝)와 가까운 곳")]
        public Vector3[] benchSpots = { new Vector3(-0.45f, 0f, 1.12f), new Vector3(-0.65f, 0f, 1.12f), new Vector3(-0.85f, 0f, 1.12f) };

        [Header("거리 (m, 작업대 모형 크기 기준)")]
        [Tooltip("자리에서 이 거리 안에서 놓으면 끼워짐 (자리가 하늘색)")] public float snapDistance = 0.05f;
        [Tooltip("조각을 들고 자리에서 이 거리 안에 오면 자리가 흰색으로 나타남 (미리 안 보여 줌)")] public float revealDistance = 0.2f;
        [Tooltip("12-08: 손으로 놓을 때 이 거리 안이면 끼움 (snapDistance 보다 넉넉하게, 조각 크기 약 9cm)")] public float placeDistance = 0.1f;

        [Header("잃어버린 조각 되돌리기")]
        public float returnDelay = 1.5f;
        [Tooltip("처음 자리보다 이만큼(m) 아래로 떨어지면 되돌림")] public float fallDistance = 0.3f;
        [Tooltip("처음 자리를 벗어난 채 이 시간(초) 동안 아무도 안 잡으면 되돌림 (0 = 끔)")] public float lostSeconds = 30f;

        [Header("소인 막기 벽 (실제 크기 마을)")]
        public float wallHeight = 3f;
        public float wallThickness = 0.3f;

        [Header("표시 색")]
        [Tooltip("반투명 머티리얼 (URP Unlit Transparent)")] public Material ghostMaterial;
        public Color nextColor = new Color(1f, 1f, 1f, 0.35f);
        public Color readyColor = new Color(0.45f, 0.85f, 1f, 0.55f);

        [Header("문구")]
        public string benchText = "끊어진 다리를 고쳐 주세요";
        public string blockedText = "다리가 끊겨 있어요\n작업대에서(큰 몸으로) 다리 조각을 끼워야 건널 수 있어요";
        public string orderText = "가운데 조각은 양쪽 조각을 먼저 끼워야 해요";
        public string doneMessage = "다리 수리 완료! 이제 건널 수 있어요";

        public UnityEvent onCompleted;

        public int PlacedCount { get; private set; }
        public bool Done => pieces != null && PlacedCount >= pieces.Length;

        readonly List<GameObject> ghosts = new List<GameObject>();
        readonly List<Material> ghostMats = new List<Material>();
        readonly List<GameObject> walls = new List<GameObject>();
        readonly HashSet<StoneBridgePiece> gliding = new HashSet<StoneBridgePiece>();
        Transform[] miniPieces, bigPieces;
        Vector3[] homePos; Quaternion[] homeRot; float[] stuckTime, lostTime;
        Transform holder, carrier, miniSplit, bigSplit;
        bool ready, benchHinted;
        float blockedCooldown;

        void Start()
        {
            var flow = ShopFlow.Instance;
            var w = flow ? flow.World : null;
            miniSplit = w && w.miniRoot ? w.miniRoot.Find(SplitPath) : null;
            bigSplit = w && w.bigRoot ? w.bigRoot.Find(SplitPath) : null;
            var benchGo = GameObject.Find(BenchPath);
            if (!miniSplit || !bigSplit || !benchGo || pieces == null || pieces.Length == 0)
            {
                Debug.LogWarning("[다리] 마을 다리 조각(Bridge_Split) 또는 작업대를 못 찾아서 다리 수리를 끕니다");
                foreach (var p in pieces) if (p) p.gameObject.SetActive(false);
                enabled = false; return;
            }
            var bench = benchGo.transform;
            carrier = bench.Find(CarrierName);

            int n = pieces.Length;
            miniPieces = new Transform[n]; bigPieces = new Transform[n];
            homePos = new Vector3[n]; homeRot = new Quaternion[n]; stuckTime = new float[n]; lostTime = new float[n];

            MakeWalls();

            holder = new GameObject("BridgePieces (다리 조각, 실행 중)").transform;
            holder.SetParent(bench, false);
            float topY = BenchTopY(bench);

            for (int i = 0; i < n; i++)
            {
                var p = pieces[i];
                p.owner = this;
                miniPieces[i] = miniSplit.Find(p.townPieceName);
                bigPieces[i] = bigSplit.Find(p.townPieceName);
                if (!miniPieces[i] || !bigPieces[i]) { Debug.LogWarning("[다리] 마을에서 조각을 못 찾음: " + p.townPieceName); continue; }
                SetShown(miniPieces[i], false);
                SetShown(bigPieces[i], false);

                // 제자리 (작업대 모형 안)
                var target = new GameObject("Target_" + p.name).transform;
                target.SetParent(miniPieces[i], false);
                p.Target = target;

                // 작업대 위로 옮김 (모형과 같은 크기·방향)
                var t = p.transform;
                t.SetParent(holder, true);
                t.rotation = miniPieces[i].rotation;
                t.localScale = Vector3.one;
                var ls = miniPieces[i].lossyScale; var hs = holder.lossyScale;
                t.localScale = new Vector3(ls.x / hs.x, ls.y / hs.y, ls.z / hs.z);
                var spot = benchSpots != null && i < benchSpots.Length ? benchSpots[i] : new Vector3(0.3f + 0.22f * i, 0f, 1.1f);
                t.position = bench.TransformPoint(new Vector3(spot.x, 0f, spot.z));
                var rb = RendererBounds(t);
                t.position += Vector3.up * (topY + 0.003f - rb.min.y);
                if (p.Body)
                {
                    p.Body.position = t.position; p.Body.rotation = t.rotation;
                    p.Body.linearVelocity = Vector3.zero; p.Body.angularVelocity = Vector3.zero;
                }
                homePos[i] = t.position; homeRot[i] = t.rotation;

                Material m = ghostMaterial ? new Material(ghostMaterial) : null;
                ghostMats.Add(m);
                ghosts.Add(MakeGhost(p, target, m));
            }
            ready = true;
        }

        // ------------------------------------------------------------------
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

        /// 실제 크기 마을: 끊긴 구간(3조각 전체) 양쪽 끝에 보이지 않는 벽
        void MakeWalls()
        {
            bool has = false; Bounds lb = default;   // bigSplit 기준 좌표
            foreach (var p in pieces)
            {
                var t = p ? bigSplit.Find(p.townPieceName) : null;
                var mf = t ? t.GetComponent<MeshFilter>() : null;
                if (!mf || !mf.sharedMesh) continue;
                var mb = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    var q = bigSplit.InverseTransformPoint(t.TransformPoint(c));
                    if (!has) { lb = new Bounds(q, Vector3.zero); has = true; } else lb.Encapsulate(q);
                }
            }
            if (!has) return;
            float h = lb.size.y + wallHeight;
            foreach (float x in new[] { lb.min.x, lb.max.x })
            {
                var g = new GameObject("BridgeGapWall (보이지 않는 벽, 다리 수리 전)");
                g.transform.SetParent(transform, false);
                g.transform.SetPositionAndRotation(bigSplit.TransformPoint(new Vector3(x, lb.min.y + h * 0.5f, lb.center.z)), bigSplit.rotation);
                g.transform.localScale = Vector3.one;
                var bc = g.AddComponent<BoxCollider>();
                var s = bigSplit.lossyScale;
                bc.size = new Vector3(wallThickness * s.x, h * s.y, (lb.size.z + 0.4f) * s.z);
                walls.Add(g);
            }
        }

        /// 조각 모양 그대로 자리(target)에 반투명 복사본
        GameObject MakeGhost(StoneBridgePiece p, Transform target, Material mat)
        {
            var root = new GameObject("Ghost_" + p.name);
            root.transform.SetParent(target, false);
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

        bool Near(StoneBridgePiece p) => p.Target && Vector3.Distance(p.transform.position, p.Target.position) < Mathf.Max(snapDistance, placeDistance);

        bool CanPlace(StoneBridgePiece p)
        {
            if (!p.needsOthersFirst) return true;
            foreach (var o in pieces) if (o && o != p && !o.needsOthersFirst && !o.Placed) return false;
            return true;
        }

        void Update()
        {
            if (!ready) return;

            // 작업대 모형이 꺼져 있거나(예: 성당 수리 중) 아직 작업대에 안 올라왔으면 작업대 위 조각도 숨김
            bool benchOn = BenchReady();
            if (holder.gameObject.activeSelf != benchOn) holder.gameObject.SetActive(benchOn);
            // 끼운 조각은 작업대 위에 다시 나타나면 안 됨 (거인·소인 상태 일치)
            foreach (var p in pieces) if (p && p.Placed && p.gameObject.activeSelf && !gliding.Contains(p)) p.gameObject.SetActive(false);

            Hints(benchOn);

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);
            for (int i = 0; i < pieces.Length; i++)
            {
                var p = pieces[i];
                if (i >= ghosts.Count || !ghosts[i]) continue;
                // 튜토리얼 아님: 자리는 미리 안 보여 줌. 들고 가까이 왔을 때만 흰색, 끼울 만큼 가까우면 하늘색
                bool show = !p.Placed && CanPlace(p) && p.Held && p.Target
                            && Vector3.Distance(p.transform.position, p.Target.position) < revealDistance;
                if (ghosts[i].activeSelf != show) ghosts[i].SetActive(show);
                if (!show) continue;
                bool near = Near(p);
                var c = near ? readyColor : nextColor;
                c.a *= near ? 1f : Mathf.Lerp(0.7f, 1f, pulse);
                SetColor(ghostMats[i], c);
            }

            if (benchOn) ReturnLostPieces();

#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f4Key.wasPressedThisFrame && !Done)
                foreach (var p in pieces) if (p && !p.Placed && CanPlace(p)) { Place(p, true); break; }
#endif
        }

        bool BenchReady()
        {
            var flow = ShopFlow.Instance;
            if (flow && flow.CurrentStage < ShopFlow.Stage.OnBench) return false;
            if (!carrier) return true;
            if (!carrier.gameObject.activeInHierarchy) return false;
            var d = carrier.position - holder.position; d.y = 0f;
            return d.magnitude < 1.2f;   // 모형이 작업대 위에 있을 때만
        }

        void Hints(bool benchOn)
        {
            if (Done) return;
            var cam = Camera.main;
            var tr = MiniatureTravel.Instance;
            if (!cam) return;
            bool inMini = tr && tr.InMiniature;
            if (!inMini && benchOn && !benchHinted && Vector3.Distance(cam.transform.position, miniSplit.position) < 1.0f)
            {
                benchHinted = true;
                GuideMessage.Show(benchText, 5f);
            }
            if (inMini && walls.Count > 0 && Time.time > blockedCooldown)
            {
                var head = cam.transform.position;
                foreach (var w in walls)
                {
                    var col = w.GetComponent<Collider>();
                    if (col && (col.ClosestPoint(head) - head).sqrMagnitude < 1.2f * 1.2f)
                    {
                        blockedCooldown = Time.time + 15f;
                        GuideMessage.Show(blockedText, 4f);
                        break;
                    }
                }
            }
        }

        void ReturnLostPieces()
        {
            for (int i = 0; i < pieces.Length; i++)
            {
                var p = pieces[i];
                if (!p || p.Placed || p.Held || !p.Target) { if (i < stuckTime.Length) { stuckTime[i] = 0f; lostTime[i] = 0f; } continue; }
                var pos = p.transform.position;
                bool stuck = pos.y < homePos[i].y - fallDistance;
                stuckTime[i] = stuck ? stuckTime[i] + Time.deltaTime : 0f;
                bool away = (pos - homePos[i]).sqrMagnitude > 0.03f * 0.03f;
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
                GuideMessage.Show(p.label + "이(가) 작업대로 돌아왔어요", 2f);
            }
        }

        internal void OnGrabbed(StoneBridgePiece p) => ShopSfx.Play(ShopSfx.Click, 0.4f);

        internal void OnReleased(StoneBridgePiece p)
        {
            if (p.Placed || Done || !Near(p)) return;
            if (!CanPlace(p)) { GuideMessage.Show(orderText, 2.5f); return; }
            StartCoroutine(PlaceNextFrame(p));
        }

        IEnumerator PlaceNextFrame(StoneBridgePiece p)
        {
            yield return null; // XRI 가 놓을 때 Rigidbody 설정을 되돌린 다음에 고정
            Place(p, false);
        }

        public bool Place(StoneBridgePiece p, bool glideFromCurrent)
        {
            if (p.Placed || !p.Target) return false;
            p.Placed = true;
            PlacedCount++;
            if (p.Held && p.Grab.interactionManager)
                p.Grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)p.Grab);
            p.Grab.enabled = false;
            if (p.Body) { p.Body.isKinematic = true; p.Body.useGravity = false; }
            foreach (var c in p.GetComponentsInChildren<Collider>()) c.enabled = false;
            if (!p.gameObject.activeInHierarchy) { Snap(p); return true; }   // 작업대가 꺼져 있으면 바로
            StartCoroutine(Glide(p, glideFromCurrent ? 0.8f : 0.2f));
            return true;
        }

        IEnumerator Glide(StoneBridgePiece p, float time)
        {
            gliding.Add(p);
            var t = p.transform; var target = p.Target;
            Vector3 p0 = t.position; Quaternion r0 = t.rotation;
            for (float k = 0f; k < time; k += Time.deltaTime)
            {
                float s = Mathf.SmoothStep(0f, 1f, k / time);
                t.SetPositionAndRotation(Vector3.Lerp(p0, target.position, s), Quaternion.Slerp(r0, target.rotation, s));
                yield return null;
            }
            gliding.Remove(p);
            Snap(p);
        }

        /// 끼움 완료: 작업대 조각은 치우고 마을(모형·실제 크기)의 원래 조각을 다시 보이게
        void Snap(StoneBridgePiece p)
        {
            int i = System.Array.IndexOf(pieces, p);
            p.transform.SetPositionAndRotation(p.Target.position, p.Target.rotation);
            if (i >= 0)
            {
                if (miniPieces[i]) SetShown(miniPieces[i], true);
                if (bigPieces[i]) SetShown(bigPieces[i], true);
                if (i < ghosts.Count && ghosts[i]) ghosts[i].SetActive(false);
            }
            p.gameObject.SetActive(false);

            ShopSfx.Play(ShopSfx.Stone, 0.9f);
            XRFeedback.PulseBoth(0.6f, 0.12f);
            if (!Done) GuideMessage.Show($"{p.label} 끼움 ({PlacedCount}/{pieces.Length})", 2.5f, true);
            else StartCoroutine(Finish());
        }

        IEnumerator Finish()
        {
            foreach (var w in walls) if (w) Destroy(w);
            walls.Clear();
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
