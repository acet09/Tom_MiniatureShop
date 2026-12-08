using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using Miniature;

/// <summary>
/// 기획안(1201) 2-1 공방 배치 + S1 시작 반영. 다시 돌려도 같은 결과.
/// 배치도 방향: 위 = 동쪽(+x, 입구 문 벽) · 오른쪽 = 남쪽(-z)
/// </summary>
public static class PlanS1Setup
{
    const string FlowRoot = "--SHOP FLOW (용성)--";
    const string MatDir = "Assets/_Miniature/Materials";

    [MenuItem("Tools/Miniature/기획안 1201/Setup 2-1 배치 + S1 시작")]
    public static void Setup()
    {
        var root = GameObject.Find(FlowRoot);
        if (!root) { Debug.LogError("[PlanS1] " + FlowRoot + " 없음"); return; }
        var flow = root.GetComponent<ShopFlow>();
        var log = new System.Text.StringBuilder("[PlanS1] ");

        // ---- ★ 시작 위치: 작업 부스 앞, 작업 부스(서쪽)를 바라봄
        if (flow.startPoint)
        {
            flow.startPoint.name = "ShopStart (작업 부스 앞)";
            flow.startPoint.SetPositionAndRotation(new Vector3(-0.5f, 0f, 1.1f), Quaternion.Euler(0f, 270f, 0f));
        }

        // ---- 텔레포트 앵커 2개 추가 (작업 부스 앞은 기존 StandAnchor)
        var travelRoot = GameObject.Find("--TRAVEL (미니어처 진입·귀환)--").transform;
        // 1204: 흐름에서 쓰지 않고 손님 동선을 막아(공 모양 충돌체 → 손님이 올라감) 만들지 않음. 남아 있으면 지움
        foreach (var n in new[] { "Anchor_Display (오른쪽 장식장 앞)", "Anchor_CounterBack (카운터 뒤)" })
        {
            var a0 = travelRoot.Find(n); if (a0) Object.DestroyImmediate(a0.gameObject);
            var s0 = travelRoot.Find(n + " · Stand"); if (s0) Object.DestroyImmediate(s0.gameObject);
        }

        // ---- ④ 벨: 카운터 왼쪽 끝 (작업 부스 쪽)
        var bell = GameObject.Find("--WORKSHOP (수리점)--/Counter (계산대)/Bell");
        if (bell) { var p = bell.transform.position; bell.transform.position = new Vector3(p.x, p.y, 0.1f); }

        // ---- ③ 오른쪽 장식장 가운데 칸 비우기 (수리 완료품 자리). 지우지 않고 끄기만 함
        var caseA = GameObject.Find("--진열 모형 (Miniature Models)--/진열장 A — 수리 의뢰품 (작업실 쪽)");
        int hidden = 0;
        if (caseA)
            foreach (Transform c in caseA.transform)
            {
                var rs = c.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) continue;
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                if (b.min.y > 1.08f && b.min.y < 1.5f) { c.gameObject.SetActive(false); hidden++; }
            }
        log.Append("가운데 칸에서 끈 모형 " + hidden + "개 · ");

        // ---- 모형 1·2 (임시)
        foreach (var n in new[] { "Model1 (큰 등대 · 임시)", "Model2 (작은 비행선 · 임시)", "MessagePanel (메시지 창)" })
        { var t = root.transform.Find(n); if (t) Object.DestroyImmediate(t.gameObject); }
        var m1 = BuildLighthouse(root.transform, new Vector3(-1.8f, 0.95f, 0.45f));
        BuildAirship(root.transform, new Vector3(-1.65f, 0.95f, 1.7f));

        var mk = new GameObject("Marker (주황)");
        mk.transform.SetParent(m1.transform, false);
        mk.transform.localPosition = new Vector3(0f, 0.33f, 0f);
        var mg = mk.AddComponent<MarkerGlow>(); mg.size = new Vector3(0.34f, 0.7f, 0.34f); mg.color = MarkerGlow.Orange;
        mk.SetActive(false);

