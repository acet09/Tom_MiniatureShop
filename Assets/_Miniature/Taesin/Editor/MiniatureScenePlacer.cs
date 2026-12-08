// 태신 영역: B 비행선(외부·내부)을 씬의 "--미니어처 (태신)--" 아래에 프리팹 인스턴스로 놓음
// → 게임을 시작하지 않아도 Hierarchy·Scene 에서 보이고 직접 고칠 수 있음. Play 때 차례가 오면 작업대로 옮겨 씀
// 메뉴 Tools/Taesin/미니어처 씬에 배치 (이미 있으면 건너뜀). 씬 저장은 직접 Ctrl+S
// A 성당은 CathedralRepairBoot 가 씬 인스턴스를 쓰도록 바뀐 뒤에 추가 (지금은 Play 때 Resources 에서 만듦)
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Miniature.Missions;

namespace Miniature.TaesinEditor
{
    public static class MiniatureScenePlacer
    {
        const string BPrefab = "Assets/_Miniature/Taesin/완성/B_작은물건/Resources/B_Airship/P_B_Airship.prefab";
        const string BInPrefab = "Assets/_Miniature/Taesin/완성/B_작은물건/Resources/B_Airship/P_B_Interior.prefab";
        // 보관 자리: 가게·거리 밖 (작업대와 안 겹침). Play 때 작업대로 옮겨짐
        static readonly Vector3 BPos = new Vector3(4f, 0f, 80f);
        static readonly Vector3 BInPos = new Vector3(260f, 0f, 260f);

        [MenuItem("Tools/Taesin/미니어처 씬에 배치")]
        public static void Place()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Play 를 끄고 실행하세요"); return; }
            var root = GameObject.Find(MiniatureHierarchy.RootName);
            if (!root)
            {
                root = new GameObject(MiniatureHierarchy.RootName, typeof(MiniatureHierarchy));
                Undo.RegisterCreatedObjectUndo(root, "미니어처 씬에 배치");
            }
            else if (!root.GetComponent<MiniatureHierarchy>()) Undo.AddComponent<MiniatureHierarchy>(root);
            foreach (var p in new[] { MiniatureHierarchy.A, MiniatureHierarchy.BOut, MiniatureHierarchy.BIn, MiniatureHierarchy.V1, MiniatureHierarchy.V2, MiniatureHierarchy.Common })
                MiniatureHierarchy.Get(p);

            if (!Object.FindAnyObjectByType<AirshipRepair>(FindObjectsInactive.Include)) Put(BPrefab, MiniatureHierarchy.BOut, BPos, "P_B_Airship (B 외부)");
            if (!Object.FindAnyObjectByType<AirshipInteriorRepair>(FindObjectsInactive.Include)) Put(BInPrefab, MiniatureHierarchy.BIn, BInPos, "P_B_Interior (B 내부)");
            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("[Taesin] 미니어처를 씬에 배치했어요 (B 외부 (4,0,80), B 내부 (260,0,260)). 저장은 Ctrl+S");
        }

        static void Put(string path, string group, Vector3 pos, string name)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!pf) { Debug.LogWarning("프리팹 없음: " + path); return; }
            var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, MiniatureHierarchy.Get(group));
            g.name = name;
            g.transform.SetPositionAndRotation(pos, Quaternion.identity);
            Undo.RegisterCreatedObjectUndo(g, "미니어처 씬에 배치");
        }
    }
}
#endif
