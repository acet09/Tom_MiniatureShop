// 태신 영역: 합쳐진 중세 마을 메시(MED_Town)를 건물·나무·소품 단위 오브젝트로 분리한다.
// 원본 MED_Town.asset 은 건드리지 않고, 조각 메시는 Taesin/Meshes/MedievalSplit/MED_Town_Split.asset 에 저장.
// P_TownA 의 Medieval_LowPoly 는 그대로 두고 MeshRenderer 만 끈 뒤, 그 아래에 조각 오브젝트를 넣는다.
// 다시 돌리면 이전 분리 결과를 지우고 새로 만든다.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Miniature.Missions.EditorTools
{
    public static class MedievalSplitter
    {
        const string SrcMesh = "Assets/_Miniature/Meshes/Medieval/MED_Town.asset";
        const string TownPrefab = "Assets/_Miniature/Taesin/Town/P_TownA.prefab";
        const string OutDir = "Assets/_Miniature/Taesin/Meshes/MedievalSplit";
        const string OutAsset = OutDir + "/MED_Town_Split.asset";
        const string SplitRootName = "Split (태신 분리)";

        [MenuItem("Tools/Taesin/중세 마을 오브젝트 분리 (P_TownA)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[Split] Play 모드를 끄고 실행하세요."); return; }
            var src = AssetDatabase.LoadAssetAtPath<Mesh>(SrcMesh);
            if (!src) { Debug.LogError("[Split] 원본 메시 없음: " + SrcMesh); return; }

            var v = src.vertices; var nrm = src.normals; var uv = src.uv; var tan = src.tangents;
            var tri = src.triangles;
            int n = v.Length;

            // 1) 붙어 있는 조각(같은 위치 정점 + 삼각형 연결)
            var par = new int[n]; for (int i = 0; i < n; i++) par[i] = i;
            var pos = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < n; i++)
            {
                var k = new Vector3Int(Mathf.RoundToInt(v[i].x * 1000), Mathf.RoundToInt(v[i].y * 1000), Mathf.RoundToInt(v[i].z * 1000));
                int o; if (pos.TryGetValue(k, out o)) Union(par, i, o); else pos[k] = i;
            }
            for (int i = 0; i < tri.Length; i += 3) { Union(par, tri[i], tri[i + 1]); Union(par, tri[i], tri[i + 2]); }

            var compOf = new Dictionary<int, int>(); var compBounds = new List<Bounds>();
            var vComp = new int[n];
            for (int i = 0; i < n; i++)
            {
                int r = Find(par, i); int c;
                if (!compOf.TryGetValue(r, out c)) { c = compBounds.Count; compOf[r] = c; compBounds.Add(new Bounds(v[i], Vector3.zero)); }
                else { var b = compBounds[c]; b.Encapsulate(v[i]); compBounds[c] = b; }
                vComp[i] = c;
            }
            int C = compBounds.Count;
            for (int c = 0; c < C; c++)
            {
                var b = compBounds[c]; var s = b.size;
                b.size = new Vector3(Mathf.Max(s.x, 0.02f), Mathf.Max(s.y, 0.02f), Mathf.Max(s.z, 0.02f)); compBounds[c] = b;
            }

            // 2) 작은 조각이 큰 조각 안에 절반 이상 들어가면 합침 (창문·문·탑 → 건물)
            var cp = new int[C]; for (int i = 0; i < C; i++) cp[i] = i;
            for (int i = 0; i < C; i++)
                for (int j = i + 1; j < C; j++)
                {
                    Bounds A = compBounds[i], B = compBounds[j];
                    bool aBig = Vol(A) >= Vol(B);
                    var big = aBig ? A : B; var sm = aBig ? B : A; big.Expand(0.1f);
                    var d = Vector3.Min(big.max, sm.max) - Vector3.Max(big.min, sm.min);
                    if (d.x <= 0 || d.y <= 0 || d.z <= 0) continue;
                    if (d.x * d.y * d.z >= 0.5f * Vol(sm)) Union(cp, i, j);
                }
            var cl = Groups(cp, compBounds);

            // 조각별 삼각형 수·초록(잎) 삼각형 수
            var pal = ReadPalette();
            var cTris = new int[C]; var cGreen = new int[C];
            for (int i = 0; i < tri.Length; i += 3)
            {
                int c = vComp[tri[i]]; cTris[c]++;
                if (pal != null && uv.Length == n)
                {
                    var u = (uv[tri[i]] + uv[tri[i + 1]] + uv[tri[i + 2]]) / 3f;
                    var col = pal.GetPixelBilinear(u.x, u.y);
                    if (col.g > col.r * 1.15f && col.g > col.b * 1.1f) cGreen[c]++;
                }
            }
            System.Func<IEnumerable<int>, float> greenFrac = cs => { int t = 0, g = 0; foreach (var c in cs) { t += cTris[c]; g += cGreen[c]; } return t > 0 ? (float)g / t : 0f; };
            System.Func<Bounds, float, bool> isBuilding = (b, gf) => gf <= 0.3f && b.size.x * b.size.z >= 12f && b.size.y >= 3f;

            // 3) 작은 묶음끼리 닿아 있으면 합침 (나무 기둥+잎, 사람 몸+머리). 건물과는 합치지 않음
            int G = cl.Count;
            var gb = cl.Select(g => g.bounds).ToList();
            var gBuild = cl.Select(g => isBuilding(g.bounds, greenFrac(g.comps))).ToList();
            var gp = new int[G]; for (int i = 0; i < G; i++) gp[i] = i;
            for (int i = 0; i < G; i++)
            {
                if (gBuild[i]) continue;
                var a = gb[i]; a.Expand(0.02f);
                for (int j = i + 1; j < G; j++)
                {
                    if (gBuild[j]) continue;
                    var d = Vector3.Min(a.max, gb[j].max) - Vector3.Max(a.min, gb[j].min);
                    if (d.x <= 0 || d.y <= 0 || d.z <= 0) continue;
                    // 살짝 스치는 것(울타리 끝과 나무 잎 등)은 합치지 않음
                    bool thin = Elongated(gb[i]) || Elongated(gb[j]);
                    if (!thin || d.x * d.y * d.z >= 0.1f * Mathf.Min(Vol(gb[i]), Vol(gb[j]))) Union(gp, i, j);
                }
            }
            var fin = new Dictionary<int, Grp>();
            for (int g = 0; g < G; g++)
            {
                int r = Find(gp, g); Grp fg;
                if (!fin.TryGetValue(r, out fg)) { fg = new Grp { bounds = gb[g] }; fin[r] = fg; } else fg.bounds.Encapsulate(gb[g]);
                fg.comps.AddRange(cl[g].comps);
            }
            var finals = fin.Values.ToList();
            var kinds = finals.Select(g =>
            {
                float gf = greenFrac(g.comps);
                if (gf > 0.3f) return g.bounds.size.y >= 2.5f ? "Tree" : "Bush";
                if (isBuilding(g.bounds, gf)) return "Building";
                float fp = g.bounds.size.x * g.bounds.size.z;
                return (g.bounds.size.y >= 4f && fp >= 4f && fp < 12f && HasTrunk(g, compBounds)) ? "Tree" : "Prop"; // 초록이 아닌 나무(침엽수 등)
            }).ToList();

            // 4) 건물 안(또는 위)에 대부분 들어간 것(지붕 조각·창가 화분·다른 건물 조각)은 그 건물에 합침. 나무는 제외
            var order = Enumerable.Range(0, finals.Count).OrderByDescending(i => Vol(finals[i].bounds)).ToList();
            var mergedInto = new int[finals.Count]; for (int i = 0; i < finals.Count; i++) mergedInto[i] = i;
            foreach (var i in order)
            {
                if (kinds[i] != "Building" || mergedInto[i] != i) continue;
                var big = finals[i].bounds; big.Expand(0.3f);
                foreach (var j in order)
                {
                    if (j == i || mergedInto[j] != j || kinds[j] == "Tree") continue;
                    if (kinds[j] == "Bush" && finals[j].bounds.min.y < 0.3f) continue; // 땅 위 덤불은 따로 둠
                    var sm = finals[j].bounds; if (Vol(sm) >= Vol(finals[i].bounds)) continue;
                    var d = Vector3.Min(big.max, sm.max) - Vector3.Max(big.min, sm.min);
                    if (d.x <= 0 || d.y <= 0 || d.z <= 0) continue;
                    if (d.x * d.y * d.z >= 0.4f * Vol(sm)) mergedInto[j] = i;
                }
            }
            var compToFinal = new int[C];
            var finalBounds = new Dictionary<int, Bounds>();
            for (int i = 0; i < finals.Count; i++)
            {
                int r = mergedInto[i];
                foreach (var c in finals[i].comps) compToFinal[c] = r;
                Bounds fb; if (finalBounds.TryGetValue(r, out fb)) { fb.Encapsulate(finals[i].bounds); finalBounds[r] = fb; } else finalBounds[r] = finals[i].bounds;
            }
            // 4-1) 나무 두 그루가 붙어 한 묶음이 된 경우: 줄기마다 따로 나눔 (잎은 가까운 줄기로)
            var byFinal = new Dictionary<int, List<int>>();
            for (int c = 0; c < C; c++) { List<int> l; if (!byFinal.TryGetValue(compToFinal[c], out l)) { l = new List<int>(); byFinal[compToFinal[c]] = l; } l.Add(c); }
            foreach (var kv in byFinal.ToList())
            {
                if (kinds[kv.Key] != "Tree") continue;
                var trunks = kv.Value.Where(c => cTris[c] > 0 && (float)cGreen[c] / cTris[c] < 0.3f && compBounds[c].size.y > 0.8f
                                                 && compBounds[c].size.x < 1.2f && compBounds[c].size.z < 1.2f).ToList();
                if (trunks.Count < 2) continue;
                var keys = new List<int> { kv.Key };
                for (int t = 1; t < trunks.Count; t++) { keys.Add(kinds.Count); kinds.Add("Tree"); }
                var nb = new Dictionary<int, Bounds>();
                foreach (var c in kv.Value)
                {
                    var p = compBounds[c].center; int best = 0; float bd = float.MaxValue;
                    for (int t = 0; t < trunks.Count; t++)
                    {
                        var q = compBounds[trunks[t]].center; float d = (p.x - q.x) * (p.x - q.x) + (p.z - q.z) * (p.z - q.z);
                        if (d < bd) { bd = d; best = t; }
                    }
                    int key = keys[best]; compToFinal[c] = key;
                    Bounds b; if (nb.TryGetValue(key, out b)) { b.Encapsulate(compBounds[c]); nb[key] = b; } else nb[key] = compBounds[c];
                }
                foreach (var b in nb) finalBounds[b.Key] = b.Value;
            }

            var trisOf = new Dictionary<int, List<int>>();
            for (int i = 0; i < tri.Length; i += 3)
            {
                int f = compToFinal[vComp[tri[i]]];
                List<int> l; if (!trisOf.TryGetValue(f, out l)) { l = new List<int>(); trisOf[f] = l; }
                l.Add(tri[i]); l.Add(tri[i + 1]); l.Add(tri[i + 2]);
            }

            // 5) 메시 저장 (한 파일에 하위 에셋으로)
            Directory.CreateDirectory(OutDir);
            AssetDatabase.DeleteAsset(OutAsset);
            var holder = new Mesh { name = "_info" };
            AssetDatabase.CreateAsset(holder, OutAsset);

            var items = new List<Item>();
            foreach (var kv in trisOf)
                items.Add(new Item { key = kv.Key, bounds = finalBounds[kv.Key], tris = kv.Value, kind = kinds[kv.Key] });
            var counter = new Dictionary<string, int>();
            foreach (var it in items.OrderBy(x => x.kind).ThenBy(x => x.bounds.center.x).ThenBy(x => x.bounds.center.z))
            {
                int k; counter.TryGetValue(it.kind, out k); counter[it.kind] = ++k;
                it.name = string.Format("{0}_{1:00}", it.kind, k);
                it.pivot = new Vector3(it.bounds.center.x, it.bounds.min.y, it.bounds.center.z);
                it.mesh = BuildMesh(it, v, nrm, uv, tan);
                AssetDatabase.AddObjectToAsset(it.mesh, OutAsset);
            }
            AssetDatabase.SaveAssets();

            // 6) P_TownA 에 적용
            var root = PrefabUtility.LoadPrefabContents(TownPrefab);
            try
            {
                var town = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Medieval_LowPoly");
                if (!town) { Debug.LogError("[Split] P_TownA 안에 Medieval_LowPoly 없음"); return; }
                var old = town.Find(SplitRootName); if (old) Object.DestroyImmediate(old.gameObject);
                var srcMr = town.GetComponent<MeshRenderer>();
                var mat = srcMr.sharedMaterial;
                // 작업대 모형은 움직이므로(운반) 정적 배칭은 빼야 함: 배칭되면 조각이 시작 위치에 남아 안 보임
                var flags = GameObjectUtility.GetStaticEditorFlags(town.gameObject) & ~StaticEditorFlags.BatchingStatic;

                var splitRoot = new GameObject(SplitRootName).transform;
                splitRoot.SetParent(town, false);
                var cats = new Dictionary<string, Transform>();
                foreach (var it in items.OrderBy(x => x.name))
                {
                    Transform cat;
                    if (!cats.TryGetValue(it.kind, out cat))
                    {
                        cat = new GameObject(it.kind + "s").transform; cat.SetParent(splitRoot, false); cats[it.kind] = cat;
                        GameObjectUtility.SetStaticEditorFlags(cat.gameObject, flags);
                    }
                    var go = new GameObject(it.name);
                    go.layer = town.gameObject.layer;
                    go.transform.SetParent(cat, false);
                    go.transform.localPosition = it.pivot;
                    go.AddComponent<MeshFilter>().sharedMesh = it.mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = srcMr.shadowCastingMode;
                    mr.receiveShadows = srcMr.receiveShadows;
                    GameObjectUtility.SetStaticEditorFlags(go, flags);
                }
                GameObjectUtility.SetStaticEditorFlags(splitRoot.gameObject, flags);
                srcMr.enabled = false; // 합쳐진 원본은 끔 (오브젝트·메시는 그대로 둠)
                PrefabUtility.SaveAsPrefabAsset(root, TownPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            Debug.Log("[Split] 완료: " + string.Join(", ", counter.Select(kv => kv.Key + " " + kv.Value)) + " (원본 정점 " + n + ")");
        }

        class Item { public int key; public Bounds bounds; public List<int> tris; public string kind, name; public Vector3 pivot; public Mesh mesh; }
        class Grp { public List<int> comps = new List<int>(); public Bounds bounds; }

        static Mesh BuildMesh(Item it, Vector3[] v, Vector3[] nrm, Vector2[] uv, Vector4[] tan)
        {
            var remap = new Dictionary<int, int>();
            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nu = new List<Vector2>(); var nt = new List<Vector4>();
            var idx = new int[it.tris.Count];
            for (int i = 0; i < it.tris.Count; i++)
            {
                int o = it.tris[i]; int m;
                if (!remap.TryGetValue(o, out m))
                {
                    m = nv.Count; remap[o] = m;
                    nv.Add(v[o] - it.pivot);
                    if (nrm.Length == v.Length) nn.Add(nrm[o]);
                    if (uv.Length == v.Length) nu.Add(uv[o]);
                    if (tan.Length == v.Length) nt.Add(tan[o]);
                }
                idx[i] = m;
            }
            var mesh = new Mesh { name = it.name };
            if (nv.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(nv);
            if (nn.Count > 0) mesh.SetNormals(nn);
            if (nu.Count > 0) mesh.SetUVs(0, nu);
            if (nt.Count > 0) mesh.SetTangents(nt);
            mesh.SetTriangles(idx, 0);
            mesh.RecalculateBounds();
            if (nn.Count == 0) mesh.RecalculateNormals();
            return mesh;
        }

        static Texture2D ReadPalette()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Miniature/Materials/M_LowPolyModels.mat");
            var tex = mat ? mat.mainTexture : null;
            if (!tex) return null;
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(tex, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0); t.Apply();
            t.filterMode = FilterMode.Point;
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            return t;
        }

        static List<Grp> Groups(int[] p, List<Bounds> b)
        {
            var map = new Dictionary<int, Grp>();
            for (int i = 0; i < p.Length; i++)
            {
                int r = Find(p, i); Grp g;
                if (!map.TryGetValue(r, out g)) { g = new Grp { bounds = b[i] }; map[r] = g; } else g.bounds.Encapsulate(b[i]);
                g.comps.Add(i);
            }
            return map.Values.ToList();
        }

        static bool Elongated(Bounds b)
        {
            var s = b.size; float mx = Mathf.Max(s.x, Mathf.Max(s.y, s.z)), mn = Mathf.Min(s.x, Mathf.Min(s.y, s.z));
            return mx > 8f * mn;
        }

        // 묶음 가운데 바닥에 가는 줄기가 있으면 나무로 봄
        static bool HasTrunk(Grp g, List<Bounds> cb)
        {
            var c = g.bounds.center;
            foreach (var i in g.comps)
            {
                var b = cb[i];
                if (b.size.x < 0.7f && b.size.z < 0.7f && b.size.y > 0.6f && b.min.y < g.bounds.min.y + 0.2f
                    && Mathf.Abs(b.center.x - c.x) < 0.6f && Mathf.Abs(b.center.z - c.z) < 0.6f) return true;
            }
            return false;
        }

        static float Vol(Bounds b) { return b.size.x * b.size.y * b.size.z; }
        static int Find(int[] p, int x) { while (p[x] != x) { p[x] = p[p[x]]; x = p[x]; } return x; }
        static void Union(int[] p, int a, int b) { a = Find(p, a); b = Find(p, b); if (a != b) p[b] = a; }
    }
}
