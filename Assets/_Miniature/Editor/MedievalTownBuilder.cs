using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Tools > Miniature > Build Medieval Town (중세 마을)
/// P_TownA 프리팹(작업대 디오라마 1/40 + 실제 크기 마을이 공유)을 중세 마을로 꾸민다. 단위 = 실제 크기 m.
///  - 성: 성벽·성가퀴·원형 망루 4·성문 탑·내성(킵)·깃발 (부서진 성문 Damage_C 유지)
///  - 집 2채: 하프팀버 목조 골조 집 (초가 / 기와), 굴뚝, 덧창, 꽃상자
///  - 병사(창병·궁수·기사), 마을 사람, 말·마차(Palmov), 우물, 시장 노점, 대장간, 풍차, 건초, 울타리, 돌담, 횃불, 깃발, 나무, 나룻배, 오리
///  - 기존 박스 모양 렌더러는 숨기고 콜라이더는 유지 (걷기·충돌 그대로)
///  - 진입 핀 1·2·3, 귀환 지점, 다리 수리 구역 주변은 비워 둠
/// 결과: 프리팹 아래 "Medieval (중세 장식)" — 로우폴리 메쉬 1개 + Palmov 메쉬 1개 + 콜라이더들
/// </summary>
public static partial class MiniatureModelsBuilder
{
    const string TownPrefab = TaesinArea.TownPrefab; // 태신 영역
    const string MedDir = TaesinArea.TownMeshDir;
    const string MedGroup = "Medieval (중세 장식)";
    static System.Random mrnd;

    [MenuItem("Tools/Miniature/태신 (미니어처)/Build Medieval Town (중세 마을 다시 만들기)")]
    public static void MedievalMenu()
    {
        if (!TaesinArea.Confirm("중세 마을 모형(P_TownA)을 처음부터 다시 만듭니다.")) return;
        BuildMedievalTown();
    }

    struct PalmovPut { public string prefab; public Vector3 pos; public float yaw; public float scale; }
    struct ColPut { public string name; public Vector3 center; public Vector3 size; public float yaw; }

