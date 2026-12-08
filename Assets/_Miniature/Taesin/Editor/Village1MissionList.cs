// 태신 영역: 중세마을 1 체크리스트를 새 미션 순서로 맞춤 (P_W1_Missions)
// 1. 석상 [일반]  2. 다리 [소인]  3. 집 벽 [벽 일반, 못 소인]
// RepairTask 는 위에서부터 체크리스트 순서 → 자식 순서와 title 만 바꿈 (미션 내용은 아직 그대로)
using UnityEditor;
using UnityEngine;

namespace Miniature.Missions.EditorTools
{
    public static class Village1MissionList
    {
        const string Path = "Assets/_Miniature/Taesin/Missions/P_W1_Missions.prefab";

        [MenuItem("Tools/Taesin/중세마을1 체크리스트 맞추기 (석상·다리·집 벽)")]
        public static void Apply()
        {
            var root = PrefabUtility.LoadPrefabContents(Path);
            try
            {
                Set(root, "Task_Statue", "석상", 0);
                Set(root, "Task_Bridge", "다리", 1);
                Set(root, "Task_ClockTower", "집 벽", 2);
                foreach (var c in root.GetComponents<Component>())
                {
                    if (!c) continue;
                    var so = new SerializedObject(c);
                    var hint = so.FindProperty("arrivalHint");
                    if (hint == null || hint.propertyType != SerializedPropertyType.String) continue;
                    hint.stringValue = "중세마을에 들어왔어요!\n먼저 광장의 기사 석상을 고쳐 주세요";
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.SaveAsPrefabAsset(root, Path);
                Debug.Log("[Village1] 체크리스트: 석상 → 다리 → 집 벽");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void Set(GameObject root, string prefix, string title, int order)
        {
            Transform t = null;
            foreach (Transform c in root.transform) if (c.name.StartsWith(prefix)) { t = c; break; }
            if (!t) { Debug.LogWarning($"[Village1] {prefix} 없음"); return; }
            var task = t.GetComponent<RepairTask>();
            if (task) task.title = title;
            // StartPoint, ReturnPadPoint 다음, 다른 것보다 먼저
            int first = int.MaxValue;
            foreach (Transform c in root.transform) if (c.GetComponent<RepairTask>()) first = Mathf.Min(first, c.GetSiblingIndex());
            t.SetSiblingIndex(first == int.MaxValue ? order : first + order);
        }
    }
}
