using System.Collections.Generic;
using Miniature;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// 기획안 v3 소품·인물 저폴리 모델 (팔레트 머티리얼). ShopFlowSetup 이 이름으로 불러 씀.
///  가게: SignBoard LockPlate LockBolt Cloth Bag HammerTool Tweezers PortalRing Merlon
///  미니어처(태신 영역에 배치): Plank RopeCoil Arrow Cat FountainBasin FountainWater Pedestal StatueBody StatueArm StatueShield StatueCrest
///                            ClockTower ClockHandH ClockHandM Gear GearSlot
///  인물: Customer Chief VillagerA VillagerB Kid
/// </summary>
public static partial class MiniatureModelsBuilder
{
    const string StoryMeshDir = "Assets/_Miniature/Meshes/Story";
    const string NpcDir = "Assets/_Miniature/Prefabs/NPC";
    // 수리점(용성)에서 쓰는 소품. 나머지(판자·조각상·시계탑·톱니·고양이 등)는 미니어처 미션용 → 태신 폴더
    static readonly HashSet<string> shopKinds = new HashSet<string> { "SignBoard", "LockPlate", "LockBolt", "Cloth", "Bag", "HammerTool", "Tweezers", "PortalRing", "Merlon" };
    static string StoryDir(string kind) => shopKinds.Contains(kind) ? StoryMeshDir : TaesinArea.MissionModelDir;
    static bool ShopNpc(string kind) => kind == "Customer";
    static readonly Dictionary<string, Mesh> storyMeshes = new Dictionary<string, Mesh>();

    public static void BeginStoryBuild()
    {
        storyMeshes.Clear();
        EnsureFolder(StoryMeshDir);
        EnsureFolder(NpcDir);
        EnsureFolder(TaesinArea.MissionModelDir);
        EnsureFolder(TaesinArea.NpcMeshDir);
        lpMat = null;
        EnsureMaterial();
    }

