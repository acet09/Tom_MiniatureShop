// 중세마을 1 다리 건너 집(House_21) 벽 수리 + 못 박기 미션 만들기 (태신 영역)
// P_TownA 는 건드리지 않음 (정면 1층 벽 3장은 Play 때 HouseWallRepair 가 숨김)
// P_W1_Missions:
//   Task_ClockTower (체크리스트 "집 벽") 아래 "HouseWall (집 벽 수리)" — HouseWallRepair + 작업대 위 잡는 벽 1개 (정면 벽 3장 모양 그대로 복사)
//   루트 아래 "AutoReturn (모두 끝나면 30초 뒤 귀환)" — Village1AutoReturn
// 메뉴: Tools/Taesin/중세마을1 집 벽 수리 만들기 (다시 돌리면 위 두 오브젝트만 새로 만듦)
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions.EditorTools
{
    public static class HouseWallBuilder
    {
        const string Root = "Assets/_Miniature/Taesin";
        const string TownPrefab = "Assets/_Miniature/Taesin/Town/P_TownA.prefab";
        const string MissionsPrefab = Root + "/Missions/P_W1_Missions.prefab";
        const string GhostMatPath = Root + "/Materials/M_KS_Ghost.mat";
        const string DarkMatPath = Root + "/ThirdParty/MedievalVillageMegaKit/Materials/M_V1_InnerBlack.mat";
        const string TaskPrefix = "Task_ClockTower";
        const string RepairName = "HouseWall (집 벽 수리)";
        const string AutoName = "AutoReturn (모두 끝나면 30초 뒤 귀환)";

        [MenuItem("Tools/Taesin/중세마을1 집 벽 수리 만들기")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[집 벽] Play 를 끄고 실행하세요"); return; }
            var town = PrefabUtility.LoadPrefabContents(TownPrefab);
            try
            {
                var house = town.transform.Find(HouseWallRepair.HousePath);
                if (!house) { Debug.LogError("[집 벽] P_TownA 에서 " + HouseWallRepair.HousePath + " 를 못 찾음"); return; }
                var pivot = house.localToWorldMatrix * Matrix4x4.Translate(HouseWallRepair.WallPivot);
                var pivotInv = pivot.inverse;
                var rel = town.transform.worldToLocalMatrix * pivot;   // 마을 프리팹 기준

                var root = PrefabUtility.LoadPrefabContents(MissionsPrefab);
                try
                {
                    Transform task = null;
                    foreach (Transform c in root.transform) if (c.name.StartsWith(TaskPrefix)) task = c;
                    if (!task) { Debug.LogError("[집 벽] P_W1_Missions 에 " + TaskPrefix + " 없음"); return; }
                    var old = task.Find(RepairName);
                    if (old) Object.DestroyImmediate(old.gameObject);

                    var rep = new GameObject(RepairName);
                    rep.transform.SetParent(task, false);
                    var repair = rep.AddComponent<HouseWallRepair>();

                    // 작업대 위 잡는 벽 (실제 크기로 만들고 Play 때 모형 크기로 줄임)
                    var g = new GameObject("BenchWall (떨어진 집 벽)");
                    g.transform.SetParent(rep.transform, false);
                    g.transform.SetPositionAndRotation(root.transform.TransformPoint(rel.GetColumn(3)), root.transform.rotation * rel.rotation);
                    Bounds b = default; bool has = false; int count = 0;
                    foreach (Transform w in house)
                    {
                        if (!HouseWallRepair.IsWallPart(w)) continue;
                        foreach (var mf in w.GetComponentsInChildren<MeshFilter>())
                        {
                            var m = pivotInv * mf.transform.localToWorldMatrix;
                            var c = new GameObject(w.name);
                            c.transform.SetParent(g.transform, false);
                            c.transform.localPosition = m.GetColumn(3);
                            c.transform.localRotation = m.rotation;
                            c.transform.localScale = m.lossyScale;
                            c.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                            c.AddComponent<MeshRenderer>().sharedMaterials = mf.GetComponent<MeshRenderer>().sharedMaterials;
                            var mb = mf.sharedMesh.bounds;
                            for (int k = 0; k < 8; k++)
                            {
                                var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                                if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
                            }
                            count++;
                        }
                    }
                    if (count == 0) { Debug.LogError("[집 벽] 정면 1층 벽을 못 찾음"); return; }
                    var col = g.AddComponent<BoxCollider>();
                    col.center = b.center; col.size = b.size;
                    var rb = g.AddComponent<Rigidbody>();
                    rb.mass = 0.3f;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                    var grab = g.AddComponent<XRGrabInteractable>();
                    grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
                    grab.useDynamicAttach = true;
                    grab.throwOnDetach = false;
                    g.AddComponent<HouseWallPiece>();

                    repair.piece = g.GetComponent<HouseWallPiece>();
                    repair.ghostMaterial = AssetDatabase.LoadAssetAtPath<Material>(GhostMatPath);
                    repair.darkMaterial = AssetDatabase.LoadAssetAtPath<Material>(DarkMatPath);
                    var rt = task.GetComponent<RepairTask>();
                    if (rt) rt.title = "집 벽";

                    var oldAuto = root.transform.Find(AutoName);
                    if (oldAuto) Object.DestroyImmediate(oldAuto.gameObject);
                    var auto = new GameObject(AutoName);
                    auto.transform.SetParent(root.transform, false);
                    auto.AddComponent<Village1AutoReturn>();

                    PrefabUtility.SaveAsPrefabAsset(root, MissionsPrefab);
                    Debug.Log($"[집 벽] P_W1_Missions 에 집 벽 수리 만듦 (벽 조각 메시 {count}개, 크기 {b.size}). F3 = 벽 끼우기/못 하나 박기, F2 = 못 자리 표시 켜기·끄기");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            finally { PrefabUtility.UnloadPrefabContents(town); }
            AssetDatabase.SaveAssets();
        }
    }
}
