using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 용성 영역 모델 품질 올리기 (1204). 새 에셋 없이:
///  1) 상자(Cube)로 만든 가구·벽·소품의 모서리를 살짝 둥글리고(빛이 모서리에 맺힘), UV 를 실제 크기(m) 기준으로 다시 깜
///  2) 단색 재질에 반복 질감(나뭇결·마루·회벽·아스팔트·보도블록·골판지) + 노멀맵을 입힌 복사본을 만들어 바꿔 끼움
/// 원본 재질·태신 영역(미니어처)은 건드리지 않음. Revert 메뉴로 되돌릴 수 있음.
/// </summary>
public static class ShopPolishBuilder
{
    const string TexDir = "Assets/_Miniature/Textures/Polish";
    const string MatDir = "Assets/_Miniature/Materials/Polish";
    const string MeshPath = "Assets/_Miniature/Meshes/ShopPolish_Boxes.asset";
    const string MeshDir = "Assets/_Miniature/Meshes/Polish";
    const string Suffix = "__polish";
    static readonly string[] Roots = { "--WORKSHOP (수리점)--", "--WORKSHOP 소품 (Props)--", "--STREET (주변 번화가)--", "--SHOP FLOW (용성)--", "--THEME (톰의 공방 테마)--" };
    static readonly string[] SkipUnder = { "DioramaCarrier", "World1", "Miniature_", "TownA", "Missions" };

    // 원본 재질 이름 → (질감 종류, 1m 당 반복, 노멀 세기)
    static readonly Dictionary<string, (string kind, float perMeter, float bump)> Map = new Dictionary<string, (string, float, float)>
    {
        { "M_Wood", ("wood", 1.1f, 0.7f) }, { "M_WoodDark", ("wood", 1.1f, 0.7f) }, { "M_Frame", ("wood", 1.4f, 0.6f) }, { "M_Door", ("wood", 1.0f, 0.8f) },
        { "M_PlankNew", ("wood", 1.2f, 0.7f) }, { "M_P_woodMid", ("wood", 1.3f, 0.7f) }, { "M_P_woodLight", ("wood", 1.3f, 0.7f) }, { "M_ShopDoor", ("wood", 1.0f, 0.8f) },
        { "M_Floor", ("planks", 1.0f, 1.0f) },
        { "M_Wall", ("plaster", 0.5f, 0.5f) }, { "M_Ceiling", ("plaster", 0.5f, 0.5f) }, { "M_Trim", ("plaster", 0.6f, 0.4f) }, { "M_Curb", ("plaster", 0.8f, 0.6f) },
        { "M_Asphalt", ("asphalt", 0.5f, 0.8f) }, { "M_Sidewalk", ("paving", 0.5f, 0.9f) }, { "M_Paving", ("paving", 0.5f, 0.9f) },
        { "M_P_cardboard", ("paper", 3f, 0.5f) }, { "M_Parcel_Cardboard", ("paper", 3f, 0.5f) },
    };

