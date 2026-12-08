using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Miniature.EditorTools
{
    /// <summary>
    /// 1204: 가게 벽 이음매 틈새 없애기 + 사용감 있는 텍스처.
    /// ① 벽 조각(BevelBox)은 모서리가 7mm 깎여 있어서 이어 붙인 곳마다 V자 홈(줄)이 보였음
    ///    → 가게 벽·인방은 모서리 안 깎인 상자 + 월드 좌표 UV(조각이 달라도 무늬가 끊기지 않음)로 바꿈
    /// ② 회벽·바닥 판자·나무에 얼룩·손때·잔금·긁힘·찍힘 텍스처 (직접 생성, 유료 에셋 없음)
    /// 되돌리기 메뉴로 원래대로.
    /// </summary>
    public static class ShopWornSetup
    {
        const string Menu = "Tools/Miniature/가게 틈새·사용감 (1204)/";
        const string TexDir = "Assets/_Miniature/Textures/Worn";
        const string MeshDir = "Assets/_Miniature/Meshes/Seamless";
        const string MatDir = "Assets/_Miniature/Materials/Polish";
        const string PolishMeshDir = "Assets/_Miniature/Meshes/Polish";
        const string BackupPath = TexDir + "/backup_원래텍스처.json";
        const string RoomPath = "--WORKSHOP (수리점)--/Room";

        static readonly Dictionary<string, string> MatToTex = new Dictionary<string, string>
        {
            { "M_Wall__polish", "T_Worn_plaster" },
            { "M_Ceiling__polish", "T_Worn_plaster" },
            { "M_Trim__polish", "T_Worn_plaster" },
            { "M_Floor__polish", "T_Worn_planks" },
            { "M_Wood__polish", "T_Worn_wood" },
            { "M_WoodDark__polish", "T_Worn_wood" },
            { "M_Door__polish", "T_Worn_wood" },
            { "M_ShopDoor__polish", "T_Worn_wood" },
            { "M_Frame__polish", "T_Worn_wood" },
            { "M_P_woodLight__polish", "T_Worn_wood" },
            { "M_P_woodMid__polish", "T_Worn_wood" },
        };

        [System.Serializable] class Entry { public string mat, baseMap, bumpMap; }
        [System.Serializable] class Backup { public List<Entry> items = new List<Entry>(); }

        [MenuItem(Menu + "적용 (틈새 없애기 + 사용감 텍스처)")]
        public static void Apply()
        {
            int t = ApplyTextures();
            int m = SeamlessWalls();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[가게 사용감] 재질 {t}개에 사용감 텍스처 · 벽 조각 {m}개 이음매 없앰. 씬 저장(Ctrl+S) 필요");
        }

        [MenuItem(Menu + "되돌리기")]
        public static void Revert()
        {
            int t = 0, m = 0;
            if (File.Exists(BackupPath))
            {
                var bk = JsonUtility.FromJson<Backup>(File.ReadAllText(BackupPath));
                foreach (var e in bk.items)
                {
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(e.mat);
                    if (!mat) continue;
                    var a = string.IsNullOrEmpty(e.baseMap) ? null : AssetDatabase.LoadAssetAtPath<Texture>(e.baseMap);
                    var n = string.IsNullOrEmpty(e.bumpMap) ? null : AssetDatabase.LoadAssetAtPath<Texture>(e.bumpMap);
                    Undo.RecordObject(mat, "worn revert");
                    mat.SetTexture("_BaseMap", a); if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", a);
                    mat.SetTexture("_BumpMap", n);
                    EditorUtility.SetDirty(mat); t++;
                }
            }
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var mesh = mf.sharedMesh;
                if (!mesh || !mesh.name.StartsWith("Seamless__")) continue;
                var orig = mesh.name.Split(new[] { "__" }, System.StringSplitOptions.None)[1];
                var o = AssetDatabase.LoadAssetAtPath<Mesh>($"{PolishMeshDir}/{orig}.asset");
                if (!o) continue;
                Undo.RecordObject(mf, "worn revert"); mf.sharedMesh = o; m++;
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[가게 사용감] 되돌림: 재질 {t}개 · 벽 조각 {m}개. 씬 저장(Ctrl+S) 필요");
        }

        // ------------------------------------------------------------------
        static int ApplyTextures()
        {
            foreach (var n in new[] { "T_Worn_plaster", "T_Worn_planks", "T_Worn_wood" })
            {
                Import($"{TexDir}/{n}.png", false);
                Import($"{TexDir}/{n}_N.png", true);
            }
            var bk = File.Exists(BackupPath) ? JsonUtility.FromJson<Backup>(File.ReadAllText(BackupPath)) : new Backup();
            int count = 0;
            foreach (var kv in MatToTex)
            {
                var path = $"{MatDir}/{kv.Key}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!mat) continue;
                var a = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{kv.Value}.png");
                var n = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{kv.Value}_N.png");
                if (!a) continue;
                if (!bk.items.Exists(e => e.mat == path))
                {
                    var oa = mat.GetTexture("_BaseMap"); var on = mat.GetTexture("_BumpMap");
                    if (!(oa && oa.name.StartsWith("T_Worn")))
                        bk.items.Add(new Entry { mat = path, baseMap = oa ? AssetDatabase.GetAssetPath(oa) : "", bumpMap = on ? AssetDatabase.GetAssetPath(on) : "" });
                }
                Undo.RecordObject(mat, "worn textures");
                mat.SetTexture("_BaseMap", a); if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", a);
                if (n) { mat.SetTexture("_BumpMap", n); mat.EnableKeyword("_NORMALMAP"); }
                EditorUtility.SetDirty(mat);
                count++;
            }
            File.WriteAllText(BackupPath, JsonUtility.ToJson(bk, true));
            AssetDatabase.ImportAsset(BackupPath);
            AssetDatabase.SaveAssets();
            return count;
        }

        static void Import(string path, bool normal)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) return;
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.anisoLevel = 4;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SaveAndReimport();
        }

        // ------------------------------------------------------------------
        /// 가게 벽·인방: 모서리 안 깎인 상자 + 월드 좌표 UV (1m = UV 1)
        static int SeamlessWalls()
        {
            var room = GameObject.Find(RoomPath);
            if (!room) { Debug.LogWarning("[가게 사용감] Room 을 못 찾음"); return 0; }
            if (!AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.CreateFolder("Assets/_Miniature/Meshes", "Seamless");
            int n = 0;
            foreach (var mf in room.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<MeshRenderer>();
                var mesh = mf.sharedMesh;
                if (!r || !mesh || !r.sharedMaterial) continue;
                if (r.sharedMaterial.name != "M_Wall__polish") continue;
                if (!mesh.name.StartsWith("BevelBox")) continue;
                var box = BuildBox(mf.transform, mesh.name);
                var path = AssetDatabase.GenerateUniqueAssetPath($"{MeshDir}/{box.name}.asset");
                AssetDatabase.CreateAsset(box, path);
                Undo.RecordObject(mf, "seamless walls");
                mf.sharedMesh = box;
                n++;
            }
            AssetDatabase.SaveAssets();
            return n;
        }

        static Mesh BuildBox(Transform t, string origName)
        {
            var v = new List<Vector3>(); var nr = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var d in dirs)
            {
                Vector3 a = d.x != 0 ? Vector3.forward : Vector3.right;
                if (d.z != 0) a = Vector3.right;
                Vector3 b = Vector3.Cross(d, a);
                Vector3 c = d * 0.5f;
                Vector3[] q = { c - a * 0.5f - b * 0.5f, c + a * 0.5f - b * 0.5f, c + a * 0.5f + b * 0.5f, c - a * 0.5f + b * 0.5f };
                int s = v.Count;
                var wn = t.TransformDirection(d).normalized;
                foreach (var p in q)
                {
                    v.Add(p); nr.Add(d);
                    var w = t.TransformPoint(p);
                    float ax = Mathf.Abs(wn.x), ay = Mathf.Abs(wn.y), az = Mathf.Abs(wn.z);
                    if (ax >= ay && ax >= az) uv.Add(new Vector2(w.z, w.y));
                    else if (ay >= az) uv.Add(new Vector2(w.x, w.z));
                    else uv.Add(new Vector2(w.x, w.y));
                }
                // 바깥을 보는 앞면이 되도록 감는 방향 맞춤
                var fn = Vector3.Cross(q[1] - q[0], q[2] - q[0]);
                if (Vector3.Dot(fn, d) > 0f) tri.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
                else tri.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
            }
            var m = new Mesh { name = $"Seamless__{origName}__{t.name}" };
            m.SetVertices(v); m.SetNormals(nr); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }
}
