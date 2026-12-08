using Miniature;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using VRPark;

/// <summary>
/// Tools > Miniature > Setup Travel (미니어처 진입·귀환)
/// 현재 씬에 미니어처 진입·귀환 장치를 설치한다. 이미 있으면 지우고 다시 만든다.
///  - "--TRAVEL (미니어처 진입·귀환)--" : MiniatureTravel 매니저, 작업대 옆 귀환 지점, 마을 안 "작업실로 돌아가기" 문
///  - Diorama_Root 아래 진입 핀 3개 (성 앞 / 다리 서쪽 / 집 A 앞 사거리)
/// </summary>
public static class MiniatureTravelSetup
{
    const string RootName = "--TRAVEL (미니어처 진입·귀환)--";
    const string MatDir = "Assets/_Miniature/Materials";

    // 마을 로컬 좌표(실제 크기 기준, m) / 들어간 뒤 바라볼 방향
    static readonly (string name, Vector3 local, float yaw)[] Entries =
    {
        ("EntryPoint_1 사거리 (파손 A)", new Vector3(15.0f, 0f, 1.5f), -90f),   // 처음부터 열림, 다리를 바라봄
        ("EntryPoint_2 다리 서쪽 (파손 B)", new Vector3(-9.0f, 0f, 0f), 90f),   // 다리 수리 후 열림
        ("EntryPoint_3 성 앞 (파손 C)", new Vector3(-16.5f, 0f, -2.0f), 0f),    // 다음 미션
    };
    static readonly Vector3 ExitLocal = new Vector3(8.5f, 0f, -4.0f);

    [MenuItem("Tools/Miniature/Setup Travel (미니어처 진입·귀환)")]
    public static void SetupMenu()
    {
        var root = Setup();
        if (root)
        {
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
        }
    }

