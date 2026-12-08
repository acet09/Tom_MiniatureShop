using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Miniature;

/// <summary>
/// 가게 밖 거리 품질 올리기 (1204). 로우폴리 느낌은 유지하면서 좀 더 현실적으로.
///  1) 자동차: ithappy Cartoon City FREE 차로 교체 (원래 차는 끔)
///  2) 가로수: 줄기·가지 + 여러 덩어리 잎(면이 각진 로우폴리)으로 새로 만듦, 3종 (원래 나무는 끔)
///  3) 가게 건물(Shop_*): 벽돌/회벽 벽, 창틀·창살·상인방, 모서리 기둥, 밑단 받침, 배수관, 창가 화분, 문 앞 계단·벽등, 옥상 실외기·굴뚝
/// 되돌리기 메뉴로 원래대로. 태신 영역·미니어처는 건드리지 않음.
/// </summary>
public static class StreetUpgradeBuilder
{
    const string Root = "--STREET (주변 번화가)--";
    const string Tag = "UP (1204)";
    const string Dir = "Assets/_Miniature/Street";
    const string CC = "Assets/ithappy/Cartoon_City_Free/Prefabs/Cars/";

    [MenuItem("Tools/Miniature/용성 품질/Apply Street Upgrade (차·가로수·가게 정면)")]
    public static void Apply()
    {
        Revert(false);
        var st = GameObject.Find(Root);
        if (!st) { Debug.LogError("[StreetUp] " + Root + " 없음"); return; }
        Directory.CreateDirectory(Dir + "/Meshes"); Directory.CreateDirectory(Dir + "/Materials"); Directory.CreateDirectory(Dir + "/Textures");
        int cars = Cars(st.transform.Find("Cars (주차된 차)"));
        int trees = Trees(st.transform.Find("Props (가로등·나무·벤치)"));
        int shops = Shops(st.transform.Find("Shops (상점)"));
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(st.scene);
        Debug.Log("[StreetUp] 차 " + cars + " · 가로수 " + trees + " · 가게 정면 " + shops);
    }

    [MenuItem("Tools/Miniature/용성 품질/Revert Street Upgrade (원래대로)")]
    public static void RevertMenu() => Revert(true);

    static void Revert(bool log)
    {
        var st = GameObject.Find(Root); if (!st) return;
        int n = 0;
        foreach (var t in st.GetComponentsInChildren<Transform>(true))
        {
            if (!t || t.name != Tag) continue;
            var parent = t.parent;
            Object.DestroyImmediate(t.gameObject); n++;
            if (!parent) continue;
            foreach (Transform c in parent)
                if (c.name.StartsWith("Car_") || c.name.StartsWith("Tree_")) c.gameObject.SetActive(true);
        }
        foreach (var r in st.GetComponentsInChildren<StreetUpgradeRecord>(true))
        {
            var body = r.transform.Find("Body");
            if (body)
            {
                if (r.bodyMesh) body.GetComponent<MeshFilter>().sharedMesh = r.bodyMesh;
                if (r.bodyMaterials != null && r.bodyMaterials.Length > 0) body.GetComponent<MeshRenderer>().sharedMaterials = r.bodyMaterials;
            }
            if (r.windowRenderers != null)
                for (int i = 0; i < r.windowRenderers.Length; i++) if (r.windowRenderers[i]) r.windowRenderers[i].sharedMaterial = r.windowMaterials[i];
            Object.DestroyImmediate(r); n++;
        }
        if (log) { EditorSceneManager.MarkSceneDirty(st.scene); Debug.Log("[StreetUp] 되돌림 " + n); }
    }

    static Transform Group(Transform parent)
    {
        var g = new GameObject(Tag).transform;
        g.SetParent(parent, false);
        return g;
    }

