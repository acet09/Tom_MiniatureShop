using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Miniature.EditorTools
{
    /// <summary>
    /// 1204f: 180cm 성인 남성(눈높이 1.68m · 팔꿈치 1.10m) 기준으로 비율 맞추기 + 실사 품질 무료 에셋(Poly Haven, CC0).
    /// ① 계산대 1.04m → 0.95m (계산대 위 물건도 같이 내림)
    /// ② 손님 NPC 키 1.9m대 → 1.70m 안팎
    /// ③ 가로등: 굵기 0.9m 덩어리 → Poly Haven 클래식 가로등 (3.9m, 기둥 지름 ~0.15m)
    /// ④ 쓰레기통 0.55m → Poly Haven 금속 쓰레기통 (0.9m)
    /// ⑤ 카페 테라스 → Poly Haven 야외 테이블·의자 세트
    /// 원래 것은 숨김(DecorHidden), 만든 것은 "(1204b)" → 꾸밈 메뉴의 되돌리기로 함께 원래대로 (계산대 높이·NPC 크기는 아래 '비율 되돌리기')
    /// </summary>
    public static class Proportion1204
    {
        const string Menu = "Tools/Miniature/비율·에셋 정리 (1204f)/";
        const string PH = "Assets/_Miniature/ThirdParty/PolyHaven";
        const string Tag = " (1204b)";
        const float CounterTarget = 0.95f;
        const string StateKey = "Proportion1204_state.json";

        [System.Serializable] class State { public float counterDelta; public List<string> npc = new List<string>(); public List<float> npcScale = new List<float>(); }

        [MenuItem(Menu + "적용 (계산대·NPC·가로등·쓰레기통·카페 테라스)")]
        public static void Apply()
        {
            SetupAssets();
            var st = Load();
            var log = new System.Text.StringBuilder();
            log.Append(Counter(st));
            log.Append(Npcs(st));
            log.Append(Lamps());
            log.Append(Trash());
            log.Append(Cafe());
            Save(st);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[비율 1204f] " + log + " 씬 저장(Ctrl+S) 필요");
        }

        [MenuItem(Menu + "비율 되돌리기 (계산대 높이·NPC 크기)")]
        public static void RevertProportion()
        {
            var st = Load();
            if (st.counterDelta > 0f) { MoveCounter(-st.counterDelta); st.counterDelta = 0f; }
            for (int i = 0; i < st.npc.Count; i++)
            {
                var g = GameObject.Find(st.npc[i]);
                if (g) { Undo.RecordObject(g.transform, "npc"); g.transform.localScale = Vector3.one * st.npcScale[i]; }
            }
            st.npc.Clear(); st.npcScale.Clear();
            Save(st);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[비율 1204f] 계산대 높이·NPC 크기 원래대로");
        }

        static string StatePath => Path.Combine(Application.dataPath, "_Miniature/ThirdParty/PolyHaven", StateKey);
        static State Load() => File.Exists(StatePath) ? JsonUtility.FromJson<State>(File.ReadAllText(StatePath)) : new State();
        static void Save(State s) { File.WriteAllText(StatePath, JsonUtility.ToJson(s, true)); }

        // ------------------------------------------------------------------
        // ① 계산대
        static readonly string[] OnCounter =
        {
            "--WORKSHOP 소품 (Props)--/3_손님 구역 (계산대·수리 테이블·수리 완료 선반)/FigureBase",
            "--WORKSHOP 소품 (Props)--/3_손님 구역 (계산대·수리 테이블·수리 완료 선반)/Model_Knight",
            "--WORKSHOP 소품 (Props)--/3_손님 구역 (계산대·수리 테이블·수리 완료 선반)/PottedPlant",
            "--WORKSHOP 소품 (Props)--/3_손님 구역 (계산대·수리 테이블·수리 완료 선반)/ChalkSign (미니어처 수리점)",
            "--WORKSHOP 소품 (Props)--/3_손님 구역 (계산대·수리 테이블·수리 완료 선반)/RepairWaiting (수리 대기)",
            "--SHOP FLOW (용성)--/Cloth (덮개 천)",
            "--SHOP FLOW (용성)--/CounterSpotMarker",
            "--SHOP FLOW (용성)--/AcceptPanel (의뢰 수락)",
            "--SHOP FLOW (용성)--/CarrySpots (미니어처 놓는 자리)/Counter",
        };

        static string Counter(State st)
        {
            var top = GameObject.Find("--WORKSHOP (수리점)--/Counter (계산대)/Top");
            if (!top) return "계산대 못 찾음. ";
            float now = top.GetComponent<Renderer>().bounds.max.y;
            float d = now - CounterTarget;
            if (d < 0.01f) return $"계산대 이미 {now:F2}m. ";
            MoveCounter(d);
            st.counterDelta += d;
            return $"계산대 {now:F2}→{CounterTarget:F2}m. ";
        }

        static void MoveCounter(float d)
        {
            var c = GameObject.Find("--WORKSHOP (수리점)--/Counter (계산대)").transform;
            foreach (Transform ch in c)
            {
                Undo.RecordObject(ch, "counter");
                if (ch.name == "Body")
                {
                    // 몸통: 바닥은 그대로, 키만 줄임
                    var r = ch.GetComponent<Renderer>(); float h = r.bounds.size.y, bottom = r.bounds.min.y;
                    float k = (h - d) / h;
                    ch.localScale = new Vector3(ch.localScale.x, ch.localScale.y * k, ch.localScale.z);
                    float nb = r.bounds.min.y; ch.position += Vector3.up * (bottom - nb);
                }
                else ch.position -= Vector3.up * d;
            }
            foreach (var p in OnCounter)
            {
                var g = FindIncl(p);
                if (!g) continue;
                Undo.RecordObject(g.transform, "counter"); g.transform.position -= Vector3.up * d;
            }
        }

        static GameObject FindIncl(string path)
        {
            var g = GameObject.Find(path);
            if (g) return g;
            int i = path.LastIndexOf('/');
            var parent = i > 0 ? GameObject.Find(path.Substring(0, i)) : null;
            if (!parent) return null;
            var t = parent.transform.Find(path.Substring(i + 1));
            return t ? t.gameObject : null;
        }

        // ------------------------------------------------------------------
        // ② 손님 NPC: 머리 꼭대기 1.70m 안팎 (손님마다 조금씩 다르게)
        static string Npcs(State st)
        {
            var targets = new Dictionary<string, float> { { "Customer (손님)", 1.68f }, { "Customer_B (손님 2)", 1.74f }, { "Customer_C (손님 3)", 1.62f } };
            var sb = new System.Text.StringBuilder();
            foreach (var n in Object.FindObjectsByType<SimpleNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!targets.TryGetValue(n.name, out var target)) continue;
                var sk = n.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (sk.Length == 0) continue;
                Bounds b = sk[0].bounds; foreach (var s in sk) b.Encapsulate(s.bounds);
                float top = b.max.y - n.transform.position.y;
                if (top < 0.5f) continue;
                float k = target / top;
                if (Mathf.Abs(k - 1f) < 0.02f) continue;
                var path = PathOf(n.transform);
                if (!st.npc.Contains(path)) { st.npc.Add(path); st.npcScale.Add(n.transform.localScale.x); }
                Undo.RecordObject(n.transform, "npc");
                n.transform.localScale *= k;
                sb.Append($"{n.name} {top:F2}→{target:F2}m ");
            }
            return sb.Length > 0 ? "NPC: " + sb + ". " : "NPC 그대로. ";
        }

        static string PathOf(Transform t) { var p = t.name; while (t.parent) { t = t.parent; p = t.name + "/" + p; } return p; }

        // ------------------------------------------------------------------
        // ③④⑤ 길거리 소품을 Poly Haven 모델로
        static string Lamps()
        {
            var props = GameObject.Find("--STREET (주변 번화가)--/Props (가로등·나무·벤치)");
            if (!props) return "";
            ClearMade(props.transform, "가로등_");
            int n = 0;
            foreach (Transform t in ListChildren(props.transform, "Lamppost_"))
            {
                var c = Center(t.gameObject); c.y = t.position.y;
                // 팔이 보도 방향(z)을 따라가게 → 차도·건물 쪽으로 튀어나오지 않음
                var g = Place("street_lamp_01", props.transform, "가로등_클래식", c, 90f);
                var cap = g.AddComponent<CapsuleCollider>(); cap.center = new Vector3(0, 1.9f, 0); cap.height = 3.8f; cap.radius = 0.12f;
                HideOriginal(t.gameObject); n++;
            }
            return $"가로등 {n}개 교체. ";
        }

        static string Trash()
        {
            var props = GameObject.Find("--STREET (주변 번화가)--/Props (가로등·나무·벤치)");
            if (!props) return "";
            ClearMade(props.transform, "쓰레기통_");
            int n = 0;
            foreach (Transform t in ListChildren(props.transform, "TrashCan"))
            {
                var c = Center(t.gameObject); c.y = t.position.y;
                var g = Place("metal_trash_can", props.transform, "쓰레기통_금속", c, (c.z * 41f) % 360f);
                var bc = g.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.45f, 0); bc.size = new Vector3(0.55f, 0.9f, 0.55f);
                HideOriginal(t.gameObject); n++;
            }
            return $"쓰레기통 {n}개 교체. ";
        }

        static string Cafe()
        {
            var props = GameObject.Find("--STREET (주변 번화가)--/Props (가로등·나무·벤치)");
            var terrace = props ? props.transform.Find("Cafe_Terrace") : null;
            if (!terrace) return "";
            ClearMade(props.transform, "카페테라스_");
            var b = BoundsOf(terrace.gameObject);
            int n = 0;
            for (int i = 0; i < 2; i++)
            {
                var c = new Vector3(b.center.x, terrace.position.y, Mathf.Lerp(b.min.z + 1.1f, b.max.z - 1.1f, i));
                var g = Place("outdoor_table_chair_set_01", props.transform, "카페테라스_야외 테이블", c, i == 0 ? 0f : 180f);
                var bc = g.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.4f, 0); bc.size = new Vector3(0.75f, 0.8f, 1.7f);
                n++;
            }
            HideOriginal(terrace.gameObject);
            return $"카페 테라스 테이블 세트 {n}개. ";
        }

        static List<Transform> ListChildren(Transform p, string prefix)
        {
            var l = new List<Transform>();
            foreach (Transform c in p) if (c.name.StartsWith(prefix)) l.Add(c);
            return l;
        }

        static void ClearMade(Transform parent, string prefix)
        {
            var l = new List<GameObject>();
            foreach (Transform c in parent) if (c.name.StartsWith(prefix) && c.name.EndsWith(Tag)) l.Add(c.gameObject);
            foreach (var g in l) Undo.DestroyObjectImmediate(g);
        }

        internal static void HideOriginal(GameObject g)
        {
            if (!g.activeSelf) return;
            if (!g.GetComponent<DecorHidden>()) Undo.AddComponent<DecorHidden>(g);
            Undo.RecordObject(g, "hide"); g.SetActive(false);
        }

        internal static Bounds BoundsOf(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>(true);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
        static Vector3 Center(GameObject g) => BoundsOf(g).center;

        /// 모델을 놓고, 바닥 가운데가 c 에 오게 맞춤 (모델 원점이 어디 있든)
        internal static GameObject Place(string asset, Transform parent, string name, Vector3 c, float yaw)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{PH}/{asset}/{asset}.obj");
            var host = new GameObject(name + Tag);
            Undo.RegisterCreatedObjectUndo(host, "ph");
            host.transform.SetParent(parent, false);
            host.transform.SetPositionAndRotation(c, Quaternion.Euler(0, yaw, 0));
            var m = (GameObject)PrefabUtility.InstantiatePrefab(pf, host.transform);
            m.transform.localPosition = Vector3.zero; m.transform.localRotation = Quaternion.identity;
            foreach (var r in m.GetComponentsInChildren<MeshRenderer>())
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) ms[i] = MatFor(asset, ms[i] ? ms[i].name : asset);
                r.sharedMaterials = ms;
            }
            var b = BoundsOf(m);
            var off = new Vector3(c.x - b.center.x, c.y - b.min.y, c.z - b.center.z);
            m.transform.position += off;
            return host;
        }

        // ------------------------------------------------------------------
        // 재질 (URP Lit: 색 + 노멀 + 금속도/광택 + 차폐, 유리 = 반투명, 전구 = 빛남)
        internal static void SetupAssets()
        {
            foreach (var dir in Directory.GetDirectories(Path.Combine(Application.dataPath, "_Miniature/ThirdParty/PolyHaven")))
            {
                var asset = Path.GetFileName(dir);
                var mi = AssetImporter.GetAtPath($"{PH}/{asset}/{asset}.obj") as ModelImporter;
                if (mi && (mi.materialImportMode != ModelImporterMaterialImportMode.ImportStandard || mi.globalScale != 1f))
                { mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; mi.globalScale = 1f; mi.SaveAndReimport(); }
                foreach (var f in Directory.GetFiles(Path.Combine(dir, "Textures"), "*.png"))
                {
                    var p = $"{PH}/{asset}/Textures/{Path.GetFileName(f)}";
                    var ti = AssetImporter.GetAtPath(p) as TextureImporter; if (!ti) continue;
                    bool nor = p.EndsWith("_nor_gl.png"), lin = nor || p.EndsWith("_metal.png") || p.EndsWith("_ao.png");
                    var type = nor ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    if (ti.textureType != type || ti.sRGBTexture == lin || ti.maxTextureSize != 1024)
                    { ti.textureType = type; ti.sRGBTexture = !lin; ti.maxTextureSize = 1024; ti.SaveAndReimport(); }
                }
                if (!AssetDatabase.IsValidFolder($"{PH}/{asset}/Materials")) AssetDatabase.CreateFolder($"{PH}/{asset}", "Materials");
            }
            AssetDatabase.SaveAssets();
        }

        static Material MatFor(string asset, string slot)
        {
            slot = slot.Replace(" (Instance)", "");
            var path = $"{PH}/{asset}/Materials/PH_{slot}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (slot.EndsWith("_glass"))
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000;
                m.SetColor("_BaseColor", new Color(1f, 0.93f, 0.78f, 0.35f)); m.SetFloat("_Smoothness", 0.95f);
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1f, 0.8f, 0.5f) * 0.6f);
            }
            else if (slot.EndsWith("_bulb"))
            {
                m.SetColor("_BaseColor", new Color(1f, 0.92f, 0.75f));
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1f, 0.78f, 0.45f) * 3f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                string T(string suf) => $"{PH}/{asset}/Textures/{slot}_{suf}.png";
                var diff = AssetDatabase.LoadAssetAtPath<Texture2D>(T("diff"));
                var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(T("nor_gl"));
                var met = AssetDatabase.LoadAssetAtPath<Texture2D>(T("metal"));
                var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(T("ao"));
                if (diff) m.SetTexture("_BaseMap", diff);
                m.SetColor("_BaseColor", Color.white);
                if (nor) { m.SetTexture("_BumpMap", nor); m.EnableKeyword("_NORMALMAP"); }
                if (met) { m.SetTexture("_MetallicGlossMap", met); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); m.SetFloat("_SmoothnessTextureChannel", 0f); }
                if (ao) { m.SetTexture("_OcclusionMap", ao); m.EnableKeyword("_OCCLUSIONMAP"); m.SetFloat("_OcclusionStrength", 1f); }
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }
}
