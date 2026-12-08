using System.Reflection;
using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 1208d: 마을 집 벽 못 4개를 "가방 망치로 조준해서 휘둘러" 박기.
    ///  태신 HouseWallRepair(수정 안 함)의 그립 자동 망치 대신 씀 — PlanTutorial.HammerGate 가 그쪽을 꺼 두고 이걸 켬.
    ///  못 자리 = 공개 필드 nailPoints + 집(bigHouse, 리플렉션). 못마다 hitsPerNail 번 맞으면 태신 FinishNailNow(i)(리플렉션)로 완료.
    ///  맞을 때마다 못이 조금씩 들어감. 판정은 Hammer(머리 끝 접촉 + 속도 + 방향 + 뒤로 뺐다 다시).
    /// </summary>
    public class NailStrike : MonoBehaviour
    {
        public static NailStrike Instance { get; private set; }

        Missions.HouseWallRepair hw;
        Transform house;
        MethodInfo finish;
        int[] hits; bool[] done; Transform[] nails; Hammer.Target[] targets;
        Material nailMat;

        const BindingFlags NP = BindingFlags.Instance | BindingFlags.NonPublic;

        public static NailStrike Begin(Missions.HouseWallRepair hw)
        {
            if (!hw) return null;
            if (Instance && Instance.hw == hw) return Instance;
            var house = typeof(Missions.HouseWallRepair).GetField("bigHouse", NP)?.GetValue(hw) as Transform;
            if (!house) return null;
            var g = new GameObject("NailStrike (망치로 못 박기)");
            var s = g.AddComponent<NailStrike>();
            s.hw = hw; s.house = house;
            s.finish = typeof(Missions.HouseWallRepair).GetMethod("FinishNailNow", NP);
            s.Setup();
            return Instance = s;
        }

        public int Count => hits != null ? hits.Length : 0;
        public int Hits(int i) => hits != null && i < hits.Length ? hits[i] : 0;
        public bool IsDone(int i) => done != null && i < done.Length && done[i];
        int Need => Mathf.Max(1, hw ? hw.hitsPerNail : 3);
        Vector3 Out => house.TransformDirection(Vector3.back).normalized;
        Vector3 NailWorld(int i) => house.TransformPoint(hw.nailPoints[i]);
        /// 다 박힌 못 머리가 벽면에서 나온 정도 (m) — 머리 두께(8mm)의 절반이면 벽에 딱 붙음
        public static float FlushOut = 0.004f;
        /// 지금 못 머리 위치 (맞을수록 벽 쪽으로, 마지막 타격이면 벽면에 딱)
        public Vector3 HeadPos(int i) => NailWorld(i) + Out * Mathf.Lerp(0.09f, FlushOut, Hits(i) / (float)Need);
        public Vector3 InDir => -Out;

        void Setup()
        {
            int n = hw.nailPoints.Length;
            hits = new int[n]; done = new bool[n]; nails = new Transform[n]; targets = new Hammer.Target[n];
            nailMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            nailMat.SetColor("_BaseColor", new Color(0.62f, 0.62f, 0.66f)); nailMat.SetFloat("_Metallic", 0.8f);
            for (int i = 0; i < n; i++)
            {
                int k = i;
                hits[i] = hw.Hits(i);
                if (hits[i] >= Need) { done[i] = true; continue; }
                nails[i] = BuildNail(i);
                targets[i] = new Hammer.Target
                {
                    pos = () => HeadPos(k),
                    inDir = () => InDir,
                    active = () => this && hw && !done[k] && hw.WallPlaced && MiniatureTravel.Instance && MiniatureTravel.Instance.InMiniature,
                    radius = 0.02f,
                    onHit = () => OnHit(k),
                };
                Hammer.Targets.Add(targets[i]);
            }
        }

        Transform BuildNail(int i)
        {
            var root = new GameObject("StrikeNail_" + (i + 1) + " (박을 못)").transform;
            root.SetParent(transform, false);
            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(shaft.GetComponent<Collider>());
            shaft.transform.SetParent(root, false);
            shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shaft.transform.localPosition = new Vector3(0f, 0f, -0.07f);
            shaft.transform.localScale = new Vector3(0.012f, 0.07f, 0.012f);
            shaft.GetComponent<MeshRenderer>().sharedMaterial = nailMat;
            var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(root, false);
            cap.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            cap.transform.localScale = new Vector3(0.04f, 0.004f, 0.04f);
            cap.GetComponent<MeshRenderer>().sharedMaterial = nailMat;
            root.SetPositionAndRotation(HeadPos(i), Quaternion.LookRotation(Out, Vector3.up));
            return root;
        }

        void OnHit(int i)
        {
            if (done[i]) return;
            hits[i]++;
            if (nails[i]) StartCoroutine(Drive(nails[i], HeadPos(i)));   // 1208d: 맞을 때마다 쑥 들어감
            if (hits[i] >= Need) StartCoroutine(FinishAfterDrive(i));
        }

        System.Collections.IEnumerator Drive(Transform n, Vector3 to)
        {
            var from = n.position;
            for (float k = 0f; k < 0.06f && n; k += Time.deltaTime) { n.position = Vector3.Lerp(from, to, k / 0.06f); yield return null; }
            if (n) n.position = to;
        }

        System.Collections.IEnumerator FinishAfterDrive(int i)
        {
            if (targets[i] != null) Hammer.Targets.Remove(targets[i]);   // 더는 안 맞음
            yield return new WaitForSeconds(0.08f);
            Finish(i);
        }

        /// 이 못을 완료 — 벽면까지 완전히 박힌 모습으로 (자동 시연 마무리에도 씀)
        public void Finish(int i)
        {
            if (i < 0 || i >= Count || done[i]) return;
            done[i] = true; hits[i] = Need;
            if (targets[i] != null) Hammer.Targets.Remove(targets[i]);
            if (nails[i]) Destroy(nails[i].gameObject);   // 태신 쪽이 같은 자리에 박힌 못을 만듦
            try { finish?.Invoke(hw, new object[] { i }); }
            catch (System.Exception e) { Debug.LogWarning("[NailStrike] FinishNailNow 경고: " + e.Message); }
            // 태신 못은 머리가 벽에서 6mm 남게 만들어져서 → 벽면에 딱 붙게 끝까지 밀어 넣음 (태신 코드는 안 고침, 위치만 옮김)
            var arr = typeof(Missions.HouseWallRepair).GetField("nails", NP)?.GetValue(hw) as Transform[];
            if (arr != null && i < arr.Length && arr[i])
            {
                arr[i].position = NailWorld(i) + Out * FlushOut;
                // 벽이 속 빈 얇은 판이라 벽 속으로 들어간 몸통이 비스듬히 보일 수 있음 → 다 박힌 못은 머리만 보이게
                foreach (Transform c in arr[i]) if (c.localPosition.z < -0.01f) { var r = c.GetComponent<Renderer>(); if (r) r.enabled = false; }
            }
            RepairCue.Burst(NailWorld(i) + Out * 0.02f, 0.5f, false);
        }

        void Update()
        {
            if (!hw || hw.Done) { Destroy(gameObject); return; }
            // 미니어처 밖으로 나가면 못도 숨김 (다시 들어오면 보임)
            bool show = MiniatureTravel.Instance && MiniatureTravel.Instance.InMiniature;
            for (int i = 0; i < Count; i++) if (nails[i] && nails[i].gameObject.activeSelf != show) nails[i].gameObject.SetActive(show);
        }

        void OnDestroy()
        {
            if (targets != null) foreach (var t in targets) if (t != null) Hammer.Targets.Remove(t);
            if (Instance == this) Instance = null;
        }
    }
}