    [MenuItem("Tools/Miniature/용성 품질/Apply Polish (모서리 둥글리기 + 재질 질감)")]
    public static void Apply()
    {
        Revert(false);
        Directory.CreateDirectory(TexDir); Directory.CreateDirectory(MatDir);
        var tex = new Dictionary<string, (Texture2D a, Texture2D n)>();
        foreach (var k in new[] { "wood", "planks", "plaster", "asphalt", "paving", "paper" }) tex[k] = MakeTexture(k);
        AssetDatabase.Refresh();

        var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        var meshes = new Dictionary<string, Mesh>();
        var mats = new Dictionary<Material, Material>();
        int nMesh = 0, nMat = 0;
        foreach (var r in Targets())
        {
            // ---- 재질
            var sm = r.sharedMaterials; bool changed = false;
            for (int i = 0; i < sm.Length; i++)
            {
                var m = sm[i]; if (!m) continue;
                string key = m.name;
                if (!Map.ContainsKey(key) && key.StartsWith("M_Facade_")) key = "M_Trim";
                if (!Map.TryGetValue(key, out var spec)) continue;
                if (!mats.TryGetValue(m, out var pm))
                {
                    string path = MatDir + "/" + m.name + Suffix + ".mat";
                    pm = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (!pm) { pm = new Material(m); AssetDatabase.CreateAsset(pm, path); } else pm.CopyPropertiesFromMaterial(m);
                    var t = tex[spec.kind];
                    pm.SetTexture("_BaseMap", t.a); pm.SetTexture("_MainTex", t.a);
                    pm.SetTextureScale("_BaseMap", Vector2.one * spec.perMeter); pm.SetTextureScale("_MainTex", Vector2.one * spec.perMeter);
                    pm.SetTexture("_BumpMap", t.n); pm.SetFloat("_BumpScale", spec.bump); pm.EnableKeyword("_NORMALMAP");
                    EditorUtility.SetDirty(pm);
                    mats[m] = pm;
                }
                sm[i] = pm; changed = true; nMat++;
            }
            if (changed) { r.sharedMaterials = sm; EditorUtility.SetDirty(r); }

            // ---- 상자 모서리 + 실제 크기 UV
            var mf = r.GetComponent<MeshFilter>();
            if (!mf || mf.sharedMesh != cube) continue;
            if (r.GetComponent<TextMesh>()) continue;
            var s = r.transform.lossyScale; s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            float min = Mathf.Min(s.x, Mathf.Min(s.y, s.z));
            if (min < 0.0015f) continue;
            string id = "BevelBox_" + Mathf.RoundToInt(s.x * 1000) + "_" + Mathf.RoundToInt(s.y * 1000) + "_" + Mathf.RoundToInt(s.z * 1000);
            if (!meshes.TryGetValue(id, out var bm)) { bm = BevelBox(s); bm.name = id; meshes[id] = bm; }
            mf.sharedMesh = bm; EditorUtility.SetDirty(mf); nMesh++;
        }
        // 메쉬를 에셋 하나에 모아 저장
        // (빈 메쉬를 대표로 두고 나머지를 그 안에 넣음 — 대표 메쉬를 직접 쓰면 Play 진입 때 참조가 끊기는 일이 있었음)
        // 한 파일에 모아 넣으면 Play 진입 때 일부 메쉬 참조가 끊겨서, 메쉬마다 파일 하나로 저장
        Directory.CreateDirectory(MeshDir);
        AssetDatabase.Refresh();
        AssetDatabase.StartAssetEditing();
        try { foreach (var m in meshes.Values) AssetDatabase.CreateAsset(m, MeshDir + "/" + m.name + ".asset"); }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[ShopPolish] 상자 " + nMesh + "개(모양 " + meshes.Count + "종) 모서리 처리 · 재질 칸 " + nMat + "개(재질 " + mats.Count + "종) 질감 적용");
    }

    [MenuItem("Tools/Miniature/용성 품질/Revert Polish (원래대로)")]
    public static void RevertMenu() { Revert(true); }

