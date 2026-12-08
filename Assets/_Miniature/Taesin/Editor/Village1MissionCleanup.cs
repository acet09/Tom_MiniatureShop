// 태신 영역: 옛 임시 미션 물건(석상·시계탑·고양이·판자·촌장·포탈 등)을 P_W1_Missions 에서 끈다 (지우지 않음, 나중에 참고용)
// 남기는 것: StartPoint, ReturnPadPoint, Task_* 의 RepairTask (체크리스트용) 와 MissionSet
// 메뉴: Tools/Taesin/중세마을1 옛 미션 물건 끄기
using UnityEditor;
using UnityEngine;

namespace Miniature.Missions.EditorTools
{
    public static class Village1MissionCleanup
    {
        const string Path = "Assets/_Miniature/Taesin/Missions/P_W1_Missions.prefab";

        [MenuItem("Tools/Taesin/중세마을1 옛 미션 물건 끄기")]
        public static void Apply()
        {
            var root = PrefabUtility.LoadPrefabContents(Path);
            int off = 0;
            try
            {
                foreach (var mb in root.GetComponents<MonoBehaviour>())
                    if (mb && !(mb is MissionSet) && mb.enabled) { mb.enabled = false; off++; }
                foreach (Transform c in root.transform)
                {
                    if (c.name == "StartPoint" || c.name == "ReturnPadPoint") continue;
                    if (c.GetComponent<RepairTask>())
                    {
                        foreach (var mb in c.GetComponents<MonoBehaviour>())
                            if (mb && !(mb is RepairTask) && mb.enabled) { mb.enabled = false; off++; }
                        foreach (Transform g in c) if (g.gameObject.activeSelf) { g.gameObject.SetActive(false); off++; }
                        var task = c.GetComponent<RepairTask>();
                        task.showOnComplete = new GameObject[0];
                        task.hideOnComplete = new GameObject[0];
                        task.enableOnComplete = new Behaviour[0];
                        continue;
                    }
                    if (c.gameObject.activeSelf) { c.gameObject.SetActive(false); off++; }
                }
                PrefabUtility.SaveAsPrefabAsset(root, Path);
                Debug.Log($"[Village1] 옛 미션 물건 {off}개 끔");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