        // ---- 메시지 창
        var panel = new GameObject("MessagePanel (메시지 창)");
        panel.transform.SetParent(root.transform, false);
        flow.messagePanel = panel.AddComponent<MessagePanel>();
        flow.model1Marker = mk;
        flow.planStart = true;

        EditorUtility.SetDirty(flow);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log(log.Append("완료").ToString());
    }

    /// 손님: 외부 에셋 모델(Hodaart Casual C03) + 지금 손님이 서 있는 자리에서 나타나 창가를 지나 입장
    [MenuItem("Tools/Miniature/기획안 1201/Setup 손님 (Hodaart C03 · 창가 동선)")]
    public static void SetupCustomer()
    {
        var root = GameObject.Find(FlowRoot);
        if (!root) { Debug.LogError("[PlanS1] " + FlowRoot + " 없음"); return; }
        var flow = root.GetComponent<ShopFlow>();
        var npc = flow.customer;
        if (!npc) { Debug.LogError("[PlanS1] 손님 없음"); return; }

        // 시작 위치 = 지금 손님 모델이 서 있는 자리
        var spawn = npc.transform.position; spawn.y = 0f;
        if (flow.customerOutside)
        {
            flow.customerOutside.name = "Outside (나타나는 자리)";
            flow.customerOutside.SetPositionAndRotation(spawn, Quaternion.Euler(0f, 180f, 0f));
        }
        // 가게 밖 경유지: 쇼윈도우(동쪽 벽 z -0.8~1.8) 앞을 지나 문(z -1.9) 앞까지
        var path = flow.customerOutside ? flow.customerOutside.parent : root.transform;
        var wp = path.Find("Approach_DoorFront (문 앞 · 창가를 지나서)");
        if (!wp) { wp = new GameObject("Approach_DoorFront (문 앞 · 창가를 지나서)").transform; wp.SetParent(path, false); }
        wp.SetPositionAndRotation(new Vector3(Mathf.Clamp(spawn.x, 6.1f, 6.8f), 0f, -1.9f), Quaternion.Euler(0f, 270f, 0f));
        flow.customerApproach = new[] { wp };

        // 모델 교체: 블록형 부위는 끄고 Hodaart C03 을 자식으로 붙임
        foreach (var n in new[] { "Body", "Leg_L", "Leg_R" }) { var t = npc.transform.Find(n); if (t) t.gameObject.SetActive(false); }
        var old = npc.transform.Find("Model (Hodaart C03)"); if (old) Object.DestroyImmediate(old.gameObject);
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Miniature/Characters/Hodaart/CasualCharacterCollection3/Prefabs/Characters/Character 03.prefab");
        if (!pf) { Debug.LogError("[PlanS1] Character 03 프리팹 없음"); return; }
        var model = (GameObject)PrefabUtility.InstantiatePrefab(pf, npc.transform);
        model.name = "Model (Hodaart C03)";
        model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity;
        var ls = npc.transform.lossyScale;
        model.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
        foreach (var c in model.GetComponentsInChildren<Collider>()) c.enabled = false;
        Animator body = null;
        foreach (var a in model.GetComponentsInChildren<Animator>(true))
            if (a.runtimeAnimatorController && a.runtimeAnimatorController.name == "AC_Character_Animator_Controller") body = a;
        if (body) body.applyRootMotion = false;
        npc.animator = body;
        npc.walkParam = "Walk 1";
        npc.walkSpeed = 1.2f;

        EditorUtility.SetDirty(npc); EditorUtility.SetDirty(flow);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[PlanS1] 손님 설정 완료: 나타나는 자리 " + spawn.ToString("F2") + " · animator " + (body ? body.name : "없음") + " · 손님 scale " + ls.ToString("F2"));
    }

    static void Anchor(Transform parent, string name, Vector3 pos, float yaw)
    {
        var old = parent.Find(name); if (old) Object.DestroyImmediate(old.gameObject);
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos + Vector3.up * 0.005f;
        go.transform.localScale = new Vector3(0.6f, 0.005f, 0.6f);
        go.GetComponent<Renderer>().sharedMaterial = Mat("M_AnchorPad", new Color(0.9f, 0.7f, 0.3f), true);
        var stand = new GameObject("Stand").transform;
        stand.SetParent(parent, false);
        stand.name = name + " · Stand";
        var oldS = parent.Find(stand.name); if (oldS && oldS != stand) Object.DestroyImmediate(oldS.gameObject);
        stand.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        var a = go.AddComponent<TeleportationAnchor>();
        a.teleportAnchorTransform = stand;
        a.matchOrientation = MatchOrientation.TargetUpAndForward;
    }

    // ------------------------------------------------------------------ 임시 모형
    static GameObject BuildLighthouse(Transform parent, Vector3 pos)
    {
        var g = new GameObject("Model1 (큰 등대 · 임시)");
        g.transform.SetParent(parent, false); g.transform.position = pos;
        var white = Mat("M_Plan_LH_White", new Color(0.93f, 0.92f, 0.88f));
        var red = Mat("M_Plan_LH_Red", new Color(0.75f, 0.2f, 0.17f));
        var stone = Mat("M_Plan_LH_Stone", new Color(0.5f, 0.5f, 0.52f));
        var dark = Mat("M_Plan_LH_Dark", new Color(0.18f, 0.2f, 0.24f));
        var glass = Mat("M_Plan_LH_Glass", new Color(1f, 0.88f, 0.45f), true);

        Prim(PrimitiveType.Cylinder, g.transform, "Base", new Vector3(0f, 0.025f, 0f), new Vector3(0.3f, 0.025f, 0.3f), stone);
        // 몸통 4단 (아래에서 위로 가늘어짐). 3번째 단이 빠져 있음
        float y = 0.05f; float[] w = { 0.2f, 0.18f, 0.16f, 0.145f };
        for (int i = 0; i < 4; i++)
        {
            float h = 0.11f;
            if (i == 2)
            {
                // 빠진 자리: 가느다란 심지만 남김
                Prim(PrimitiveType.Cylinder, g.transform, "Core", new Vector3(0f, y + h * 0.5f, 0f), new Vector3(0.04f, h * 0.5f, 0.04f), dark);
                var sock = new GameObject("Slot_Body (몸통 빈자리)"); sock.transform.SetParent(g.transform, false); sock.transform.localPosition = new Vector3(0f, y + h * 0.5f, 0f);
            }
            else Prim(PrimitiveType.Cylinder, g.transform, "Body_" + (i + 1), new Vector3(0f, y + h * 0.5f, 0f), new Vector3(w[i], h * 0.5f, w[i]), i % 2 == 0 ? white : red);
            y += h;
        }
        Prim(PrimitiveType.Cylinder, g.transform, "Gallery", new Vector3(0f, y + 0.01f, 0f), new Vector3(0.22f, 0.01f, 0.22f), dark);
        Prim(PrimitiveType.Cylinder, g.transform, "LampRoom", new Vector3(0f, y + 0.065f, 0f), new Vector3(0.11f, 0.045f, 0.11f), glass);
        var roofSlot = new GameObject("Slot_Roof (지붕 빈자리)"); roofSlot.transform.SetParent(g.transform, false); roofSlot.transform.localPosition = new Vector3(0f, y + 0.14f, 0f);

        // 떨어진 조각 2개: 작업대 위, 등대 앞쪽(플레이어 쪽)에 놓임
        var block = Prim(PrimitiveType.Cylinder, g.transform, "Piece_Body (떨어진 몸통 블록)", new Vector3(0.3f, 0.08f, -0.22f), new Vector3(w[2], 0.055f, w[2]), white);
        block.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        var roof = new GameObject("Piece_Roof (떨어진 등실 지붕)"); roof.transform.SetParent(g.transform, false);
        roof.transform.localPosition = new Vector3(0.32f, 0f, 0.2f); roof.transform.localRotation = Quaternion.Euler(0f, 30f, 0f);
        Prim(PrimitiveType.Cylinder, roof.transform, "Brim", new Vector3(0f, 0.01f, 0f), new Vector3(0.15f, 0.01f, 0.15f), red);
        Prim(PrimitiveType.Cylinder, roof.transform, "Cone_1", new Vector3(0f, 0.035f, 0f), new Vector3(0.11f, 0.015f, 0.11f), red);
        Prim(PrimitiveType.Cylinder, roof.transform, "Cone_2", new Vector3(0f, 0.06f, 0f), new Vector3(0.065f, 0.012f, 0.065f), red);
        Prim(PrimitiveType.Sphere, roof.transform, "Knob", new Vector3(0f, 0.085f, 0f), new Vector3(0.03f, 0.03f, 0.03f), dark);
        return g;
    }

    static GameObject BuildAirship(Transform parent, Vector3 pos)
    {
        var g = new GameObject("Model2 (작은 비행선 · 임시)");
        g.transform.SetParent(parent, false); g.transform.position = pos; g.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
        var bal = Mat("M_Plan_AS_Balloon", new Color(0.8f, 0.63f, 0.36f));
        var wood = Mat("M_Plan_AS_Wood", new Color(0.42f, 0.28f, 0.17f));
        var brass = Mat("M_Plan_AS_Brass", new Color(0.72f, 0.56f, 0.2f));
        var dark = Mat("M_Plan_LH_Dark", new Color(0.18f, 0.2f, 0.24f));
        // 받침대
        Prim(PrimitiveType.Cylinder, g.transform, "Stand_Base", new Vector3(0f, 0.006f, 0f), new Vector3(0.09f, 0.006f, 0.09f), wood);
        Prim(PrimitiveType.Cylinder, g.transform, "Stand_Pole", new Vector3(0f, 0.035f, 0f), new Vector3(0.008f, 0.03f, 0.008f), brass);
        // 기구
        Prim(PrimitiveType.Sphere, g.transform, "Balloon", new Vector3(0f, 0.125f, 0f), new Vector3(0.1f, 0.075f, 0.2f), bal);
        for (int i = -1; i <= 1; i++) Prim(PrimitiveType.Cylinder, g.transform, "Band", new Vector3(0f, 0.125f, i * 0.055f), new Vector3(0.1f - Mathf.Abs(i) * 0.012f, 0.002f, 0.076f - Mathf.Abs(i) * 0.009f), brass).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Prim(PrimitiveType.Cube, g.transform, "Fin_V", new Vector3(0f, 0.14f, -0.095f), new Vector3(0.003f, 0.05f, 0.04f), wood);
        Prim(PrimitiveType.Cube, g.transform, "Fin_H", new Vector3(0f, 0.125f, -0.095f), new Vector3(0.07f, 0.003f, 0.04f), wood);
        // 곤돌라 (엔진실 = 노란 표시가 붙을 곳)
        Prim(PrimitiveType.Cube, g.transform, "Gondola (곤돌라·엔진실)", new Vector3(0f, 0.072f, 0.005f), new Vector3(0.036f, 0.024f, 0.085f), wood);
        for (int i = -1; i <= 1; i += 2) Prim(PrimitiveType.Cylinder, g.transform, "Strut", new Vector3(0f, 0.088f, i * 0.03f), new Vector3(0.003f, 0.008f, 0.003f), brass);
        Prim(PrimitiveType.Cube, g.transform, "Propeller", new Vector3(0f, 0.072f, -0.05f), new Vector3(0.05f, 0.006f, 0.002f), dark);
        var mk = new GameObject("Marker (노랑)");
        mk.transform.SetParent(g.transform, false); mk.transform.localPosition = new Vector3(0f, 0.072f, 0.005f);
        var mg = mk.AddComponent<MarkerGlow>(); mg.size = new Vector3(0.06f, 0.045f, 0.11f); mg.color = MarkerGlow.Yellow;
        mk.SetActive(false);
        return g;
    }

    static GameObject Prim(PrimitiveType type, Transform p, string name, Vector3 lp, Vector3 scale, Material m)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(p, false);
        g.transform.localPosition = lp;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    static Material Mat(string name, Color c, bool emissive = false)
    {
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", 0.25f);
        if (emissive)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * 0.6f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
