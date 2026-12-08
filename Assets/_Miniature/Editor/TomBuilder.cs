using Miniature;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>
/// 가게 주인 "톰" (모자+고글, 멜빵바지, 가죽 앞치마, 배낭) + 3인칭 관전 카메라.
/// 실행 순서: … → Theme Polish → Build Tom. 여러 번 실행해도 같은 결과.
/// </summary>
public static partial class MiniatureModelsBuilder
{
    const string TomRoot = "--PLAYER (톰 · 3인칭)--";
    const string TomPrefab = "Assets/_Miniature/Prefabs/P_Tom.prefab";
    const string TomLayer = "ThirdPerson";

    [MenuItem("Tools/Miniature/Build Tom (가게 주인 + 3인칭 카메라)")]
    public static void BuildTomMenu() => BuildTom();

    public static void BuildTom()
    {
        EnsureFolder(ThemeDir);
        EnsureMaterial();
        int layer = EnsureLayer(TomLayer);
        int fpLayer = EnsureLayer("FirstPersonOnly");

        // ---------------- 모델 (부위별 메쉬, 피벗 = 관절) ----------------
        var root = new GameObject("P_Tom");
        Transform Part(string name, Transform parent, Vector3 pivot, System.Action<LP> build)
        {
            var lp = new LP();
            build(lp);
            var mesh = lp.Save($"{ThemeDir}/Tom_{name}.asset", "Tom_" + name);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pivot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = lpMat;
            return go.transform;
        }

        var body = Part("Body", root.transform, Vector3.zero, TomBody);
        var head = Part("Head", body, V(0, 1.45, 0), TomHead);
        var armL = Part("Arm_L", body, V(-0.27, 1.37, 0), lp => TomUpperArm(lp));
        var armR = Part("Arm_R", body, V(0.27, 1.37, 0), lp => TomUpperArm(lp));
        // 아래팔은 몸의 자식 (IK가 팔꿈치 위치에 직접 놓음 → 비틀림 없음)
        var foreL = Part("Forearm_L", body, V(-0.27, 1.06, 0), lp => TomForearm(lp, -1));
        var foreR = Part("Forearm_R", body, V(0.27, 1.06, 0), lp => TomForearm(lp, 1));
        var legL = Part("Leg_L", root.transform, V(-0.1, 0.87, 0), TomLeg);
        var legR = Part("Leg_R", root.transform, V(0.1, 0.87, 0), TomLeg);
        var av = root.AddComponent<TomAvatar>();
        av.body = body; av.head = head; av.armL = armL; av.armR = armR; av.legL = legL; av.legR = legR;
        av.forearmL = foreL; av.forearmR = foreR;
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        EnsureFolder("Assets/_Miniature/Prefabs");
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, TomPrefab);
        Object.DestroyImmediate(root);

        // ---------------- 씬 ----------------
        var scene = EditorSceneManager.GetActiveScene();
        foreach (var g in scene.GetRootGameObjects())
            if (g.name == TomRoot) Object.DestroyImmediate(g);
        var holder = new GameObject(TomRoot).transform;
        var tom = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
        tom.name = "Tom (가게 주인)";

        var travel = Object.FindFirstObjectByType<MiniatureTravel>(FindObjectsInactive.Include);
        var xrCam = travel && travel.xrOrigin ? travel.xrOrigin.Camera : Camera.main;
        if (xrCam)
        {
            xrCam.cullingMask &= ~(1 << layer); // 헤드셋(1인칭)에는 톰 몸이 안 보임
            EditorUtility.SetDirty(xrCam);
            tom.transform.position = new Vector3(xrCam.transform.position.x, 0f, xrCam.transform.position.z);
        }

