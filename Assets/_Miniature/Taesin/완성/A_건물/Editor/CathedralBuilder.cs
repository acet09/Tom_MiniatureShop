// 태신 영역: 모형 A (성당) 수리 프리팹 만들기.
// 메뉴: Tools/Taesin/모형 A 성당 수리 만들기
// - 용성의 진열장 성당(Model_Cathedral_Gothic, LP_Cathedral_Gothic)과 같은 모양을 이 스크립트가 직접 다시 만들면서
//   수리할 부품을 따로 떼어 낸다. 용성 파일(MiniatureModelsBuilder.cs, LP_Cathedral_Gothic.asset)은 건드리지 않음.
// - 떼어 내는 부품 (끼우는 순서):
//   1~4 왼쪽 정면 탑 통째로: 아래층 → 위층 → 첨탑 지붕 → 금 십자가 (층 쌓기)
//   5~7 오른쪽 옆면 버팀기둥 1·3·4번 (앞에서부터 1번, 모양이 같아서 서로 바꿔 끼워도 됨)
//   8   1번 기둥 옆 창문
//   9~11 정면 장미창: 파랑(꽉 찬 원판) → 빨강 → 노랑
// - 결과: 완성/A_건물/Meshes/A_Cathedral.asset, Materials/, Textures/, Resources/A_Cathedral/P_A_Cathedral.prefab
// 다시 돌리면 메시는 같은 에셋 안에서 갱신되고 프리팹은 새로 만든다.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions.EditorTools
{
    public static class CathedralBuilder
    {
        const string Root = "Assets/_Miniature/Taesin/완성/A_건물";
        const string MeshDir = Root + "/Meshes";
        const string MeshAsset = MeshDir + "/A_Cathedral.asset";
        const string MatDir = Root + "/Materials";
        const string TexDir = Root + "/Textures";
        const string MainMat = MatDir + "/M_A_Cathedral.mat";
        const string GhostMat = MatDir + "/M_A_Ghost.mat";
        const string PaletteTex = TexDir + "/T_A_Palette.png";
        const string SrcPaletteTex = "Assets/_Miniature/Textures/T_LowPolyPalette.png";   // 용성 팔레트 (복사만)
        const string SrcMat = "Assets/_Miniature/Materials/M_LowPolyModels.mat";
        const string PrefabDir = Root + "/Resources/A_Cathedral";
        const string PrefabPath = PrefabDir + "/P_A_Cathedral.prefab";

        // 크기·배치 (작업대 기준. 작업대 윗면 높이 0.9, 플레이어는 +x 쪽에 서서 -x 를 봄)
        const float S = 1.4f;                                         // 진열장 성당 대비 배율 (높이 약 0.7m, 가로·세로·높이 같은 비율)
        const float TopY = 0.9f;
        const float BoardH = 0.02f;
        static readonly Vector3 DioPos = new Vector3(0.12f, TopY, 0.55f);
        const float DioYaw = -65f;                                    // 정면(-Z)이 플레이어 쪽, 오른쪽 옆면도 보이게

        // 팔레트 (용성 MiniatureModelsBuilder 와 같은 번호)
        const int STONE = 12, STONEDARK = 13, SLATE = 14, GLASSDARK = 18, WOODDARK = 25, GOLD = 29, STAINBLUE = 31, STAINRED = 32;

        static readonly double[] ButtZ = { -0.06, 0.0, 0.06, 0.12 };  // 버팀기둥 위치 (앞 → 뒤 = 1~4번)
        static readonly int[] RemovedButt = { 0, 2, 3 };              // 1·3·4번 분리
        const double WinZ = -0.03;                                    // 1번 기둥 옆 측랑 창

        class PieceDef
        {
            public string name, goal, group;
            public System.Action<LP> build;
            public Vector3[] targetsOffset = { Vector3.zero }; // 같은 메시를 여러 자리에 (기둥)
            public Vector2 scatter; public Vector3 restEuler; public float minCollider = 0.03f;
        }

        [MenuItem("Tools/Taesin/모형 A 성당 수리 만들기")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[Cathedral] Play 모드를 끄고 실행하세요."); return; }
            foreach (var d in new[] { MeshDir, MatDir, TexDir, PrefabDir }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();

            var mat = GetMainMaterial();
            var ghost = GetGhostMaterial();

            // ---- 부품 정의 (끼우는 순서) ----
            var defs = new List<PieceDef>
            {
                new PieceDef { name = "탑 아래층", goal = "왼쪽 탑을 아래부터 쌓으세요\n① 탑 아래층 (문이 있는 쪽이 앞)", build = TowerLower,
                    scatter = new Vector2(0.48f, -0.08f) },
                new PieceDef { name = "탑 위층", goal = "왼쪽 탑을 아래부터 쌓으세요\n② 탑 위층을 올리세요", build = TowerUpper,
                    scatter = new Vector2(0.66f, -0.22f) },
                new PieceDef { name = "첨탑 지붕", goal = "왼쪽 탑을 아래부터 쌓으세요\n③ 뾰족한 첨탑 지붕을 올리세요", build = TowerSpire,
                    scatter = new Vector2(0.70f, 0.02f) },
                new PieceDef { name = "금 십자가", goal = "왼쪽 탑을 아래부터 쌓으세요\n④ 꼭대기에 금색 십자가를 꽂으세요", build = TowerCross,
                    scatter = new Vector2(0.80f, -0.40f), restEuler = new Vector3(0, 30, 90), minCollider = 0.045f },
            };
            for (int k = 0; k < RemovedButt.Length; k++)
            {
                int bi = RemovedButt[k];
                var sc = new[] { new Vector2(0.34f, -0.28f), new Vector2(0.50f, -0.40f), new Vector2(0.30f, -0.04f) }[k];
                defs.Add(new PieceDef
                {
                    name = "기둥 " + (bi + 1) + "번", group = "Buttress",
                    goal = $"오른쪽 옆면 기둥을 다시 끼우세요 ({k + 1}/3)\n흰색 자리에 기둥을 세우세요",
                    build = Buttress, targetsOffset = new[] { new Vector3(0, 0, (float)ButtZ[bi]) },
                    scatter = sc, restEuler = new Vector3(0, 90 * k, 0),
                });
            }
            defs.Add(new PieceDef { name = "창문", goal = "1번 기둥 옆 창문을 다시 붙이세요", build = Window,
                scatter = new Vector2(0.64f, -0.56f), restEuler = new Vector3(0, 20, 90) });
            defs.Add(new PieceDef { name = "장미창 파랑", goal = "정면 장미창을 끼우세요\n① 파란 원판", build = RoseBlue,
                scatter = new Vector2(0.40f, -0.60f), restEuler = new Vector3(90, 0, 0) });
            defs.Add(new PieceDef { name = "장미창 빨강", goal = "정면 장미창을 끼우세요\n② 빨간 원판", build = RoseRed,
                scatter = new Vector2(0.52f, -0.70f), restEuler = new Vector3(90, 0, 0) });
            defs.Add(new PieceDef { name = "장미창 노랑", goal = "정면 장미창을 끼우세요\n③ 노란 원판 (가운데)", build = RoseGold,
                scatter = new Vector2(0.76f, -0.58f), restEuler = new Vector3(90, 0, 0), minCollider = 0.04f });

            // ---- 메시 (있으면 같은 오브젝트를 갱신해서 GUID·참조 유지) ----
            var existing = AssetDatabase.LoadAllAssetsAtPath(MeshAsset).OfType<Mesh>().ToDictionary(m => m.name);
            bool newAsset = existing.Count == 0;
            var body = new LP(); Body(body);
            var bodyMesh = body.ToMesh(GetMesh(existing, "A_Cathedral_Body"), Vector3.zero, S);
            var pieceMeshes = new List<Mesh>(); var centers = new List<Vector3>();
            var built = new Dictionary<System.Action<LP>, (Mesh, Vector3)>();
            int idx = 0;
            foreach (var d in defs)
            {
                idx++;
                if (!built.TryGetValue(d.build, out var mc))
                {
                    var lp = new LP(); d.build(lp);
                    var c = lp.Center();
                    var meshName = "A_Cathedral_" + (d.group ?? ("Piece" + idx.ToString("00")));
                    mc = (lp.ToMesh(GetMesh(existing, meshName), c, S), c * S);
                    built[d.build] = mc;
                }
                pieceMeshes.Add(mc.Item1); centers.Add(mc.Item2 + d.targetsOffset[0] * S);
            }
            var all = new List<Mesh> { bodyMesh }; all.AddRange(pieceMeshes.Distinct());
            if (newAsset)
            {
                AssetDatabase.CreateAsset(bodyMesh, MeshAsset);
                foreach (var m in all.Skip(1)) AssetDatabase.AddObjectToAsset(m, bodyMesh);
            }
            else
                foreach (var m in all)
                {
                    if (!AssetDatabase.Contains(m)) AssetDatabase.AddObjectToAsset(m, MeshAsset);
                    EditorUtility.SetDirty(m);
                }
            AssetDatabase.SaveAssets();

            MakePrefab(bodyMesh, defs, pieceMeshes, centers, mat, ghost);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Cathedral] 완료: 부품 {defs.Count}개 → {PrefabPath}");
        }

        static Mesh GetMesh(Dictionary<string, Mesh> existing, string name)
        {
            if (!existing.TryGetValue(name, out var m)) { m = new Mesh { name = name }; existing[name] = m; }
            m.Clear();
            return m;
        }

        // ==================================================================
        // 모양 (용성 MiniatureModelsBuilder.Cathedral 과 같은 치수, 정면 = -Z)
        // ==================================================================
        static void Body(LP lp)
        {
            // 신랑(가운데 긴 몸체)
            lp.Col(STONE);
            lp.Box(V(0, 0.08, 0.02), V(0.12, 0.16, 0.28), 0.002);
            lp.Col(SLATE);
            Gable(lp, -0.066, 0.066, 0.16, 0.07, -0.12, 0.16);
            foreach (var s in new[] { -1, 1 })
            {
                lp.Col(STONE);
                lp.Box(V(s * 0.082, 0.05, 0.03), V(0.044, 0.1, 0.24), 0.002);
                lp.Col(SLATE);
                lp.Loft(new[]
                {
                    new[] { V(s * 0.06, 0.13, -0.092), V(s * 0.108, 0.098, -0.092), V(s * 0.06, 0.098, -0.092) },
                    new[] { V(s * 0.06, 0.13, 0.152), V(s * 0.108, 0.098, 0.152), V(s * 0.06, 0.098, 0.152) },
                });
                for (int i = 0; i < ButtZ.Length; i++)
                {
                    if (s > 0 && RemovedButt.Contains(i)) continue;   // 분리한 기둥
                    ButtressAt(lp, s, ButtZ[i]);
                }
                lp.Col(STAINBLUE);
                foreach (var z in new[] { -0.03, 0.03, 0.09 })
                {
                    if (s > 0 && z == WinZ) continue;                  // 분리한 창문
                    lp.PolyXArch(s * 0.1045, s * 0.1055, z, 0.03, Arch(0.018, 0.035, 0.012));
                }
                foreach (var z in ButtZ)
                    lp.PolyXArch(s * 0.0605, s * 0.0615, z, 0.105, Arch(0.014, 0.028, 0.01));
            }
            // 후진 + 원뿔 지붕
            lp.Col(STONE);
            lp.Frustum(V(0, 0, 0.16), 0.062, 0.062, 0.14, 8);
            lp.Col(SLATE);
            lp.Cone(V(0, 0.14, 0.16), 0.066, 0.07, 8);
            // 교차부 첨탑
            lp.Frustum(V(0, 0.2, 0.08), 0.022, 0.022, 0.03, 8);
            lp.Cone(V(0, 0.23, 0.08), 0.024, 0.11, 8);
            // 정면 쌍탑: 오른쪽(+X)만 몸체에. 왼쪽(-X) 탑은 통째로 부품 (아래층·위층·첨탑·십자가)
            {
                const int s = 1;
                lp.Col(STONE);
                lp.Box(V(s * 0.07, 0.16, -0.135), V(0.056, 0.32, 0.056), 0.002);
                TowerTop(lp, s, true);
                lp.Col(GLASSDARK);
                lp.PolyZArch(-0.1641, -0.1631, s * 0.07, 0.13, Arch(0.014, 0.035, 0.01));
                lp.Col(WOODDARK);
                lp.PolyZArch(-0.1641, -0.1631, s * 0.07, 0.0, Arch(0.018, 0.035, 0.012));
            }
            // 정면 가운데 벽 + 박공
            lp.Col(STONE);
            lp.Box(V(0, 0.11, -0.135), V(0.09, 0.22, 0.05), 0.002);
            lp.Loft(new[]
            {
                new[] { V(-0.045, 0.22, -0.16), V(0.045, 0.22, -0.16), V(0, 0.28, -0.16) },
                new[] { V(-0.045, 0.22, -0.11), V(0.045, 0.22, -0.11), V(0, 0.28, -0.11) },
            });
            // 장미창 틀만 남김 (파랑·빨강·노랑은 부품)
            lp.Col(STONEDARK);
            lp.CylZ(V(0, 0.165, -0.161), 0.033, 0.002, 12);
            // 정문
            lp.PolyZArch(-0.1612, -0.1602, 0, 0.0, Arch(0.05, 0.065, 0.03));
            lp.Col(WOODDARK);
            lp.PolyZArch(-0.1625, -0.1615, 0, 0.0, Arch(0.036, 0.058, 0.022));
            lp.Col(GOLD);
            lp.Box(V(0, 0.29, -0.135), V(0.003, 0.02, 0.003), 0);
        }

        /// 오른쪽 탑 윗부분 전체 (몸체에 그대로 붙어 있는 쪽)
        static void TowerTop(LP lp, int s, bool withBands)
        {
            lp.Col(STONEDARK);
            lp.Box(V(s * 0.07, 0.205, -0.135), V(0.06, 0.008, 0.06), 0);
            lp.Box(V(s * 0.07, 0.315, -0.135), V(0.062, 0.01, 0.062), 0);
            lp.Col(GLASSDARK);
            lp.PolyZArch(-0.1641, -0.1631, s * 0.07, 0.23, Arch(0.02, 0.045, 0.014));
            SpireAt(lp, s);
            CrossAt(lp, s);
        }

        static void SpireAt(LP lp, int s)
        {
            lp.Col(SLATE);
            lp.Cone(V(s * 0.07, 0.32, -0.135), 0.032, 0.17, 8);
            foreach (var cx in new[] { -0.024, 0.024 })
            foreach (var cz in new[] { -0.024, 0.024 })
                lp.Cone(V(s * 0.07 + cx, 0.32, -0.135 + cz), 0.006, 0.035, 6);
        }

        static void CrossAt(LP lp, int s)
        {
            lp.Col(GOLD);
            lp.Box(V(s * 0.07, 0.5, -0.135), V(0.003, 0.02, 0.003), 0);
            lp.Box(V(s * 0.07, 0.505, -0.135), V(0.012, 0.003, 0.003), 0);
        }

        // ---- 부품 ----
        static void TowerLower(LP lp)
        {
            const int s = -1;
            lp.Col(STONE);
            lp.Box(V(s * 0.07, 0.1005, -0.135), V(0.056, 0.201, 0.056), 0.002);
            lp.Col(GLASSDARK);
            lp.PolyZArch(-0.1641, -0.1631, s * 0.07, 0.13, Arch(0.014, 0.035, 0.01));
            lp.Col(WOODDARK);
            lp.PolyZArch(-0.1641, -0.1631, s * 0.07, 0.0, Arch(0.018, 0.035, 0.012));
        }

        static void TowerUpper(LP lp)
        {
            const int s = -1;
            lp.Col(STONE);
            lp.Box(V(s * 0.07, 0.2605, -0.135), V(0.056, 0.119, 0.056), 0.002);
            lp.Col(STONEDARK);
            lp.Box(V(s * 0.07, 0.205, -0.135), V(0.06, 0.008, 0.06), 0);
            lp.Box(V(s * 0.07, 0.315, -0.135), V(0.062, 0.01, 0.062), 0);
            lp.Col(GLASSDARK);
            lp.PolyZArch(-0.1641, -0.1631, s * 0.07, 0.23, Arch(0.02, 0.045, 0.014));
        }

        static void TowerSpire(LP lp) => SpireAt(lp, -1);
        static void TowerCross(LP lp) => CrossAt(lp, -1);

        static void ButtressAt(LP lp, int s, double z)
        {
            lp.Col(STONEDARK);
            lp.Frustum4(V(s * 0.112, 0, z), 0.014, 0.02, 0.008, 0.012, 0.125);
            lp.Push(V(s * 0.09, 0.135, z), V(0, 0, s * 52), Vector3.one);
            lp.Box(V(0, 0, 0), V(0.006, 0.055, 0.008), 0);
            lp.Pop();
            lp.Col(SLATE);
            lp.Pyramid(V(s * 0.112, 0.125, z), 0.008, 0.012, 0.025);
        }

        static void Buttress(LP lp) => ButtressAt(lp, 1, 0);   // z=0 기준, 자리마다 z 만 옮김

        static void Window(LP lp)
        {
            // 돌 테두리 + 파란 유리 (떼어 들 수 있게 바깥쪽으로 조금 두껍게)
            lp.Col(STONEDARK);
            lp.PolyXArch(0.1040, 0.1056, WinZ, 0.027, Arch(0.024, 0.037, 0.016));
            lp.Col(STAINBLUE);
            lp.PolyXArch(0.1045, 0.1064, WinZ, 0.03, Arch(0.018, 0.035, 0.012));
        }

        // 장미창: 앞(-Z)으로 한 겹씩 쌓임. 파랑은 가운데 구멍 없는 꽉 찬 원판
        static void RoseBlue(LP lp) { lp.Col(STAINBLUE); lp.CylZ(V(0, 0.165, -0.163), 0.028, 0.003, 12); }
        static void RoseRed(LP lp) { lp.Col(STAINRED); lp.CylZ(V(0, 0.165, -0.1655), 0.012, 0.002, 8); }
        static void RoseGold(LP lp) { lp.Col(GOLD); lp.CylZ(V(0, 0.165, -0.1673), 0.005, 0.0016, 6); }

        static void Gable(LP lp, double x0, double x1, double y, double h, double z0, double z1)
        {
            double xm = (x0 + x1) / 2;
            lp.Loft(new[]
            {
                new[] { V(x0, y, z0), V(x1, y, z0), V(xm, y + h, z0) },
                new[] { V(x0, y, z1), V(x1, y, z1), V(xm, y + h, z1) },
            });
        }

        static Vector2[] Arch(double w, double h, double peak)
        {
            double a = w / 2;
            return new[] { P2(-a, 0), P2(a, 0), P2(a, h), P2(a * 0.6, h + peak * 0.6), P2(0, h + peak), P2(-a * 0.6, h + peak * 0.6), P2(-a, h) };
        }

        // ==================================================================
        // 프리팹
        // ==================================================================
        static void MakePrefab(Mesh bodyMesh, List<PieceDef> defs, List<Mesh> meshes, List<Vector3> centers, Material mat, Material ghost)
        {
            var root = new GameObject("P_A_Cathedral");
            var repair = root.AddComponent<AssemblyRepair>();
            repair.ghostMaterial = ghost;

            var dio = new GameObject("Diorama (성당)").transform;
            dio.SetParent(root.transform, false);
            dio.localPosition = DioPos;
            dio.localRotation = Quaternion.Euler(0, DioYaw, 0);

            var bb = bodyMesh.bounds;
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Board (받침)";
            board.transform.SetParent(dio, false);
            board.transform.localPosition = new Vector3(bb.center.x, BoardH * 0.5f, bb.center.z);
            board.transform.localScale = new Vector3(bb.size.x + 0.08f, BoardH, bb.size.z + 0.08f);
            var bm = FindMat("M_Plinth") ?? FindMat("M_Frame");
            if (bm) board.GetComponent<MeshRenderer>().sharedMaterial = bm;

            var cat = new GameObject("Cathedral (성당 본체)");
            cat.transform.SetParent(dio, false);
            cat.transform.localPosition = new Vector3(0, BoardH, 0);
            cat.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
            var catRenderer = cat.AddComponent<MeshRenderer>();
            catRenderer.sharedMaterial = mat;
            repair.stuckArea = catRenderer;
            cat.AddComponent<MeshCollider>().sharedMesh = bodyMesh;   // 부품을 위에 내려놓아도 빠지지 않게

            var slots = new GameObject("Slots (부품 자리)").transform;
            slots.SetParent(cat.transform, false);
            var parts = new GameObject("Pieces (흩어진 부품)").transform;
            parts.SetParent(root.transform, false);

            var steps = new AssemblyRepair.Step[defs.Count];
            for (int i = 0; i < defs.Count; i++)
            {
                var d = defs[i]; var mesh = meshes[i];
                var t = new GameObject($"Slot_{i + 1:00} {d.name}").transform;
                t.SetParent(slots, false);
                t.localPosition = centers[i];

                var g = new GameObject($"Piece_{i + 1:00} {d.name}");
                g.transform.SetParent(parts, false);
                var rot = Quaternion.Euler(0, DioYaw, 0) * Quaternion.Euler(d.restEuler);
                float minY = float.MaxValue;
                foreach (var v in mesh.vertices) minY = Mathf.Min(minY, (rot * v).y);
                g.transform.localPosition = new Vector3(d.scatter.x, TopY - minY + 0.003f, d.scatter.y);
                g.transform.localRotation = rot;
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                g.AddComponent<MeshRenderer>().sharedMaterial = mat;
                var col = g.AddComponent<BoxCollider>();
                var b = mesh.bounds;
                col.center = b.center;
                col.size = Vector3.Max(b.size, Vector3.one * d.minCollider);
                var rb = g.AddComponent<Rigidbody>();
                rb.mass = 0.2f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                var grab = g.AddComponent<XRGrabInteractable>();
                grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
                grab.useDynamicAttach = true;
                grab.throwOnDetach = false;
                var piece = g.AddComponent<AssemblyPiece>();
                piece.group = d.group ?? "";

                steps[i] = new AssemblyRepair.Step { piece = piece, target = t, goal = d.goal };
            }
            repair.steps = steps;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
        }

        // ==================================================================
        // 머티리얼
        // ==================================================================
        static Material GetMainMaterial()
        {
            if (!File.Exists(PaletteTex) && File.Exists(SrcPaletteTex)) AssetDatabase.CopyAsset(SrcPaletteTex, PaletteTex);
            var m = AssetDatabase.LoadAssetAtPath<Material>(MainMat);
            if (!m)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(SrcMat);
                m = src ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, MainMat);
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(PaletteTex);
            if (tex) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.3f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material GetGhostMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(GhostMat);
            bool isNew = !m;
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (isNew) m = new Material(sh); else m.shader = sh;
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 2f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.35f));
            if (isNew) AssetDatabase.CreateAsset(m, GhostMat); else EditorUtility.SetDirty(m);
            return m;
        }

        static Material FindMat(string name)
        {
            foreach (var g in AssetDatabase.FindAssets(name + " t:Material"))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<Material>(p);
            }
            return null;
        }

        // ==================================================================
        // 로우폴리 메시 만들기 (용성 MiniatureModelsBuilder.LP 를 옮겨 온 것: 면마다 정점 분리, 팔레트 UV)
        // ==================================================================
        static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
        static Vector2 P2(double x, double y) => new Vector2((float)x, (float)y);

        static Vector3[] RN(int n, double rx, double rz, Vector3 c, float rot = 0f)
        {
            var r = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = rot + Mathf.PI * 2 * i / n + Mathf.PI / n;
                r[i] = c + new Vector3((float)rx * Mathf.Cos(a), 0, (float)rz * Mathf.Sin(a));
            }
            return r;
        }

        static Vector3[] RXZ(double y, double w, double d, double ch, double cx = 0, double cz = 0, int n = 8)
        {
            float hx = (float)w / 2, hz = (float)d / 2, c = (float)ch, X = (float)cx, Z = (float)cz, Y = (float)y;
            if (n == 4) return new[] { new Vector3(X - hx, Y, Z - hz), new Vector3(X + hx, Y, Z - hz), new Vector3(X + hx, Y, Z + hz), new Vector3(X - hx, Y, Z + hz) };
            c = Mathf.Min(c, Mathf.Min(hx, hz) * 0.95f);
            return new[]
            {
                new Vector3(X - hx + c, Y, Z - hz), new Vector3(X + hx - c, Y, Z - hz), new Vector3(X + hx, Y, Z - hz + c), new Vector3(X + hx, Y, Z + hz - c),
                new Vector3(X + hx - c, Y, Z + hz), new Vector3(X - hx + c, Y, Z + hz), new Vector3(X - hx, Y, Z + hz - c), new Vector3(X - hx, Y, Z - hz + c),
            };
        }

        static Vector2[] Shift(Vector2[] p, double dx, double dy)
        {
            var r = new Vector2[p.Length];
            for (int i = 0; i < p.Length; i++) r[i] = p[i] + new Vector2((float)dx, (float)dy);
            return r;
        }

        class LP
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> t = new List<int>();
            Matrix4x4 m = Matrix4x4.identity;
            readonly Stack<Matrix4x4> st = new Stack<Matrix4x4>();
            Vector2 c;

            public void Col(int i) { c = new Vector2((i % 8 + 0.5f) / 8f, 1f - (i / 8 + 0.5f) / 8f); }
            public void Push(Vector3 pos, Vector3 euler, Vector3 scale) { st.Push(m); m = m * Matrix4x4.TRS(pos, Quaternion.Euler(euler), scale); }
            public void Pop() { m = st.Pop(); }

            void Tri(Vector3 a, Vector3 b, Vector3 d, Vector3 outward)
            {
                a = m.MultiplyPoint3x4(a); b = m.MultiplyPoint3x4(b); d = m.MultiplyPoint3x4(d);
                outward = m.MultiplyVector(outward);
                var n = Vector3.Cross(b - a, d - a);
                if (n.sqrMagnitude < 1e-14f) return;
                if (Vector3.Dot(n, outward) < 0f) { var tmp = b; b = d; d = tmp; }
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(d);
                uv.Add(c); uv.Add(c); uv.Add(c);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }

            public void Loft(IList<Vector3[]> rings)
            {
                int n = rings[0].Length, k = rings.Count;
                var cen = new Vector3[k];
                for (int i = 0; i < k; i++) { var s = Vector3.zero; foreach (var p in rings[i]) s += p; cen[i] = s / n; }
                for (int i = 0; i < k - 1; i++)
                {
                    var axis = (cen[i] + cen[i + 1]) * 0.5f;
                    for (int j = 0; j < n; j++)
                    {
                        int j1 = (j + 1) % n;
                        var a = rings[i][j]; var b = rings[i][j1]; var cc = rings[i + 1][j1]; var d = rings[i + 1][j];
                        var o = (a + b + cc + d) * 0.25f - axis;
                        Tri(a, b, cc, o);
                        Tri(a, cc, d, o);
                    }
                }
                if (k > 1) { Cap(rings[0], cen[0], cen[0] - cen[1]); Cap(rings[k - 1], cen[k - 1], cen[k - 1] - cen[k - 2]); }
            }

            void Cap(Vector3[] r, Vector3 cen, Vector3 o)
            {
                if (o.sqrMagnitude < 1e-12f) return;
                for (int j = 0; j < r.Length; j++) Tri(cen, r[j], r[(j + 1) % r.Length], o);
            }

            public void Box(Vector3 cen, Vector3 size, double bevel)
            {
                float b = (float)bevel;
                float hx = size.x / 2, hz = size.z / 2, y0 = cen.y - size.y / 2, y1 = cen.y + size.y / 2;
                if (b <= 0f) { Loft(new[] { RXZ(y0, size.x, size.z, 0, cen.x, cen.z, 4), RXZ(y1, size.x, size.z, 0, cen.x, cen.z, 4) }); return; }
                b = Mathf.Min(b, Mathf.Min(hx, Mathf.Min(hz, size.y / 2)) * 0.9f);
                Loft(new[]
                {
                    RXZ(y0, size.x - 2 * b, size.z - 2 * b, b * 0.5, cen.x, cen.z),
                    RXZ(y0 + b, size.x, size.z, b, cen.x, cen.z),
                    RXZ(y1 - b, size.x, size.z, b, cen.x, cen.z),
                    RXZ(y1, size.x - 2 * b, size.z - 2 * b, b * 0.5, cen.x, cen.z),
                });
            }

            public void Frustum(Vector3 bottom, double r0, double r1, double h, int n) =>
                Loft(new[] { RN(n, r0, r0, bottom), RN(n, r1, r1, bottom + Vector3.up * (float)h) });

            public void Frustum4(Vector3 bottom, double x0, double z0, double x1, double z1, double h) =>
                Loft(new[] { RXZ(bottom.y, x0, z0, 0, bottom.x, bottom.z, 4), RXZ(bottom.y + (float)h, x1, z1, 0, bottom.x, bottom.z, 4) });

            public void Cone(Vector3 bottom, double r, double h, int n) => Frustum(bottom, r, 0.0004, h, n);

            public void Pyramid(Vector3 bottom, double hx, double hz, double h) =>
                Loft(new[] { RXZ(bottom.y, hx * 2, hz * 2, 0, bottom.x, bottom.z, 4), RXZ(bottom.y + (float)h, 0.0008, 0.0008, 0, bottom.x, bottom.z, 4) });

            public void CylZ(Vector3 cen, double r, double w, int n)
            {
                Push(cen, new Vector3(90, 0, 0), Vector3.one);
                Frustum(new Vector3(0, -(float)w / 2, 0), r, r, w, n);
                Pop();
            }

            public void PolyZ(Vector2[] p, double z0, double z1)
            {
                var a = new Vector3[p.Length]; var b = new Vector3[p.Length];
                for (int i = 0; i < p.Length; i++) { a[i] = new Vector3(p[i].x, p[i].y, (float)z0); b[i] = new Vector3(p[i].x, p[i].y, (float)z1); }
                Loft(new[] { a, b });
            }

            public void PolyZArch(double z0, double z1, double x, double y, Vector2[] arch) => PolyZ(Shift(arch, x, y), z0, z1);

            public void PolyXArch(double x0, double x1, double z, double y, Vector2[] arch)
            {
                var a = new Vector3[arch.Length]; var b = new Vector3[arch.Length];
                for (int i = 0; i < arch.Length; i++)
                {
                    a[i] = new Vector3((float)x0, arch[i].y + (float)y, arch[i].x + (float)z);
                    b[i] = new Vector3((float)x1, arch[i].y + (float)y, arch[i].x + (float)z);
                }
                Loft(new[] { a, b });
            }

            /// 정점들의 가운데 (부품 피벗)
            public Vector3 Center()
            {
                var b = new Bounds(v[0], Vector3.zero);
                foreach (var p in v) b.Encapsulate(p);
                return b.center;
            }

            /// (정점 - origin) × scale 로 메시 채우기
            public Mesh ToMesh(Mesh mesh, Vector3 origin, float scale)
            {
                var vs = new List<Vector3>(v.Count);
                foreach (var p in v) vs.Add((p - origin) * scale);
                mesh.indexFormat = vs.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(vs);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                return mesh;
            }
        }
    }
}