    static Mesh StoryMesh(string kind)
    {
        if (storyMeshes.TryGetValue(kind, out var m) && m) return m;
        var lp = new LP();
        mrnd = new System.Random(kind.GetHashCode());
        switch (kind)
        {
            case "SignBoard": SB_Sign(lp); break;
            case "LockPlate": lp.Col(IRON); lp.Box(V(0, 0, 0), V(0.24, 0.16, 0.02), 0.004); lp.Col(DARKGREY); lp.Box(V(-0.08, 0, -0.012), V(0.04, 0.06, 0.01), 0); break;
            case "LockBolt": lp.Col(GOLD); lp.Box(V(0, 0, 0), V(0.16, 0.035, 0.03), 0.004); lp.Box(V(0.03, 0.03, -0.01), V(0.025, 0.05, 0.02), 0.003); break;
            case "Cloth": lp.Col(CANVAS); lp.Box(V(0, 0.22, 0), V(1.56, 0.44, 1.26), 0.1); lp.Col(BEIGE); lp.Box(V(0, 0.02, 0), V(1.64, 0.04, 1.34), 0.01); break;
            case "Bag": SB_Bag(lp); break;
            case "HammerTool":
                lp.Col(WOOD); lp.Box(V(0, 0, 0.02), V(0.028, 0.028, 0.3), 0.005);
                lp.Col(LEATHER); lp.Box(V(0, 0, -0.09), V(0.034, 0.034, 0.11), 0.006);
                lp.Col(IRON); lp.Box(V(0, 0, 0.17), V(0.13, 0.05, 0.05), 0.006); lp.Box(V(0.07, 0, 0.17), V(0.02, 0.058, 0.058), 0.004);
                lp.Box(V(-0.075, 0.008, 0.17), V(0.04, 0.025, 0.035), 0.003);
                break;
            case "Tweezers":
                lp.Col(CHROME); lp.Box(V(-0.006, 0, 0), V(0.004, 0.006, 0.13), 0); lp.Box(V(0.006, 0, 0), V(0.004, 0.006, 0.13), 0);
                lp.Box(V(0, 0, -0.06), V(0.016, 0.007, 0.014), 0);
                break;
            case "PortalRing":
                for (int i = 0; i < 24; i++)
                {
                    float a = i * 15f;
                    lp.Push(V(Mathf.Cos(a * Mathf.Deg2Rad) * 0.36f, Mathf.Sin(a * Mathf.Deg2Rad) * 0.36f, 0), V(0, 0, a + 90f), Vector3.one);
                    lp.Col(i % 2 == 0 ? GOLD : WARM); lp.Box(V(0, 0, 0), V(0.1, 0.05, 0.07), 0.01);
                    lp.Pop();
                }
                break;
            case "Merlon": lp.Col(STONE); lp.Box(V(0, 0, 0), V(2.5, 2.0, 1.2), 0.08); lp.Col(DARKSTONE); lp.Box(V(0, 1.05, 0), V(2.6, 0.15, 1.3), 0.03); break;
            case "Plank":
                lp.Col(WOOD); lp.Box(V(0, 0, 0), V(0.9, 0.1, 3.2), 0.012);
                lp.Col(WOODDARK); foreach (var z in new[] { -1.35, 1.35 }) lp.Box(V(0, 0.052, z), V(0.92, 0.012, 0.1), 0);
                lp.Col(IRON); foreach (var z in new[] { -1.35, 1.35 }) foreach (var x in new[] { -0.3, 0.3 }) lp.Box(V(x, 0.062, z), V(0.04, 0.012, 0.04), 0);
                break;
            case "RopeCoil":
                lp.Col(BEIGE); lp.Cyl(V(0, 0, 0), 0.16, 0.07, 10);
                lp.Col(BROWN); lp.Cyl(V(0, 0.003, 0), 0.08, 0.072, 8);
                lp.Col(BEIGE); lp.Box(V(0.18, 0.03, 0.04), V(0.12, 0.04, 0.04), 0.01);
                break;
            case "Arrow":
                lp.Col(WARM);
                lp.Box(V(0, 0.01, -0.08), V(0.12, 0.02, 0.34), 0);
                lp.Push(V(0, 0, 0.14), V(0, 45, 0), Vector3.one); lp.Box(V(0, 0.01, 0), V(0.22, 0.02, 0.22), 0); lp.Pop();
                break;
            case "Cat": SB_Cat(lp); break;
            case "FountainBasin":
                lp.Col(STONEDARK); lp.Cyl(V(0, 0, 0), 1.6, 0.08, 14);
                for (int i = 0; i < 14; i++)
                {
                    float a = i * 360f / 14f;
                    lp.Push(V(Mathf.Sin(a * Mathf.Deg2Rad) * 1.55f, 0, Mathf.Cos(a * Mathf.Deg2Rad) * 1.55f), V(0, a, 0), Vector3.one);
                    lp.Col(STONE); lp.Box(V(0, 0.25, 0), V(0.74, 0.5, 0.24), 0.02);
                    lp.Col(DARKSTONE); lp.Box(V(0, 0.52, 0), V(0.78, 0.06, 0.3), 0.01);
                    lp.Pop();
                }
                break;
            case "FountainWater": lp.Col(GLASS); lp.Cyl(V(0, 0, 0), 1.45, 0.04, 16); break;
            case "Pedestal": lp.Col(STONEDARK); lp.Box(V(0, 0.12, 0), V(0.9, 0.24, 0.9), 0.03); lp.Col(STONE); lp.Box(V(0, 0.32, 0), V(0.7, 0.16, 0.7), 0.02); break;
            case "StatueBody": SB_Statue(lp); break;
            case "StatueArm":
                lp.Col(STONE); lp.Box(V(0, -0.15, 0), V(0.12, 0.3, 0.12), 0.02); lp.Box(V(0, -0.38, 0.05), V(0.11, 0.2, 0.11), 0.02);
                lp.Col(STONEDARK); lp.Box(V(0, -0.5, 0.09), V(0.1, 0.09, 0.1), 0.02);
                lp.Col(STONEDARK); lp.Box(V(0, -0.5, 0.17), V(0.2, 0.035, 0.035), 0); lp.Col(STONE); lp.Box(V(0, -0.5, 0.58), V(0.05, 0.025, 0.78), 0.004);
                break;
            case "StatueShield":
                lp.Col(STONEDARK); lp.Box(V(0, 0, 0.03), V(0.46, 0.6, 0.05), 0.02); lp.Box(V(0, -0.34, 0.03), V(0.22, 0.12, 0.05), 0.02);
                lp.Col(STONE); lp.Box(V(0, 0.04, 0.06), V(0.08, 0.36, 0.02), 0); lp.Box(V(0, 0.1, 0.06), V(0.28, 0.08, 0.02), 0);
                break;
            case "StatueCrest": lp.Col(STONE); lp.Box(V(0, 0.02, 0), V(0.12, 0.04, 0.12), 0.01); lp.Box(V(0, 0.14, -0.03), V(0.06, 0.22, 0.3), 0.02); break;
            case "ClockTower": SB_Tower(lp); break;
            case "ClockHandH": lp.Col(BLACK); lp.Box(V(0, 0.22, 0), V(0.09, 0.46, 0.03), 0); lp.Col(GOLD); lp.CylZ(V(0, 0, 0), 0.07, 0.05, 8); break;
            case "ClockHandM": lp.Col(BLACK); lp.Box(V(0, 0.34, 0), V(0.06, 0.72, 0.03), 0); break;
            case "Gear":
                lp.Col(IRON); lp.CylZ(V(0, 0, 0), 0.2, 0.06, 12);
                for (int i = 0; i < 10; i++)
                {
                    float a = i * 36f;
                    lp.Push(V(Mathf.Cos(a * Mathf.Deg2Rad) * 0.225f, Mathf.Sin(a * Mathf.Deg2Rad) * 0.225f, 0), V(0, 0, a), Vector3.one);
                    lp.Box(V(0, 0, 0), V(0.07, 0.065, 0.06), 0); lp.Pop();
                }
                lp.Col(GOLD); lp.CylZ(V(0, 0, 0), 0.06, 0.08, 8);
                break;
            case "GearSlot": lp.Col(DARKSTONE); lp.Box(V(0, 0, 0), V(0.72, 0.72, 0.06), 0.02); lp.Col(BLACK); lp.CylZ(V(0, 0, 0.02), 0.26, 0.03, 12); lp.Col(GOLD); lp.CylZ(V(0, 0, 0.06), 0.04, 0.12, 8); break;
            default: Debug.LogWarning("[Story] 모르는 소품: " + kind); lp.Col(RED); lp.Box(V(0, 0, 0), V(0.2, 0.2, 0.2), 0); break;
        }
        m = lp.Save($"{StoryDir(kind)}/ST_{kind}.asset", "ST_" + kind);
        storyMeshes[kind] = m;
        return m;
    }

