// 태신 영역: 지금 중세마을 1 을 보관용 프리팹으로 복사 (Taesin/Archive/)
// 메뉴: Tools/Taesin/중세마을1 보관 복사본 만들기
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Miniature.Missions.EditorTools
{
    public static class Village1Archive
    {
        const string Dir = "Assets/_Miniature/Taesin/Archive";

        [MenuItem("Tools/Taesin/중세마을1 보관 복사본 만들기")]
        public static void Save()
        {
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/_Miniature/Taesin", "Archive");
            var root = PrefabUtility.LoadPrefabContents("Assets/_Miniature/Taesin/Town/P_TownA.prefab");
            try
            {
                var v = root.transform.Find(Village1Builder.RootName);
                if (!v) { Debug.LogWarning("[Village1] P_TownA 에 Village1 (태신) 이 없습니다"); return; }
                string path = $"{Dir}/P_Village1_v1_1202 (보관).prefab";
                var copy = Object.Instantiate(v.gameObject);
                copy.name = "Village1 v1 (12-02 보관)";
                PrefabUtility.SaveAsPrefabAsset(copy, path);
                Object.DestroyImmediate(copy);
                Debug.Log($"[Village1] 보관: {path}");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