    public static GameObject Setup()
    {
        var xr = Object.FindFirstObjectByType<XROrigin>();
        var mini = FindByName("Miniature_A (P_TownA x1/40)");
        var big = FindTownBig();
        var bench = FindByName("Workbench (작업대)");
        if (!xr || !mini || !big || !bench)
        {
            Debug.LogError($"[Miniature] Travel setup 실패: XROrigin={xr} mini={mini} big={big} bench={bench}");
            return null;
        }

        // 기존 것 제거
        var old = FindByName(RootName);
        if (old) Undo.DestroyObjectImmediate(old.gameObject);
        foreach (var e in Object.FindObjectsByType<MiniatureEntryPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(e.gameObject);
        foreach (var e in Object.FindObjectsByType<MiniatureExitPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(e.gameObject);

        var mPin = Mat("TravelPin", new Color(1f, 0.85f, 0.3f), new Color(1f, 0.7f, 0.2f) * 1.6f);
        var mPortal = Mat("ExitPortal", new Color(1f, 0.85f, 0.6f), new Color(1f, 0.75f, 0.4f) * 0.8f);
        var mFrame = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_WoodDark.mat");
        var fade = FadeMaterial();

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Setup Travel");

        // 귀환 지점: 작업대 동쪽 옆, 작업대(서쪽)를 바라봄
        var stand = new GameObject("WorkshopStandPoint (귀환 지점)").transform;
        stand.SetParent(root.transform, false);
        stand.position = bench.position + new Vector3(1.7f, 0f, 0.45f);
        stand.rotation = Quaternion.Euler(0f, -90f, 0f);

        var travel = root.AddComponent<MiniatureTravel>();
        travel.xrOrigin = xr;
        travel.miniRoot = mini;
        travel.bigRoot = big;
        travel.workshopStandPoint = stand;
        travel.fadeMaterial = fade;

        // 진입 핀 (디오라마 위)
        var dioramaRoot = mini.parent;
        foreach (var (name, local, yaw) in Entries)
        {
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, name);
            go.transform.SetParent(dioramaRoot, false);
            go.transform.position = mini.TransformPoint(local);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.035f;
            col.center = new Vector3(0f, 0.03f, 0f);

            var vis = new GameObject("Pin").transform;
            vis.SetParent(go.transform, false);
            Prim(PrimitiveType.Cylinder, "Base", vis, new Vector3(0f, 0.002f, 0f), new Vector3(0.035f, 0.002f, 0.035f), mPin);
            Prim(PrimitiveType.Sphere, "Orb", vis, new Vector3(0f, 0.035f, 0f), Vector3.one * 0.016f, mPin);
            var arrow = Prim(PrimitiveType.Cube, "Facing", vis, new Vector3(0f, 0.004f, 0.022f), new Vector3(0.006f, 0.003f, 0.014f), mPin);
            arrow.transform.localRotation = Quaternion.identity;

            go.AddComponent<XRSimpleInteractable>();
            var ep = go.AddComponent<MiniatureEntryPoint>();
            ep.visual = vis;
        }

        // 마을 안 "작업실로 돌아가기" 문 (실제 크기 마을에만)
        var exit = new GameObject("ExitDoor (작업실로 돌아가기)");
        Undo.RegisterCreatedObjectUndo(exit, "exit");
        exit.transform.SetParent(root.transform, false);
        exit.transform.position = big.TransformPoint(ExitLocal);
        exit.transform.rotation = Quaternion.Euler(0f, -90f, 0f); // 다리(서쪽)를 바라봄
        Prim(PrimitiveType.Cube, "Post_L", exit.transform, new Vector3(-0.75f, 1.25f, 0f), new Vector3(0.18f, 2.5f, 0.18f), mFrame);
        Prim(PrimitiveType.Cube, "Post_R", exit.transform, new Vector3(0.75f, 1.25f, 0f), new Vector3(0.18f, 2.5f, 0.18f), mFrame);
        Prim(PrimitiveType.Cube, "Beam", exit.transform, new Vector3(0f, 2.55f, 0f), new Vector3(1.8f, 0.2f, 0.22f), mFrame);
        var panel = Prim(PrimitiveType.Cube, "GlowPanel", exit.transform, new Vector3(0f, 1.2f, 0f), new Vector3(1.32f, 2.3f, 0.05f), mPortal);
        var box = exit.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 1.25f, 0f);
        box.size = new Vector3(1.7f, 2.6f, 0.3f);
        exit.AddComponent<XRSimpleInteractable>();
        var xp = exit.AddComponent<MiniatureExitPoint>();
        xp.glowPanel = panel.GetComponent<Renderer>();
        Label("작업실로 돌아가기", exit.transform, new Vector3(0f, 2.95f, 0f), 180f);
        Label("작업실로 돌아가기", exit.transform, new Vector3(0f, 2.95f, 0f), 0f);

        AssetDatabase.SaveAssets();
        MiniatureStreetBuilder.ReinitGpuResidentDrawer();
        Debug.Log("[Miniature] Travel setup done (진입 핀 3개, 귀환 문 1개)");
        return root;
    }

    // ------------------------------------------------------------------
    static Transform FindByName(string name)
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == name) return t;
        return null;
    }

    static Transform FindTownBig()
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == "TownA" && t.parent && t.parent.name.StartsWith("--TOWN A")) return t;
        return null;
    }

    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        if (m) go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    static void Label(string text, Transform parent, Vector3 pos, float yaw)
    {
        var go = new GameObject("Label_" + text);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var tm = go.AddComponent<TextMesh>();
        var font = Miniature.KoreanFont.Get();
        tm.text = text;
        tm.font = font;
        tm.fontSize = 64;
        tm.characterSize = 0.04f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(1f, 0.9f, 0.6f);
        var tmat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Text3D.mat");
        go.GetComponent<MeshRenderer>().sharedMaterial = tmat ? tmat : font.material;
        if (tmat) go.AddComponent<Text3DFix>();
    }

    static Material Mat(string name, Color c, Color emission)
    {
        string p = $"{MatDir}/M_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, p);
        }
        m.SetColor("_BaseColor", c);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emission);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material FadeMaterial()
    {
        string p = MatDir + "/M_ScreenFade.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        var sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        MiniatureTravel.ConfigureFadeMaterial(m);
        EditorUtility.SetDirty(m);
        return m;
    }
}