    /// 소품 오브젝트 만들기 (메쉬 + 팔레트 머티리얼)
    public static GameObject StoryProp(string kind, Transform parent, Vector3 localPos, Vector3 localEuler, float scale = 1f, string name = null)
    {
        var go = new GameObject(name ?? kind);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(localEuler);
        go.transform.localScale = Vector3.one * scale;
        go.AddComponent<MeshFilter>().sharedMesh = StoryMesh(kind);
        go.AddComponent<MeshRenderer>().sharedMaterial = lpMat;
        return go;
    }

    // ------------------------------------------------------------------
    static void SB_Sign(LP lp)
    {
        lp.Col(WOOD); lp.Box(V(0, 0, 0), V(0.42, 0.19, 0.02), 0.006);
        lp.Col(WOODDARK);
        lp.Box(V(0, 0.1, 0), V(0.44, 0.02, 0.026), 0); lp.Box(V(0, -0.1, 0), V(0.44, 0.02, 0.026), 0);
        lp.Box(V(-0.215, 0, 0), V(0.02, 0.2, 0.026), 0); lp.Box(V(0.215, 0, 0), V(0.02, 0.2, 0.026), 0);
        lp.Col(BEIGE);
        lp.Push(V(-0.1, 0.17, 0), V(0, 0, -35), Vector3.one); lp.Box(V(0, 0, 0), V(0.006, 0.17, 0.006), 0); lp.Pop();
        lp.Push(V(0.1, 0.17, 0), V(0, 0, 35), Vector3.one); lp.Box(V(0, 0, 0), V(0.006, 0.17, 0.006), 0); lp.Pop();
        lp.Col(IRON); lp.Box(V(0, 0.25, 0), V(0.02, 0.02, 0.03), 0);
    }

    static void SB_Bag(LP lp)
    {
        lp.Col(LEATHER); lp.Box(V(0, 0.03, 0), V(0.5, 0.06, 0.24), 0.02);
        lp.Col(LEATHERDARK);
        lp.Box(V(0, 0.08, -0.11), V(0.5, 0.1, 0.03), 0.01); lp.Box(V(0, 0.07, 0.11), V(0.5, 0.07, 0.03), 0.01);
        lp.Box(V(-0.24, 0.07, 0), V(0.03, 0.08, 0.24), 0.01); lp.Box(V(0.24, 0.07, 0), V(0.03, 0.08, 0.24), 0.01);
        lp.Box(V(0, 0.1, 0), V(0.02, 0.08, 0.22), 0);
        lp.Col(GOLD); lp.Box(V(0, 0.085, 0.13), V(0.05, 0.035, 0.01), 0);
        lp.Col(LEATHER); lp.Box(V(0, 0.16, -0.14), V(0.46, 0.14, 0.02), 0.01);
    }