    // ================================================================== 자동차
    static int Cars(Transform group)
    {
        if (!group) return 0;
        var map = new Dictionary<string, (string prefab, float len)>
        {
            { "Car_Red", ("Car_19", 4.0f) }, { "Car_Blue", ("Car_06", 3.9f) }, { "Car_Taxi", ("Car_16", 4.3f) },
            { "Car_White", ("Van", 5.0f) }, { "Car_Green", ("Car_13", 4.4f) },
        };
        var up = Group(group); int n = 0;
        foreach (Transform old in group)
        {
            if (old == up || !map.TryGetValue(old.name, out var m)) continue;
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(CC + m.prefab + ".prefab");
            if (!pf) { Debug.LogWarning("[StreetUp] 차 프리팹 없음 " + m.prefab + " (Cartoon City FREE 를 먼저 가져와야 함)"); continue; }
            var car = (GameObject)PrefabUtility.InstantiatePrefab(pf, up);
            car.name = old.name + " → " + m.prefab;
            var b = BoundsOf(car);
            float s = m.len / Mathf.Max(0.1f, b.size.z);
            float sx = Mathf.Min(s, 2.0f / Mathf.Max(0.1f, b.size.x)); // 만화처럼 넓은 차폭을 실제 비율 쪽으로
            car.transform.localScale = new Vector3(sx, s, s);
            var p = old.position;
            car.transform.SetPositionAndRotation(new Vector3(p.x, GroundY(p, group), p.z), old.rotation);
            foreach (var c in car.GetComponentsInChildren<Collider>()) c.enabled = false;
            var col = car.AddComponent<BoxCollider>(); col.center = b.center; col.size = b.size;
            old.gameObject.SetActive(false); n++;
        }
        return n;
    }

    static float GroundY(Vector3 p, Transform ignore)
    {
        float best = float.NegativeInfinity;
        foreach (var h in Physics.RaycastAll(p + Vector3.up * 5f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.transform.IsChildOf(ignore)) continue;
            if (h.point.y > best) best = h.point.y;
        }
        return float.IsNegativeInfinity(best) ? p.y : best;
    }

    static Bounds BoundsOf(GameObject g)
    {
        var rs = g.GetComponentsInChildren<Renderer>();
        var b = rs.Length > 0 ? rs[0].bounds : new Bounds(g.transform.position, Vector3.one);
        foreach (var r in rs) b.Encapsulate(r.bounds);
        b.center -= g.transform.position;
        return b;
    }

    // ================================================================== 가로수
    static int Trees(Transform group)
    {
        if (!group) return 0;
        var bark = Mat("M_SU_Bark", new Color(0.36f, 0.26f, 0.19f), 0.1f);
        var leaves = new[] { Mat("M_SU_LeafDark", new Color(0.20f, 0.38f, 0.17f), 0.15f), Mat("M_SU_LeafMid", new Color(0.29f, 0.50f, 0.22f), 0.15f), Mat("M_SU_LeafLight", new Color(0.43f, 0.62f, 0.27f), 0.15f) };
        var mats = new[] { bark, leaves[0], leaves[1], leaves[2] };
        var meshes = new Mesh[3];
        for (int v = 0; v < 3; v++) meshes[v] = SaveMesh(TreeMesh(101 + v * 37), "SU_Tree_" + (char)('A' + v));
        var up = Group(group); int n = 0, i = 0;
        var olds = new List<Transform>();
        foreach (Transform c in group) if (c.name.StartsWith("Tree_")) olds.Add(c);
        foreach (var old in olds)
        {
            var t = new GameObject(old.name + " (새 가로수)");
            t.transform.SetParent(up, false);
            t.transform.SetPositionAndRotation(new Vector3(old.position.x, GroundY(old.position, group), old.position.z), Quaternion.Euler(0f, (i * 73) % 360, 0f));
            t.transform.localScale = Vector3.one * (0.95f + 0.1f * ((i * 7) % 3) / 2f);
            t.AddComponent<MeshFilter>().sharedMesh = meshes[i % 3];
            t.AddComponent<MeshRenderer>().sharedMaterials = mats;
            var cc = t.AddComponent<CapsuleCollider>(); cc.center = new Vector3(0f, 1.2f, 0f); cc.height = 2.4f; cc.radius = 0.2f;
            old.gameObject.SetActive(false); n++; i++;
        }
        return n;
    }

