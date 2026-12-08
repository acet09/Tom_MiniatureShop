// 태신 영역: Play 중 Hierarchy 정리 — 태신이 만든 미니어처를 한 그룹 아래에 모음 (씬은 안 바뀜, 저장 필요 없음)
//   --미니어처 (태신)--
//     A 성당        ← 작업대 성당 수리 (P_A_Cathedral)
//     B 비행선
//       외부        ← 작업대 위 비행선 모형 (P_B_Airship)
//       내부        ← 소인이 들어가는 비행선 내부 (P_B_Interior)
//         P_B_Interior / 수리_1 레버, 수리_2 조타 핸들, 수리_3 톱니
// 12-04: B 비행선은 씬에 미리 놓아 편집 화면에서도 보임 (메뉴 Tools/Taesin/미니어처 씬에 배치). Play 때 차례가 오면 작업대로 옮겨 씀
//     중세_1        ← 마을 진입 표시 등 Play 때 생기는 태신 오브젝트
//     중세_2 (아직 없음)
//     공통 (태신 시스템)   ← 나가기 창, 머리 충돌, F9 키
// 중세마을 1 모형 자체(P_TownA)는 용성 그룹(--TOWN A--, 작업대 DioramaCarrier) 안에 있고 흐름이 그 자리를 써서 옮기지 않음
using UnityEngine;

namespace Miniature.Missions
{
    public class MiniatureHierarchy : MonoBehaviour
    {
        public const string RootName = "--미니어처 (태신)--";
        public const string A = "A 성당";
        public const string B = "B 비행선";
        public const string BOut = "B 비행선/외부";
        public const string BIn = "B 비행선/내부";
        public const string V1 = "중세_1";
        public const string V2 = "중세_2 (아직 없음)";
        public const string Common = "공통 (태신 시스템)";

        static Transform root;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { root = null; }

        public static Transform Root
        {
            get
            {
                if (root) return root;
                var g = GameObject.Find(RootName);
                root = g ? g.transform : new GameObject(RootName, typeof(MiniatureHierarchy)).transform;
                foreach (var p in new[] { A, BOut, BIn, V1, V2, Common }) Get(p);
                return root;
            }
        }

        /// "B 비행선/내부" 같은 경로의 그룹 (없으면 만듦, 위치 0·회전 0)
        public static Transform Get(string path)
        {
            var t = Root;
            foreach (var part in path.Split('/'))
            {
                var c = t.Find(part);
                if (!c) { c = new GameObject(part).transform; c.SetParent(t, false); }
                t = c;
            }
            return t;
        }

        /// 오브젝트를 그룹 아래로 (월드 위치 그대로)
        public static void Put(Component c, string path) { if (c) c.transform.SetParent(Get(path), true); }
        public static void Put(GameObject g, string path) { if (g) g.transform.SetParent(Get(path), true); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { var r = Root; }

        // 씬이 시작되고 다른 태신 오브젝트가 스스로 생긴 뒤(Start) 한 번 모음
        void Start()
        {
            var r = Root;
            if (CathedralRepairBoot.Instance) Put(CathedralRepairBoot.Instance, A);
            Put(Object.FindAnyObjectByType<Village1Entry>(), V1);
            Put(Object.FindAnyObjectByType<MiniatureExitMenu>(), Common);
            Put(Object.FindAnyObjectByType<HeadBlocker>(), Common);
            Put(Object.FindAnyObjectByType<SkipNextKey>(), Common);
            r.SetAsLastSibling();
        }
    }
}
