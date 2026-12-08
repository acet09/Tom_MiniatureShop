using System.Collections.Generic;
using Miniature;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object = UnityEngine.Object;

/// <summary>
/// Tools > Miniature > Build Tool Roll (공구 가방)
/// 작업대 공구세트(ToolSet)를 펼쳐진 가죽 롤업 공구 가방으로 다시 만든다 (로우폴리).
///  - 주머니 9칸에 정밀 공구: 드라이버(+, -), 니퍼, 롱노우즈, 양구 스패너, 커터칼, 붓, 줄, 핀셋 / 가방 옆에 망치·핀셋
///  - ToolBoxPickup 연결 유지: tableScrewdriver = 가방 속 드라이버, highlight = 가죽 바탕
///  - 손에 쥐는 드라이버(ControllerHand)도 같은 디자인 메쉬로 교체
/// </summary>
public static partial class MiniatureModelsBuilder
{
    const string ToolDir = "Assets/_Miniature/Meshes/Tools";

    [MenuItem("Tools/Miniature/Build Tool Roll (공구 가방)")]
    public static void ToolRollMenu()
    {
        if (BuildToolRoll()) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    public static bool BuildToolRoll()
    {
        var toolSet = GameObject.Find("ToolSet (공구세트)");
        if (!toolSet) { Debug.LogError("[ToolRoll] ToolSet (공구세트) 가 없습니다"); return false; }
        EnsureFolder(ToolDir);
        EnsureMaterial();
        var rr = new System.Random(77);

        // 이전 것 정리 (글자는 유지)
        for (int i = toolSet.transform.childCount - 1; i >= 0; i--)
        {
            var c = toolSet.transform.GetChild(i);
            if (c.name.StartsWith("Label_")) continue;
            Undo.DestroyObjectImmediate(c.gameObject);
        }

        const float W = 0.52f, D = 0.3f;
        const float TS = 1.3f; // 공구 크기 배율
        var roll = new GameObject("ToolRoll (공구 가방)").transform;
        Undo.RegisterCreatedObjectUndo(roll.gameObject, "tool roll");
        roll.SetParent(toolSet.transform, false);
        roll.localPosition = Vector3.zero;
        roll.localRotation = Quaternion.Euler(0f, -90f, 0f); // 주머니 쪽이 플레이어(+X) 를 봄

        // ---- 가죽 바탕 + 주머니 + 덮개 + 끈 (강조용 렌더러 하나) ----
        var lp = new LP();
        TR_Leather(lp, W, D);
        var leather = MeshObj(roll, "Roll_Leather", lp.Save($"{ToolDir}/TR_Leather.asset", "TR_Leather"));

        // ---- 주머니에 꽂힌 공구 (하나로 합침) + 꺼내 놓은 공구 ----
        const int pockets = 9;
        float pw = (W - 0.06f) / pockets;
        float pocketTop = -D * 0.5f + 0.1f; // 주머니 윗단 (z)
        var tools = new LP();
        // 0번 칸 = 집을 드라이버 (따로)
        System.Action<LP>[] inPocket =
        {
            null,
            t => TR_Screwdriver(t, BLUE, false, 0.009f),
            t => TR_Nipper(t),
            t => TR_LongNose(t),
            t => TR_Spanner(t),
            t => TR_Cutter(t),
            t => TR_Brush(t),
            t => TR_File(t),
            t => TR_Screwdriver(t, GREEN, true, 0.008f),
        };
        Vector3 Slot(int i) => new Vector3(-W * 0.5f + 0.03f + pw * (i + 0.5f), 0.004f, pocketTop + 0.03f + (float)rr.NextDouble() * 0.02f);
        for (int i = 1; i < pockets; i++)
        {
            tools.Push(Slot(i), new Vector3(0f, (float)(rr.NextDouble() * 8 - 4), 0f), Vector3.one * TS);
            inPocket[i](tools);
            tools.Pop();
        }
        // 가방 옆에 꺼내 놓은 망치·핀셋
        tools.Push(new Vector3(W * 0.5f + 0.1f, 0f, 0.03f), new Vector3(0f, 18f, 0f), Vector3.one * TS);
        TR_Hammer(tools);
        tools.Pop();
        tools.Push(new Vector3(W * 0.5f + 0.05f, 0f, -0.1f), new Vector3(0f, -35f, 0f), Vector3.one * TS);
        TR_Tweezers(tools);
        tools.Pop();
        MeshObj(roll, "Roll_Tools", tools.Save($"{ToolDir}/TR_Tools.asset", "TR_Tools"));

        // 집을 드라이버 (0번 칸, 빨강 +)
        var sdl = new LP();
        sdl.Push(Vector3.zero, Vector3.zero, Vector3.one * TS);
        TR_Screwdriver(sdl, RED, true, 0.009f);
        sdl.Pop();
        var sd = MeshObj(roll, "Screwdriver (정밀 드라이버)", sdl.Save($"{ToolDir}/TR_Screwdriver.asset", "TR_Screwdriver"));
        sd.transform.localPosition = Slot(0);
        sd.transform.localRotation = Quaternion.Euler(0f, 3f, 0f);

        // 손에 쥐는 드라이버 (세로: 손잡이 아래, 끝이 위)
        var hand = new LP();
        hand.Push(new Vector3(0f, 0.045f, -0.0117f), new Vector3(90f, 0f, 0f), Vector3.one * TS);
        TR_Screwdriver(hand, RED, true, 0.009f);
        hand.Pop();
        var handMesh = hand.Save($"{ToolDir}/TR_Screwdriver_Hand.asset", "TR_Screwdriver_Hand");

        // ---- 클릭 범위: 드라이버만 (조금 넉넉하게) ----
        var mb = sd.GetComponent<MeshFilter>().sharedMesh.bounds;
        var col = sd.AddComponent<BoxCollider>();
        col.center = mb.center + new Vector3(0f, 0.01f, 0f);
        col.size = mb.size + new Vector3(0.035f, 0.04f, 0.02f);
        var inter = toolSet.GetComponent<XRSimpleInteractable>();
        if (inter)
        {
            Undo.RecordObject(inter, "colliders");
            inter.colliders.Clear();
            inter.colliders.Add(col);
            EditorUtility.SetDirty(inter);
        }
        var pick = toolSet.GetComponent<ToolBoxPickup>();
        if (pick)
        {
            Undo.RecordObject(pick, "pickup");
            pick.tableScrewdriver = sd;
            pick.highlight = leather.GetComponent<Renderer>();
            pick.toolHighlight = sd.GetComponent<Renderer>();
            EditorUtility.SetDirty(pick);
        }
        foreach (var h in Object.FindObjectsByType<ControllerHand>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.RecordObject(h, "hand tool");
            h.screwdriverMesh = handMesh;
            h.screwdriverMaterial = lpMat;
            EditorUtility.SetDirty(h);
        }
        var label = toolSet.transform.Find("Label_공구세트");
        if (label) label.position = new Vector3(label.position.x, 1.12f, label.position.z);
        AssetDatabase.SaveAssets();
        Debug.Log("[ToolRoll] 공구 가방 완료");
        return true;
    }

    static GameObject MeshObj(Transform parent, string name, Mesh mesh)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = lpMat;
        return go;
    }