    /// 줄기(0) · 잎 어두움(1) · 중간(2) · 밝음(3). 면마다 정점을 따로 둬서 각진 로우폴리 음영
    static Mesh TreeMesh(int seed)
    {
        var rng = new System.Random(seed);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var subs = new List<int>[4]; for (int k = 0; k < 4; k++) subs[k] = new List<int>();
        var v = new List<Vector3>();
        // 줄기: 살짝 휘며 가늘어지는 7각기둥
        var bend = new Vector3(R(-0.15f, 0.15f), 0f, R(-0.15f, 0.15f));
        Vector3 P(float h) => new Vector3(bend.x * h * h / 7f, h, bend.z * h * h / 7f);
        var rings = new[] { (0f, 0.24f), (0.25f, 0.19f), (1.3f, 0.16f), (2.4f, 0.12f), (3.1f, 0.08f) };
        for (int k = 0; k < rings.Length - 1; k++) Prism(v, subs[0], P(rings[k].Item1), P(rings[k + 1].Item1), rings[k].Item2, rings[k + 1].Item2, 7, R(0f, 1f));
        // 가지 3~4개
        int nb = 3 + rng.Next(2);
        var tips = new List<Vector3>();
        for (int k = 0; k < nb; k++)
        {
            float a = (k + R(-0.25f, 0.25f)) / nb * Mathf.PI * 2f, h = R(1.6f, 2.3f);
            var from = P(h); var dir = new Vector3(Mathf.Cos(a), R(0.7f, 1.1f), Mathf.Sin(a)).normalized;
            var to = from + dir * R(0.9f, 1.3f);
            Prism(v, subs[0], from, to, 0.085f, 0.04f, 5, R(0f, 1f));
            tips.Add(to);
        }
        // 잎 덩어리: 가지 끝 + 위 + 사이사이
        var blobs = new List<(Vector3 c, float r)>();
        foreach (var tp in tips) blobs.Add((tp + new Vector3(0f, 0.25f, 0f), R(0.85f, 1.1f)));
        blobs.Add((P(3.3f) + new Vector3(0f, 0.45f, 0f), R(1.05f, 1.25f)));
        for (int k = 0; k < 3; k++) { float a = R(0f, Mathf.PI * 2f); blobs.Add((P(3.0f) + new Vector3(Mathf.Cos(a) * R(0.6f, 0.9f), R(-0.1f, 0.5f), Mathf.Sin(a) * R(0.6f, 0.9f)), R(0.8f, 1.0f))); }
        float minY = float.MaxValue, maxY = float.MinValue; foreach (var bl in blobs) { minY = Mathf.Min(minY, bl.c.y); maxY = Mathf.Max(maxY, bl.c.y); }
        foreach (var bl in blobs)
        {
            float t = Mathf.InverseLerp(minY, maxY, bl.c.y);
            int sub = t < 0.35f ? 1 : t < 0.75f ? 2 : 3;
            if (rng.NextDouble() < 0.25) sub = Mathf.Clamp(sub + (rng.NextDouble() < 0.5 ? -1 : 1), 1, 3);
            Blob(v, subs[sub], bl.c, bl.r, rng);
        }
        var m = new Mesh { name = "SU_Tree_" + seed };
        m.SetVertices(v); m.subMeshCount = 4;
        for (int k = 0; k < 4; k++) m.SetTriangles(subs[k], k);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static void Tri(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c) { int i = v.Count; v.Add(a); v.Add(b); v.Add(c); t.Add(i); t.Add(i + 1); t.Add(i + 2); }

    static void Prism(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, float ra, float rb, int sides, float twist)
    {
        var axis = (b - a).normalized;
        var u = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized; var w = Vector3.Cross(axis, u);
        for (int i = 0; i < sides; i++)
        {
            float a0 = (i + twist) / sides * Mathf.PI * 2f, a1 = (i + 1 + twist) / sides * Mathf.PI * 2f;
            Vector3 d0 = u * Mathf.Cos(a0) + w * Mathf.Sin(a0), d1 = u * Mathf.Cos(a1) + w * Mathf.Sin(a1);
            Vector3 p0 = a + d0 * ra, p1 = a + d1 * ra, q0 = b + d0 * rb, q1 = b + d1 * rb;
            Tri(v, t, p0, q0, p1); Tri(v, t, p1, q0, q1);
        }
    }

    /// 한 번 쪼갠 정이십면체(80면)를 울퉁불퉁하게
    static void Blob(List<Vector3> v, List<int> t, Vector3 c, float r, System.Random rng)
    {
        float k = (1f + Mathf.Sqrt(5f)) / 2f;
        var p = new List<Vector3> { new(-1, k, 0), new(1, k, 0), new(-1, -k, 0), new(1, -k, 0), new(0, -1, k), new(0, 1, k), new(0, -1, -k), new(0, 1, -k), new(k, 0, -1), new(k, 0, 1), new(-k, 0, -1), new(-k, 0, 1) };
        for (int i = 0; i < p.Count; i++) p[i] = p[i].normalized;
        int[] f = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
        var mid = new Dictionary<long, int>();
        int Mid(int a, int b) { long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; if (mid.TryGetValue(key, out int i)) return i; p.Add(((p[a] + p[b]) * 0.5f).normalized); mid[key] = p.Count - 1; return p.Count - 1; }
        var f2 = new List<int>();
        for (int i = 0; i < f.Length; i += 3) { int a = f[i], b = f[i + 1], d = f[i + 2]; int ab = Mid(a, b), bd = Mid(b, d), da = Mid(d, a); f2.AddRange(new[] { a, ab, da, b, bd, ab, d, da, bd, ab, bd, da }); }
        var q = new Vector3[p.Count];
        for (int i = 0; i < p.Count; i++)
        {
            float j = 1f + ((float)rng.NextDouble() - 0.5f) * 0.32f;
            var s = p[i] * r * j; s.y *= 0.82f; if (s.y < -r * 0.45f) s.y = -r * 0.45f + (s.y + r * 0.45f) * 0.3f; // 아래쪽은 납작하게
            q[i] = c + s;
        }
        for (int i = 0; i < f2.Count; i += 3) Tri(v, t, q[f2[i]], q[f2[i + 2]], q[f2[i + 1]]);
    }

    // ================================================================== 가게 정면
    static int Shops(Transform group)
    {
        if (!group) return 0;
        var trim = Mat("M_SU_Trim", new Color(0.92f, 0.89f, 0.82f), 0.25f);
        var trimDark = Mat("M_SU_TrimDark", new Color(0.30f, 0.27f, 0.25f), 0.2f);
        var stone = Mat("M_SU_Stone", new Color(0.55f, 0.53f, 0.50f), 0.15f);
        var metal = Mat("M_SU_Metal", new Color(0.42f, 0.44f, 0.46f), 0.55f, 0.6f);
        var glass = Mat("M_SU_Glass", new Color(0.16f, 0.22f, 0.30f), 0.92f, 0.25f);
        var planter = Mat("M_SU_Planter", new Color(0.45f, 0.28f, 0.18f), 0.2f);
        var leaf = Mat("M_SU_LeafMid", new Color(0.29f, 0.50f, 0.22f), 0.15f);
        var flowers = new[] { Mat("M_SU_FlowerRed", new Color(0.85f, 0.22f, 0.25f), 0.3f), Mat("M_SU_FlowerPink", new Color(0.95f, 0.55f, 0.70f), 0.3f), Mat("M_SU_FlowerYellow", new Color(0.98f, 0.80f, 0.25f), 0.3f) };
        var lamp = Mat("M_SU_Lamp", new Color(1f, 0.85f, 0.55f), 0.5f, 0f, true);
        var brickTex = BrickTexture();
        int n = 0, idx = 0;
        foreach (Transform shop in group)
        {
            if (!shop.name.StartsWith("Shop_")) continue;
            var body = shop.Find("Body"); if (!body) continue;
            var rec = shop.gameObject.AddComponent<StreetUpgradeRecord>();
            var bmf = body.GetComponent<MeshFilter>(); var bmr = body.GetComponent<MeshRenderer>();
            rec.bodyMesh = bmf.sharedMesh; rec.bodyMaterials = bmr.sharedMaterials;
            var size = body.localScale; float fz = size.z * 0.5f, hw = size.x * 0.5f, top = body.localPosition.y + size.y * 0.5f;
            var up = Group(shop);
            var rng = new System.Random(shop.name.GetHashCode());
            bool brick = idx % 2 == 0;

            // 벽: 세로가 항상 높이 방향인 UV 상자 + 벽돌(짝수)/회벽(홀수)
            bmf.sharedMesh = SaveMesh(WallBox(size), "SU_Wall_" + Mathf.RoundToInt(size.x * 100) + "_" + Mathf.RoundToInt(size.y * 100) + "_" + Mathf.RoundToInt(size.z * 100));
            if (brick)
            {
                var src = bmr.sharedMaterial; var path = Dir + "/Materials/" + src.name.Replace("__polish", "") + "_Brick.mat";
                var bm = AssetDatabase.LoadAssetAtPath<Material>(path); if (!bm) { bm = new Material(src); AssetDatabase.CreateAsset(bm, path); }
                bm.CopyPropertiesFromMaterial(src);
                bm.SetColor("_BaseColor", Color.Lerp(src.GetColor("_BaseColor"), new Color(0.62f, 0.33f, 0.24f), 0.55f));
                bm.SetTexture("_BaseMap", brickTex.a); bm.SetTextureScale("_BaseMap", Vector2.one); bm.SetTexture("_BumpMap", brickTex.n); bm.SetFloat("_BumpScale", 1f); bm.EnableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(bm);
                bmr.sharedMaterial = bm;
            }

            // 창: 유리 재질 + 창틀 4변 + 십자 창살 + 위 상인방 (+ 화분 절반 정도)
            var wr = new List<Renderer>(); var wm = new List<Material>();
            foreach (Transform w in shop)
            {
                if (w.name != "Window") continue;
                var r = w.GetComponent<Renderer>(); wr.Add(r); wm.Add(r.sharedMaterial); r.sharedMaterial = glass;
                var c = w.localPosition; var s = w.localScale; float z = fz + 0.06f, fw = 0.09f;
                Box(up, "WinFrame_T", new Vector3(c.x, c.y + s.y / 2 + fw / 2, z), new Vector3(s.x + fw * 2, fw, 0.1f), trim);
                Box(up, "WinFrame_B", new Vector3(c.x, c.y - s.y / 2 - fw / 2, z), new Vector3(s.x + fw * 2, fw, 0.1f), trim);
                Box(up, "WinFrame_L", new Vector3(c.x - s.x / 2 - fw / 2, c.y, z), new Vector3(fw, s.y, 0.1f), trim);
                Box(up, "WinFrame_R", new Vector3(c.x + s.x / 2 + fw / 2, c.y, z), new Vector3(fw, s.y, 0.1f), trim);
                Box(up, "WinBar_V", new Vector3(c.x, c.y, fz + 0.035f), new Vector3(0.045f, s.y, 0.04f), trim);
                Box(up, "WinBar_H", new Vector3(c.x, c.y + s.y * 0.18f, fz + 0.035f), new Vector3(s.x, 0.045f, 0.04f), trim);
                Box(up, "WinLintel", new Vector3(c.x, c.y + s.y / 2 + fw + 0.07f, fz + 0.08f), new Vector3(s.x + 0.36f, 0.14f, 0.16f), brick ? stone : trim);
                if (rng.NextDouble() < 0.55)
                {
                    float by = c.y - s.y / 2 - fw - 0.22f;
                    Box(up, "Planter", new Vector3(c.x, by, fz + 0.2f), new Vector3(s.x * 0.95f, 0.24f, 0.26f), planter);
                    var fl = flowers[rng.Next(flowers.Length)];
                    for (int k = 0; k < 4; k++)
                    {
                        float x = c.x - s.x * 0.36f + k * s.x * 0.24f;
                        Blobs(up, "PlanterLeaf", new Vector3(x, by + 0.2f, fz + 0.2f), 0.15f, k % 2 == 0 ? leaf : fl, rng);
                    }
                }
            }
            rec.windowRenderers = wr.ToArray(); rec.windowMaterials = wm.ToArray();

            // 모서리 기둥 · 밑단 받침
            foreach (var sx in new[] { -1f, 1f })
                Box(up, "Pilaster", new Vector3(sx * (hw - 0.17f), top * 0.5f, fz + 0.07f), new Vector3(0.34f, top - 0.05f, 0.16f), brick ? stone : trim);
            Box(up, "Plinth", new Vector3(0f, 0.2f, fz + 0.06f), new Vector3(size.x + 0.04f, 0.4f, 0.14f), stone);

            // 배수관 (모서리 기둥 옆)
            float px = (rng.NextDouble() < 0.5 ? -1f : 1f) * (hw - 0.45f);
            Cyl(up, "Drainpipe", new Vector3(px, top * 0.5f, fz + 0.14f), new Vector3(0.09f, top * 0.5f, 0.09f), metal);
            Box(up, "Drainpipe_Head", new Vector3(px, top - 0.25f, fz + 0.16f), new Vector3(0.22f, 0.2f, 0.18f), metal);

            // 문 앞 계단 · 손잡이 · 벽등
            var door = shop.Find("Door");
            if (door)
            {
                var d = door.localPosition; var ds = door.localScale;
                Box(up, "DoorStep", new Vector3(d.x, 0.07f, fz + 0.3f), new Vector3(ds.x + 0.5f, 0.14f, 0.6f), stone);
                Cyl(up, "DoorHandle", new Vector3(d.x - ds.x * 0.35f, d.y - 0.05f, fz + 0.09f), new Vector3(0.05f, 0.05f, 0.05f), metal);
                float lx = d.x + (d.x > 0 ? -1f : 1f) * (ds.x * 0.5f + 0.35f);
                Box(up, "WallLamp_Base", new Vector3(lx, 2.45f, fz + 0.06f), new Vector3(0.14f, 0.22f, 0.08f), trimDark);
                Box(up, "WallLamp_Arm", new Vector3(lx, 2.52f, fz + 0.16f), new Vector3(0.05f, 0.05f, 0.2f), trimDark);
                Cyl(up, "WallLamp_Bulb", new Vector3(lx, 2.42f, fz + 0.26f), new Vector3(0.16f, 0.1f, 0.16f), lamp);
            }

            // 옥상: 실외기 · 환기 파이프 · (가끔) 굴뚝
            float ry = top + 0.25f;
            float ax = (float)(rng.NextDouble() - 0.5) * size.x * 0.5f, az = -size.z * 0.15f;
            Box(up, "Roof_AC", new Vector3(ax, ry + 0.3f, az), new Vector3(0.9f, 0.6f, 0.6f), metal);
            Cyl(up, "Roof_AC_Fan", new Vector3(ax, ry + 0.62f, az), new Vector3(0.45f, 0.03f, 0.45f), trimDark);
            Cyl(up, "Roof_Vent", new Vector3(-ax * 0.6f, ry + 0.35f, az - 1.2f), new Vector3(0.18f, 0.35f, 0.18f), metal);
            if (rng.NextDouble() < 0.5) Box(up, "Roof_Chimney", new Vector3((hw - 0.9f) * (ax > 0 ? -1 : 1), ry + 0.7f, -size.z * 0.3f), new Vector3(0.6f, 1.4f, 0.6f), brick ? stone : trimDark);

            n++; idx++;
        }
        return n;
    }

    static GameObject Box(Transform p, string name, Vector3 lp, Vector3 size, Material m) => Prim(PrimitiveType.Cube, p, name, lp, size, m);
    static GameObject Cyl(Transform p, string name, Vector3 lp, Vector3 size, Material m) => Prim(PrimitiveType.Cylinder, p, name, lp, size, m);

    static GameObject Prim(PrimitiveType type, Transform p, string name, Vector3 lp, Vector3 size, Material m)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(p, false);
        g.transform.localPosition = lp; g.transform.localScale = size;
        var r = g.GetComponent<Renderer>(); r.sharedMaterial = m;
        if (size.x < 0.3f && size.y < 0.3f && size.z < 0.3f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }

    static Mesh blobMesh;
    static void Blobs(Transform p, string name, Vector3 lp, float r, Material m, System.Random rng)
    {
        if (!blobMesh)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            Blob(v, t, Vector3.zero, 1f, new System.Random(7));
            var mesh = new Mesh { name = "SU_Blob" }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            blobMesh = SaveMesh(mesh, "SU_Blob");
        }
        var g = new GameObject(name);
        g.transform.SetParent(p, false); g.transform.localPosition = lp; g.transform.localScale = Vector3.one * r * (0.85f + (float)rng.NextDouble() * 0.3f);
        g.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
        g.AddComponent<MeshFilter>().sharedMesh = blobMesh;
        var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// 단위 상자(로컬 크기로 늘림). 옆면 UV: U = 가로(m), V = 높이(m) / 윗·아랫면: x·z (m)
    static Mesh WallBox(Vector3 size)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tg = new List<Vector4>(); var t = new List<int>();
        void Face(Vector3 nrm, Vector3 right, Vector3 upv, float w, float h)
        {
            int i = v.Count; var c = nrm * 0.5f;
            Vector3[] q = { c - right * 0.5f - upv * 0.5f, c + right * 0.5f - upv * 0.5f, c + right * 0.5f + upv * 0.5f, c - right * 0.5f + upv * 0.5f };
            Vector2[] u = { new(0, 0), new(w, 0), new(w, h), new(0, h) };
            for (int k = 0; k < 4; k++) { v.Add(q[k]); n.Add(nrm); uv.Add(u[k]); tg.Add(new Vector4(right.x, right.y, right.z, 1f)); }
            t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }
        Face(Vector3.forward, Vector3.left, Vector3.up, size.x, size.y);
        Face(Vector3.back, Vector3.right, Vector3.up, size.x, size.y);
        Face(Vector3.right, Vector3.forward, Vector3.up, size.z, size.y);
        Face(Vector3.left, Vector3.back, Vector3.up, size.z, size.y);
        Face(Vector3.up, Vector3.right, Vector3.forward, size.x, size.z);
        Face(Vector3.down, Vector3.right, Vector3.back, size.x, size.z);
        var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTangents(tg); m.SetTriangles(t, 0);
        // 감김 방향 보정 (바깥을 보게)
        var tri = m.triangles;
        for (int i = 0; i < tri.Length; i += 3)
        {
            var a = v[tri[i]]; var b = v[tri[i + 1]]; var c = v[tri[i + 2]];
            if (Vector3.Dot(Vector3.Cross(Vector3.Scale(b - a, size), Vector3.Scale(c - a, size)), n[tri[i]]) < 0f) { int x = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = x; }
        }
        m.triangles = tri; m.RecalculateBounds();
        return m;
    }

