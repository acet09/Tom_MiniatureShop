using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Miniature.EditorTools
{
    /// <summary>
    /// 1204g: 가게 내부 정비
    /// ① 소화기: 벽걸이 → 바닥에 놓는 한국식 소화기 (Poly Haven, 받침대에 '소화기' 글씨)
    /// ② 구석 화분 치우기 (가게 구석엔 보통 화분을 두지 않음)
    /// ③ 쇼윈도: 나무 상자 → 단 높이가 다른 진열대 + 완성 디오라마 3점 + 작은 미니어처 + 가격표
    ///    + 길 쪽에서 읽히는 'SALE' 현수막, 상단 유리 띠 문구
    /// 만든 것은 "(1204b)", 원래 것은 숨김(DecorHidden) → 꾸밈 메뉴 '되돌리기'로 함께 원래대로
    /// </summary>
    public static class ShopInterior1204
    {
        const string Menu = "Tools/Miniature/비율·에셋 정리 (1204f)/";
        const string Tag = " (1204b)";
        const string MatDir = "Assets/_Miniature/Materials/Decor1204";

        [MenuItem(Menu + "가게 내부 정비 (소화기·구석 화분·쇼윈도 진열)")]
        public static void Apply()
        {
            Proportion1204.SetupAssets();
            var log = new System.Text.StringBuilder();
            log.Append(Extinguisher());
            log.Append(CornerPlants());
            log.Append(Window());
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[가게 내부 1204g] " + log + " 씬 저장(Ctrl+S) 필요");
        }

        static void Clear(Transform parent, string prefix)
        {
            var l = new List<GameObject>();
            foreach (Transform c in parent) if (c.name.StartsWith(prefix) && c.name.EndsWith(Tag)) l.Add(c.gameObject);
            foreach (var g in l) Undo.DestroyObjectImmediate(g);
        }

        // ① 소화기 ------------------------------------------------------------
        static string Extinguisher()
        {
            var safe = GameObject.Find("--WORKSHOP 소품 (Props)--/4_안전 구역 (소화기)");
            if (!safe) return "소화기 구역 못 찾음. ";
            Clear(safe.transform, "소화기_");
            Vector3 spot = new Vector3(-4.6f, 0f, -2.78f);   // 화분을 치운 서남쪽 구석 (기대 놓인 판자와 안 겹침)
            foreach (var n in new[] { "FireHoldeWall", "FireExtinguisher" })
            {
                var t = safe.transform.Find(n);
                if (t) Proportion1204.HideOriginal(t.gameObject);
            }
            // 받침대 글씨가 가게 안쪽(+z)을 보게
            var g = Proportion1204.Place("korean_fire_extinguisher_01", safe.transform, "소화기_바닥", spot, 180f);
            var bc = g.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.33f, 0); bc.size = new Vector3(0.3f, 0.66f, 0.3f);
            // 표지판은 소화기 바로 위 (바닥에서 1.2m)
            var sign = safe.transform.Find("Sign_소화기");
            if (sign) { Undo.RecordObject(sign, "sign"); var p = sign.position; sign.position = new Vector3(spot.x, 1.2f, p.z); }
            return "소화기 바닥으로. ";
        }

        // ② 구석 화분 --------------------------------------------------------
        static string CornerPlants()
        {
            int n = 0;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t.name != "PottedPlant") continue;
                var b = Proportion1204.BoundsOf(t.gameObject);
                if (b.min.y > 0.2f) continue;                      // 바닥 화분만 (선반 위 작은 화분은 그대로)
                bool nearX = Mathf.Abs(Mathf.Abs(b.center.x) - 5f) < 0.75f, nearZ = Mathf.Abs(Mathf.Abs(b.center.z) - 3f) < 0.75f;
                if (nearX && nearZ) { Proportion1204.HideOriginal(t.gameObject); n++; }
            }
            return $"구석 화분 {n}개 치움. ";
        }

        // ③ 쇼윈도 -----------------------------------------------------------
        static Material Mat(string name, Color c, float smooth = 0.3f)
        {
            var path = $"{MatDir}/M_D_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); EditorUtility.SetDirty(m);
            return m;
        }
        static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }

        static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name = name; g.transform.SetParent(parent, false);
            g.transform.position = center; g.transform.localScale = size;
            g.GetComponent<MeshRenderer>().sharedMaterial = m;
            return g;
        }

        /// 소화기 표지판(한글 폰트가 들어간 글자판)을 본떠 길 쪽(+x)을 보는 글자판
        static GameObject Sign(Transform parent, string name, Vector3 pos, Vector2 plate, Material plateMat, string text, float charSize, Color col, bool plateOn = true)
        {
            var tmpl = GameObject.Find("--WORKSHOP 소품 (Props)--/4_안전 구역 (소화기)/Sign_소화기");
            if (!tmpl) return null;
            var g = Object.Instantiate(tmpl, parent);
            g.name = name;
            g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, -90f, 0));   // 앞(+z 의 반대)이 길 쪽을 봄
            g.transform.localScale = Vector3.one;
            var pl = g.transform.Find("Plate");
            if (pl) { pl.localScale = new Vector3(plate.x, plate.y, 0.01f); pl.GetComponent<MeshRenderer>().sharedMaterial = plateMat; pl.gameObject.SetActive(plateOn); }
            foreach (var tm in g.GetComponentsInChildren<TextMesh>(true)) { tm.text = text; tm.characterSize = charSize; tm.color = col; tm.gameObject.name = "Text"; }
            return g;
        }

        static string Window()
        {
            var sw = GameObject.Find("--WORKSHOP (수리점)--/ShowWindow (쇼윈도우)");
            if (!sw) return "쇼윈도 못 찾음. ";
            Clear(sw.transform, "쇼윈도");
            foreach (var n in new[] { "Display_Riser", "Display_Item_1", "Display_Item_2", "Display_Item_3" })
            { var t = sw.transform.Find(n); if (t) Proportion1204.HideOriginal(t.gameObject); }

            var root = new GameObject("쇼윈도 진열" + Tag).transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "window");
            root.SetParent(sw.transform, false);
            root.localPosition = Vector3.zero; root.localRotation = Quaternion.identity; root.localScale = Vector3.one;

            var stage = sw.transform.Find("Display_Stage");
            var sb = stage ? Proportion1204.BoundsOf(stage.gameObject) : new Bounds(new Vector3(4.65f, 0.275f, 0.45f), new Vector3(0.7f, 0.55f, 2.5f));
            float top = sb.max.y, x = sb.center.x + 0.02f;
            var wood = Mat("PlinthWood", H("3B2618"), 0.45f);
            var felt = Mat("Felt", H("5B1F2A"), 0.05f);
            var card = Mat("PriceCard", H("F6F1E6"), 0.2f);
            var red = Mat("SaleRed", H("C8202F"), 0.35f);
            var cream = Mat("WindowCream", H("F2E6C8"), 0.2f);

            // 디오라마 3점: 가운데가 가장 높은 단
            var disp = new Dictionary<string, Transform>();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.parent && t.parent.name.StartsWith("진열장 B")) disp[t.name] = t;
            var plan = new[] {
                ("Diorama_Wild West Station 1:500", -0.42f, 0.10f, "₩42,000"),
                ("Diorama_Treasure Island 1:800", 0.45f, 0.30f, "₩58,000"),
                ("Diorama_Winter Village 1:500", 1.32f, 0.18f, "₩45,000"),
            };
            int placed = 0;
            foreach (var (src, z, h, price) in plan)
            {
                var plinthC = new Vector3(x, top + h * 0.5f, z);
                Box(root, "단", plinthC, new Vector3(0.5f, h, 0.5f), wood);
                Box(root, "천", new Vector3(x, top + h + 0.004f, z), new Vector3(0.5f, 0.008f, 0.5f), felt);
                if (disp.TryGetValue(src, out var d))
                {
                    // 주의: 진열 모형들은 진열장 전체가 프리팹 하나(P_DisplayMiniatures)라서 InstantiatePrefab 을 쓰면 진열장 통째가 복사됨
                    //       → 그 모형 하나만 복제
                    var g = Object.Instantiate(d.gameObject, root);
                    g.name = src.Replace("Diorama_", "진열_");
                    g.transform.rotation = d.rotation; g.transform.localScale = d.lossyScale;
                    g.SetActive(true);
                    var b = Proportion1204.BoundsOf(g);
                    g.transform.position += new Vector3(x - b.center.x, top + h + 0.008f - b.min.y, z - b.center.z);
                    placed++;
                }
                // 가격표 (길 쪽으로 세운 작은 카드)
                var tag = Sign(root, "가격표", new Vector3(sb.max.x - 0.05f, top + 0.04f, z), new Vector2(0.16f, 0.07f), card, price, 0.0045f, H("2B2B2B"));
                if (tag) tag.transform.rotation = Quaternion.Euler(-15f, -90f, 0);
            }
            // 작은 미니어처 (디오라마 사이 앞쪽)
            var smalls = new[] { ("Model_Steamship", 0.0f), ("Model_Biplane_Yellow", 0.9f), ("Model_Dragon_Green", 1.62f) };
            foreach (var (src, z) in smalls)
            {
                if (!disp.TryGetValue(src, out var d)) continue;
                var g = Object.Instantiate(d.gameObject, root);   // 모형 하나만 복제 (위 주의 참고)
                g.name = "진열_" + src.Replace("Model_", "");
                g.transform.rotation = d.rotation * Quaternion.Euler(0, 30f, 0); g.transform.localScale = d.lossyScale;
                Box(root, "작은 단", new Vector3(x + 0.12f, top + 0.03f, z), new Vector3(0.18f, 0.06f, 0.18f), wood);
                var b = Proportion1204.BoundsOf(g);
                g.transform.position += new Vector3(x + 0.12f - b.center.x, top + 0.06f - b.min.y, z - b.center.z);
                placed++;
            }

            // SALE 현수막 (가로대에 매달림, 길 쪽에서 읽힘)
            float gx = 4.995f;
            var banner = Sign(root, "SALE 현수막", new Vector3(gx, 1.74f, 0.45f), new Vector2(1.3f, 0.3f), red, "SALE  수리 완료품 최대 30%", 0.011f, Color.white);
            foreach (float dz in new[] { -0.55f, 0.55f })
                Box(root, "줄", new Vector3(gx, 1.92f, 0.45f + dz), new Vector3(0.006f, 0.06f, 0.006f), Mat("Chain", H("8C8C8C"), 0.6f));
            // 상단 유리 띠 문구
            Sign(root, "유리 문구", new Vector3(gx + 0.06f, 2.22f, 0.45f), new Vector2(2.5f, 0.12f), cream, "MINIATURE REPAIR · 수리 · 복원 · 판매", 0.0075f, H("6B4A2E"));
            // 오른쪽 아래 작은 안내 카드
            Sign(root, "상담 카드", new Vector3(gx, 0.95f, 1.62f), new Vector2(0.26f, 0.12f), cream, "수리 상담 환영", 0.006f, H("C8202F"));
            return $"쇼윈도 미니어처 {placed}점 + SALE 현수막. ";
        }
    }
}