    static void Revert(bool log)
    {
        var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        int n = 0;
        foreach (var r in Targets())
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf && mf.sharedMesh && mf.sharedMesh.name.StartsWith("BevelBox_")) { mf.sharedMesh = cube; EditorUtility.SetDirty(mf); n++; }
            var sm = r.sharedMaterials; bool ch = false;
            for (int i = 0; i < sm.Length; i++)
            {
                if (!sm[i] || !sm[i].name.EndsWith(Suffix)) continue;
                string on = sm[i].name.Substring(0, sm[i].name.Length - Suffix.Length);
                Material orig = null;
                foreach (var g in AssetDatabase.FindAssets(on + " t:Material", new[] { "Assets/_Miniature/Materials" }))
                {
                    var p = AssetDatabase.GUIDToAssetPath(g);
                    if (Path.GetFileNameWithoutExtension(p) == on && !p.Contains("/Polish/")) orig = AssetDatabase.LoadAssetAtPath<Material>(p);
                }
                if (orig) { sm[i] = orig; ch = true; n++; }
            }
            if (ch) { r.sharedMaterials = sm; EditorUtility.SetDirty(r); }
        }
        if (AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath)) AssetDatabase.DeleteAsset(MeshPath);
        if (AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.DeleteAsset(MeshDir);
        if (log) { EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene()); Debug.Log("[ShopPolish] 되돌림 " + n + "곳"); }
    }

    static IEnumerable<MeshRenderer> Targets()
    {
        foreach (var rn in Roots)
        {
            var g = GameObject.Find(rn); if (!g) continue;
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool skip = false;
                for (var t = r.transform; t && !skip; t = t.parent) foreach (var k in SkipUnder) if (t.name.Contains(k)) { skip = true; break; }
                if (!skip) yield return r;
            }
        }
    }

    // ------------------------------------------------------------------ 모서리를 깎은 상자 (UV = 실제 길이 m, 긴 쪽이 U)
    static Mesh BevelBox(Vector3 size)
    {
        float min = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
        float b = Mathf.Min(Mathf.Clamp(min * 0.08f, 0.0008f, 0.007f), min * 0.3f);
        var lb = new Vector3(b / size.x, b / size.y, b / size.z);
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tg = new List<Vector4>(); var sg = new List<Vector3>(); var tris = new List<int>();
        var E = new[] { Vector3.right, Vector3.up, Vector3.forward };
        for (int a = 0; a < 3; a++)
            for (int si = 0; si < 2; si++)
            {
                float s = si == 0 ? -1f : 1f; int ua = (a + 1) % 3, va = (a + 2) % 3;
                bool swap = size[va] > size[ua];
                int[] su = { -1, 1, 1, -1 }, sv = { -1, -1, 1, 1 };
                for (int k = 0; k < 4; k++)
                {
                    var p = E[a] * (0.5f * s) + E[ua] * (su[k] * (0.5f - lb[ua])) + E[va] * (sv[k] * (0.5f - lb[va]));
                    v.Add(p); n.Add(E[a] * s);
                    float mu = (p[ua] + 0.5f) * size[ua], mv = (p[va] + 0.5f) * size[va];
                    uv.Add(swap ? new Vector2(mv, mu) : new Vector2(mu, mv));
                    var t = swap ? E[va] : E[ua]; tg.Add(new Vector4(t.x, t.y, t.z, swap ? -s : s));
                    var sign = Vector3.zero; sign[a] = s; sign[ua] = su[k]; sign[va] = sv[k]; sg.Add(sign);
                }
                int f = (a * 2 + si) * 4;
                Tri(tris, v, size, f, f + 1, f + 2, E[a] * s); Tri(tris, v, size, f, f + 2, f + 3, E[a] * s);
            }
        System.Func<int, float, Vector3, int> find = (axis, s, want) =>
        {
            int f = (axis * 2 + (s > 0 ? 1 : 0)) * 4;
            for (int k = 0; k < 4; k++) { bool ok = true; for (int c = 0; c < 3; c++) if (c != axis && want[c] != 0 && sg[f + k][c] != want[c]) ok = false; if (ok) return f + k; }
            return f;
        };
        // 모서리 12개
        for (int a = 0; a < 3; a++)
            for (int bx = a + 1; bx < 3; bx++)
            {
                int c = 3 - a - bx;
                for (int sa = -1; sa <= 1; sa += 2) for (int sb = -1; sb <= 1; sb += 2)
                {
                    var w0 = Vector3.zero; w0[bx] = sb; w0[c] = -1; var w1 = w0; w1[c] = 1;
                    var x0 = Vector3.zero; x0[a] = sa; x0[c] = -1; var x1 = x0; x1[c] = 1;
                    int A0 = find(a, sa, w0), A1 = find(a, sa, w1), B0 = find(bx, sb, x0), B1 = find(bx, sb, x1);
                    var o = E[a] * sa + E[bx] * sb;
                    Tri(tris, v, size, A0, A1, B1, o); Tri(tris, v, size, A0, B1, B0, o);
                }
            }
        // 꼭짓점 8개
        for (int sx = -1; sx <= 1; sx += 2) for (int sy = -1; sy <= 1; sy += 2) for (int sz = -1; sz <= 1; sz += 2)
        {
            var w = new Vector3(sx, sy, sz);
            Tri(tris, v, size, find(0, sx, w), find(1, sy, w), find(2, sz, w), w);
        }
        var m = new Mesh();
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTangents(tg); m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        return m;
    }

    static void Tri(List<int> t, List<Vector3> v, Vector3 size, int i, int j, int k, Vector3 outward)
    {
        var a = Vector3.Scale(v[i], size); var b = Vector3.Scale(v[j], size); var c = Vector3.Scale(v[k], size);
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f) { int x = j; j = k; k = x; }
        t.Add(i); t.Add(j); t.Add(k);
    }

    // ------------------------------------------------------------------ 반복 질감 (밝기 무늬 + 높이 → 노멀)
    const int N = 512;
    static float Hash(int x, int y, int seed) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f; } }
    static float VNoise(float x, float y, int px, int py, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y); float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        System.Func<int, int, float> h = (i, j) => Hash(((i % px) + px) % px, ((j % py) + py) % py, seed);
        return Mathf.Lerp(Mathf.Lerp(h(x0, y0), h(x0 + 1, y0), fx), Mathf.Lerp(h(x0, y0 + 1), h(x0 + 1, y0 + 1), fx), fy);
    }
    static float Fbm(float u, float v, int px, int py, int oct, int seed)
    {
        float s = 0f, a = 0.5f, tot = 0f;
        for (int o = 0; o < oct; o++) { s += a * VNoise(u * px, v * py, px, py, seed + o * 17); tot += a; a *= 0.5f; px *= 2; py *= 2; }
        return s / tot;
    }

    static (Texture2D, Texture2D) MakeTexture(string kind)
    {
        var alb = new float[N * N]; var hgt = new float[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = x / (float)N, v = y / (float)N, a = 1f, h = 0.5f;
                if (kind == "wood")
                {
                    float warp = Fbm(u, v, 2, 3, 2, 11);
                    float ring = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (v * 9f + warp * 1.1f));
                    float fine = Fbm(u, v, 3, 128, 3, 23);
                    a = 0.93f + 0.05f * (ring - 0.5f) + 0.09f * (fine - 0.5f);
                    h = 0.35f * ring + 0.65f * fine;
                }
                else if (kind == "planks")
                {
                    int rows = 8; float fv = v * rows; int row = Mathf.FloorToInt(fv); float lv = fv - row;
                    float off = Hash(row, 7, 5); float lu = Mathf.Repeat(u + off, 1f);
                    float tone = 0.84f + 0.2f * Hash(row, Mathf.FloorToInt(u + off), 31);
                    float fine = Fbm(u, v, 4, 128, 3, 41);
                    float gap = Mathf.Min(Mathf.Min(lv, 1f - lv) * rows, Mathf.Min(lu, 1f - lu)) / 0.012f; gap = Mathf.Clamp01(gap);
                    a = tone * (0.93f + 0.14f * (fine - 0.5f)) * Mathf.Lerp(0.55f, 1f, gap);
                    h = gap * (0.8f + 0.2f * fine);
                }
                else if (kind == "plaster")
                {
                    float big = Fbm(u, v, 4, 4, 4, 51), sm = Fbm(u, v, 48, 48, 2, 61);
                    a = 0.95f + 0.06f * (big - 0.5f) + 0.04f * (sm - 0.5f);
                    h = 0.6f * big + 0.4f * sm;
                }
                else if (kind == "asphalt")
                {
                    float sp = Fbm(u, v, 96, 96, 2, 71), big = Fbm(u, v, 5, 5, 3, 73);
                    a = 0.9f + 0.2f * (sp - 0.5f) + 0.08f * (big - 0.5f);
                    h = sp;
                }
                else if (kind == "paving")
                {
                    int g = 4; float fu = u * g, fv = v * g; int cx = Mathf.FloorToInt(fu), cy = Mathf.FloorToInt(fv);
                    float eu = fu - cx, ev = fv - cy;
                    float gap = Mathf.Clamp01(Mathf.Min(Mathf.Min(eu, 1f - eu), Mathf.Min(ev, 1f - ev)) / 0.03f);
                    float sp = Fbm(u, v, 64, 64, 2, 81);
                    a = (0.88f + 0.14f * Hash(cx, cy, 83)) * (0.96f + 0.08f * (sp - 0.5f)) * Mathf.Lerp(0.6f, 1f, gap);
                    h = gap * (0.85f + 0.15f * sp);
                }
                else // paper
                {
                    float fib = Fbm(u, v, 64, 24, 3, 91), corr = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * v * 40f);
                    a = 0.95f + 0.07f * (fib - 0.5f) + 0.025f * (corr - 0.5f);
                    h = 0.6f * fib + 0.4f * corr;
                }
                alb[y * N + x] = Mathf.Clamp01(a); hgt[y * N + x] = h;
            }
        float strength = kind == "planks" || kind == "paving" ? 5f : kind == "wood" ? 1.6f : 2.2f;
        var ta = new Texture2D(N, N, TextureFormat.RGB24, false); var tn = new Texture2D(N, N, TextureFormat.RGB24, false);
        var ca = new Color[N * N]; var cn = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float a = alb[y * N + x]; ca[y * N + x] = new Color(a, a, a);
                float dx = hgt[y * N + (x + 1) % N] - hgt[y * N + (x + N - 1) % N], dy = hgt[((y + 1) % N) * N + x] - hgt[((y + N - 1) % N) * N + x];
                var nv = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                cn[y * N + x] = new Color(nv.x * 0.5f + 0.5f, nv.y * 0.5f + 0.5f, nv.z * 0.5f + 0.5f);
            }
        ta.SetPixels(ca); tn.SetPixels(cn);
        string pa = TexDir + "/T_Polish_" + kind + ".png", pn = TexDir + "/T_Polish_" + kind + "_N.png";
        File.WriteAllBytes(pa, ta.EncodeToPNG()); File.WriteAllBytes(pn, tn.EncodeToPNG());
        Object.DestroyImmediate(ta); Object.DestroyImmediate(tn);
        AssetDatabase.ImportAsset(pa); AssetDatabase.ImportAsset(pn);
        var ia = (TextureImporter)AssetImporter.GetAtPath(pa); ia.wrapMode = TextureWrapMode.Repeat; ia.anisoLevel = 4; ia.SaveAndReimport();
        var inm = (TextureImporter)AssetImporter.GetAtPath(pn); inm.textureType = TextureImporterType.NormalMap; inm.wrapMode = TextureWrapMode.Repeat; inm.anisoLevel = 4; inm.SaveAndReimport();
        return (AssetDatabase.LoadAssetAtPath<Texture2D>(pa), AssetDatabase.LoadAssetAtPath<Texture2D>(pn));
    }
}
