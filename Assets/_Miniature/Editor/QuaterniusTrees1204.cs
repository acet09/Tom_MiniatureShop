using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Miniature.EditorTools
{
    /// <summary>
    /// 1204e: 가로수를 무료 에셋(Quaternius Ultimate Stylized Nature, CC0)으로.
    /// 서쪽 = 느티나무 역할(NormalTree, 둥근 활엽수) / 동쪽 = 단풍나무(MapleTree).
    /// 잎은 알파 컷아웃 + 양면 URP 재질. 원래 가로수는 숨김(DecorHidden) 그대로, 되돌리기는 꾸밈 메뉴의 되돌리기와 같이 됨.
    /// </summary>
    public static class QuaterniusTrees1204
    {
        const string Menu = "Tools/Miniature/가게 꾸밈·식물 (1204b)/";
        const string Root = "Assets/_Miniature/ThirdParty/Quaternius_Nature";
        const string Tag = " (1204b)";

        public enum MapleColor { 빨강, 주황, 초록, 벚꽃분홍 }
        public static MapleColor mapleColor = MapleColor.빨강;

        [MenuItem(Menu + "가로수 에셋 (느티나무·단풍나무)")]
        public static void Apply()
        {
            Setup();
            var up = GameObject.Find("--STREET (주변 번화가)--/Props (가로등·나무·벤치)/UP (1204)");
            if (!up) return;
            // 이전 가로수(직접 만든 초안 / 이 메뉴로 만든 것) 지우기
            var old = new List<GameObject>();
            foreach (Transform c in up.transform) if (c.name.StartsWith("가로수_") && c.name.EndsWith(Tag)) old.Add(c.gameObject);
            foreach (var g in old) Undo.DestroyObjectImmediate(g);

            var spots = new List<Transform>();
            foreach (Transform c in up.transform) if (c.name.StartsWith("Tree_")) spots.Add(c);
            int n = 0, iw = 0, ie = 0;
            foreach (var t in spots)
            {
                bool west = t.name.StartsWith("Tree_W");
                string kind = west ? "NormalTree" : "MapleTree";
                int[] pick = west ? new[] { 1, 2, 4, 3 } : new[] { 2, 3, 1, 5 };
                int v = west ? pick[iw++ % pick.Length] : pick[ie++ % pick.Length];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Models/{kind}_{v}.fbx");
                if (!pf) continue;
                var host = new GameObject((west ? "가로수_느티나무" : "가로수_단풍나무") + Tag);
                Undo.RegisterCreatedObjectUndo(host, "tree");
                host.transform.SetParent(up.transform, false);
                host.transform.SetPositionAndRotation(t.position, Quaternion.Euler(0, (t.position.z * 53f) % 360f, 0));
                var model = (GameObject)PrefabUtility.InstantiatePrefab(pf, host.transform);
                model.transform.localPosition = Vector3.zero;
                // NormalTree FBX 는 임포트 때 x 90° 가 한 번 더 붙어 옆으로 누움 → 이미 Y 가 위이므로 회전 0
                if (kind == "NormalTree") model.transform.localRotation = Quaternion.identity;
                // 재질: 이름에 Bark / Leaves 가 들어간 칸에 맞춰 바꿈
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    var ms = r.sharedMaterials;
                    for (int i = 0; i < ms.Length; i++)
                    {
                        var nm = ms[i] ? ms[i].name : "";
                        if (nm.Contains("Bark")) ms[i] = Mat(kind + "_Bark");
                        else if (nm.Contains("Leaves")) ms[i] = Mat(kind + "_Leaves");
                    }
                    r.sharedMaterials = ms;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
                // 크기: 키를 목표 높이로 (느티나무 6.2m · 단풍나무 5.4m), 바닥을 땅에
                var b = Bounds(model);
                float target = west ? 6.2f : 5.4f;
                if (b.size.y > 0.1f) model.transform.localScale = Vector3.one * (target / b.size.y);
                b = Bounds(model);
                model.transform.position += Vector3.up * (t.position.y - b.min.y);
                // 줄기 충돌
                var cap = host.AddComponent<CapsuleCollider>(); cap.center = new Vector3(0, 1.2f, 0); cap.height = 2.4f; cap.radius = 0.22f;
                // 원래 가로수 숨기기
                if (t.gameObject.activeSelf)
                {
                    if (!t.GetComponent<DecorHidden>()) Undo.AddComponent<DecorHidden>(t.gameObject);
                    Undo.RecordObject(t.gameObject, "hide"); t.gameObject.SetActive(false);
                }
                n++;
            }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[가로수 1204e] Quaternius 나무 {n}그루 (서쪽 느티나무 · 동쪽 단풍나무 {mapleColor}). 씬 저장(Ctrl+S) 필요");
        }

        [MenuItem(Menu + "단풍나무 색: 빨강")] static void C0() { mapleColor = MapleColor.빨강; Recolor(); }
        [MenuItem(Menu + "단풍나무 색: 주황")] static void C1() { mapleColor = MapleColor.주황; Recolor(); }
        [MenuItem(Menu + "단풍나무 색: 초록 (여름)")] static void C2() { mapleColor = MapleColor.초록; Recolor(); }
        [MenuItem(Menu + "단풍나무 색: 벚꽃 분홍")] static void C3() { mapleColor = MapleColor.벚꽃분홍; Recolor(); }

        static void Recolor()
        {
            Setup();
            Debug.Log("[가로수 1204e] 단풍나무 잎 색: " + mapleColor);
        }

        static Bounds Bounds(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        // ------------------------------------------------------------------
        static void Setup()
        {
            foreach (var n in new[] { "NormalTree_Bark_Normal", "MapleTree_Bark_Normal" }) Import($"{Root}/Textures/{n}.png", true, 1024);
            foreach (var n in new[] { "NormalTree_Bark", "MapleTree_Bark" }) Import($"{Root}/Textures/{n}.png", false, 1024);
            foreach (var n in new[] { "NormalTree_Leaves", "NormalTree_Leaves_Dark", "MapleTree_Leaves", "MapleTree_Leaves_BW" }) Import($"{Root}/Textures/{n}.png", false, 1024, true);
            if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");

            Bark("NormalTree_Bark", "NormalTree_Bark", "NormalTree_Bark_Normal");
            Bark("MapleTree_Bark", "MapleTree_Bark", "MapleTree_Bark_Normal");
            Leaves("NormalTree_Leaves", "NormalTree_Leaves", Color.white);
            // 단풍나무: 원래 빨간 잎, 또는 흑백 잎에 색을 입혀 주황·초록·벚꽃 분홍
            switch (mapleColor)
            {
                case MapleColor.빨강: Leaves("MapleTree_Leaves", "MapleTree_Leaves", Color.white); break;
                case MapleColor.주황: Leaves("MapleTree_Leaves", "MapleTree_Leaves_BW", new Color(1f, 0.62f, 0.22f)); break;
                case MapleColor.초록: Leaves("MapleTree_Leaves", "MapleTree_Leaves_BW", new Color(0.55f, 0.8f, 0.35f)); break;
                default: Leaves("MapleTree_Leaves", "MapleTree_Leaves_BW", new Color(1f, 0.78f, 0.86f)); break;
            }
            AssetDatabase.SaveAssets();
        }

        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/Q_{name}.mat");

        static Material Get(string name)
        {
            var path = $"{Root}/Materials/Q_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            return m;
        }

        static void Bark(string name, string tex, string normal)
        {
            var m = Get(name);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/{tex}.png"));
            m.SetColor("_BaseColor", Color.white);
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/{normal}.png");
            if (n) { m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(m);
        }

        static void Leaves(string name, string tex, Color tint)
        {
            var m = Get(name);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/{tex}.png"));
            m.SetColor("_BaseColor", tint);
            // 알파 컷아웃 + 양면
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.45f); m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f); m.doubleSidedGI = true;
            m.SetFloat("_Smoothness", 0.15f);
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            EditorUtility.SetDirty(m);
        }

        static void Import(string path, bool normal, int max, bool alpha = false)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) return;
            bool dirty = false;
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != type) { ti.textureType = type; dirty = true; }
            if (ti.maxTextureSize != max) { ti.maxTextureSize = max; dirty = true; }
            if (alpha && !ti.alphaIsTransparency) { ti.alphaIsTransparency = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.45f; dirty = true; }
            if (dirty) ti.SaveAndReimport();
        }
    }
}
