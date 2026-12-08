// 태신 영역: 중세마을 1 의 집·지형을 태신이 준 키트집 마을(Town/Medieval_1_Kit/Medieval_1_Kit.fbx)로 바꿈 (2026-12-08)
// 메뉴: Tools/Taesin/중세마을1 키트집 마을로 바꾸기
// - 처음 한 번 지금 Village1 을 Taesin/Archive/P_Village1_v2_1204 (보관).prefab 로 보관
// - 옛 Buildings·Land·Nature 는 이름 뒤에 "(12-04 옛, 꺼 둠)" 을 붙여 꺼 둠, 옛 바닥(흙·풀·계단)도 꺼 둠
// - 다리(Bridge_Split)·석상 자리·보이지 않는 벽·진입/귀환 자리는 그대로. 키트 마을의 새 돌다리는 넣지 않음
// - 다리 건너 집(키트 집_14)은 House_21 이라는 이름으로, 정면이 -Z 를 보게 감싸서 넣음 (집 벽 수리가 이 이름을 씀)
// - 다시 돌리면 새로 넣은 것만 지우고 다시 만듦
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Miniature.Missions.EditorTools
{
    public static class Village1KitBuilder
    {
        public const string TownPrefab = "Assets/_Miniature/Taesin/Town/P_TownA.prefab";
        const string KitPath = "Assets/_Miniature/Taesin/Town/Medieval_1_Kit/Medieval_1_Kit.fbx";
        const string ArchiveDir = "Assets/_Miniature/Taesin/Archive";
        const string ArchivePath = ArchiveDir + "/P_Village1_v2_1204 (보관).prefab";
        const string OldTag = " (12-04 옛, 꺼 둠)";
        /// 키트 마을 높이 맞춤 (1층 바닥 = Village1 기준 3.52)
        const float YOffset = 2.2f;
        const string TerrainRoot = "마을_한적한_작은_마을";
        const string BridgeHouse = "집_14_자리";
        const string Walk = "Walkable (텔레포트 바닥)";
        const string GroundName = "KitGround (키트 마을 바닥)";
        static readonly string[] Groups = { "Buildings (건물)", "Land (절벽·바위)", "Nature (나무·울타리)" };
        static readonly string[] OldFloors = { "BP_dirt", "BP_grass", "Mesh", "Stairs_A (계단 A)", "Stairs_B (계단 B)", "Stairs_C (계단 C)" };

        [MenuItem("Tools/Taesin/중세마을1 키트집 마을로 바꾸기")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[키트 마을] Play 를 끄고 실행하세요"); return; }
            var kit = AssetDatabase.LoadAssetAtPath<GameObject>(KitPath);
            if (!kit) { Debug.LogError("[키트 마을] " + KitPath + " 없음"); return; }
            var root = PrefabUtility.LoadPrefabContents(TownPrefab);
            try
            {
                var v = root.transform.Find(Village1Builder.RootName);
                if (!v) { Debug.LogError("[키트 마을] P_TownA 에 Village1 (태신) 없음"); return; }
                var walk = v.Find(Walk);

                // 1) 처음 한 번 보관
                if (!File.Exists(ArchivePath) && v.Find(Groups[0] + OldTag) == null)
                {
                    if (!AssetDatabase.IsValidFolder(ArchiveDir)) AssetDatabase.CreateFolder("Assets/_Miniature/Taesin", "Archive");
                    var copy = Object.Instantiate(v.gameObject);
                    copy.name = "Village1 v2 (12-04 보관)";
                    PrefabUtility.SaveAsPrefabAsset(copy, ArchivePath);
                    Object.DestroyImmediate(copy);
                    Debug.Log("[키트 마을] 옛 마을 보관: " + ArchivePath);
                }

                // 2) 옛 것 끄기 / 지난번에 만든 새 것 지우기
                foreach (var g in Groups)
                {
                    var cur = v.Find(g);
                    if (!cur) continue;
                    if (v.Find(g + OldTag) == null) { cur.name = g + OldTag; cur.gameObject.SetActive(false); }
                    else Object.DestroyImmediate(cur.gameObject);
                }
                foreach (var n in OldFloors) { var t = walk.Find(n); if (t) t.gameObject.SetActive(false); }
                var oldGround = walk.Find(GroundName);
                if (oldGround) Object.DestroyImmediate(oldGround.gameObject);

                var buildings = Group(v, Groups[0]);
                var land = Group(v, Groups[1]);
                var nature = Group(v, Groups[2]);
                var ground = Group(walk, GroundName);
                // 보이지 않는 벽·자리 표시보다 앞에 오게
                buildings.SetSiblingIndex(1); land.SetSiblingIndex(2); nature.SetSiblingIndex(3);

                // 3) 키트 마을 놓기 (FBX 는 x 가 뒤집혀 들어와서 Y 180° 로 돌림)
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(kit, v);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                inst.transform.localPosition = new Vector3(0f, YOffset, 0f);
                inst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                inst.transform.localScale = Vector3.one;

                int nHouse = 0, nGround = 0, nLand = 0, nNature = 0, nSkip = 0;
                var kids = new List<Transform>();
                foreach (Transform c in inst.transform) kids.Add(c);
                foreach (var c in kids)
                {
                    if (c.name == TerrainRoot) continue;
                    if (c.name.EndsWith("_기초")) { c.SetParent(land, true); AddMeshColliders(c); nLand++; continue; }
                    Transform house;
                    if (c.name == BridgeHouse)
                    {
                        // 정면(+Z)이 -Z 를 보게 감쌈 → House_21 의 정면 벽은 z<0, y=0 부터
                        house = new GameObject("House_21").transform;
                        house.SetParent(buildings, false);
                        house.SetPositionAndRotation(c.position, c.rotation * Quaternion.Euler(0f, 180f, 0f));
                        var parts = new List<Transform>();
                        foreach (Transform p in c) parts.Add(p);
                        foreach (var p in parts) p.SetParent(house, true);
                        Object.DestroyImmediate(c.gameObject);
                    }
                    else
                    {
                        house = c;
                        house.SetParent(buildings, true);
                        house.name = c.name.Replace("_자리", "");
                    }
                    Village1KitFixes.FitHouse(house);   // 12-08: 지붕 빼고 벽에 딱 맞게 (계단 경사판은 '집 콜라이더·계단 경사 맞추기' 메뉴)
                    nHouse++;
                }

                var terr = inst.transform.Find(TerrainRoot);
                var tk = new List<Transform>();
                foreach (Transform c in terr) tk.Add(c);
                foreach (var c in tk)
                {
                    var kind = Classify(c);
                    if (kind == 0) { Object.DestroyImmediate(c.gameObject); nSkip++; }
                    else if (kind == 1) { c.SetParent(ground, true); AddMeshColliders(c); nGround++; }
                    else if (kind == 2) { c.SetParent(land, true); AddMeshColliders(c); nLand++; }
                    else { c.SetParent(nature, true); nNature++; }
                }
                Object.DestroyImmediate(inst);

                PrefabUtility.SaveAsPrefabAsset(root, TownPrefab);
                Debug.Log($"[키트 마을] P_TownA 에 키트 마을 넣음: 집 {nHouse}, 바닥 {nGround}, 절벽·벽 {nLand}, 나무·울타리 {nNature}, 뺀 새 돌다리 {nSkip}");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static int MeshNum(string n)
        {
            const string p = "마을_Mesh_";
            if (!n.StartsWith(p)) return -1;
            int.TryParse(n.Substring(p.Length), out int k);
            return k;
        }

        /// 0 = 뺌(새 돌다리), 1 = 걷는 바닥, 2 = 절벽·벽·바위, 3 = 나무·울타리 등 (콜라이더 없음)
        static int Classify(Transform c)
        {
            int k = MeshNum(c.name);
            if (c.name == "마을_돌다리" || (k >= 291 && k <= 321)) return 0;
            if (c.name.EndsWith("_바닥")) return 1;
            if (c.name.EndsWith("_벽") || c.name == "마을_절벽" || c.name == "마을_바위섬") return 2;
            var r = c.GetComponent<Renderer>();
            string m = r && r.sharedMaterial ? r.sharedMaterial.name : "";
            if (m == "Material_1" || m == "Material_3" || m.StartsWith("MI_Brick")) return 1;   // 흙길·풀밭·계단
            if (m == "Material_0" || m == "Material_2") return 2;                               // 바위
            return 3;
        }

        static void AddMeshColliders(Transform t)
        {
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh && !mf.GetComponent<Collider>()) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }

        /// 집 사이 틈으로 못 들어가게 조금 크게 (옛 마을과 같은 방식)
        static void AddHouseCollider(Transform house)
        {
            var inv = house.worldToLocalMatrix;
            Bounds b = default; bool has = false;
            foreach (var mf in house.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                var m = inv * mf.transform.localToWorldMatrix; var mb = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                    if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
                }
            }
            if (!has) return;
            var s = house.lossyScale;
            var bc = house.gameObject.AddComponent<BoxCollider>();
            float h = b.size.y * 0.8f;   // 지붕 끝은 빼고
            bc.center = new Vector3(b.center.x, b.min.y + h * 0.5f, b.center.z);
            bc.size = new Vector3(b.size.x + 0.8f / Mathf.Abs(s.x), h, b.size.z + 0.8f / Mathf.Abs(s.z));
        }
    }
}
