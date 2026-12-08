// 태신 영역: 작업대 포탈(BenchPortal)은 이제 쓰지 않음.
// 씬은 용성 담당이라 지우지 않고, 편집 화면(Scene 뷰 + Game 뷰)에서만 안 보이게 숨긴다.
// - Scene 뷰: SceneVisibilityManager 로 숨김
// - Game 뷰: Renderer.forceRenderingOff (저장되지 않는 값이라 씬이 바뀌지 않음. Play 하면 원래대로 돌아감)
// 모형 A 성당(P_A_Cathedral 의 testOnPlay)이 켜져 있으면 작업대 위 마을 모형(DioramaCarrier)도 같이 숨긴다
// (Play 중에는 CathedralRepairBoot 가 꺼 둠). 씬에서 완전히 지우는 건 용성에게 요청.
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Miniature.Missions.EditorTools
{
    [InitializeOnLoad]
    static class HideBenchPortal
    {
        const string PortalName = "BenchPortal (작업대 포탈)";
        const string CarrierName = "DioramaCarrier (미니어처 운반)";
        const string CathedralPrefab = "Assets/_Miniature/Taesin/완성/A_건물/Resources/A_Cathedral/P_A_Cathedral.prefab";

        static HideBenchPortal()
        {
            EditorApplication.delayCall += Apply;
            EditorSceneManager.sceneOpened += (s, m) => Apply();
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += Apply; };
        }

        static bool CathedralOn()
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(CathedralPrefab);
            var rep = pf ? pf.GetComponent<AssemblyRepair>() : null;
            return rep && rep.testOnPlay && rep.hideOldMiniature;
        }

        [MenuItem("Tools/Taesin/작업대 포탈 숨기기 (편집 화면)")]
        static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            bool hideCarrier = CathedralOn();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var sc = SceneManager.GetSceneAt(i);
                if (!sc.isLoaded) continue;
                foreach (var root in sc.GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == PortalName) Hide(t.gameObject, true);
                        else if (t.name == CarrierName) Hide(t.gameObject, hideCarrier);
                        else if (t.name == "Model_Cathedral_Gothic" && t.parent && t.parent.name.StartsWith("진열장 윗면"))
                            Hide(t.gameObject, true);   // 진열장 맨 위 성당 모형 (사용자 요청으로 숨김, 용성에게 삭제 요청)
                    }
            }
            SceneView.RepaintAll();
        }

        static void Hide(GameObject go, bool hide)
        {
            if (hide)
            {
                SceneVisibilityManager.instance.Hide(go, true);
                SceneVisibilityManager.instance.DisablePicking(go, true);
            }
            else
            {
                SceneVisibilityManager.instance.Show(go, true);
                SceneVisibilityManager.instance.EnablePicking(go, true);
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = hide;
        }
    }
}