    // ------------------------------------------------------------------
    // 가방 (가로 X = W, 깊이 Z = D, 바닥 y = 0). 주머니 = -Z 쪽, 덮개 = +Z 쪽
    // ------------------------------------------------------------------
    static void TR_Leather(LP lp, float W, float D)
    {
        lp.Col(LEATHER);
        lp.Box(V(0, 0.0025, 0), V(W, 0.005, D), 0.002);
        // 가장자리 박음질
        lp.Col(BEIGE);
        float s = 0.012f;
        lp.Box(V(0, 0.0052, -D * 0.5 + s), V(W - 2 * s, 0.0008, 0.0016), 0);
        lp.Box(V(0, 0.0052, D * 0.5 - s), V(W - 2 * s, 0.0008, 0.0016), 0);
        lp.Box(V(-W * 0.5 + s, 0.0052, 0), V(0.0016, 0.0008, D - 2 * s), 0);
        lp.Box(V(W * 0.5 - s, 0.0052, 0), V(0.0016, 0.0008, D - 2 * s), 0);
        // 주머니 (칸마다 살짝 부푼 가죽)
        const int n = 9;
        float pw = (W - 0.06f) / n;
        float z0 = -D * 0.5f + 0.015f, z1 = -D * 0.5f + 0.1f;
        for (int i = 0; i < n; i++)
        {
            float x = -W * 0.5f + 0.03f + pw * (i + 0.5f);
            lp.Col(LEATHERDARK);
            lp.Loft(new[]
            {
                RXZ(0.005, pw - 0.002, z1 - z0, 0.002, x, (z0 + z1) * 0.5, 8),
                RXZ(0.022, pw - 0.003, z1 - z0 - 0.004, 0.004, x, (z0 + z1) * 0.5 - 0.002, 8),
                RXZ(0.026, pw - 0.01, z1 - z0 - 0.012, 0.004, x, (z0 + z1) * 0.5 - 0.004, 8),
            });
            lp.Col(BEIGE); // 칸 사이 박음질
            lp.Box(V(x - pw * 0.5, 0.013, (z0 + z1) * 0.5), V(0.0014, 0.017, z1 - z0 - 0.006), 0);
        }
        lp.Col(BEIGE);
        lp.Box(V(0, 0.0235, z1 - 0.006), V(W - 0.07, 0.001, 0.0016), 0);
        // 덮개: 위쪽 가장자리에서 살짝 들려 올라감
        lp.Push(V(0, 0.005, D * 0.5 - 0.005), V(-28, 0, 0), Vector3.one);
        lp.Col(LEATHER);
        lp.Box(V(0, 0.0025, 0.05), V(W - 0.01, 0.005, 0.1), 0.002);
        lp.Col(BEIGE);
        lp.Box(V(0, 0.0055, 0.09), V(W - 0.04, 0.0008, 0.0016), 0);
        lp.Pop();
        // 묶는 끈 2개 (왼쪽으로 늘어짐)
        foreach (var z in new[] { -0.07f, 0.06f })
        {
            lp.Col(LEATHERDARK);
            lp.Box(V(-W * 0.5 - 0.04, 0.0015, z), V(0.08, 0.003, 0.014), 0.001);
            lp.Push(V(-W * 0.5 - 0.1, 0.0015, z + 0.012), V(0, 25, 0), Vector3.one);
            lp.Box(V(0, 0, 0), V(0.07, 0.003, 0.014), 0.001);
            lp.Pop();
            lp.Col(CHROME);
            lp.Box(V(-W * 0.5 + 0.01, 0.006, z), V(0.012, 0.003, 0.018), 0.001);
        }
    }