    static void SB_Cat(LP lp)
    {
        lp.Col(ORANGE); lp.Box(V(0, 0.13, 0), V(0.16, 0.14, 0.32), 0.03);
        foreach (var x in new[] { -0.05, 0.05 }) foreach (var z in new[] { -0.11, 0.11 }) lp.Box(V(x, 0.04, z), V(0.045, 0.08, 0.045), 0.01);
        lp.Box(V(0, 0.24, 0.18), V(0.15, 0.13, 0.13), 0.03);
        lp.Push(V(0, 0.2, -0.17), V(-50, 0, 0), Vector3.one); lp.Box(V(0, 0.08, 0), V(0.03, 0.18, 0.03), 0.01); lp.Pop();
        lp.Col(BLACK); foreach (var x in new[] { -0.035, 0.035 }) lp.Box(V(x, 0.25, 0.247), V(0.02, 0.025, 0.008), 0);
        lp.Col(PINK); lp.Box(V(0, 0.22, 0.248), V(0.02, 0.014, 0.008), 0);
        lp.Col(IRON); lp.Box(V(0, 0.32, 0.18), V(0.17, 0.06, 0.15), 0.015);
        foreach (var x in new[] { -0.06, 0.06 }) lp.Pyramid(V(x, 0.33, 0.15), 0.018, 0.018, 0.06);
        lp.Col(RED); lp.Box(V(0, 0.39, 0.17), V(0.025, 0.07, 0.15), 0.008);
    }

    static void SB_Statue(LP lp)
    {
        lp.Col(STONE);
        foreach (var x in new[] { -0.09, 0.09 }) lp.Box(V(x, 0.35, 0), V(0.14, 0.7, 0.16), 0.02);
        lp.Col(STONEDARK); foreach (var x in new[] { -0.09, 0.09 }) lp.Box(V(x, 0.05, 0.02), V(0.15, 0.1, 0.2), 0.02);
        lp.Col(STONE); lp.Box(V(0, 0.95, 0), V(0.42, 0.5, 0.24), 0.04);
        lp.Col(STONEDARK); lp.Box(V(0, 0.84, 0.125), V(0.3, 0.44, 0.02), 0.005); lp.Box(V(0, 0.72, 0), V(0.44, 0.06, 0.26), 0.01);
        // 왼팔 (방패 드는 팔, 앞으로 굽힘) — 방패 자리
        lp.Col(STONE); lp.Box(V(-0.27, 1.03, 0), V(0.12, 0.3, 0.12), 0.02); lp.Box(V(-0.29, 0.86, 0.1), V(0.11, 0.11, 0.26), 0.02);
        // 오른쪽 어깨 (팔이 떨어져 나감)
        lp.Col(STONEDARK); lp.Box(V(0.25, 1.15, 0), V(0.12, 0.09, 0.13), 0.02);
        // 머리·투구
        lp.Col(STONE); lp.Cyl(V(0, 1.2, 0), 0.06, 0.06, 6); lp.Box(V(0, 1.37, 0), V(0.24, 0.27, 0.25), 0.04);
        lp.Col(STONEDARK); lp.Box(V(0, 1.38, 0.126), V(0.17, 0.035, 0.01), 0); lp.Box(V(0, 1.5, 0), V(0.26, 0.03, 0.27), 0.01);
    }