    public static bool BuildMedievalTown()
    {
        EnsureFolder(MedDir);
        EnsureMaterial();
        mrnd = new System.Random(1450);
        var root = PrefabUtility.LoadPrefabContents(TownPrefab);
        try
        {
            var old = root.transform.Find(MedGroup);
            if (old) Object.DestroyImmediate(old.gameObject);

            var castle = root.transform.Find("Castle (파손 C)");
            var houseA = root.transform.Find("House_A (파손 A)");
            var house2 = root.transform.Find("House_2");
            if (!castle || !houseA || !house2) { Debug.LogError("[Medieval] 성/집을 찾지 못함"); return false; }

            // 기존 박스 모양 숨기기 (콜라이더 유지)
            foreach (Transform c in castle)
                if (c.name == "Keep" || c.name.StartsWith("Merlon") || c.name.StartsWith("Window") || c.name.StartsWith("Gate_"))
                    Hide(c);
            foreach (var h in new[] { houseA, house2 })
                foreach (Transform c in h)
                    if (c.name == "Walls" || c.name == "Roof" || c.name == "Door" || c.name.StartsWith("Window")) Hide(c);
            var refHuman = root.transform.Find("RefHuman_1.8m");
            if (refHuman) Hide(refHuman);

            var lp = new LP();
            var palmov = new List<PalmovPut>();
            var cols = new List<ColPut>();

            // ---------------- 성 ----------------
            lp.Push(castle.localPosition, castle.localEulerAngles, Vector3.one);
            MT_Castle(lp);
            lp.Pop();
            // ---------------- 집 2채 ----------------
            lp.Push(houseA.localPosition, houseA.localEulerAngles, Vector3.one);
            MT_House(lp, 8f, 6f, 4f, 2.6f, true, PLASTER, -2f, 2f, 2.4f);
            lp.Pop();
            lp.Push(house2.localPosition, house2.localEulerAngles, Vector3.one);
            MT_House(lp, 9f, 6f, 3.6f, 2.6f, false, CREAM, -2.3f, 2.3f, -2.6f);
            lp.Pop();

            MT_Populate(lp, palmov, cols);

            // ---------------- 저장 ----------------
            var group = new GameObject(MedGroup).transform;
            group.SetParent(root.transform, false);
            var mesh = lp.Save($"{MedDir}/MED_Town.asset", "MED_Town");
            var town = new GameObject("Medieval_LowPoly");
            town.transform.SetParent(group, false);
            town.AddComponent<MeshFilter>().sharedMesh = mesh;
            town.AddComponent<MeshRenderer>().sharedMaterial = lpMat;

            var pm = CombinePalmov(palmov);
            if (pm)
            {
                var p = new GameObject("Medieval_Palmov (말·마차)");
                p.transform.SetParent(group, false);
                p.AddComponent<MeshFilter>().sharedMesh = pm;
                p.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(SceneMatPath);
            }
            var cg = new GameObject("Colliders (큰 구조물)").transform;
            cg.SetParent(group, false);
            foreach (var c in cols)
            {
                var go = new GameObject(c.name);
                go.transform.SetParent(cg, false);
                go.transform.localPosition = c.center;
                go.transform.localRotation = Quaternion.Euler(0, c.yaw, 0);
                go.AddComponent<BoxCollider>().size = c.size;
            }
            foreach (var t in group.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);

            PrefabUtility.SaveAsPrefabAsset(root, TownPrefab);
            Debug.Log($"[Medieval] 중세 마을 완료: 정점 {mesh.vertexCount} + Palmov {(pm ? pm.vertexCount : 0)}, 콜라이더 {cols.Count}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        MiniatureStreetBuilder.ReinitGpuResidentDrawer();
        return true;
    }

    static void Hide(Transform t)
    {
        var r = t.GetComponent<Renderer>();
        if (r) r.enabled = false;
    }

    static Mesh CombinePalmov(List<PalmovPut> list)
    {
        var cis = new List<CombineInstance>();
        var temps = new List<GameObject>();
        foreach (var p in list)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(PA + p.prefab + ".prefab");
            if (!pf) { Debug.LogWarning("[Medieval] Palmov 없음: " + p.prefab); continue; }
            var inst = (GameObject)Object.Instantiate(pf);
            temps.Add(inst);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var m = Matrix4x4.TRS(p.pos, Quaternion.Euler(0, p.yaw, 0), Vector3.one * p.scale);
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.sharedMesh) continue;
                for (int i = 0; i < mf.sharedMesh.subMeshCount; i++)
                    cis.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = i, transform = m * mf.transform.localToWorldMatrix });
            }
        }
        foreach (var t in temps) Object.DestroyImmediate(t);
        if (cis.Count == 0) return null;
        string path = $"{MedDir}/MED_Palmov.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = !mesh;
        if (isNew) mesh = new Mesh();
        mesh.Clear();
        mesh.name = "MED_Palmov";
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.CombineMeshes(cis.ToArray(), true, true);
        mesh.RecalculateBounds();
        if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    // ==================================================================
    // 배치 (마을 로컬 좌표, m) — 조금씩 불규칙하게 (고정 시드)
    // ==================================================================
    static float R(double a, double b) => (float)(a + mrnd.NextDouble() * (b - a));

    /// 로우폴리 모델 놓기. jitter = 위치·방향·크기 조금씩 흔들기. 최종 위치·방향을 돌려줌
    static (Vector3 pos, float yaw) Put(LP lp, Action<LP> f, double x, double z, double yaw, double s = 1, double y = 0, bool jitter = true)
    {
        var pos = V(x, y, z);
        float yy = (float)yaw;
        float sc = (float)s;
        if (jitter)
        {
            pos += new Vector3(R(-0.25, 0.25), 0, R(-0.25, 0.25));
            yy += R(-12, 12);
            sc *= R(0.93, 1.07);
        }
        lp.Push(pos, new Vector3(0, yy, 0), Vector3.one * sc);
        f(lp);
        lp.Pop();
        return (pos, yy);
    }

    static void Horse(List<PalmovPut> pl, string color, double x, double z, double yaw)
        => pl.Add(new PalmovPut { prefab = "Animals/horse " + color, pos = V(x, 0, z), yaw = (float)yaw + R(-8, 8), scale = R(0.82, 0.9) });

    /// 마차 + 앞에 매인 말
    static void CartWithHorse(List<PalmovPut> pl, List<ColPut> cols, string horse, double x, double z, double yaw)
    {
        var q = Quaternion.Euler(0, (float)yaw, 0);
        var c = V(x, 0, z);
        pl.Add(new PalmovPut { prefab = "Vehicles/cart", pos = c, yaw = (float)yaw, scale = 0.85f });
        var hp = c + q * new Vector3(0, 0, 3.0f);
        pl.Add(new PalmovPut { prefab = "Animals/horse " + horse, pos = hp, yaw = (float)yaw, scale = 0.85f });
        cols.Add(new ColPut { name = "Cart", center = c + q * new Vector3(0, 0.9f, -0.3f) , size = new Vector3(2.1f, 1.8f, 3.6f), yaw = (float)yaw });
    }

    static void MT_Populate(LP lp, List<PalmovPut> pl, List<ColPut> cols)
    {
        // ================= 서쪽 (성 쪽) =================
        // 성문 경비 (핀 3 = (-16.5, -2) 주변은 비움)
        Put(lp, l => MT_Spearman(l, RED), -19.1, 0.7, 180, 1, 0, false);
        Put(lp, l => MT_Spearman(l, RED), -13.9, 0.7, 180, 1, 0, false);
        // 성벽 위 궁수
        Put(lp, MT_Archer, -21.6, 2.65, 185, 1, 6.0, false);
        Put(lp, MT_Archer, -11.4, 2.65, 170, 1, 6.0, false);
        Put(lp, MT_Archer, -15.6, 2.05, 190, 1, 8.4, false);
        Put(lp, l => MT_Spearman(l, RED), -17.4, 2.25, 175, 1, 8.4, false);
        // 성 안뜰
        Put(lp, l => MT_Spearman(l, RED), -12.4, 6.3, 250);
        Put(lp, MT_Barrel, -21.6, 3.6, 0);
        Put(lp, MT_Barrel, -21.1, 4.4, 0, 0.9);
        Put(lp, MT_Crate, -11.9, 3.7, 15);
        Put(lp, MT_Crate, -12.1, 4.5, 40, 0.8, 0.0);
        // 기사 + 흰 말 (광장 동쪽)
        Put(lp, l => MT_Knight(l, CLOTHBLUE), -12.3, -1.0, 215);
        Horse(pl, "white", -10.9, 0.4, 200);
        cols.Add(new ColPut { name = "Horse", center = V(-10.9, 0.9, 0.4), size = new Vector3(0.8f, 1.8f, 2.2f), yaw = 200 });
        // 광장 사람들
        Put(lp, l => MT_Peasant(l, BROWN), -20.9, -1.8, 60);
        Put(lp, l => MT_Woman(l, CLOTHBLUE), -21.7, -0.7, 120);
        Put(lp, l => MT_Woman(l, MAROON), -13.0, -2.9, 300);
        // 광장 횃불·깃발
        Put(lp, MT_Torch, -22.6, -3.3, 0, 1, 0, false);
        Put(lp, MT_Torch, -10.4, -3.3, 0, 1, 0, false);
        Put(lp, MT_Torch, -20.2, 1.3, 0, 1, 0, false);
        Put(lp, MT_Torch, -12.8, 1.3, 0, 1, 0, false);
        Put(lp, l => MT_Banner(l, RED), -22.9, 1.6, 0, 1, 0, false);
        Put(lp, l => MT_Banner(l, CLOTHBLUE), -10.2, 1.7, 180, 1, 0, false);
        // 서쪽 시장 (광장 남쪽)
        var s1 = Put(lp, l => MT_Stall(l, RED, WHITE, 0), -20.4, -6.4, 180);
        var s2 = Put(lp, l => MT_Stall(l, CLOTHBLUE, YELLOW, 1), -15.1, -6.9, 180);
        cols.Add(new ColPut { name = "Stall", center = s1.pos + Vector3.up * 0.5f, size = new Vector3(2.3f, 1f, 1f), yaw = s1.yaw });
        cols.Add(new ColPut { name = "Stall", center = s2.pos + Vector3.up * 0.5f, size = new Vector3(2.3f, 1f, 1f), yaw = s2.yaw });
        Put(lp, l => MT_Merchant(l), -20.4, -7.3, 180);
        Put(lp, l => MT_Woman(l, GREEN), -15.0, -7.8, 180);
        Put(lp, l => MT_Peasant(l, OLIVE()), -15.4, -5.0, 10);
        Put(lp, MT_Crate, -22.4, -6.6, 10);
        Put(lp, MT_Crate, -22.6, -7.4, 35, 0.8);
        Put(lp, MT_Sack, -18.3, -6.2, 0);
        Put(lp, MT_Sack, -18.0, -6.8, 0, 0.9);
        Put(lp, MT_Barrel, -13.0, -7.2, 0);
        Put(lp, MT_Barrel, -12.6, -6.4, 0, 0.9);
        // 우물
        var w1 = Put(lp, MT_Well, -11.8, -10.0, 20);
        cols.Add(new ColPut { name = "Well", center = w1.pos + Vector3.up * 0.6f, size = new Vector3(2f, 1.2f, 2f), yaw = 0 });
        Put(lp, l => MT_Woman(l, PURPLE), -13.1, -9.4, 60);
        // 대장간
        var sm = Put(lp, MT_Smithy, -23.2, -12.0, 90, 1, 0, false);
        cols.Add(new ColPut { name = "Smithy", center = sm.pos + Vector3.up * 1.2f, size = new Vector3(4.2f, 2.4f, 3.2f), yaw = sm.yaw });
        Put(lp, l => MT_Smith(l), -21.0, -11.3, -80);
        Put(lp, MT_Barrel, -21.2, -13.8, 0);
        pl.Add(new PalmovPut { prefab = "Environment/chest", pos = V(-21.6, 0, -9.9), yaw = 75, scale = 0.6f });
        Put(lp, l => MT_StoneWall(l, 5), -25.6, -16.5, -90);
        // 풍차 + 건초밭
        var wm = Put(lp, MT_Windmill, -12.6, 15.2, -60, 1, 0, false);
        cols.Add(new ColPut { name = "Windmill", center = wm.pos + Vector3.up * 3.5f, size = new Vector3(3.8f, 7f, 3.8f), yaw = 0 });
        Put(lp, MT_HayRound, -9.4, 12.6, 30);
        Put(lp, MT_HayRound, -8.3, 14.9, 80);
        Put(lp, MT_HayRound, -10.1, 17.4, 10);
        Put(lp, MT_Haystack, -17.2, 15.4, 0);
        Put(lp, MT_HayBlock, -15.6, 13.4, 20);
        Put(lp, l => MT_Peasant(l, BROWN), -10.4, 13.5, 120);
        Put(lp, l => MT_Fence(l, 6), -21.2, 12.2, 0, 1, 0, false);
        Put(lp, l => MT_Fence(l, 5), -7.0, 10.6, -90, 1, 0, false);
        CartWithHorse(pl, cols, "brown", -8.2, 6.0, 165);
        Put(lp, MT_HayBlock, -8.15, 5.7, 165, 0.75, 1.25, false);
        // 다리 서쪽 순찰 (핀 2 = (-9, 0) 주변은 비움)
        Put(lp, l => MT_Spearman(l, CLOTHBLUE), -7.7, 3.1, 100);
        Put(lp, l => MT_Spearman(l, CLOTHBLUE), -7.9, -3.2, 80);
        Put(lp, MT_Torch, -6.3, 2.15, 0, 1, 0, false);
        Put(lp, MT_Torch, -6.3, -2.15, 0, 1, 0, false);
        Put(lp, MT_Signpost, -10.1, -2.7, 30);
        // 서쪽 나무·덤불·바위
        foreach (var (x, z, oak) in new[] { (-24.5, -17.2, true), (-20.6, -18.4, false), (-13.2, -17.6, true), (-8.6, -16.4, false), (-25.0, 8.8, false), (-24.8, 16.2, true), (-21.0, 18.6, false), (-16.8, 18.9, true), (-6.9, 18.4, false), (-25.0, -4.6, true), (-7.4, -12.6, true) })
            Put(lp, oak ? (Action<LP>)MT_Oak : MT_Pine, x, z, R(0, 360), R(0.85, 1.15));
        foreach (var (x, z) in new[] { (-6.8, -8.2), (-7.2, 8.8), (-24.2, 2.4), (-9.3, -13.4), (-19.5, -14.8), (-23.6, 12.4) }) Put(lp, MT_Bush, x, z, R(0, 360));
        foreach (var (x, z) in new[] { (-6.4, -14.2), (-23.0, 14.6), (-11.0, -15.4), (-24.8, -9.0) }) Put(lp, MT_Rock, x, z, R(0, 360), R(0.8, 1.3));

        // ================= 강 =================
        Put(lp, MT_Rowboat, -2.6, -8.6, 25, 1, -0.62);
        foreach (var (x, z, yaw) in new[] { (-1.5, 7.5, 30.0), (-0.5, 8.5, 50.0), (-2.4, 9.2, 10.0), (1.8, -13.0, 200.0), (2.6, -12.2, 190.0) })
            Put(lp, MT_Duck, x, z, yaw, 1, -0.6);

        // ================= 동쪽 (사거리 쪽) =================
        // 다리 동쪽 (수리 구역 x 1.5~3.5 비움)
        Put(lp, MT_Torch, 5.8, 2.15, 0, 1, 0, false);
        Put(lp, MT_Torch, 5.8, -2.15, 0, 1, 0, false);
        Put(lp, l => MT_Spearman(l, CLOTHBLUE), 6.6, 3.0, 260);
        Put(lp, MT_Archer, 7.5, 3.7, 240);
        // 마차 (서쪽 길 남쪽 갓길)
        CartWithHorse(pl, cols, "brown", 11.6, -3.6, -90);
        Put(lp, MT_Crate, 11.8, -3.5, 10, 0.8, 1.3, false);
        Put(lp, l => MT_Peasant(l, BROWN), 12.5, -2.3, 200);
        // 동쪽 시장 (사거리 북서쪽, 핀 1 = (15, 1.5) 주변 비움)
        var s3 = Put(lp, l => MT_Stall(l, CLOTHBLUE, WHITE, 2), 8.3, 5.6, 0);
        var s4 = Put(lp, l => MT_Stall(l, RED, YELLOW, 3), 11.0, 6.4, -8);
        cols.Add(new ColPut { name = "Stall", center = s3.pos + Vector3.up * 0.5f, size = new Vector3(2.3f, 1f, 1f), yaw = s3.yaw });
        cols.Add(new ColPut { name = "Stall", center = s4.pos + Vector3.up * 0.5f, size = new Vector3(2.3f, 1f, 1f), yaw = s4.yaw });
        Put(lp, l => MT_Merchant(l), 8.3, 6.5, 0);
        Put(lp, l => MT_Woman(l, MAROON), 11.0, 7.3, 0);
        Put(lp, l => MT_Peasant(l, OLIVE()), 8.8, 3.6, 175);
        Put(lp, l => MT_Woman(l, CLOTHBLUE), 10.6, 4.1, 200);
        Put(lp, MT_Barrel, 6.4, 6.0, 0);
        Put(lp, MT_Barrel, 6.2, 4.7, 0, 0.9);
        Put(lp, MT_Sack, 12.7, 5.9, 0);
        Put(lp, MT_Sack, 12.9, 6.5, 0, 0.85);
        pl.Add(new PalmovPut { prefab = "Environment/Box/box", pos = V(6.6, 0, 7.5), yaw = 20, scale = 0.5f });
        Put(lp, l => MT_Banner(l, RED), 12.4, 2.7, 0, 1, 0, false);
        Put(lp, MT_Torch, 12.3, -2.6, 0, 1, 0, false);
        Put(lp, MT_Torch, 17.9, 2.7, 0, 1, 0, false);
        Put(lp, MT_Signpost, 17.9, -2.7, 220);
        // 집 A 주변 (문 앞 (13, 7) 비움, 귀환 지점 (21.5, 7.5) 비움)
        Put(lp, MT_Bench, 17.4, 7.1, 0);
        Put(lp, MT_Barrel, 18.6, 7.3, 0);
        Put(lp, l => MT_Fence(l, 5), 10.2, 8.2, -90, 1, 0, false);
        // 집 2 주변 (문 앞 (17.3, -5.3) 비움)
        var w2 = Put(lp, MT_Well, 20.2, -4.0, 0);
        cols.Add(new ColPut { name = "Well", center = w2.pos + Vector3.up * 0.6f, size = new Vector3(2f, 1.2f, 2f), yaw = 0 });
        Put(lp, l => MT_Woman(l, GREEN), 19.0, -2.9, 30);
        Put(lp, l => MT_Peasant(l, BROWN), 21.6, -5.0, -60);
        pl.Add(new PalmovPut { prefab = "Environment/hitching post", pos = V(23.0, 0, -7.9), yaw = 90, scale = 0.9f });
        Horse(pl, "brown", 23.9, -6.9, 85);
        Horse(pl, "black", 23.9, -8.9, 100);
        cols.Add(new ColPut { name = "Horses", center = V(23.9, 0.9, -7.9), size = new Vector3(2.4f, 1.8f, 3f), yaw = 0 });
        Put(lp, MT_HayBlock, 21.4, -10.6, 15);
        Put(lp, MT_Haystack, 24.1, -11.6, 0, 0.8);
        Put(lp, l => MT_Fence(l, 5), 20.4, -12.9, 0, 1, 0, false);
        Put(lp, l => MT_Fence(l, 6), 25.6, -12.9, -90, 1, 0, false);
        Put(lp, MT_Crate, 11.4, -5.3, 25);
        Put(lp, MT_Barrel, 12.2, -5.6, 0);
        // 동쪽 길을 걸어오는 창병 둘
        Put(lp, l => MT_Spearman(l, RED), 22.6, 0.7, 270);
        Put(lp, l => MT_Spearman(l, RED), 23.8, -0.6, 270);
        Put(lp, l => MT_StoneWall(l, 6), 7.8, -14.6, 0);
        // 동쪽 나무·덤불·바위
        foreach (var (x, z, oak) in new[] { (24.5, -16.6, true), (20.0, -17.9, false), (8.0, -16.6, true), (6.3, -12.4, false), (6.6, 14.6, false), (8.6, 17.8, true), (24.5, 16.8, false), (24.9, 3.0, true), (20.6, 18.3, true), (13.6, 17.9, false) })
            Put(lp, oak ? (Action<LP>)MT_Oak : MT_Pine, x, z, R(0, 360), R(0.85, 1.15));
        foreach (var (x, z) in new[] { (6.0, -7.4), (24.9, -3.9), (19.8, 14.0), (5.9, 10.4), (16.5, -14.5) }) Put(lp, MT_Bush, x, z, R(0, 360));
        foreach (var (x, z) in new[] { (5.6, -9.9), (25.0, 12.0), (12.0, -17.2) }) Put(lp, MT_Rock, x, z, R(0, 360), R(0.8, 1.3));
    }

    static int OLIVE() => MOSS;

    // ==================================================================
    // 성 (성 로컬: 정면 = -Z, 기존 Keep 콜라이더 14 x 8 안쪽)
    // ==================================================================
    static void MT_Castle(LP lp)
    {
        var r = new System.Random(9);
        float Rr(double a, double b) => (float)(a + r.NextDouble() * (b - a));
        const float H = 6f;
        // 안뜰 바닥
        lp.Col(DARKSTONE);
        lp.Box(V(0, 0.06, 0), V(12.4, 0.12, 6.4), 0);
        // 성벽
        lp.Col(STONE);
        lp.Box(V(-5.4, H / 2, -3.5), V(3.2, H, 1.0), 0.05);
        lp.Box(V(5.4, H / 2, -3.5), V(3.2, H, 1.0), 0.05);
        lp.Box(V(0, H / 2, 3.5), V(14, H, 1.0), 0.05);
        lp.Box(V(-6.5, H / 2, 0), V(1.0, H, 6.0), 0.05);
        lp.Box(V(6.5, H / 2, 0), V(1.0, H, 6.0), 0.05);
        // 벽돌 무늬 (바깥면)
        lp.Col(STONEDARK);
        for (int i = 0; i < 26; i++)
        {
            float x = Rr(-6.6, 6.6);
            if (Mathf.Abs(x) < 4.0f) continue;
            lp.Box(V(x, Rr(0.4, 5.6), -4.02), V(Rr(0.5, 0.9), 0.3, 0.06), 0);
        }
        for (int i = 0; i < 16; i++)
        {
            lp.Box(V(-7.02, Rr(0.4, 5.6), Rr(-2.6, 2.6)), V(0.06, 0.3, Rr(0.5, 0.9)), 0);
            lp.Box(V(7.02, Rr(0.4, 5.6), Rr(-2.6, 2.6)), V(0.06, 0.3, Rr(0.5, 0.9)), 0);
        }
        // 성가퀴 (오른쪽 앞 하나는 떨어져 나감 — Damage_C 의 Fallen_Merlon)
        lp.Col(STONE);
        foreach (var x in new[] { -6.0, -4.6 }) lp.Box(V(x, H + 0.4, -3.78), V(0.7, 0.8, 0.45), 0.03);
        lp.Box(V(4.6, H + 0.4, -3.78), V(0.7, 0.8, 0.45), 0.03);
        for (double x = -6.0; x <= 6.01; x += 1.4) lp.Box(V(x, H + 0.4, 3.78), V(0.7, 0.8, 0.45), 0.03);
        for (double z = -2.1; z <= 2.11; z += 1.4)
        {
            lp.Box(V(-6.78, H + 0.4, z), V(0.45, 0.8, 0.7), 0.03);
            lp.Box(V(6.78, H + 0.4, z), V(0.45, 0.8, 0.7), 0.03);
        }
        // 모서리 원형 망루
        int ti = 0;
        foreach (var (tx, tz) in new[] { (-6.3, -3.3), (6.3, -3.3), (-6.3, 3.3), (6.3, 3.3) })
        {
            lp.Col(STONE);
            lp.FrustumOct(V(tx, 0, tz), 1.8, 1.8, 1.6, 1.6, 8.2);
            lp.Col(STONEDARK);
            lp.Frustum(V(tx, 7.8, tz), 1.62, 1.95, 0.4, 8);
            lp.Col(STONE);
            lp.Frustum(V(tx, 8.2, tz), 1.95, 1.95, 0.35, 8);
            for (int k = 0; k < 8; k++)
            {
                lp.Push(V(tx, 8.55, tz), V(0, k * 45 + 22.5, 0), Vector3.one);
                lp.Box(V(0, 0.35, 1.78), V(0.55, 0.7, 0.3), 0.02);
                lp.Pop();
            }
            lp.Col(ti < 2 ? SLATE : ROOFTILE);
            lp.Cone(V(tx, 8.55, tz), 1.75, 3.6, 8);
            lp.Col(WOODDARK);
            lp.Cyl(V(tx, 12.0, tz), 0.04, 1.4, 5);
            lp.Col(ti % 2 == 0 ? RED : CLOTHBLUE);
            lp.Push(V(tx, 0, tz), V(0, Rr(-20, 20), 0), Vector3.one);
            lp.PolyZ(new[] { P2(0.04, 13.35), P2(1.0, 13.2), P2(0.85, 12.95), P2(1.0, 12.75), P2(0.04, 12.85) }, -0.015, 0.015);
            lp.Pop();
            // 화살 구멍
            lp.Col(BLACK);
            foreach (var a in new[] { 160f, 200f, 270f, 90f })
                foreach (var y in new[] { 2.8f, 5.6f })
                {
                    lp.Push(V(tx, y, tz), V(0, a, 0), Vector3.one);
                    lp.Box(V(0, 0, 1.74), V(0.12, 0.7, 0.06), 0);
                    lp.Pop();
                }
            ti++;
        }
        // 성문 탑 2개 + 문 위 벽
        foreach (var s in new[] { -1, 1 })
        {
            double gx = s * 2.7;
            lp.Col(STONE);
            lp.Box(V(gx, 4.5, -3.5), V(2.2, 9, 2.4), 0.05);
            lp.Col(STONEDARK);
            lp.Box(V(gx, 9.1, -3.5), V(2.5, 0.3, 2.7), 0.02);
            lp.Col(STONE);
            foreach (var (mx, mz) in new[] { (-0.9, -1.1), (0.0, -1.1), (0.9, -1.1), (-0.9, 1.1), (0.9, 1.1), (-1.1, 0.0), (1.1, 0.0) })
                lp.Box(V(gx + mx, 9.6, -3.5 + mz), V(0.5, 0.7, 0.4), 0.02);
            lp.Col(BLACK);
            lp.Box(V(gx, 6.2, -4.72), V(0.14, 0.9, 0.05), 0);
            // 깃발 천 (문 탑 정면)
            lp.Col(s < 0 ? RED : CLOTHBLUE);
            lp.PolyZ(new[] { P2(gx - 0.6, 8.2), P2(gx + 0.6, 8.2), P2(gx + 0.6, 5.4), P2(gx, 5.0), P2(gx - 0.6, 5.4) }, -4.75, -4.72);
            lp.Col(GOLD);
            lp.Box(V(gx, 7.0, -4.765), V(0.4, 0.4, 0.02), 0);
            lp.Box(V(gx, 8.2, -4.73), V(1.3, 0.08, 0.08), 0);
            // 문 옆 횃불
            lp.Col(IRON);
            lp.Box(V(s * 1.75, 3.0, -4.78), V(0.1, 0.3, 0.18), 0);
            lp.Col(FLAME);
            lp.Cone(V(s * 1.75, 3.15, -4.86), 0.11, 0.35, 5);
        }
        lp.Col(STONE);
        lp.Box(V(0, 6.6, -3.5), V(3.2, 4.6, 2.0), 0.03);
        lp.Col(STONEDARK);
        lp.Box(V(0, 4.2, -4.52), V(3.4, 0.35, 0.12), 0);
        lp.Col(STONE);
        foreach (var mx in new[] { -1.0, 0.0, 1.0 }) lp.Box(V(mx, 9.25, -4.3), V(0.5, 0.7, 0.4), 0.02);
        // 반쯤 올라간 쇠창살
        lp.Col(IRON);
        for (double x = -1.35; x <= 1.36; x += 0.45) lp.Box(V(x, 3.55, -3.6), V(0.08, 1.2, 0.08), 0);
        lp.Box(V(0, 3.3, -3.6), V(2.9, 0.08, 0.08), 0);
        lp.Box(V(0, 3.9, -3.6), V(2.9, 0.08, 0.08), 0);
        for (double x = -1.35; x <= 1.36; x += 0.45)
        {
            lp.Push(V(x, 2.95, -3.6), V(180, 0, 0), Vector3.one);
            lp.Cone(Vector3.zero, 0.06, 0.18, 4);
            lp.Pop();
        }
        // 내성 (킵)
        lp.Col(STONE);
        lp.Box(V(0, 5.5, 1.2), V(5.0, 11, 3.4), 0.05);
        lp.Col(STONEDARK);
        lp.Box(V(0, 11.1, 1.2), V(5.4, 0.3, 3.8), 0.02);
        lp.Col(STONE);
        for (double x = -2.3; x <= 2.31; x += 1.15)
        {
            lp.Box(V(x, 11.6, -0.6), V(0.55, 0.7, 0.35), 0.02);
            lp.Box(V(x, 11.6, 3.0), V(0.55, 0.7, 0.35), 0.02);
        }
        lp.Box(V(-2.55, 11.6, 1.2), V(0.35, 0.7, 0.55), 0.02);
        lp.Box(V(2.55, 11.6, 1.2), V(0.35, 0.7, 0.55), 0.02);
        lp.Col(STONE);
        lp.FrustumOct(V(1.9, 11.25, 2.4), 0.6, 0.6, 0.55, 0.55, 1.4);
        lp.Col(SLATE);
        lp.Cone(V(1.9, 12.65, 2.4), 0.75, 1.6, 8);
        lp.Col(BLACK);
        foreach (var (wx, wy) in new[] { (-1.4, 6.8), (0.0, 6.8), (1.4, 6.8), (-1.4, 9.2), (1.4, 9.2) })
            lp.PolyZArch(-0.53, -0.5, wx, wy, Arch(0.5, 0.9, 0.3));
        lp.Col(WOODDARK);
        lp.PolyZArch(-0.53, -0.5, 0, 0.12, Arch(1.3, 1.9, 0.5));
        lp.Col(STONEDARK);
        lp.Box(V(0, 0.2, -0.9), V(2.0, 0.16, 0.8), 0);
        lp.Col(WOODDARK);
        lp.Cyl(V(-0.8, 11.25, 1.2), 0.05, 3.2, 5);
        lp.Col(CLOTHBLUE);
        lp.PolyZ(new[] { P2(-0.75, 14.4), P2(0.9, 14.2), P2(0.7, 13.8), P2(0.9, 13.4), P2(-0.75, 13.5) }, 1.18, 1.22);
        lp.Col(GOLD);
        lp.Box(V(0.0, 13.9, 1.17), V(0.3, 0.3, 0.02), 0);
    }

    // ==================================================================
    // 하프팀버 집 (집 로컬: 정면 = -Z). 지붕 윗면은 기존 지붕(프리즘)과 같은 위치 (Damage_A 지붕 구멍이 맞게)
    // ==================================================================
    static void MT_House(LP lp, float w, float d, float wallH, float roofH, bool thatch, int plaster, float doorX, float winX, float chimX)
    {
        float hw = w / 2, hd = d / 2;
        float gH = (wallH - 0.7f) * 0.48f, yG = 0.7f + gH, hU = wallH - yG;
        // 돌 기단 + 1층 + 돌출된 2층
        lp.Col(STONE);
        lp.Box(V(0, 0.35, 0), V(w + 0.1, 0.7, d + 0.1), 0.04);
        lp.Col(plaster);
        lp.Box(V(0, 0.7 + gH / 2, 0), V(w, gH, d), 0);
        lp.Box(V(0, yG + hU / 2, 0), V(w + 0.3, hU, d + 0.3), 0);
        // 들보
        lp.Col(TIMBER);
        lp.Box(V(0, 0.76, 0), V(w + 0.04, 0.12, d + 0.04), 0);
        lp.Box(V(0, yG, 0), V(w + 0.36, 0.22, d + 0.36), 0.02);
        lp.Box(V(0, wallH - 0.08, 0), V(w + 0.36, 0.18, d + 0.36), 0.02);
        foreach (var sx in new[] { -1, 1 })
        foreach (var sz in new[] { -1, 1 })
        {
            lp.Box(V(sx * hw, 0.7 + gH / 2, sz * hd), V(0.2, gH, 0.2), 0);
            lp.Box(V(sx * (hw + 0.15), yG + hU / 2, sz * (hd + 0.15)), V(0.2, hU, 0.2), 0);
        }
        // 2층 앞뒤 기둥 + 사선 버팀목
        float uw = w + 0.3f, pw = uw / 5f, ang = Mathf.Atan2(hU, pw) * Mathf.Rad2Deg, dl = Mathf.Sqrt(pw * pw + hU * hU);
        foreach (var sz in new[] { -1, 1 })
        {
            float zf = sz * (hd + 0.17f);
            for (int k = 1; k < 5; k++) lp.Box(V(-uw / 2 + k * pw, yG + hU / 2, zf), V(0.14, hU, 0.06), 0);
            foreach (var (k, sg) in new[] { (0, 1), (4, -1) })
            {
                lp.Push(V(-uw / 2 + (k + 0.5) * pw, yG + hU / 2, zf), V(0, 0, sg * ang), Vector3.one);
                lp.Box(Vector3.zero, V(dl, 0.12, 0.06), 0);
                lp.Pop();
            }
            lp.Box(V(0, yG + hU * 0.2, zf), V(uw, 0.1, 0.06), 0);
        }
        // 옆면 기둥 + 버팀목
        float ud = d + 0.3f, pd = ud / 4f, angS = Mathf.Atan2(hU, pd) * Mathf.Rad2Deg, dlS = Mathf.Sqrt(pd * pd + hU * hU);
        foreach (var sx in new[] { -1, 1 })
        {
            float xf = sx * (hw + 0.17f);
            for (int k = 1; k < 4; k++) lp.Box(V(xf, yG + hU / 2, -ud / 2 + k * pd), V(0.06, hU, 0.14), 0);
            lp.Push(V(xf, yG + hU / 2, -ud / 2 + 1.5 * pd), V(angS, 0, 0), Vector3.one);
            lp.Box(Vector3.zero, V(0.06, 0.12, dlS), 0);
            lp.Pop();
            lp.Push(V(xf, yG + hU / 2, -ud / 2 + 2.5 * pd), V(-angS, 0, 0), Vector3.one);
            lp.Box(Vector3.zero, V(0.06, 0.12, dlS), 0);
            lp.Pop();
            // 1층 옆 기둥
            lp.Box(V(sx * (hw + 0.02), 0.7 + gH / 2, 0), V(0.06, gH, 0.14), 0);
        }
        // 문 (뾰족 아치) + 디딤돌
        lp.Col(TIMBER);
        lp.PolyZArch(-hd - 0.05, -hd + 0.02, doorX, 0.7, Arch(1.3, 1.4, 0.45));
        lp.Col(WOODDARK);
        lp.PolyZArch(-hd - 0.08, -hd - 0.04, doorX, 0.7, Arch(1.05, 1.3, 0.38));
        lp.Col(IRON);
        lp.Box(V(doorX - 0.2, 1.1, -hd - 0.09), V(0.5, 0.06, 0.02), 0);
        lp.Box(V(doorX - 0.2, 1.8, -hd - 0.09), V(0.5, 0.06, 0.02), 0);
        lp.Box(V(doorX + 0.35, 1.45, -hd - 0.1), V(0.06, 0.06, 0.04), 0);
        lp.Col(STONE);
        lp.Box(V(doorX, 0.18, -hd - 0.45), V(1.5, 0.36, 0.6), 0.04);
        lp.Box(V(doorX, 0.5, -hd - 0.22), V(1.4, 0.3, 0.4), 0.04);
        // 창문 (1층 1개, 2층 앞뒤 2~3개, 옆 1개)
        MT_Window(lp, V(winX, 0.7 + gH * 0.55, -hd - 0.03), 1.0f, 0.75f, true, thatch ? CLOTHBLUE : DARKGREEN);
        float zU = -(hd + 0.15f) - 0.04f;
        var ups = w > 8.5f ? new[] { -uw * 0.3f, 0f, uw * 0.3f } : new[] { -uw * 0.25f, uw * 0.25f };
        foreach (var x in ups)
        {
            MT_Window(lp, V(x, yG + hU * 0.58, zU), 0.8f, 0.7f, x != 0f, thatch ? CLOTHBLUE : DARKGREEN);
            MT_Window(lp, V(x, yG + hU * 0.58, -zU), 0.8f, 0.7f, false, 0, true);
        }
        foreach (var sx in new[] { -1, 1 })
        {
            lp.Push(V(sx * (hw + 0.19), yG + hU * 0.58, 0), V(0, sx * 90, 0), Vector3.one);
            MT_Window(lp, Vector3.zero, 0.7f, 0.65f, false, 0, true);
            lp.Pop();
        }
        // 박공벽 (삼각형) + 버팀목
        float rd = (d + 0.8f) / 2, rl = w + 0.6f;
        foreach (var sx in new[] { -1, 1 })
        {
            float x0 = sx * (hw + 0.06f), x1 = sx * (hw + 0.16f);
            lp.Col(plaster);
            lp.Loft(new[]
            {
                new[] { V(x0, wallH, -hd - 0.15), V(x0, wallH, hd + 0.15), V(x0, wallH + roofH - 0.15, 0) },
                new[] { V(x1, wallH, -hd - 0.15), V(x1, wallH, hd + 0.15), V(x1, wallH + roofH - 0.15, 0) },
            });
            lp.Col(TIMBER);
            lp.Box(V(sx * (hw + 0.18), wallH + (roofH - 0.2) / 2, 0), V(0.06, roofH - 0.2, 0.14), 0);
            lp.Box(V(sx * (hw + 0.18), wallH + 0.7, 0), V(0.06, 0.12, d * 0.55), 0);
        }
        // 지붕: 두 장의 경사판 (윗면 = 기존 지붕 면)
        float L = Mathf.Sqrt(rd * rd + roofH * roofH), a = Mathf.Atan2(roofH, rd) * Mathf.Rad2Deg;
        float th = thatch ? 0.38f : 0.22f;
        int rc = thatch ? THATCH : ROOFTILE;
        foreach (var sz in new[] { -1, 1 })
        {
            var cen = V(0, wallH + roofH / 2 - rd / L * th / 2, sz * (rd / 2 - roofH / L * th / 2));
            var dir = new Vector3(0, -roofH, sz * rd).normalized; // 처마 쪽
            cen += dir * 0.12f;
            lp.Push(cen, V(sz * a, 0, 0), Vector3.one);
            lp.Col(rc);
            lp.Box(Vector3.zero, V(rl + (thatch ? 0.25 : 0.1), th, L + 0.3), thatch ? 0.08 : 0.02);
            if (!thatch)
            {
                lp.Col(MAROON);
                for (float t = -L / 2 + 0.2f; t < L / 2 + 0.05f; t += 0.45f)
                    lp.Box(V(0, th / 2 + 0.015, -sz * t), V(rl + 0.1, 0.05, 0.07), 0);
            }
            else
            {
                lp.Col(STRAW);
                lp.Box(V(0, -th / 2 + 0.05, sz * (L / 2 + 0.12)), V(rl + 0.3, 0.12, 0.12), 0.04);
            }
            lp.Pop();
        }
        lp.Col(thatch ? STRAW : MAROON);
        lp.CylX(V(0, wallH + roofH + 0.02, 0), thatch ? 0.26 : 0.16, rl + 0.15, 6);
        // 굴뚝
        lp.Col(STONE);
        lp.Box(V(chimX, wallH + roofH * 0.55, 1.1), V(0.8, roofH * 1.1 + 1.0, 0.8), 0.03);
        lp.Col(DARKSTONE);
        lp.Box(V(chimX, wallH + roofH * 1.1 + 0.55, 1.1), V(0.95, 0.15, 0.95), 0.02);
        lp.Col(BLACK);
        lp.Box(V(chimX, wallH + roofH * 1.1 + 0.62, 1.1), V(0.5, 0.02, 0.5), 0);
    }

    static void MT_Window(LP lp, Vector3 c, float w, float h, bool flowers, int shutter, bool back = false)
    {
        float zs = back ? 1f : -1f;
        lp.Col(GLASSDARK);
        lp.Box(c, V(w, h, 0.06), 0);
        lp.Col(WARM);
        lp.Box(c + V(0, 0, zs * 0.005), V(w * 0.8, h * 0.8, 0.06), 0);
        lp.Col(TIMBER);
        lp.Box(c + V(0, 0, zs * 0.04), V(0.07, h, 0.04), 0);
        lp.Box(c + V(0, 0, zs * 0.04), V(w, 0.07, 0.04), 0);
        lp.Box(c + V(0, -h / 2 - 0.05, zs * 0.06), V(w + 0.2, 0.1, 0.14), 0);
        lp.Box(c + V(0, h / 2 + 0.05, zs * 0.04), V(w + 0.15, 0.1, 0.1), 0);
        if (shutter != 0)
        {
            lp.Col(shutter);
            foreach (var s in new[] { -1, 1 })
            {
                lp.Push(c + V(s * (w / 2 + 0.22), 0, zs * 0.12), V(0, s * 25, 0), Vector3.one);
                lp.Box(Vector3.zero, V(w * 0.48, h, 0.05), 0.01);
                lp.Pop();
            }
        }
        if (flowers)
        {
            lp.Col(WOODDARK);
            lp.Box(c + V(0, -h / 2 - 0.2, zs * 0.18), V(w, 0.2, 0.25), 0.02);
            int[] fc = { RED, PINK, YELLOW, RED, PURPLE };
            for (int i = 0; i < 5; i++)
            {
                lp.Col(i % 2 == 0 ? LEAF : DARKGREEN);
                lp.Sphere(c + V(-w / 2 + 0.12 + i * (w - 0.24) / 4, -h / 2 - 0.06, zs * 0.18), 0.1, 0.08, 0.1, 5, 3);
                lp.Col(fc[i]);
                lp.Sphere(c + V(-w / 2 + 0.12 + i * (w - 0.24) / 4, -h / 2 + 0.0, zs * 0.22), 0.05, 0.05, 0.05, 5, 3);
            }
        }
    }

    // ==================================================================
    // 사람 (키 약 1.75m, 정면 = -Z)
    // ==================================================================
    static void MT_Body(LP lp, int legs, int torso, int arms, bool skirt = false, int boots = LEATHERDARK)
    {
        if (skirt)
        {
            lp.Col(legs);
            lp.FrustumOct(V(0, 0.02, 0), 0.3, 0.27, 0.2, 0.16, 0.85);
        }
        else
        {
            lp.Col(boots);
            lp.Box(V(-0.1, 0.07, -0.03), V(0.14, 0.14, 0.24), 0.03);
            lp.Box(V(0.1, 0.07, -0.03), V(0.14, 0.14, 0.24), 0.03);
            lp.Col(legs);
            lp.Frustum4(V(-0.1, 0.12, 0), 0.12, 0.13, 0.15, 0.16, 0.72);
            lp.Frustum4(V(0.1, 0.12, 0), 0.12, 0.13, 0.15, 0.16, 0.72);
        }
        lp.Col(torso);
        lp.FrustumOct(V(0, 0.8, 0), 0.2, 0.13, 0.24, 0.15, 0.56);
        lp.Col(LEATHERDARK);
        lp.FrustumOct(V(0, 0.86, 0), 0.205, 0.135, 0.21, 0.138, 0.06);
        foreach (var s in new[] { -1, 1 })
        {
            lp.Push(V(s * 0.28, 1.33, 0), V(0, 0, s * 7), Vector3.one);
            lp.Col(arms);
            lp.Frustum4(V(0, -0.5, 0), 0.09, 0.1, 0.12, 0.12, 0.52);
            lp.Col(SKIN);
            lp.Sphere(V(0, -0.55, 0), 0.055, 0.06, 0.055, 6, 3);
            lp.Pop();
        }
        lp.Col(SKIN);
        lp.Cyl(V(0, 1.35, 0), 0.06, 0.1, 6);
        lp.Sphere(V(0, 1.54, 0), 0.12, 0.13, 0.12, 8, 5);
        lp.Col(BLACK);
        lp.Box(V(-0.045, 1.56, -0.115), V(0.025, 0.025, 0.01), 0);
        lp.Box(V(0.045, 1.56, -0.115), V(0.025, 0.025, 0.01), 0);
    }

    static void MT_KiteShield(LP lp, Vector3 pos, float yaw, int col)
    {
        lp.Push(pos, V(0, yaw, 0), Vector3.one);
        lp.Col(col);
        lp.PolyZ(new[] { P2(-0.22, 0.26), P2(0.22, 0.26), P2(0.21, -0.05), P2(0, -0.45), P2(-0.21, -0.05) }, -0.02, 0.02);
        lp.Col(GOLD);
        lp.Box(V(0, 0.02, -0.025), V(0.06, 0.4, 0.01), 0);
        lp.Box(V(0, 0.08, -0.025), V(0.3, 0.06, 0.01), 0);
        lp.Pop();
    }

    static void MT_Spearman(LP lp, int tabard)
    {
        MT_Body(lp, GREY, GREY, GREY);
        lp.Col(tabard);
        lp.Box(V(0, 1.02, -0.15), V(0.32, 0.62, 0.02), 0.005);
        lp.Box(V(0, 1.02, 0.15), V(0.32, 0.62, 0.02), 0.005);
        lp.Col(GOLD);
        lp.Box(V(0, 1.1, -0.162), V(0.06, 0.3, 0.004), 0);
        lp.Col(IRON);
        lp.FrustumOct(V(0, 1.59, 0), 0.135, 0.135, 0.1, 0.1, 0.12);
        lp.Cyl(V(0, 1.6, 0), 0.21, 0.025, 10);
        lp.Col(WOODDARK);
        lp.Cyl(V(0.33, 0.02, -0.06), 0.022, 2.5, 6);
        lp.Col(IRON);
        lp.Cone(V(0.33, 2.52, -0.06), 0.045, 0.24, 4);
        MT_KiteShield(lp, V(-0.38, 1.0, -0.06), -55, tabard);
    }

    static void MT_Archer(LP lp)
    {
        MT_Body(lp, BROWN, DARKGREEN, DARKGREEN);
        lp.Col(DARKGREEN);
        lp.Push(V(0, 1.55, 0.03), V(22, 0, 0), Vector3.one);
        lp.Cone(Vector3.zero, 0.15, 0.32, 7);
        lp.Pop();
        lp.Box(V(0, 1.38, 0.02), V(0.36, 0.08, 0.3), 0.02);
        // 활 (왼손)
        lp.Col(WOODDARK);
        var rings = new List<Vector3[]>();
        for (int i = 0; i <= 6; i++)
        {
            float t = i / 6f;
            float r = Mathf.Lerp(0.012f, 0.022f, Mathf.Sin(t * Mathf.PI));
            rings.Add(RN(6, r, r, V(-0.38, 0.5 + t * 1.15, -0.05 - 0.16 * Mathf.Sin(t * Mathf.PI))));
        }
        lp.Loft(rings);
        lp.Col(BEIGE);
        lp.Box(V(-0.38, 1.075, -0.05), V(0.006, 1.15, 0.006), 0);
        // 화살통 (등)
        lp.Push(V(0.08, 1.1, 0.17), V(-12, 0, 18), Vector3.one);
        lp.Col(LEATHER);
        lp.Cyl(V(0, -0.25, 0), 0.07, 0.5, 7);
        lp.Col(WHITE);
        for (int i = 0; i < 3; i++) lp.Box(V(-0.025 + i * 0.025, 0.3, 0), V(0.012, 0.12, 0.03), 0);
        lp.Pop();
    }

    static void MT_Knight(LP lp, int tabard)
    {
        MT_Body(lp, CHROME, CHROME, CHROME, false, IRON);
        lp.Col(MAROON);
        lp.Box(V(0, 0.95, 0.17), V(0.46, 0.85, 0.03), 0.01);
        lp.Col(tabard);
        lp.Box(V(0, 1.02, -0.155), V(0.34, 0.66, 0.02), 0.005);
        lp.Col(GOLD);
        lp.Box(V(0, 1.08, -0.168), V(0.07, 0.36, 0.004), 0);
        lp.Box(V(0, 1.14, -0.168), V(0.24, 0.07, 0.004), 0);
        lp.Col(CHROME);
        lp.Box(V(0, 1.55, 0), V(0.25, 0.3, 0.26), 0.03);
        lp.Col(BLACK);
        lp.Box(V(0, 1.58, -0.131), V(0.18, 0.025, 0.006), 0);
        lp.Col(RED);
        lp.Push(V(0, 1.72, 0.03), V(-20, 0, 0), Vector3.one);
        lp.Sphere(V(0, 0.07, 0), 0.04, 0.11, 0.07, 6, 3);
        lp.Pop();
        // 칼 (오른손, 아래로)
        lp.Col(CHROME);
        lp.Box(V(0.33, 0.5, -0.09), V(0.05, 0.75, 0.012), 0.004);
        lp.Col(GOLD);
        lp.Box(V(0.33, 0.9, -0.09), V(0.2, 0.035, 0.035), 0.005);
        lp.Col(LEATHERDARK);
        lp.Box(V(0.33, 0.99, -0.09), V(0.035, 0.15, 0.035), 0);
        lp.Col(GOLD);
        lp.Sphere(V(0.33, 1.08, -0.09), 0.03, 0.03, 0.03, 6, 3);
        MT_KiteShield(lp, V(-0.38, 1.0, -0.06), -50, tabard);
    }

    static void MT_Peasant(LP lp, int tunic)
    {
        MT_Body(lp, BROWN, tunic, tunic);
        lp.Col(THATCH);
        lp.Cyl(V(0, 1.63, 0), 0.25, 0.025, 10);
        lp.Cone(V(0, 1.65, 0), 0.13, 0.16, 8);
    }

    static void MT_Woman(LP lp, int dress)
    {
        MT_Body(lp, dress, dress, dress, true);
        lp.Col(WHITE);
        lp.Box(V(0, 0.75, -0.2), V(0.3, 0.7, 0.02), 0.01);
        lp.Sphere(V(0, 1.6, 0.015), 0.135, 0.1, 0.135, 8, 4);
        lp.Col(BROWN);
        lp.Sphere(V(0, 1.42, 0.1), 0.1, 0.12, 0.06, 6, 3);
    }

    static void MT_Merchant(LP lp)
    {
        MT_Body(lp, BROWN, RED, RED);
        lp.Col(RED);
        lp.Sphere(V(0, 1.0, -0.06), 0.22, 0.2, 0.17, 8, 4);
        lp.Col(CLOTHBLUE);
        lp.Cyl(V(0, 1.63, 0), 0.15, 0.08, 8);
        lp.Sphere(V(0.04, 1.71, 0.04), 0.12, 0.05, 0.12, 6, 3);
    }

    static void MT_Smith(LP lp)
    {
        MT_Body(lp, BROWN, BEIGE, BEIGE);
        lp.Col(LEATHER);
        lp.Box(V(0, 0.9, -0.17), V(0.36, 0.95, 0.02), 0.01);
        lp.Col(WOOD);
        lp.Push(V(0.32, 0.8, -0.1), V(-70, 0, 0), Vector3.one);
        lp.Cyl(V(0, 0, 0), 0.02, 0.45, 5);
        lp.Col(IRON);
        lp.Box(V(0, 0.45, 0), V(0.16, 0.08, 0.08), 0.01);
        lp.Pop();
    }

    static void MT_Duck(LP lp)
    {
        lp.Col(WHITE);
        lp.Sphere(V(0, 0.08, 0), 0.13, 0.09, 0.2, 7, 4);
        lp.Cone(V(0, 0.1, 0.17), 0.06, 0.1, 5);
        lp.Col(DARKGREEN);
        lp.Sphere(V(0, 0.25, -0.15), 0.07, 0.075, 0.07, 6, 3);
        lp.Col(ORANGE);
        lp.Box(V(0, 0.24, -0.23), V(0.05, 0.02, 0.07), 0.005);
    }

    // ==================================================================
    // 건물·소품
    // ==================================================================
    static void MT_Well(LP lp)
    {
        lp.Col(STONE);
        lp.FrustumOct(V(0, 0, 0), 0.95, 0.95, 0.9, 0.9, 0.85);
        lp.Col(DARKSTONE);
        for (int i = 0; i < 10; i++)
        {
            lp.Push(V(0, 0.18 + (i % 3) * 0.24, 0), V(0, i * 37, 0), Vector3.one);
            lp.Box(V(0, 0, 0.9), V(0.38, 0.18, 0.1), 0.02);
            lp.Pop();
        }
        lp.Col(STONEDARK);
        lp.Cyl(V(0, 0.85, 0), 0.98, 0.1, 8);
        lp.Col(GLASSDARK);
        lp.Cyl(V(0, 0.95, 0), 0.75, 0.01, 8);
        lp.Col(WOOD);
        lp.Box(V(-0.85, 1.65, 0), V(0.14, 1.6, 0.14), 0.02);
        lp.Box(V(0.85, 1.65, 0), V(0.14, 1.6, 0.14), 0.02);
        lp.Col(WOODDARK);
        lp.CylX(V(0, 1.95, 0), 0.07, 1.9, 6);
        lp.Box(V(1.0, 1.85, 0), V(0.05, 0.25, 0.05), 0);
        lp.Col(BEIGE);
        lp.Box(V(0, 1.55, 0), V(0.02, 0.8, 0.02), 0);
        lp.Col(WOOD);
        lp.Frustum(V(0, 1.05, 0), 0.12, 0.15, 0.2, 7);
        lp.Col(THATCH);
        lp.Loft(new[]
        {
            new[] { V(-1.15, 2.4, -0.85), V(-1.15, 2.4, 0.85), V(-1.15, 3.0, 0) },
            new[] { V(1.15, 2.4, -0.85), V(1.15, 2.4, 0.85), V(1.15, 3.0, 0) },
        });
    }

    static void MT_Stall(LP lp, int c1, int c2, int goods)
    {
        lp.Col(WOOD);
        lp.Box(V(0, 0.45, 0), V(2.2, 0.9, 0.9), 0.04);
        lp.Col(WOODDARK);
        for (int i = 0; i < 4; i++) lp.Box(V(-0.85 + i * 0.57, 0.45, -0.46), V(0.06, 0.85, 0.03), 0);
        lp.Box(V(0, 0.91, 0), V(2.3, 0.05, 1.0), 0.01);
        foreach (var x in new[] { -1.05, 1.05 })
        {
            lp.Box(V(x, 1.15, -0.42), V(0.1, 2.3, 0.1), 0.01);
            lp.Box(V(x, 1.3, 0.42), V(0.1, 2.6, 0.1), 0.01);
        }
        // 줄무늬 천막 (앞으로 기울어짐)
        lp.Push(V(0, 2.45, 0), V(-14, 0, 0), Vector3.one);
        for (int i = 0; i < 6; i++)
        {
            lp.Col(i % 2 == 0 ? c1 : c2);
            lp.Box(V(-1.25 + 0.2 + i * 0.42, 0, 0), V(0.42, 0.04, 1.5), 0);
        }
        for (int i = 0; i < 6; i++)
        {
            lp.Col(i % 2 == 0 ? c1 : c2);
            lp.Box(V(-1.25 + 0.2 + i * 0.42, -0.12, -0.75), V(0.42, 0.22, 0.03), 0);
        }
        lp.Pop();
        // 물건
        int[][] sets = { new[] { RED, LIME, YELLOW }, new[] { ORANGE, BEIGE, RED }, new[] { BEIGE, BROWN, STRAW }, new[] { PURPLE, GREEN, ORANGE } };
        var set = sets[goods % sets.Length];
        for (int b = 0; b < 3; b++)
        {
            float x = -0.7f + b * 0.7f;
            lp.Col(WOODDARK);
            lp.Box(V(x, 1.0, 0), V(0.55, 0.14, 0.5), 0.02);
            lp.Col(set[b]);
            for (int k = 0; k < 6; k++)
                lp.Sphere(V(x - 0.17 + (k % 3) * 0.17, 1.1, -0.1 + (k / 3) * 0.2), 0.08, 0.07, 0.08, 6, 3);
        }
    }

    static void MT_Smithy(LP lp)
    {
        lp.Col(DARKSTONE);
        lp.Box(V(0, 0.05, 0), V(4.2, 0.1, 3.2), 0);
        lp.Col(TIMBER);
        foreach (var x in new[] { -1.95, 1.95 })
        foreach (var z in new[] { -1.45, 1.45 })
            lp.Box(V(x, 1.45, z), V(0.18, 2.9, 0.18), 0.02);
        lp.Col(STONE);
        lp.Box(V(0, 0.6, 1.45), V(4.0, 1.2, 0.3), 0.03);
        lp.Push(V(0, 2.95, 0), V(-12, 0, 0), Vector3.one);
        lp.Col(ROOFTILE);
        lp.Box(Vector3.zero, V(4.6, 0.16, 3.6), 0.02);
        lp.Col(MAROON);
        for (float t = -1.6f; t < 1.7f; t += 0.45f) lp.Box(V(0, 0.1, t), V(4.6, 0.05, 0.07), 0);
        lp.Pop();
        // 화로 + 굴뚝
        lp.Col(DARKSTONE);
        lp.Box(V(-1.1, 0.5, 0.7), V(1.4, 1.0, 1.2), 0.05);
        lp.Col(EMBER);
        lp.Box(V(-1.1, 1.02, 0.65), V(0.9, 0.05, 0.7), 0);
        lp.Col(FLAME);
        lp.Cone(V(-1.25, 1.03, 0.6), 0.15, 0.3, 5);
        lp.Cone(V(-0.95, 1.03, 0.75), 0.12, 0.22, 5);
        lp.Col(STONE);
        lp.Frustum4(V(-1.1, 1.0, 1.05), 1.0, 0.7, 0.55, 0.45, 2.9);
        lp.Col(BLACK);
        lp.Box(V(-1.1, 3.91, 1.05), V(0.35, 0.02, 0.3), 0);
        // 모루
        lp.Col(WOODDARK);
        lp.Cyl(V(0.6, 0.1, -0.3), 0.25, 0.5, 8);
        lp.Col(IRON);
        lp.Box(V(0.6, 0.66, -0.3), V(0.5, 0.14, 0.2), 0.02);
        lp.Box(V(0.6, 0.56, -0.3), V(0.22, 0.12, 0.15), 0);
        lp.ConeX(V(0.85, 0.66, -0.3), 0.07, 0.2, 5);
        // 숫돌, 무기 걸이
        lp.Col(STONE);
        lp.CylZ(V(1.4, 0.55, 0.6), 0.38, 0.12, 10);
        lp.Col(WOOD);
        lp.Box(V(1.4, 0.3, 0.6), V(0.5, 0.06, 0.3), 0);
        lp.Col(WOODDARK);
        lp.Box(V(0.3, 1.6, 1.25), V(1.6, 0.08, 0.08), 0);
        lp.Col(CHROME);
        for (int i = 0; i < 4; i++) lp.Box(V(-0.3 + i * 0.4, 1.15, 1.22), V(0.06, 0.8, 0.015), 0.005);
    }

    static void MT_Windmill(LP lp)
    {
        lp.Col(STONE);
        lp.Frustum(V(0, 0, 0), 2.35, 2.25, 0.7, 8);
        lp.Col(PLASTER);
        lp.FrustumOct(V(0, 0.7, 0), 2.2, 2.2, 1.6, 1.6, 6.3);
        lp.Col(TIMBER);
        lp.Frustum(V(0, 3.6, 0), 1.96, 1.96, 0.15, 8);
        lp.Col(WOODDARK);
        lp.PolyZArch(-2.12, -2.0, 0, 0.7, Arch(0.9, 1.4, 0.35));
        lp.Col(GLASSDARK);
        lp.Box(V(0, 4.6, -1.78), V(0.5, 0.6, 0.06), 0);
        lp.Box(V(1.8, 2.4, 0), V(0.06, 0.6, 0.5), 0);
        lp.Col(THATCH);
        lp.Cone(V(0, 7.0, 0), 1.95, 2.6, 8);
        lp.Col(WOODDARK);
        lp.CylZ(V(0, 7.3, -1.8), 0.25, 0.8, 8);
        lp.Push(V(0, 7.3, -2.25), V(0, 0, 18), Vector3.one);
        for (int k = 0; k < 4; k++)
        {
            lp.Push(Vector3.zero, V(0, 0, k * 90), Vector3.one);
            lp.Col(WOODDARK);
            lp.Box(V(0, 2.5, 0), V(0.14, 5.0, 0.1), 0.01);
            lp.Col(CANVAS);
            lp.Box(V(0.42, 3.0, 0.03), V(0.7, 3.6, 0.03), 0);
            lp.Col(WOOD);
            for (float y = 1.3f; y < 4.9f; y += 0.6f) lp.Box(V(0.42, y, 0.0), V(0.78, 0.05, 0.05), 0);
            lp.Box(V(0.78, 3.0, 0.0), V(0.05, 3.6, 0.05), 0);
            lp.Pop();
        }
        lp.Pop();
    }

    static void MT_HayRound(LP lp)
    {
        lp.Col(STRAW);
        lp.CylX(V(0, 0.6, 0), 0.6, 1.2, 10);
        lp.Col(THATCH);
        lp.CylX(V(-0.61, 0.6, 0), 0.45, 0.02, 10);
        lp.CylX(V(0.61, 0.6, 0), 0.45, 0.02, 10);
    }

    static void MT_HayBlock(LP lp)
    {
        lp.Col(STRAW);
        lp.Box(V(0, 0.27, 0), V(1.0, 0.54, 0.6), 0.04);
        lp.Col(THATCH);
        lp.Box(V(-0.25, 0.27, 0), V(0.04, 0.56, 0.62), 0);
        lp.Box(V(0.25, 0.27, 0), V(0.04, 0.56, 0.62), 0);
    }

    static void MT_Haystack(LP lp)
    {
        lp.Col(THATCH);
        lp.Sphere(V(0, 0.6, 0), 1.3, 1.1, 1.3, 8, 4);
        lp.Col(STRAW);
        lp.Cone(V(0, 1.4, 0), 0.8, 0.9, 8);
        lp.Col(WOODDARK);
        lp.Cyl(V(0, 1.9, 0), 0.04, 0.7, 5);
    }

    static void MT_Barrel(LP lp)
    {
        lp.Col(WOOD);
        lp.Loft(new[] { RN(10, 0.3, 0.3, V(0, 0, 0)), RN(10, 0.36, 0.36, V(0, 0.45, 0)), RN(10, 0.3, 0.3, V(0, 0.9, 0)) });
        lp.Col(IRON);
        lp.Frustum(V(0, 0.13, 0), 0.325, 0.34, 0.06, 10);
        lp.Frustum(V(0, 0.71, 0), 0.34, 0.325, 0.06, 10);
        lp.Col(WOODDARK);
        lp.Cyl(V(0, 0.9, 0), 0.28, 0.01, 10);
    }

    static void MT_Crate(LP lp)
    {
        lp.Col(WOOD);
        lp.Box(V(0, 0.35, 0), V(0.7, 0.7, 0.7), 0.02);
        lp.Col(WOODDARK);
        foreach (var s in new[] { -1, 1 })
        {
            lp.Box(V(0, 0.35, s * 0.355), V(0.72, 0.08, 0.02), 0);
            lp.Box(V(s * 0.355, 0.35, 0), V(0.02, 0.08, 0.72), 0);
            lp.Box(V(0, 0.68, s * 0.355), V(0.72, 0.06, 0.02), 0);
            lp.Box(V(0, 0.03, s * 0.355), V(0.72, 0.06, 0.02), 0);
        }
    }

    static void MT_Sack(LP lp)
    {
        lp.Col(CANVAS);
        lp.Sphere(V(0, 0.3, 0), 0.28, 0.32, 0.24, 7, 4);
        lp.Cone(V(0, 0.55, 0), 0.1, 0.15, 6);
        lp.Col(BROWN);
        lp.Cyl(V(0, 0.58, 0), 0.06, 0.03, 6);
    }

    static void MT_Fence(LP lp, int len)
    {
        var r = new System.Random(len * 31 + 7);
        lp.Col(WOODDARK);
        for (int i = 0; i <= len; i++)
        {
            lp.Push(V(i * 1.25 * len / (float)len, 0, 0), V((r.NextDouble() - 0.5) * 8, 0, (r.NextDouble() - 0.5) * 8), Vector3.one);
            lp.Box(V(0, 0.55, 0), V(0.12, 1.1, 0.12), 0.02);
            lp.Pop();
        }
        lp.Col(WOOD);
        float L = len * 1.25f;
        lp.Box(V(L / 2, 0.45, 0), V(L, 0.08, 0.06), 0);
        lp.Box(V(L / 2, 0.85, 0), V(L, 0.08, 0.06), 0);
    }

    static void MT_StoneWall(LP lp, int len)
    {
        var r = new System.Random(len * 13 + 1);
        float x = 0;
        while (x < len)
        {
            float w = (float)(0.5 + r.NextDouble() * 0.4);
            lp.Col(r.NextDouble() < 0.5 ? STONE : DARKSTONE);
            lp.Box(V(x + w / 2, 0.22, 0), V(w, 0.44, 0.55), 0.05);
            float w2 = w * 0.8f;
            lp.Col(r.NextDouble() < 0.5 ? STONE : STONEDARK);
            lp.Box(V(x + w / 2 + (r.NextDouble() - 0.5) * 0.1, 0.62, 0), V(w2, 0.36, 0.5), 0.05);
            x += w + 0.02f;
        }
    }

    static void MT_Torch(LP lp)
    {
        lp.Col(WOODDARK);
        lp.Box(V(0, 1.1, 0), V(0.14, 2.2, 0.14), 0.02);
        lp.Col(IRON);
        lp.Frustum(V(0, 2.2, 0), 0.12, 0.2, 0.18, 6);
        lp.Col(FLAME);
        lp.Cone(V(0, 2.36, 0), 0.15, 0.42, 6);
        lp.Col(YELLOW);
        lp.Cone(V(0, 2.36, 0), 0.08, 0.3, 5);
    }

    static void MT_Banner(LP lp, int col)
    {
        lp.Col(WOODDARK);
        lp.Cyl(V(0, 0, 0), 0.05, 4.0, 6);
        lp.Col(GOLD);
        lp.Sphere(V(0, 4.05, 0), 0.08, 0.08, 0.08, 6, 3);
        lp.Box(V(0.6, 3.9, 0), V(1.25, 0.06, 0.06), 0);
        lp.Col(col);
        lp.PolyZ(new[] { P2(0.06, 3.88), P2(1.2, 3.88), P2(1.2, 2.65), P2(0.63, 2.95), P2(0.06, 2.65) }, -0.015, 0.015);
        lp.Col(GOLD);
        lp.Box(V(0.63, 3.4, -0.02), V(0.3, 0.3, 0.01), 0);
    }

    static void MT_Signpost(LP lp)
    {
        lp.Col(WOODDARK);
        lp.Box(V(0, 1.1, 0), V(0.12, 2.2, 0.12), 0.02);
        lp.Col(WOOD);
        lp.PolyZ(new[] { P2(0.05, 1.95), P2(0.85, 1.95), P2(1.0, 1.8), P2(0.85, 1.65), P2(0.05, 1.65) }, -0.03, 0.03);
        lp.Push(V(0, 0, 0), V(0, 120, 0), Vector3.one);
        lp.PolyZ(new[] { P2(0.05, 1.55), P2(0.75, 1.55), P2(0.9, 1.4), P2(0.75, 1.25), P2(0.05, 1.25) }, -0.03, 0.03);
        lp.Pop();
    }

    static void MT_Bench(LP lp)
    {
        lp.Col(WOOD);
        lp.Box(V(0, 0.45, 0), V(1.6, 0.08, 0.4), 0.02);
        lp.Col(WOODDARK);
        lp.Box(V(-0.65, 0.22, 0), V(0.1, 0.44, 0.35), 0);
        lp.Box(V(0.65, 0.22, 0), V(0.1, 0.44, 0.35), 0);
    }

    static void MT_Oak(LP lp)
    {
        lp.Col(WOODDARK);
        lp.Frustum(V(0, 0, 0), 0.38, 0.22, 2.8, 7);
        lp.Push(V(0, 2.2, 0), V(0, 0, 35), Vector3.one);
        lp.Frustum(V(0, 0, 0), 0.14, 0.08, 1.3, 5);
        lp.Pop();
        lp.Col(LEAF);
        lp.Sphere(V(0, 3.7, 0), 1.8, 1.5, 1.8, 8, 4);
        lp.Col(DARKGREEN);
        lp.Sphere(V(1.1, 3.3, 0.5), 1.2, 1.0, 1.2, 7, 4);
        lp.Col(MOSS);
        lp.Sphere(V(-0.9, 3.4, -0.6), 1.3, 1.1, 1.2, 7, 4);
        lp.Col(LEAF);
        lp.Sphere(V(0.2, 4.7, 0.2), 1.2, 1.0, 1.2, 7, 4);
    }

    static void MT_Pine(LP lp)
    {
        lp.Col(WOODDARK);
        lp.Cyl(V(0, 0, 0), 0.25, 1.6, 6);
        int[] c = { DARKGREEN, GREEN, DARKGREEN, GREEN };
        float[] y = { 1.0f, 2.4f, 3.6f, 4.7f }, r = { 1.9f, 1.5f, 1.1f, 0.7f }, h = { 2.4f, 2.2f, 2.0f, 1.7f };
        for (int i = 0; i < 4; i++) { lp.Col(c[i]); lp.Cone(V(0, y[i], 0), r[i], h[i], 8); }
    }

    static void MT_Bush(LP lp)
    {
        lp.Col(LEAF);
        lp.Sphere(V(0, 0.4, 0), 0.7, 0.55, 0.7, 7, 4);
        lp.Col(DARKGREEN);
        lp.Sphere(V(0.5, 0.3, 0.3), 0.5, 0.4, 0.5, 6, 3);
        lp.Col(MOSS);
        lp.Sphere(V(-0.45, 0.32, -0.2), 0.5, 0.4, 0.45, 6, 3);
    }

    static void MT_Rock(LP lp)
    {
        lp.Col(DARKSTONE);
        lp.Sphere(V(0, 0.15, 0), 0.65, 0.5, 0.55, 5, 3);
        lp.Col(STONE);
        lp.Sphere(V(0.55, 0.1, 0.3), 0.35, 0.28, 0.3, 5, 3);
    }

    static void MT_Rowboat(LP lp)
    {
        lp.Col(WOOD);
        Hull(lp, 3.2, 0.62, 0.42, 0.0);
        lp.Col(WOODDARK);
        lp.Box(V(-0.5, 0.36, 0), V(0.25, 0.05, 1.0), 0);
        lp.Box(V(0.5, 0.36, 0), V(0.25, 0.05, 0.9), 0);
        foreach (var s in new[] { -1, 1 })
        {
            lp.Push(V(0.0, 0.42, s * 0.62), V(0, s * 15, s * -12), Vector3.one);
            lp.Box(V(0, 0, s * 0.7), V(0.06, 0.05, 1.6), 0);
            lp.Box(V(0, -0.02, s * 1.45), V(0.04, 0.2, 0.4), 0);
            lp.Pop();
        }
    }
}