        var sc = new GameObject("SpectatorCamera (3인칭 · V)");
        sc.transform.SetParent(holder, false);
        var cam = sc.AddComponent<Camera>();
        cam.fieldOfView = 55f;
        cam.nearClipPlane = 0.03f;
        cam.farClipPlane = 1500f;
        cam.depth = (xrCam ? xrCam.depth : 0f) + 5f;
        cam.cullingMask = ~((1 << 5) | (1 << fpLayer)); // UI·1인칭 손 제외, 톰 포함
        cam.enabled = false;
        var ucd = sc.AddComponent<UniversalAdditionalCameraData>();
        ucd.renderPostProcessing = true;
        ucd.allowXRRendering = false; // 헤드셋에는 안 그림 (모니터 전용)
        var spec = sc.AddComponent<SpectatorCamera>();
        spec.target = tom.GetComponent<TomAvatar>();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Tom] 가게 주인 톰 + 3인칭 관전 카메라 완료 (Play 중 V = 시점 바꾸기)");
    }

    static int EnsureLayer(string name)
    {
        int l = LayerMask.NameToLayer(name);
        if (l >= 0) return l;
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tm.FindProperty("layers");
        for (int i = 8; i < 32; i++)
        {
            var p = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(p.stringValue))
            {
                p.stringValue = name;
                tm.ApplyModifiedProperties();
                return i;
            }
        }
        Debug.LogError("[Tom] 빈 레이어가 없습니다");
        return 0;
    }

    // ==================================================================
    // 톰 모델 (높이 약 1.78m, 앞 = +Z)
    // ==================================================================
    static void TomBody(LP lp)
    {
        // 골반·몸통
        lp.Col(NAVY); lp.Box(V(0, 0.92, 0), V(0.38, 0.2, 0.24), 0.03);
        lp.Col(CREAM); lp.Box(V(0, 1.18, 0), V(0.44, 0.48, 0.25), 0.04);
        lp.Col(CREAM); lp.Box(V(0, 1.37, 0), V(0.5, 0.1, 0.24), 0.04); // 어깨선
        // 멜빵바지 가슴판·멜빵
        lp.Col(NAVY);
        lp.Box(V(0, 1.12, 0.128), V(0.3, 0.3, 0.02), 0.005);
        foreach (var x in new[] { -0.12, 0.12 })
        {
            lp.Box(V(x, 1.3, 0.128), V(0.05, 0.16, 0.02), 0);
            lp.Box(V(x, 1.22, -0.128), V(0.05, 0.32, 0.02), 0);
        }
        lp.Col(GOLD);
        foreach (var x in new[] { -0.12, 0.12 }) lp.Box(V(x, 1.25, 0.14), V(0.035, 0.035, 0.01), 0);
        // 가죽 앞치마 + 주머니 + 꽂힌 공구
        lp.Col(LEATHER); lp.Box(V(0, 0.93, 0.15), V(0.36, 0.52, 0.02), 0.005);
        lp.Col(LEATHERDARK); lp.Box(V(0, 0.96, 0.163), V(0.22, 0.12, 0.012), 0);
        lp.Col(IRON);
        lp.Box(V(-0.06, 1.04, 0.165), V(0.012, 0.09, 0.012), 0);
        lp.Box(V(-0.03, 1.05, 0.165), V(0.01, 0.1, 0.01), 0);
        lp.Col(RED); lp.Box(V(0.05, 1.03, 0.166), V(0.02, 0.07, 0.016), 0);
        // 허리띠 + 버클 + 공구 주머니
        lp.Col(LEATHERDARK); lp.Box(V(0, 0.88, 0), V(0.42, 0.07, 0.27), 0.01);
        lp.Col(GOLD); lp.Box(V(0, 0.88, 0.14), V(0.06, 0.05, 0.012), 0);
        lp.Col(LEATHER); lp.Box(V(0.23, 0.82, 0.02), V(0.08, 0.15, 0.13), 0.01);
        lp.Col(WOODDARK); lp.Box(V(0.23, 0.92, 0.04), V(0.025, 0.08, 0.025), 0);
        // 배낭 + 덮개 + 침낭
        lp.Col(LEATHER); lp.Box(V(0, 1.15, -0.22), V(0.34, 0.4, 0.17), 0.03);
        lp.Col(LEATHERDARK); lp.Box(V(0, 1.31, -0.225), V(0.35, 0.11, 0.18), 0.02);
        lp.Col(GOLD); lp.Box(V(0, 1.26, -0.315), V(0.05, 0.04, 0.01), 0);
        lp.Col(LEATHERDARK); lp.Box(V(0, 1.04, -0.31), V(0.24, 0.14, 0.05), 0.01);
        lp.Col(BEIGE); lp.CylX(V(0, 1.42, -0.22), 0.065, 0.42, 8);
        lp.Col(LEATHERDARK); foreach (var x in new[] { -0.13, 0.13 }) lp.CylX(V(x, 1.42, -0.22), 0.07, 0.025, 8);
        // 목
        lp.Col(SKIN); lp.Cyl(V(0, 1.4, 0), 0.06, 0.07, 8);
    }

    static void TomHead(LP lp)
    {
        lp.Col(SKIN); lp.Box(V(0, 0.13, 0), V(0.23, 0.26, 0.24), 0.035);
        lp.Box(V(0, 0.12, 0.13), V(0.045, 0.055, 0.04), 0.01); // 코
        lp.Box(V(-0.12, 0.13, 0), V(0.03, 0.06, 0.05), 0.005); lp.Box(V(0.12, 0.13, 0), V(0.03, 0.06, 0.05), 0.005);
        lp.Col(BLACK);
        foreach (var x in new[] { -0.055, 0.055 }) lp.Box(V(x, 0.165, 0.121), V(0.03, 0.03, 0.008), 0);
        lp.Col(BROWN);
        foreach (var x in new[] { -0.055, 0.055 }) lp.Box(V(x, 0.197, 0.121), V(0.055, 0.015, 0.01), 0);
        lp.Box(V(0, 0.03, 0.095), V(0.22, 0.1, 0.07), 0.02);   // 수염
        lp.Box(V(0, 0.08, 0.128), V(0.13, 0.03, 0.03), 0.008); // 콧수염
        lp.Box(V(0, 0.17, -0.1), V(0.24, 0.13, 0.06), 0.02);    // 뒷머리
        lp.Box(V(-0.115, 0.15, -0.02), V(0.02, 0.1, 0.12), 0); lp.Box(V(0.115, 0.15, -0.02), V(0.02, 0.1, 0.12), 0);
        // 납작 모자 + 챙 + 고글
        lp.Col(WOODDARK); lp.Box(V(0, 0.29, -0.005), V(0.26, 0.08, 0.27), 0.035);
        lp.Box(V(0, 0.262, 0.15), V(0.22, 0.02, 0.1), 0.008);
        lp.Col(LEATHERDARK); lp.Box(V(0, 0.305, 0), V(0.27, 0.025, 0.28), 0);
        foreach (var x in new[] { -0.048, 0.048 })
        {
            lp.Col(GOLD); lp.CylZ(V(x, 0.315, 0.14), 0.038, 0.03, 10);
            lp.Col(GLASS); lp.CylZ(V(x, 0.315, 0.152), 0.027, 0.012, 10);
        }
    }

    static void TomUpperArm(LP lp)
    {
        lp.Col(CREAM);
        lp.Box(V(0, -0.02, 0), V(0.13, 0.12, 0.13), 0.03);
        lp.Box(V(0, -0.16, 0), V(0.115, 0.27, 0.12), 0.02);
        lp.Col(BEIGE); lp.Box(V(0, -0.3, 0), V(0.125, 0.05, 0.13), 0.01); // 걷어 올린 소매
    }

    static void TomForearm(LP lp, int side)
    {
        // 장갑은 없앰: 끝(-0.31)이 1인칭 손 모델의 손목(Cuff)에 닿고, 손은 손가락 있는 손 모델이 맡음 (1129)
        lp.Col(SKIN); lp.Box(V(0, -0.155, 0), V(0.085, 0.31, 0.095), 0.015);
    }

    static void TomArm(LP lp, int side)
    {
        lp.Col(CREAM);
        lp.Box(V(0, -0.02, 0), V(0.13, 0.12, 0.13), 0.03);
        lp.Box(V(0, -0.16, 0), V(0.115, 0.27, 0.12), 0.02);
        lp.Col(BEIGE); lp.Box(V(0, -0.31, 0), V(0.125, 0.05, 0.13), 0.01); // 걷어 올린 소매
        lp.Col(SKIN); lp.Box(V(0, -0.44, 0), V(0.09, 0.22, 0.1), 0.015);
        lp.Col(LEATHER); lp.Box(V(0, -0.6, 0.01), V(0.1, 0.12, 0.11), 0.02); // 작업 장갑
        lp.Box(V(-side * 0.05, -0.58, 0.04), V(0.03, 0.06, 0.04), 0.008); // 엄지
    }

    static void TomLeg(LP lp)
    {
        lp.Col(NAVY); lp.Box(V(0, -0.36, 0), V(0.15, 0.66, 0.17), 0.02);
        lp.Col(STAINBLUE); lp.Box(V(0, -0.38, 0.086), V(0.09, 0.09, 0.01), 0); // 무릎 덧댐
        lp.Col(LEATHERDARK); lp.Box(V(0, -0.78, 0.035), V(0.155, 0.15, 0.26), 0.02);
        lp.Col(BLACK); lp.Box(V(0, -0.855, 0.035), V(0.165, 0.03, 0.27), 0);
    }
}
