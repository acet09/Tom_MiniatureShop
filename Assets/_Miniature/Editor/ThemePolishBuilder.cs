using System.Collections.Generic;
using System.IO;
using System.Linq;
using Miniature;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>
/// "톰의 이상한 미니어처 가게" 테마 (기획안 PDF 느낌): 어두운 공방 + 따뜻한 호박색 조명, 불 켜진 창문, 랜턴, 굴뚝 연기, 산·바위.
/// 실행 순서: … → Setup Shop Flow (용성) → Theme Polish (톰의 공방 테마). 여러 번 실행해도 같은 결과.
/// </summary>
public static partial class MiniatureModelsBuilder
{
    const string ThemeRoot = "--THEME (톰의 공방 테마)--";
    const string ThemeGroup = "Theme (테마 장식)";
    const string ThemeDir = "Assets/_Miniature/Meshes/Theme";
    const string WarmProfilePath = "Assets/_Miniature/Settings/WarmLook_Profile.asset";

    static readonly Color TorchCol = new Color(1f, 0.62f, 0.3f);
    static readonly Color LampCol = new Color(1f, 0.76f, 0.5f);

    [MenuItem("Tools/Miniature/Theme Polish (톰의 공방 테마)")]
    public static void ThemePolishMenu() => ThemePolish();

    public static void ThemePolish()
    {
        EnsureFolder(ThemeDir);
        EnsureFolder("Assets/_Miniature/Settings");
        lpMat = null;
        var lm = EnsureMaterial(); // 바뀐 팔레트로 텍스처 다시 씀
        SetupGlow(lm);
        TuneMaterials();
        var smoke = SmokeMaterial();
        // 마을 테마(산·랜턴·연기)와 마을 등불은 태신 영역 → 'Town Theme' 메뉴(태신 확인 필요)에서만 다시 만듦

        var scene = EditorSceneManager.GetActiveScene();
        foreach (var g in scene.GetRootGameObjects().Where(g => g.name == ThemeRoot).ToList()) Object.DestroyImmediate(g);
        var root = new GameObject(ThemeRoot).transform;

        NoStaticBatchForSkyShop();
        WarmVolume(root);
        ShopLights();
        PlinthTrim();
        WorkbenchProps(root);
        TimeOfDayTheme(lm);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[Theme] 톰의 공방 테마 적용 완료");
    }