    // ------------------------------------------------------------------
    // 정밀 공구 (눕힌 상태: 손잡이 = +Z, 끝 = -Z, 바닥 y = 0)
    // ------------------------------------------------------------------
    static void TR_Screwdriver(LP lp, int handle, bool phillips, float r)
    {
        float cy = r;
        lp.Col(handle);
        lp.Loft(new[]
        {
            ROctAt(V(0, cy, 0.0), r * 0.45), ROctAt(V(0, cy, 0.008), r * 0.8), ROctAt(V(0, cy, 0.02), r),
            ROctAt(V(0, cy, 0.062), r * 0.95), ROctAt(V(0, cy, 0.07), r * 0.75),
        });
        lp.Col(BLACK); // 미끄럼 방지 홈
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.PI * 0.5f + 0.4f;
            lp.Box(V(Mathf.Cos(a) * r * 0.93, cy + Mathf.Sin(a) * r * 0.93, 0.04), V(0.0016, 0.0016, 0.03), 0);
        }
        lp.Col(CHROME); // 돌아가는 뚜껑
        lp.Loft(new[] { ROctAt(V(0, cy, 0.07), r * 0.6), ROctAt(V(0, cy, 0.078), r * 0.6) });
        lp.CylZ(V(0, cy, -0.04), 0.0018, 0.08, 6);
        if (phillips)
        {
            lp.Push(V(0, cy, -0.08), V(-90, 0, 0), Vector3.one);
            lp.Cone(Vector3.zero, 0.0019, 0.008, 4);
            lp.Pop();
        }
        else lp.Box(V(0, cy, -0.084), V(0.004, 0.0012, 0.008), 0);
    }

    static void TR_Handles(LP lp, int grip, float spread, float len)
    {
        foreach (var s in new[] { -1f, 1f })
        {
            lp.Col(CHROME);
            lp.PolyY(new[] { P2(s * 0.002, 0.0), P2(s * 0.007, 0.0), P2(s * (spread * 0.4 + 0.006), len * 0.35), P2(s * (spread * 0.4), len * 0.35) }, 0.001, 0.005);
            lp.Col(grip);
            lp.PolyY(new[] { P2(s * spread * 0.38, len * 0.3), P2(s * (spread * 0.38 + 0.009), len * 0.3), P2(s * (spread + 0.009), len), P2(s * spread, len) }, 0.0, 0.007);
        }
    }

    static void TR_Nipper(LP lp)
    {
        TR_Handles(lp, ORANGE, 0.014f, 0.075f);
        lp.Col(CHROME);
        lp.PolyY(new[] { P2(-0.009, 0.0), P2(0.009, 0.0), P2(0.007, -0.022), P2(0.0, -0.03), P2(-0.007, -0.022) }, 0.0, 0.006);
        lp.Col(DARKGREY);
        lp.Box(V(0, 0.0061, -0.016), V(0.0012, 0.0004, 0.026), 0);
        lp.Cyl(V(0, 0.006, -0.004), 0.004, 0.0015, 8);
    }

    static void TR_LongNose(LP lp)
    {
        TR_Handles(lp, YELLOW, 0.013f, 0.075f);
        lp.Col(CHROME);
        lp.PolyY(new[] { P2(-0.007, 0.0), P2(0.007, 0.0), P2(0.003, -0.045), P2(0.0012, -0.058), P2(-0.0012, -0.058), P2(-0.003, -0.045) }, 0.0, 0.005);
        lp.Col(DARKGREY);
        lp.Box(V(0, 0.0051, -0.03), V(0.0008, 0.0004, 0.05), 0);
        lp.Cyl(V(0, 0.005, -0.003), 0.0035, 0.0015, 8);
    }

    static void TR_Spanner(LP lp)
    {
        lp.Col(CHROME);
        lp.PolyY(new[] { P2(-0.005, -0.05), P2(0.005, -0.05), P2(0.0045, 0.05), P2(-0.0045, 0.05) }, 0.0, 0.004);
        foreach (var end in new[] { -1f, 1f })
        {
            float z = end * 0.058f, r = end > 0 ? 0.012f : 0.010f;
            lp.Push(V(0, 0, z), V(0, end > 0 ? 15 : -15, 0), Vector3.one);
            lp.Col(CHROME);
            lp.Cyl(V(0, 0, 0), r, 0.0045, 10);
            lp.Col(LEATHER); // 입 벌어진 부분 (바닥 가죽색)
            lp.Box(V(0, 0.0024, end * r * 0.5), V(r * 0.95, 0.0046, r * 1.1), 0);
            lp.Pop();
        }
        lp.Col(GREY);
        lp.Box(V(0, 0.0041, 0), V(0.004, 0.0004, 0.05), 0);
    }

    static void TR_Cutter(LP lp)
    {
        lp.Col(YELLOW);
        lp.Box(V(0, 0.0055, 0.025), V(0.014, 0.011, 0.1), 0.002);
        lp.Col(BLACK);
        lp.Box(V(0, 0.0115, 0.04), V(0.007, 0.002, 0.016), 0.001);
        lp.Box(V(0, 0.0055, 0.0745), V(0.012, 0.009, 0.002), 0);
        lp.Col(CHROME);
        lp.PolyY(new[] { P2(-0.005, -0.025), P2(0.005, -0.025), P2(0.005, -0.04), P2(-0.005, -0.052) }, 0.004, 0.0056);
    }

    static void TR_Brush(LP lp)
    {
        lp.Col(RED);
        lp.Loft(new[] { ROctAt(V(0, 0.004, 0.09), 0.0025), ROctAt(V(0, 0.004, 0.02), 0.004), ROctAt(V(0, 0.004, 0.0), 0.0035) });
        lp.Col(CHROME);
        lp.Loft(new[] { ROctAt(V(0, 0.004, 0.0), 0.0037), ROctAt(V(0, 0.004, -0.016), 0.0032) });
        lp.Col(BEIGE);
        lp.Loft(new[] { ROctAt(V(0, 0.004, -0.016), 0.003), ROctAt(V(0, 0.004, -0.03), 0.0034), ROctAt(V(0, 0.004, -0.038), 0.0006) });
    }

    static void TR_File(LP lp)
    {
        lp.Col(WOODDARK);
        lp.Loft(new[] { ROctAt(V(0, 0.006, 0.075), 0.004), ROctAt(V(0, 0.006, 0.065), 0.0058), ROctAt(V(0, 0.006, 0.01), 0.006), ROctAt(V(0, 0.006, 0.0), 0.004) });
        lp.Col(DARKGREY);
        lp.PolyY(new[] { P2(-0.005, 0.0), P2(0.005, 0.0), P2(0.003, -0.085), P2(-0.003, -0.085) }, 0.004, 0.008);
        lp.Col(GREY);
        for (int i = 0; i < 9; i++) lp.Box(V(0, 0.0082, -0.008 - i * 0.008), V(0.008 - i * 0.0004, 0.0004, 0.0012), 0);
    }

    static void TR_Hammer(LP lp)
    {
        lp.Col(WOOD);
        lp.Loft(new[] { ROctAt(V(0, 0.008, -0.07), 0.006), ROctAt(V(0, 0.008, 0.05), 0.0075), ROctAt(V(0, 0.008, 0.07), 0.007) });
        lp.Col(IRON);
        lp.Box(V(0, 0.011, 0.075), V(0.06, 0.02, 0.018), 0.003);
        lp.Col(CHROME);
        lp.Box(V(0.031, 0.011, 0.075), V(0.004, 0.017, 0.016), 0.001);
    }

    static void TR_Tweezers(LP lp)
    {
        lp.Col(CHROME);
        foreach (var s in new[] { -1f, 1f })
            lp.PolyY(new[] { P2(s * 0.002, 0.055), P2(s * 0.006, 0.055), P2(s * 0.0035, -0.06), P2(s * 0.0012, -0.06) }, 0.0, 0.0016);
        lp.Box(V(0, 0.0008, 0.058), V(0.012, 0.0016, 0.008), 0.001);
    }
}
