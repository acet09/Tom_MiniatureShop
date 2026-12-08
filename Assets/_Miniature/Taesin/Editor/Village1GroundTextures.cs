// 태신 영역: 중세마을 1 (키트집 마을) 땅에 흙·잔디 텍스처 입히기 (2026-12-08)
// 메뉴: Tools/Taesin/중세마을1 땅 텍스처 (흙·잔디)
// - 로우폴리에 맞게 사진 같은 고퀄 대신 부드러운 얼룩 + 작은 점(흙)·짧은 풀잎(잔디)만 넣은 256px 텍스처를 코드로 만듦
// - 바닥 메시의 UV 를 마을 기준 가로·세로 좌표로 새로 만든 복사본을 씀 (메시마다 이음매 없이 이어짐). 원래 FBX 는 안 바꿈
// - 색은 키트 원래 색 그대로 (흙 Material_1, 잔디 Material_3). 밝기·크기는 맨 위 값
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Miniature.Missions.EditorTools
{
    public static class Village1GroundTextures
    {
        const string MatDir = "Assets/_Miniature/Taesin/Materials/Village1Kit";
        const string MeshDir = "Assets/_Miniature/Taesin/Town/Meshes/KitGround";
        const string GroundPath = "Village1 (태신)/Walkable (텔레포트 바닥)/KitGround (키트 마을 바닥)";
        /// 텍스처 한 장이 덮는 크기 (m)
        const float Tile = 4f;
        const int Size = 256;
        static readonly Color DirtColor = new Color(0.796f, 0.667f, 0.486f);
        static readonly Color GrassColor = new Color(0.525f, 0.702f, 0.243f);

        [MenuItem("Tools/Taesin/중세마을1 땅 텍스처 (흙·잔디)")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[땅 텍스처] Play 를 끄고 실행하세요"); return; }
            Folder(MatDir); Folder(MeshDir);
            var dirt = MakeMat("M_V1Kit_Dirt", MakeTex("T_V1Kit_Dirt", DirtColor, false));
            var grass = MakeMat("M_V1Kit_Grass", MakeTex("T_V1Kit_Grass", GrassColor, true));

            var root = PrefabUtility.LoadPrefabContents(Village1KitBuilder.TownPrefab);
            try
            {
                var g = root.transform.Find(GroundPath);
                var v = root.transform.Find("Village1 (태신)");
                if (!g) { Debug.LogError("[땅 텍스처] 키트 마을 바닥이 없음 — 먼저 '중세마을1 키트집 마을로 바꾸기'"); return; }
                int nd = 0, ng = 0;
                foreach (Transform c in g)
                {
                    var mr = c.GetComponent<MeshRenderer>(); var mf = c.GetComponent<MeshFilter>();
                    if (!mr || !mf || !mf.sharedMesh) continue;
                    string mn = mr.sharedMaterial ? mr.sharedMaterial.name : "";
                    bool isDirt = mn == "Material_1" || mn == dirt.name, isGrass = mn == "Material_3" || mn == grass.name;
                    if (!isDirt && !isGrass) continue;   // 계단(벽돌)은 그대로
                    var src = mf.sharedMesh;
                    string path = $"{MeshDir}/{c.name}_UV.asset";
                    var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    var toV = v.worldToLocalMatrix * c.localToWorldMatrix;
                    var verts = src.vertices; var uv = new Vector2[verts.Length];
                    for (int i = 0; i < verts.Length; i++) { var p = toV.MultiplyPoint3x4(verts[i]); uv[i] = new Vector2(p.x, p.z) / Tile; }
                    if (m && m == src) { m.uv = uv; EditorUtility.SetDirty(m); }   // 다시 돌릴 때: UV 만 새로
                    else
                    {
                        if (m) AssetDatabase.DeleteAsset(path);
                        var copy = Object.Instantiate(src);
                        copy.name = c.name + "_UV";
                        copy.uv = uv;
                        AssetDatabase.CreateAsset(copy, path); m = copy;
                    }
                    mf.sharedMesh = m;
                    var mc = c.GetComponent<MeshCollider>(); if (mc) mc.sharedMesh = m;
                    mr.sharedMaterial = isDirt ? dirt : grass;
                    if (isDirt) nd++; else ng++;
                }
                PrefabUtility.SaveAsPrefabAsset(root, Village1KitBuilder.TownPrefab);
                AssetDatabase.SaveAssets();
                Debug.Log($"[땅 텍스처] 흙 {nd}곳, 잔디 {ng}곳에 텍스처 입힘 ({Tile}m 마다 반복)");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            Folder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static Material MakeMat(string name, Texture2D tex)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.08f); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------- 텍스처 (이음매 없는 값 노이즈 + 점/풀잎, 몇 단계로 끊어 로우폴리 느낌) ----------------
        static Texture2D MakeTex(string name, Color baseCol, bool grass)
        {
            var rnd = new System.Random(grass ? 7 : 3);
            var px = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float u = (float)x / Size, w = (float)y / Size;
                    float big = Noise(u, w, 4, grass ? 11 : 5) - 0.5f;     // 큰 얼룩
                    float mid = Noise(u, w, 16, grass ? 23 : 17) - 0.5f;   // 잔 얼룩
                    float k = big * 0.16f + mid * 0.07f;
                    k = Mathf.Round(k / 0.035f) * 0.035f;                  // 단계로 끊기
                    var c = baseCol * (1f + k);
                    if (grass) c = Color.Lerp(c, new Color(0.62f, 0.72f, 0.28f), Mathf.Clamp01(big) * 0.35f);   // 밝은 곳은 살짝 노랗게
                    c.a = 1f; px[y * Size + x] = c;
                }
            if (grass)
            {
                for (int i = 0; i < 520; i++)   // 짧은 풀잎 (진한·밝은 세로 선)
                {
                    int x = rnd.Next(Size), y = rnd.Next(Size), len = 3 + rnd.Next(4);
                    float s = rnd.NextDouble() < 0.7 ? 0.82f : 1.12f;
                    for (int j = 0; j < len; j++) Mul(px, x + (j > len / 2 ? 1 : 0), y + j, s);
                }
            }
            else
            {
                for (int i = 0; i < 180; i++)   // 작은 돌·흙 알갱이
                {
                    int x = rnd.Next(Size), y = rnd.Next(Size), r = 1 + rnd.Next(2);
                    float s = rnd.NextDouble() < 0.6 ? 0.86f : 1.1f;
                    for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++) if (dx * dx + dy * dy <= r * r) Mul(px, x + dx, y + dy, s);
                }
            }
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true);
            tex.SetPixels(px); tex.Apply();
            string path = $"{MatDir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat; imp.filterMode = FilterMode.Bilinear; imp.maxTextureSize = 256;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void Mul(Color[] px, int x, int y, float s)
        {
            x = ((x % Size) + Size) % Size; y = ((y % Size) + Size) % Size;
            var c = px[y * Size + x] * s; c.a = 1f; px[y * Size + x] = c;
        }

        /// 이음매 없는 값 노이즈 (격자 n 칸, 끝이 처음과 이어짐)
        static float Noise(float u, float v, int n, int seed)
        {
            float x = u * n, y = v * n;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float a = H(x0, y0, n, seed), b = H(x0 + 1, y0, n, seed), c = H(x0, y0 + 1, n, seed), d = H(x0 + 1, y0 + 1, n, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float H(int x, int y, int n, int seed)
        {
            x = ((x % n) + n) % n; y = ((y % n) + n) % n;
            int h = x * 374761393 + y * 668265263 + seed * 144269;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }
    }
}
