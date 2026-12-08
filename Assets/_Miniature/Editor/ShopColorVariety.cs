using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Miniature.EditorTools
{
    /// <summary>
    /// 1204: 가게마다 벽색·사용감 다르게.
    /// - 톰의 미니어처 수리점(Room 벽·천장): 깨끗한 회벽
    /// - 길가 상점: 회벽 가게는 사용감 3단계(약·중·강) 중 하나 + 무늬 위치 랜덤,
    ///   벽돌 가게는 때 낀 벽돌 2종 중 하나. 채움 상점은 색도 서로 안 겹치게 새로 뽑음
    ///   (이름 있는 상점은 대표 색 유지하고 살짝만 흔듦)
    /// 상점 이름으로 씨앗을 정해서, 다시 눌러도 같은 결과. '다시 섞기'로 새로 뽑기.
    /// </summary>
    public static class ShopColorVariety
    {
        const string Menu = "Tools/Miniature/가게 틈새·사용감 (1204)/";
        const string TexDir = "Assets/_Miniature/Textures/Worn";
        const string BackupPath = TexDir + "/backup_가게색.json";
        const string ShopsPath = "--STREET (주변 번화가)--/Shops (상점)";
        static readonly string[] CleanMats = { "Assets/_Miniature/Materials/Polish/M_Wall__polish.mat", "Assets/_Miniature/Materials/Polish/M_Ceiling__polish.mat" };

        [System.Serializable] class Entry { public string mat, baseMap; public Color color; public Vector2 offset; }
        [System.Serializable] class Backup { public List<Entry> items = new List<Entry>(); }

        [MenuItem(Menu + "가게마다 벽색·사용감 다르게")]
        public static void Apply() => Run(0);

        [MenuItem(Menu + "가게마다 벽색·사용감 다시 섞기")]
        public static void Reshuffle() => Run(System.Environment.TickCount);

        [MenuItem(Menu + "가게 벽색 되돌리기")]
        public static void Revert()
        {
            if (!File.Exists(BackupPath)) { Debug.Log("[가게 벽색] 되돌릴 기록 없음"); return; }
            var bk = JsonUtility.FromJson<Backup>(File.ReadAllText(BackupPath));
            foreach (var e in bk.items)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(e.mat); if (!m) continue;
                Undo.RecordObject(m, "shop color revert");
                var t = string.IsNullOrEmpty(e.baseMap) ? null : AssetDatabase.LoadAssetAtPath<Texture>(e.baseMap);
                m.SetTexture("_BaseMap", t); if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", t);
                m.SetColor("_BaseColor", e.color); if (m.HasProperty("_Color")) m.SetColor("_Color", e.color);
                m.SetTextureOffset("_BaseMap", e.offset);
                EditorUtility.SetDirty(m);
            }
            File.Delete(BackupPath); File.Delete(BackupPath + ".meta");
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets();
            Debug.Log($"[가게 벽색] 원래대로 {bk.items.Count}개");
        }

        static void Run(int salt)
        {
            foreach (var n in new[] { "T_Clean_plaster", "T_Worn_plaster_A", "T_Worn_plaster_B", "T_Worn_plaster_C", "T_Worn_brick_A", "T_Worn_brick_B" })
                Import($"{TexDir}/{n}.png", false);
            foreach (var n in new[] { "T_Clean_plaster_N", "T_Worn_plaster_A_N", "T_Worn_plaster_B_N", "T_Worn_plaster_C_N" })
                Import($"{TexDir}/{n}.png", true);

            var bk = File.Exists(BackupPath) ? JsonUtility.FromJson<Backup>(File.ReadAllText(BackupPath)) : new Backup();
            int done = 0;

            // 1) 톰의 가게: 깨끗하게
            foreach (var p in CleanMats)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (!m) continue;
                Remember(bk, m);
                SetTex(m, "T_Clean_plaster", true);
                done++;
            }

            // 2) 길가 상점: 랜덤
            var shops = GameObject.Find(ShopsPath);
            var usedHues = new List<float>();
            if (shops)
                foreach (Transform s in shops.transform)
                {
                    var body = s.Find("Body"); var r = body ? body.GetComponent<Renderer>() : null;
                    if (!r || !r.sharedMaterial) continue;
                    var m = r.sharedMaterial;
                    var path = AssetDatabase.GetAssetPath(m);
                    if (string.IsNullOrEmpty(path) || path.Contains("/Taesin/")) continue;
                    Remember(bk, m);
                    var rnd = new System.Random(Hash(s.name) ^ salt);
                    var orig = bk.items.Find(e => e.mat == path);
                    bool brick = m.name.Contains("Brick") || (orig != null && orig.baseMap.Contains("Brick"));
                    bool infill = s.name.Contains("(채움)");

                    if (brick) SetTex(m, rnd.Next(2) == 0 ? "T_Worn_brick_A" : "T_Worn_brick_B", false);
                    else SetTex(m, new[] { "T_Worn_plaster_A", "T_Worn_plaster_B", "T_Worn_plaster_C" }[rnd.Next(3)], true);
                    m.SetTextureOffset("_BaseMap", new Vector2((float)rnd.NextDouble(), (float)rnd.NextDouble()));

                    Color baseCol = orig != null ? orig.color : m.GetColor("_BaseColor");
                    Color c;
                    if (infill) c = brick ? BrickColor(rnd) : PastelColor(rnd, usedHues);
                    else
                    {
                        // 이름 있는 상점: 대표 색 유지, 밝기·채도만 살짝
                        Color.RGBToHSV(baseCol, out var h, out var sa, out var v);
                        c = Color.HSVToRGB(h, Mathf.Clamp01(sa * Rand(rnd, 0.9f, 1.1f)), Mathf.Clamp01(v * Rand(rnd, 0.94f, 1.04f)));
                    }
                    m.SetColor("_BaseColor", c); if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                    EditorUtility.SetDirty(m);
                    done++;
                }

            File.WriteAllText(BackupPath, JsonUtility.ToJson(bk, true));
            AssetDatabase.ImportAsset(BackupPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[가게 벽색] 재질 {done}개 (톰의 가게 = 깨끗, 상점 = 색·사용감 랜덤). 재질만 바뀌어서 씬 저장은 필요 없음");
        }

        static void Remember(Backup bk, Material m)
        {
            var path = AssetDatabase.GetAssetPath(m);
            if (bk.items.Exists(e => e.mat == path)) return;
            var t = m.GetTexture("_BaseMap");
            bk.items.Add(new Entry { mat = path, baseMap = t ? AssetDatabase.GetAssetPath(t) : "", color = m.GetColor("_BaseColor"), offset = m.GetTextureOffset("_BaseMap") });
        }

        static void SetTex(Material m, string tex, bool withNormal)
        {
            var a = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{tex}.png");
            if (!a) return;
            Undo.RecordObject(m, "shop color variety");
            m.SetTexture("_BaseMap", a); if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", a);
            if (withNormal)
            {
                var n = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{tex}_N.png");
                if (n) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
            }
        }

        /// 서로 너무 비슷하지 않은 부드러운 색 (색상환에서 이미 쓴 색과 0.06 이상 떨어지게)
        static Color PastelColor(System.Random rnd, List<float> used)
        {
            float h = 0f;
            for (int i = 0; i < 30; i++)
            {
                h = (float)rnd.NextDouble();
                bool ok = true;
                foreach (var u in used) if (Mathf.Abs(Mathf.DeltaAngle(h * 360f, u * 360f)) < 22f) ok = false;
                if (ok) break;
            }
            used.Add(h);
            return Color.HSVToRGB(h, Rand(rnd, 0.18f, 0.42f), Rand(rnd, 0.74f, 0.92f));
        }

        static Color BrickColor(System.Random rnd) =>
            Color.HSVToRGB(Rand(rnd, 0.0f, 0.085f), Rand(rnd, 0.32f, 0.58f), Rand(rnd, 0.58f, 0.82f));

        static float Rand(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        static int Hash(string s) { unchecked { int h = 23; foreach (var ch in s) h = h * 31 + ch; return h; } }

        static void Import(string path, bool normal)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) return;
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.anisoLevel = 4;
            ti.maxTextureSize = 1024;
            ti.SaveAndReimport();
        }
    }
}