    static void SB_Tower(LP lp)
    {
        lp.Col(STONE); lp.Box(V(0, 4.5, 0), V(3.4, 9, 3.4), 0.1);
        lp.Col(DARKSTONE); lp.Box(V(0, 0.15, 0), V(3.6, 0.3, 3.6), 0.03); lp.Box(V(0, 3.0, 0), V(3.5, 0.25, 3.5), 0.02); lp.Box(V(0, 8.0, 0), V(3.55, 0.3, 3.55), 0.02);
        foreach (var x in new[] { -1.65, 1.65 }) foreach (var z in new[] { -1.65, 1.65 }) lp.Box(V(x, 4.5, z), V(0.3, 9, 0.3), 0.02);
        lp.Col(ROOFTILE); lp.Pyramid(V(0, 9.0, 0), 2.1, 2.1, 3.2);
        lp.Col(GOLD); lp.Cone(V(0, 12.1, 0), 0.12, 0.7, 6);
        // 시계판 (북쪽 +Z)
        lp.Col(GOLD); lp.CylZ(V(0, 6.4, 1.7), 1.12, 0.05, 20);
        lp.Col(CREAM); lp.CylZ(V(0, 6.4, 1.73), 1.0, 0.05, 20);
        lp.Col(BLACK);
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f * Mathf.Deg2Rad;
            lp.Box(V(Mathf.Sin(a) * 0.85f, 6.4 + Mathf.Cos(a) * 0.85f, 1.76), V(0.06, i % 3 == 0 ? 0.18 : 0.1, 0.02), 0);
        }
        // 기계실 입구
        lp.Col(BLACK); lp.Box(V(0, 1.15, 1.71), V(1.6, 2.2, 0.04), 0);
        lp.Col(DARKSTONE); lp.Box(V(0, 2.35, 1.76), V(1.9, 0.22, 0.14), 0.02);
        lp.Box(V(-0.88, 1.15, 1.76), V(0.16, 2.3, 0.14), 0.02); lp.Box(V(0.88, 1.15, 1.76), V(0.16, 2.3, 0.14), 0.02);
        lp.Col(GOLD); lp.CylZ(V(-0.45, 1.75, 1.66), 0.28, 0.05, 10); lp.CylZ(V(0.42, 0.65, 1.66), 0.22, 0.05, 10);
        lp.Col(IRON); lp.CylZ(V(0.45, 1.8, 1.66), 0.18, 0.05, 10);
        // 창
        lp.Col(BLACK); foreach (var y in new[] { 4.2, 5.0 }) lp.Box(V(0, y, -1.71), V(0.3, 0.6, 0.04), 0);
    }

    // ==================================================================
    // 인물 (부위별, SimpleNPC)
    // ==================================================================
    public static GameObject NpcPrefab(string kind)
    {
        string path = $"{(ShopNpc(kind) ? NpcDir : TaesinArea.NpcDir)}/P_NPC_{kind}.prefab";
        var root = new GameObject("P_NPC_" + kind);
        Transform Part(string n, Transform parent, Vector3 pivot, System.Action<LP> build)
        {
            var lp = new LP();
            build(lp);
            var mesh = lp.Save($"{(ShopNpc(kind) ? StoryMeshDir : TaesinArea.NpcMeshDir)}/NPC_{kind}_{n}.asset", $"NPC_{kind}_{n}");
            var go = new GameObject(n);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pivot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = lpMat;
            return go.transform;
        }
        int top, bottom, hair, hat = -1, skin = SKIN;
        bool dress = false, beard = false, staff = false;
        string disp;
        switch (kind)
        {
            case "Customer": top = BEIGE; bottom = MAROON; hair = BROWN; hat = STRAW; dress = true; disp = "손님"; break;
            case "Chief": top = DARKGREEN; bottom = DARKGREEN; hair = STONE; hat = MAROON; dress = true; beard = true; staff = true; disp = "촌장"; break;
            case "VillagerB": top = CREAM; bottom = CLOTHBLUE; hair = BROWN; hat = RED; dress = true; disp = "주민"; break;
            case "Kid": top = RED; bottom = BROWN; hair = WOODDARK; disp = "아이"; break;
            default: top = BROWN; bottom = NAVY; hair = WOODDARK; hat = LEATHER; disp = "주민"; break;
        }
        var body = Part("Body", root.transform, Vector3.zero, lp =>
        {
            lp.Col(top); lp.Box(V(0, 1.16, 0), V(0.4, 0.46, 0.24), 0.04);
            lp.Box(V(0, 1.36, 0), V(0.46, 0.09, 0.23), 0.03);
            if (dress) { lp.Col(bottom); lp.Frustum(V(0, 0.12, 0), 0.34, 0.22, 0.86, 10); }
            else { lp.Col(bottom); lp.Box(V(0, 0.9, 0), V(0.36, 0.18, 0.22), 0.03); }
            lp.Col(kind == "Chief" ? GOLD : LEATHERDARK); lp.Box(V(0, 0.95, 0), V(0.4, 0.06, 0.25), 0.01);
            if (kind == "VillagerB") { lp.Col(CREAM); lp.Box(V(0, 0.7, 0.2), V(0.34, 0.5, 0.02), 0.005); }
            if (kind == "Customer") { lp.Col(PLASTER); lp.Box(V(0, 1.3, 0.03), V(0.48, 0.12, 0.28), 0.04); }
            lp.Col(skin); lp.Cyl(V(0, 1.39, 0), 0.055, 0.07, 8);
        });
        var head = Part("Head", body, V(0, 1.45, 0), lp =>
        {
            lp.Col(skin); lp.Box(V(0, 0.13, 0), V(0.22, 0.25, 0.23), 0.035);
            lp.Box(V(0, 0.11, 0.125), V(0.04, 0.05, 0.04), 0.01);
            lp.Col(BLACK); foreach (var x in new[] { -0.052, 0.052 }) lp.Box(V(x, 0.16, 0.117), V(0.028, 0.028, 0.008), 0);
            lp.Col(hair); lp.Box(V(0, 0.2, -0.04), V(0.24, 0.14, 0.2), 0.03);
            if (kind == "Customer" || kind == "VillagerB") lp.Sphere(V(0, 0.2, -0.15), 0.07, 0.07, 0.07, 6, 3);
            if (beard) { lp.Col(WHITE); lp.Box(V(0, 0.0, 0.09), V(0.2, 0.18, 0.08), 0.03); lp.Box(V(0, 0.07, 0.125), V(0.12, 0.03, 0.03), 0.01); lp.Col(GOLD); foreach (var x in new[] { -0.052, 0.052 }) lp.CylZ(V(x, 0.16, 0.124), 0.028, 0.008, 8); }
            if (hat == STRAW) { lp.Col(STRAW); lp.Cyl(V(0, 0.25, 0), 0.24, 0.025, 12); lp.Cyl(V(0, 0.27, 0), 0.12, 0.1, 10); lp.Col(RED); lp.Cyl(V(0, 0.275, 0), 0.125, 0.03, 10); }
            else if (hat >= 0 && kind == "VillagerB") { lp.Col(hat); lp.Box(V(0, 0.24, -0.01), V(0.25, 0.1, 0.25), 0.04); }
            else if (hat >= 0) { lp.Col(hat); lp.Cyl(V(0, 0.25, 0), 0.13, 0.08, 10); }
        });
        Transform Arm(string n, float x, bool withStaff) => Part(n, body, V(x, 1.36, 0), lp =>
        {
            lp.Col(top); lp.Box(V(0, -0.2, 0), V(0.11, 0.42, 0.12), 0.02);
            lp.Col(skin); lp.Box(V(0, -0.47, 0.01), V(0.09, 0.12, 0.1), 0.02);
            if (withStaff) { lp.Col(WOOD); lp.Box(V(0, -0.45, 0.06), V(0.04, 1.5, 0.04), 0.008); lp.Col(GOLD); lp.Sphere(V(0, 0.32, 0.06), 0.05, 0.05, 0.05, 6, 3); }
        });
        var armL = Arm("Arm_L", -0.25f, false);
        var armR = Arm("Arm_R", 0.25f, staff);
        Transform Leg(string n, float x) => Part(n, root.transform, V(x, 0.86, 0), lp =>
        {
            lp.Col(dress ? bottom : bottom); lp.Box(V(0, -0.36, 0), V(0.14, 0.66, 0.16), 0.02);
            lp.Col(LEATHERDARK); lp.Box(V(0, -0.79, 0.03), V(0.15, 0.13, 0.24), 0.02);
        });
        var legL = Leg("Leg_L", -0.1f);
        var legR = Leg("Leg_R", 0.1f);
        var npc = root.AddComponent<SimpleNPC>();
        npc.displayName = disp;
        npc.body = body; npc.head = head; npc.armL = armL; npc.armR = armR; npc.legL = legL; npc.legR = legR;
        if (kind == "Kid") { root.transform.localScale = Vector3.one * 0.65f; npc.bubbleHeight = 2.4f; npc.walkSpeed = 1.6f; }
        root.layer = 2; // Ignore Raycast: 3인칭 카메라·바닥 검사가 NPC 몸에 막히지 않게
        var cap = root.AddComponent<CapsuleCollider>();
        cap.center = V(0, 0.9, 0); cap.height = 1.8f; cap.radius = 0.25f;
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }
}