    // ================================================================== 공용
    static Mesh SaveMesh(Mesh m, string name)
    {
        string path = Dir + "/Meshes/" + name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        m.name = name;
        if (old) { EditorUtility.CopySerialized(m, old); return old; }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material Mat(string name, Color c, float smooth, float metal = 0f, bool emissive = false)
    {
        string path = Dir + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        if (emissive) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 1.6f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
        EditorUtility.SetDirty(m);
        return m;
    }

    /// 벽돌 (1m 반복: 12줄 × 4.5장, 줄눈 밝게·움푹)
    static (Texture2D a, Texture2D n) BrickTexture()
    {
        const int N = 512; string pa = Dir + "/Textures/T_SU_Brick.png", pn = Dir + "/Textures/T_SU_Brick_N.png";
        if (!File.Exists(pa))
        {
            var alb = new float[N * N]; var hgt = new float[N * N];
            int rows = 12; float perRow = 4.5f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    float fv = v * rows; int row = Mathf.FloorToInt(fv); float lv = fv - row;
                    float fu = u * perRow * 2f / 2f + (row % 2) * 0.5f; // 엇갈림
                    fu = u * 4f + (row % 2) * 0.5f; int col = Mathf.FloorToInt(fu); float lu = fu - col;
                    float mortar = Mathf.Min(Mathf.Min(lv, 1f - lv) / 0.12f, Mathf.Min(lu, 1f - lu) / 0.035f); mortar = Mathf.Clamp01(mortar);
                    uint h = (uint)((col & 3) * 73856093 ^ row * 19349663); h = (h ^ (h >> 13)) * 1274126177u;
                    float tone = 0.82f + 0.22f * ((h & 1023) / 1023f);
                    float grain = 0.95f + 0.1f * Mathf.PerlinNoise(u * 60f, v * 60f);
                    alb[y * N + x] = Mathf.Lerp(1.15f, tone * grain, mortar);
                    hgt[y * N + x] = mortar * (0.85f + 0.15f * grain);
                }
            var ta = new Texture2D(N, N, TextureFormat.RGB24, false); var tn = new Texture2D(N, N, TextureFormat.RGB24, false);
            var ca = new Color[N * N]; var cn = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float a = Mathf.Clamp01(alb[y * N + x] * 0.8f); ca[y * N + x] = new Color(a, a, a);
                    float dx = hgt[y * N + (x + 1) % N] - hgt[y * N + (x + N - 1) % N], dy = hgt[((y + 1) % N) * N + x] - hgt[((y + N - 1) % N) * N + x];
                    var nv = new Vector3(-dx * 4f, -dy * 4f, 1f).normalized; cn[y * N + x] = new Color(nv.x * 0.5f + 0.5f, nv.y * 0.5f + 0.5f, nv.z * 0.5f + 0.5f);
                }
            ta.SetPixels(ca); tn.SetPixels(cn);
            File.WriteAllBytes(pa, ta.EncodeToPNG()); File.WriteAllBytes(pn, tn.EncodeToPNG());
            Object.DestroyImmediate(ta); Object.DestroyImmediate(tn);
            AssetDatabase.ImportAsset(pa); AssetDatabase.ImportAsset(pn);
            var ia = (TextureImporter)AssetImporter.GetAtPath(pa); ia.wrapMode = TextureWrapMode.Repeat; ia.anisoLevel = 4; ia.SaveAndReimport();
            var inm = (TextureImporter)AssetImporter.GetAtPath(pn); inm.textureType = TextureImporterType.NormalMap; inm.wrapMode = TextureWrapMode.Repeat; inm.anisoLevel = 4; inm.SaveAndReimport();
        }
        return (AssetDatabase.LoadAssetAtPath<Texture2D>(pa), AssetDatabase.LoadAssetAtPath<Texture2D>(pn));
    }
}