    // ==================================================================
    // 팔레트 발광 (창문 WARM · 불꽃 FLAME · 숯불 EMBER)
    // ==================================================================
    static void SetupGlow(Material lm)
    {
        string tp = TexDir + "/T_LowPolyEmission.png";
        var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        var glow = new Dictionary<int, Color> { { WARM, new Color(1f, 0.8f, 0.48f) }, { FLAME, new Color(1f, 0.55f, 0.18f) }, { EMBER, new Color(1f, 0.35f, 0.08f) } };
        for (int y = 0; y < 32; y++)
        for (int x = 0; x < 32; x++)
        {
            int i = (7 - y / 4) * 8 + x / 4;
            tex.SetPixel(x, y, glow.TryGetValue(i, out var c) ? c : Color.black);
        }
        tex.Apply();
        File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), tp), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(tp, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(tp);
        imp.filterMode = FilterMode.Point;
        imp.mipmapEnabled = false;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.SaveAndReimport();
        lm.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
        lm.EnableKeyword("_EMISSION");
        lm.SetColor("_EmissionColor", Color.white * 1.0f);
        lm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(lm);
    }

    static void TuneMaterials()
    {
        void M(string path, Color c, float smooth, float metal = 0f)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) return;
            m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(m);
        }
        string d = MatDir + "/";
        M(d + "M_Grass.mat", new Color(0.40f, 0.50f, 0.27f), 0.15f);
        M(d + "M_Grass2.mat", new Color(0.44f, 0.53f, 0.29f), 0.15f);
        M(d + "M_Water.mat", new Color(0.16f, 0.33f, 0.42f, 0.82f), 0.95f, 0.1f);
        M(d + "M_RiverBed.mat", new Color(0.24f, 0.21f, 0.17f), 0.2f);
        M(d + "M_Road.mat", new Color(0.68f, 0.58f, 0.45f), 0.15f);
        M(d + "M_Frame.mat", new Color(0.27f, 0.16f, 0.09f), 0.55f);
        M(d + "M_Wood.mat", new Color(0.56f, 0.38f, 0.24f), 0.3f);
        M(d + "M_WoodDark.mat", new Color(0.30f, 0.19f, 0.11f), 0.45f);
        M(d + "M_Stone.mat", new Color(0.60f, 0.56f, 0.50f), 0.15f);
        M(d + "Shop/M_Plinth.mat", new Color(0.27f, 0.16f, 0.09f), 0.5f);
        M(d + "Shop/M_SteamGround.mat", new Color(0.36f, 0.31f, 0.26f), 0.15f);
        M(d + "Shop/M_SteamBrick.mat", new Color(0.50f, 0.26f, 0.18f), 0.15f);
        M(d + "Shop/M_SteamBrass.mat", new Color(0.72f, 0.54f, 0.24f), 0.6f, 0.6f);
        M(d + "Shop/M_FutureGround.mat", new Color(0.16f, 0.17f, 0.20f), 0.5f);
        M(d + "Shop/M_FutureWhite.mat", new Color(0.80f, 0.79f, 0.76f), 0.5f);
        M(d + "Shop/M_FutureGlass.mat", new Color(0.30f, 0.50f, 0.60f), 0.85f);
    }

    static Material SmokeMaterial()
    {
        string tp = TexDir + "/T_SoftParticle.png";
        if (!AssetDatabase.LoadAssetAtPath<Texture2D>(tp))
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float r = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f;
                float a = Mathf.Clamp01(1f - r);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
            }
            tex.Apply();
            File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), tp), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(tp, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(tp);
            imp.alphaIsTransparency = true;
            imp.SaveAndReimport();
        }
        string mp = MatDir + "/M_Smoke.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (!m)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(m, mp);
        }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
        m.SetColor("_BaseColor", new Color(0.8f, 0.77f, 0.74f, 0.5f));
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    // ==================================================================
    // 중세 마을 프리팹: 산 · 가장자리 바위 · 랜턴 · 굴뚝 연기 · 조명 자리
    // ==================================================================
    static bool BuildTownTheme(Material smokeMat)
    {
        var root = PrefabUtility.LoadPrefabContents(TownPrefab);
        try
        {
            var old = root.transform.Find(ThemeGroup);
            if (old) Object.DestroyImmediate(old.gameObject);
            mrnd = new System.Random(2026);
            var lp = new LP();
            var lightPts = new List<Vector3>();

            // 산 (뒤쪽 배경 — 작업대 위에서 보면 PDF처럼 모형 뒤 산)
            var mountains = new (float x, float z, float r, float h)[] { (-19.5f, 15.5f, 5.8f, 13f), (-12.5f, 16.8f, 3.8f, 8.5f), (-17.0f, -18.0f, 3.0f, 7.5f), (-23.0f, -17.6f, 3.0f, 6.5f) };
            foreach (var mt in mountains)
            {
                lp.Push(V(mt.x, -0.2, mt.z), V(0, R(0, 360), 0), Vector3.one);
                TH_Mountain(lp, mt.r, mt.h);
                lp.Pop();
                for (int k = 0; k < 5; k++)
                {
                    float a = R(0, Mathf.PI * 2f);
                    float px = mt.x + Mathf.Cos(a) * mt.r * R(0.95, 1.25), pz = mt.z + Mathf.Sin(a) * mt.r * R(0.95, 1.25);
                    if (Mathf.Abs(pz) > 19.4f || Mathf.Abs(px) > 25.4f || (px > -6.5f && px < 5.5f)) continue;
                    Put(lp, MT_Pine, px, pz, R(0, 360), R(0.6, 0.95));
                }
            }

            // 가장자리 바위 (모형 테두리 안쪽)
            for (float x = -24.5f; x <= 24.5f; x += 2.7f)
            {
                if (x > -7f && x < 6f) continue; // 강
                foreach (var z in new[] { -19.2f, 19.2f })
                    Put(lp, MT_Rock, x + R(-0.6, 0.6), z + R(-0.3, 0.3), R(0, 360), R(1.1, 2.0), -0.35);
            }
            for (float z = -17.5f; z <= 17.5f; z += 2.7f)
                foreach (var x in new[] { -25.2f, 25.2f })
                    Put(lp, MT_Rock, x + R(-0.3, 0.3), z + R(-0.6, 0.6), R(0, 360), R(1.1, 2.0), -0.35);

            // 랜턴 기둥
            var lanterns = new (float x, float z)[] { (13.4f, 7.6f), (16.6f, -6.8f), (22.8f, 2.3f), (9.4f, -2.4f), (-19.8f, -8.5f), (-11.3f, -12.2f), (-9.6f, 2.0f) };
            foreach (var (x, z) in lanterns)
            {
                Put(lp, TH_LanternPost, x, z, R(0, 360), 1, 0, false);
                lightPts.Add(V(x, 2.62, z));
            }
            // 기존 횃불 자리
            foreach (var (x, z) in new[] { (-22.6, -3.3), (-10.4, -3.3), (-20.2, 1.3), (-12.8, 1.3), (-6.3, 2.15), (-6.3, -2.15), (5.8, 2.15), (5.8, -2.15), (12.3, -2.6), (17.9, 2.7) })
                lightPts.Add(V(x, 2.55, z));

            var group = new GameObject(ThemeGroup).transform;
            group.SetParent(root.transform, false);
            var mesh = lp.Save($"{MedDir}/MED_Theme.asset", "MED_Theme");
            var go = new GameObject("Theme_LowPoly");
            go.transform.SetParent(group, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = lpMat;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);

            // 산 콜라이더 (걸어 들어가지 않게)
            foreach (var mt in mountains)
            {
                var c = new GameObject("MountainCollider").transform;
                c.SetParent(group, false);
                c.localPosition = V(mt.x, mt.h * 0.35f, mt.z);
                var cc = c.gameObject.AddComponent<CapsuleCollider>();
                cc.radius = mt.r * 0.8f;
                cc.height = mt.h * 0.7f;
            }

            // 조명 자리 (실제 크기 마을에만 씬에서 조명을 붙임)
            var lpRoot = new GameObject("LightPoints (조명 자리)").transform;
            lpRoot.SetParent(group, false);
            foreach (var p in lightPts)
            {
                var t = new GameObject("LightPoint").transform;
                t.SetParent(lpRoot, false);
                t.localPosition = p;
            }

            // 굴뚝 연기
            var houseA = root.transform.Find("House_A (파손 A)");
            var house2 = root.transform.Find("House_2");
            var chims = new List<Vector3>();
            if (houseA) chims.Add(houseA.localPosition + houseA.localRotation * V(2.4, 4 + 2.6 * 1.1 + 0.7, 1.1));
            if (house2) chims.Add(house2.localPosition + house2.localRotation * V(-2.6, 3.6 + 2.6 * 1.1 + 0.7, 1.1));
            chims.Add(V(-22.15, 4.0, -10.9)); // 대장간
            foreach (var c in chims) Smoke(group, c, smokeMat);

            PrefabUtility.SaveAsPrefabAsset(root, TownPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return true;
    }

    static void TH_Mountain(LP lp, float r, float h)
    {
        lp.Col(MOSS);
        lp.Frustum(V(0, 0, 0), r * 1.08, r * 0.9, h * 0.1, 8);
        lp.Col(DARKSTONE);
        lp.Frustum(V(0, 0, 0), r, r * 0.42, h * 0.52, 7);
        lp.Col(STONEDARK);
        lp.Frustum(V(r * 0.05, h * 0.5, r * 0.03), r * 0.44, r * 0.17, h * 0.3, 6);
        lp.Col(STONE);
        lp.Frustum(V(r * 0.06, h * 0.79, r * 0.04), r * 0.18, r * 0.02, h * 0.21, 6);
        for (int k = 0; k < 3; k++)
        {
            float a = k * 2.1f + 0.4f;
            lp.Col(k % 2 == 0 ? STONEDARK : DARKSTONE);
            lp.Cone(V(Mathf.Cos(a) * r * 0.62, 0, Mathf.Sin(a) * r * 0.62), r * 0.5, h * (0.38 + 0.1 * k), 6);
        }
    }

    static void TH_LanternPost(LP lp)
    {
        lp.Col(DARKSTONE);
        lp.Box(V(0, 0.1, 0), V(0.4, 0.2, 0.4), 0.02);
        lp.Col(WOODDARK);
        lp.Box(V(0, 1.25, 0), V(0.14, 2.3, 0.14), 0.02);
        lp.Col(IRON);
        lp.Box(V(0, 2.42, 0), V(0.44, 0.06, 0.44), 0.01);
        lp.Col(WARM);
        lp.Box(V(0, 2.63, 0), V(0.3, 0.36, 0.3), 0);
        lp.Col(IRON);
        foreach (var sx in new[] { -1, 1 })
        foreach (var sz in new[] { -1, 1 })
            lp.Box(V(sx * 0.16, 2.63, sz * 0.16), V(0.05, 0.38, 0.05), 0);
        lp.Box(V(0, 2.83, 0), V(0.42, 0.05, 0.42), 0.01);
        lp.Pyramid(V(0, 2.85, 0), 0.24, 0.24, 0.24);
        lp.Box(V(0, 3.12, 0), V(0.06, 0.08, 0.06), 0);
    }

    static void Smoke(Transform parent, Vector3 local, Material mat)
    {
        var go = new GameObject("ChimneySmoke (굴뚝 연기)");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 5f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.82f, 0.8f, 0.78f, 0.45f);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 40;
        var em = ps.emission;
        em.rateOverTime = 3.5f;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 8f;
        sh.radius = 0.15f;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 2.6f)));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = ShadowCastingMode.Off;
        rend.receiveShadows = false;
    }

    // ==================================================================
    // 씬: 색감 · 조명 · 받침 · 소품
    // ==================================================================
    static void WarmVolume(Transform root)
    {
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(WarmProfilePath);
        if (!p)
        {
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, WarmProfilePath);
        }
        foreach (var c in p.components.ToList()) { p.Remove(c.GetType()); Object.DestroyImmediate(c, true); }
        T Add<T>() where T : VolumeComponent
        {
            var c = p.Add<T>(true);
            c.name = typeof(T).Name;
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, p);
            return c;
        }
        Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
        var bl = Add<Bloom>();
        bl.threshold.Override(1.35f); bl.intensity.Override(0.4f); bl.scatter.Override(0.55f); bl.tint.Override(new Color(1f, 0.82f, 0.6f));
        var ca = Add<ColorAdjustments>();
        ca.postExposure.Override(0.25f); ca.contrast.Override(12f); ca.colorFilter.Override(new Color(1f, 0.96f, 0.9f)); ca.saturation.Override(2f);
        Add<WhiteBalance>().temperature.Override(6f);
        var smh = Add<ShadowsMidtonesHighlights>();
        smh.shadows.Override(new Vector4(1f, 0.92f, 0.85f, -0.05f));
        var vg = Add<Vignette>();
        vg.intensity.Override(0.3f); vg.smoothness.Override(0.45f); vg.color.Override(new Color(0.12f, 0.06f, 0.02f));
        EditorUtility.SetDirty(p);
        AssetDatabase.SaveAssets();

        var go = new GameObject("WarmLook (전역 색감)");
        go.transform.SetParent(root, false);
        var v = go.AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = 0f;
        v.sharedProfile = p;
    }

    /// 하늘의 수리점(SkyShop)은 실행 중에 수리점 메쉬를 복사하는데, 정적 배칭된 메쉬는 합쳐진 덩어리라 복사가 깨짐 → 수리점만 정적 배칭 끔
    static void NoStaticBatchForSkyShop()
    {
        int n = 0;
        foreach (var name in new[] { "--WORKSHOP (수리점)--", "--WORKSHOP 소품 (Props)--", "--진열 모형 (Miniature Models)--", "--LIGHTING--" })
        {
            var g = GameObject.Find(name);
            if (!g) continue;
            foreach (var t in g.GetComponentsInChildren<Transform>(true))
            {
                var f = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                if ((f & StaticEditorFlags.BatchingStatic) == 0) continue;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, f & ~StaticEditorFlags.BatchingStatic);
                n++;
            }
        }
        Debug.Log($"[Theme] 수리점 정적 배칭 해제 {n}개 (하늘의 수리점 복사용)");
    }

    static IEnumerable<Light> ShopPointLights()
    {
        foreach (var n in new[] { "--LIGHTING--", "--WORKSHOP 소품 (Props)--", "--WORKSHOP (수리점)--" })
        {
            var g = GameObject.Find(n);
            if (!g) continue;
            foreach (var l in g.GetComponentsInChildren<Light>(true))
                if (l.type != LightType.Directional) yield return l;
        }
    }

    static void ShopLights()
    {
        foreach (var l in ShopPointLights())
        {
            l.color = l.name.Contains("Case") ? new Color(1f, 0.85f, 0.65f) : LampCol;
            EditorUtility.SetDirty(l);
        }
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.2f, 0.17f, 0.14f);
    }

    static Light PointLight(Transform parent, string name, Vector3 pos, Color c, float intensity, float range, bool flicker)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        if (flicker) go.AddComponent<FlickerLight>();
        return l;
    }

    [MenuItem("Tools/Miniature/태신 (미니어처)/Town Theme (마을 산·랜턴·연기·등불 다시 만들기)")]
    public static void TownThemeMenu()
    {
        if (!TaesinArea.Confirm("마을 모형(P_TownA)의 테마 장식과 마을 등불(P_TownLights)을 다시 만듭니다.")) return;
        EnsureFolder(ThemeDir);
        lpMat = null;
        EnsureMaterial();
        if (!BuildTownTheme(SmokeMaterial())) return;
        var scene = EditorSceneManager.GetActiveScene();
        foreach (var g in scene.GetRootGameObjects().Where(g => g.name == "TownLights (중세 마을 등불)").ToList()) Object.DestroyImmediate(g);
        var tmp = new GameObject("tmp").transform;
        TownLights(tmp);
        if (tmp.childCount > 0)
        {
            var lights = tmp.GetChild(0);
            lights.SetParent(null, true);
            PrefabUtility.SaveAsPrefabAssetAndConnect(lights.gameObject, TaesinArea.TownLightsPrefab, InteractionMode.AutomatedAction);
        }
        Object.DestroyImmediate(tmp.gameObject);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[Theme] 마을 테마·등불 다시 만듦 (태신 영역)");
    }

    static void TownLights(Transform root)
    {
        var tr = Object.FindFirstObjectByType<MiniatureTravel>(FindObjectsInactive.Include);
        var big = tr ? tr.bigRoot : null;
        if (!big) return;
        var pts = big.Find(ThemeGroup + "/LightPoints (조명 자리)");
        if (!pts) { Debug.LogWarning("[Theme] 마을 조명 자리를 찾지 못함"); return; }
        var g = new GameObject("TownLights (중세 마을 등불)").transform;
        g.SetParent(root, false);
        foreach (Transform p in pts) PointLight(g, "TorchLight", p.position, TorchCol, 1.6f, 6.5f, true);
    }

    static void PlinthTrim()
    {
        var wb = GameObject.Find("--WORKSHOP (수리점)--/Workbench (작업대)");
        if (!wb) return;
        var frame = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Frame.mat");
        var plinthMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Shop/M_Plinth.mat");
        // 중세 마을 받침: 원목 + 아래 받침판
        var carrierT = wb.transform.Find("DioramaCarrier (미니어처 운반)");
        var dp = carrierT ? carrierT.Find("Diorama_Plinth") : wb.transform.Find("Diorama_Plinth");
        if (dp)
        {
            if (plinthMat) dp.GetComponent<Renderer>().sharedMaterial = plinthMat;
            var holder = dp.parent;
            var oldBase = holder.Find("Diorama_PlinthBase");
            if (oldBase) Object.DestroyImmediate(oldBase.gameObject);
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(b.GetComponent<Collider>());
            b.name = "Diorama_PlinthBase";
            b.transform.SetParent(holder, false);
            var s = dp.localScale;
            b.transform.position = new Vector3(dp.position.x, holder.position.y + 0.006f, dp.position.z);
            b.transform.rotation = dp.rotation;
            b.transform.localScale = new Vector3(s.x + 0.06f, 0.012f, s.z + 0.06f);
            b.GetComponent<Renderer>().sharedMaterial = frame;
        }
        // 세계 ②③ 받침: 테두리
        foreach (var n in new[] { "Diorama_W2 (증기 도시)", "Diorama_W3 (미래 도시)" })
        {
            var h = wb.transform.Find(n);
            var pl = h ? h.Find("Plinth") : null;
            if (!pl) continue;
            var oldRim = h.Find("Rim");
            if (oldRim) Object.DestroyImmediate(oldRim.gameObject);
            var rim = new GameObject("Rim").transform;
            rim.SetParent(h, false);
            var s = pl.localScale;
            float y = pl.localPosition.y + s.y * 0.5f + 0.006f, t = 0.014f;
            foreach (var (pos, size) in new[]
            {
                (new Vector3(0f, y, s.z * 0.5f - t * 0.5f), new Vector3(s.x, 0.02f, t)),
                (new Vector3(0f, y, -s.z * 0.5f + t * 0.5f), new Vector3(s.x, 0.02f, t)),
                (new Vector3(s.x * 0.5f - t * 0.5f, y, 0f), new Vector3(t, 0.02f, s.z)),
                (new Vector3(-s.x * 0.5f + t * 0.5f, y, 0f), new Vector3(t, 0.02f, s.z)),
            })
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(c.GetComponent<Collider>());
                c.name = "RimSide";
                c.transform.SetParent(rim, false);
                c.transform.localPosition = pos;
                c.transform.localScale = size;
                c.GetComponent<Renderer>().sharedMaterial = frame;
            }
            if (plinthMat) pl.GetComponent<Renderer>().sharedMaterial = plinthMat;
        }
    }

    static GameObject PropMesh(Transform parent, string name, System.Action<LP> build, Vector3 pos, float yaw)
    {
        var lp = new LP();
        build(lp);
        var mesh = lp.Save($"{ThemeDir}/TH_{name}.asset", "TH_" + name);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = lpMat;
        return go;
    }

    static void WorkbenchProps(Transform root)
    {
        var g = new GameObject("Workbench Props (작업대 소품)").transform;
        g.SetParent(root, false);

        // 스탠드 조명 (모형 위로 팔을 뻗음)
        var lamp = PropMesh(g, "DeskLamp (스탠드)", lp =>
        {
            lp.Col(GOLD); lp.Cyl(V(0, 0, 0), 0.075, 0.02, 10);
            lp.Col(IRON); lp.Cyl(V(0, 0.02, 0), 0.012, 0.46, 6);
            lp.Cyl(V(0, 0.46, 0), 0.02, 0.03, 8);
            lp.Push(V(0, 0.47, 0), V(0, 0, -12), Vector3.one);
            lp.Box(V(0.17, 0, 0), V(0.36, 0.018, 0.018), 0);
            lp.Pop();
            lp.Col(DARKGREEN); lp.Frustum(V(0.35, 0.33, 0), 0.095, 0.035, 0.11, 10);
            lp.Col(WARM); lp.Sphere(V(0.35, 0.345, 0), 0.032, 0.032, 0.032, 8, 4);
        }, new Vector3(-3.45f, 0.9f, 0.08f), 40f);
        var bulb = lamp.transform.TransformPoint(new Vector3(0.35f, 0.33f, 0f));
        var spot = new GameObject("DeskLamp Light").transform;
        spot.SetParent(lamp.transform, true);
        spot.position = bulb;
        spot.rotation = Quaternion.LookRotation(new Vector3(-2.6f, 0.97f, -0.65f) - bulb);
        var sl = spot.gameObject.AddComponent<Light>();
        sl.type = LightType.Spot; sl.spotAngle = 85f; sl.innerSpotAngle = 40f; sl.range = 2.2f; sl.intensity = 3.2f;
        sl.color = new Color(1f, 0.74f, 0.45f); sl.shadows = LightShadows.Soft;

        // 랜턴 (작업대 앞쪽)
        var lan = PropMesh(g, "Lantern (랜턴)", lp =>
        {
            lp.Col(IRON); lp.Cyl(V(0, 0, 0), 0.05, 0.015, 8);
            lp.Col(WARM); lp.Box(V(0, 0.07, 0), V(0.07, 0.1, 0.07), 0);
            lp.Col(FLAME); lp.Cone(V(0, 0.04, 0), 0.012, 0.035, 5);
            lp.Col(IRON);
            foreach (var sx in new[] { -1, 1 }) foreach (var sz in new[] { -1, 1 }) lp.Box(V(sx * 0.037, 0.07, sz * 0.037), V(0.01, 0.11, 0.01), 0);
            lp.Box(V(0, 0.125, 0), V(0.085, 0.01, 0.085), 0);
            lp.Pyramid(V(0, 0.13, 0), 0.045, 0.045, 0.04);
            lp.Box(V(0, 0.19, 0), V(0.05, 0.008, 0.006), 0);
            lp.Box(V(-0.022, 0.18, 0), V(0.006, 0.025, 0.006), 0);
            lp.Box(V(0.022, 0.18, 0), V(0.006, 0.025, 0.006), 0);
        }, new Vector3(-1.72f, 0.9f, -1.86f), 20f);
        PointLight(lan.transform, "Lantern Light", lan.transform.position + Vector3.up * 0.08f, new Color(1f, 0.6f, 0.28f), 0.9f, 1.3f, true);

        // 확대경
        PropMesh(g, "Magnifier (확대경)", lp =>
        {
            lp.Push(V(0, 0.006, 0), V(90, 0, 0), Vector3.one);
            lp.Col(GOLD); lp.CylZ(V(0, 0, 0), 0.05, 0.006, 16);
            lp.Col(GLASS); lp.CylZ(V(0, 0, 0), 0.043, 0.009, 16);
            lp.Pop();
            lp.Col(GOLD); lp.Box(V(0.062, 0.006, 0), V(0.03, 0.01, 0.012), 0);
            lp.Col(WOODDARK); lp.Box(V(0.12, 0.007, 0), V(0.09, 0.014, 0.016), 0.003);
        }, new Vector3(-1.97f, 0.9f, -2.24f), 25f);

        // 부품 트레이
        PropMesh(g, "PartsTray (부품 트레이)", lp =>
        {
            lp.Col(WOOD); lp.Box(V(0, 0.005, 0), V(0.16, 0.01, 0.11), 0);
            lp.Col(WOODDARK);
            lp.Box(V(0, 0.018, 0.052), V(0.16, 0.026, 0.006), 0); lp.Box(V(0, 0.018, -0.052), V(0.16, 0.026, 0.006), 0);
            lp.Box(V(0.077, 0.018, 0), V(0.006, 0.026, 0.11), 0); lp.Box(V(-0.077, 0.018, 0), V(0.006, 0.026, 0.11), 0);
            lp.Box(V(-0.025, 0.016, 0), V(0.004, 0.02, 0.1), 0); lp.Box(V(0.025, 0.016, 0), V(0.004, 0.02, 0.1), 0);
            lp.Box(V(0.051, 0.016, 0), V(0.05, 0.02, 0.004), 0);
            var r = new System.Random(7);
            int[] cols = { GOLD, IRON, RED, CHROME, WOOD, STONE };
            for (int i = 0; i < 22; i++)
            {
                int cell = i % 3;
                float cx = -0.05f + cell * 0.05f;
                lp.Col(cols[(i + cell) % cols.Length]);
                lp.Box(V(cx + (float)(r.NextDouble() - 0.5) * 0.035, 0.014, (float)(r.NextDouble() - 0.5) * 0.085), V(0.008, 0.006, 0.008), 0);
            }
        }, new Vector3(-2.45f, 0.9f, -2.28f), 0f);

        // 연필꽂이
        PropMesh(g, "PencilCup (연필꽂이)", lp =>
        {
            lp.Col(WOODDARK); lp.Cyl(V(0, 0, 0), 0.036, 0.09, 10);
            lp.Col(BLACK); lp.Cyl(V(0, 0.088, 0), 0.03, 0.003, 10);
            var cols = new[] { YELLOW, RED, GREEN, WOOD, BLUE };
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.25f;
                lp.Push(V(Mathf.Cos(a) * 0.014f, 0.02, Mathf.Sin(a) * 0.014f), V(Mathf.Sin(a) * 10f, 0, Mathf.Cos(a) * 10f), Vector3.one);
                lp.Col(cols[i]); lp.Cyl(V(0, 0, 0), 0.0045, 0.13 + i * 0.008, 6);
                lp.Col(BEIGE); lp.Cone(V(0, 0.13 + i * 0.008, 0), 0.0045, 0.014, 6);
                lp.Pop();
            }
        }, new Vector3(-3.5f, 0.9f, -2.28f), 0f);
    }

    static void WorldLights(Transform root)
    {
        var g = new GameObject("WorldLights (세계 ②③ 등불)").transform;
        g.SetParent(root, false);
        var w2 = GameObject.Find("World2_Steam (실제 크기)");
        if (w2)
            foreach (var r in w2.GetComponentsInChildren<Renderer>())
                if (r.name == "GasLamp") PointLight(g, "GasLampLight", r.bounds.center, TorchCol, 2.2f, 8f, true);
        var w3 = GameObject.Find("World3_Future (실제 크기)");
        if (w3)
            foreach (var r in w3.GetComponentsInChildren<Renderer>())
                if (r.name == "EnergyRing") PointLight(g, "EnergyLight", r.bounds.center, new Color(0.3f, 0.9f, 1f), 4f, 18f, false);
    }

    static void TimeOfDayTheme(Material lm)
    {
        var flow = Object.FindFirstObjectByType<ShopFlow>(FindObjectsInactive.Include);
        if (!flow) return;
        var old = flow.GetComponent<TimeOfDay>();
        var sun = old ? old.sun : null;
        if (old) Object.DestroyImmediate(old);
        var tod = flow.gameObject.AddComponent<TimeOfDay>(); // 새 기본값(따뜻한 프리셋)
        tod.sun = sun;
        tod.glowMaterials = new[] { lm };
        flow.timeOfDay = tod;
        // 마감 때 끌 조명에 작업대 스탠드 추가 (랜턴은 켜 둠)
        var lamp = GameObject.Find(ThemeRoot + "/Workbench Props (작업대 소품)/DeskLamp (스탠드)/DeskLamp Light");
        var list = (flow.shopLights ?? new Light[0]).Where(l => l).ToList();
        if (lamp && !list.Contains(lamp.GetComponent<Light>())) list.Add(lamp.GetComponent<Light>());
        flow.shopLights = list.ToArray();
        EditorUtility.SetDirty(flow);
    }
}
