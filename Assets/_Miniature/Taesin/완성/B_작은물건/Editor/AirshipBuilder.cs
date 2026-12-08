// 태신 영역: 모형 B 비행선 만들기 (GLB 를 그대로 Unity 메시·머티리얼·프리팹으로 바꿈, 추가 에셋 없음)
// 메뉴 Tools/Taesin/모형 B 비행선 만들기
//  - GLB/ModelB_Airship.glb  → Resources/B_Airship/P_B_Airship.prefab  (작업대 위 비행선 모형, AirshipRepair)
//  - GLB/ModelB_Interior.glb → Resources/B_Airship/P_B_Interior.prefab (소인이 들어가는 비행선 내부, 실제 크기)
// glTF 패키지가 없어서(Packages 수정 금지) 여기서 GLB 를 직접 읽음. 좌표: Unity = (-x, y, z)
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Miniature.Missions;

namespace Miniature.TaesinEditor
{
    public static class AirshipBuilder
    {
        const string Root = "Assets/_Miniature/Taesin/완성/B_작은물건";
        const string MeshDir = Root + "/Meshes";
        const string MatDir = Root + "/Materials";
        const string PrefabDir = Root + "/Resources/B_Airship";
        // 작업대(Workbench) 기준 비행선 자리: 윗면 높이 0.9, 마을 모형과 같은 자리 부근
        static readonly Vector3 BenchLocal = new Vector3(0.1f, 0.9f, 0.45f);
        const float BenchYaw = 180f;   // 진입 표시(PortalPoint)가 작업대 앞(플레이어가 서는 +x 쪽)으로 오게

        [MenuItem("Tools/Taesin/모형 B 비행선 만들기")]
        public static void Build()
        {
            var mats = new Dictionary<string, Material>();
            var ship = LoadGlb(Root + "/GLB/ModelB_Airship.glb", "Ship", mats, false);
            var inner = LoadGlb(Root + "/GLB/ModelB_Interior.glb", "Interior", mats, true);

            // ---------------- 작업대 모형 ----------------
            var shipRoot = new GameObject("P_B_Airship");
            var model = ship.transform; model.name = "Model (비행선)";
            model.SetParent(shipRoot.transform, false);
            model.localPosition = BenchLocal;
            model.localRotation = Quaternion.Euler(0f, BenchYaw, 0f);
            var rep = shipRoot.AddComponent<AirshipRepair>();
            rep.model = model;
            rep.portalPoint = model.Find("PortalPoint");
            rep.gondolaTrigger = model.Find("GondolaTrigger");
            // 프로펠러: 얇은 축(z)으로 9 rad/s (3D뷰어와 같음). 톱니를 고치면 돎
            foreach (var pn in new[] { "Propeller_L", "Propeller_R" })
            {
                var pt = model.Find(pn);
                if (!pt) continue;
                var sp = pt.gameObject.AddComponent<AirshipSpinner>();
                sp.localAxis = Vector3.forward; sp.degreesPerSecond = 9f * Mathf.Rad2Deg * (pn.EndsWith("L") ? 1f : -1f);
            }
            var shipPath = PrefabDir + "/P_B_Airship.prefab";
            PrefabUtility.SaveAsPrefabAsset(shipRoot, shipPath);
            Object.DestroyImmediate(shipRoot);

            // ---------------- 내부 (실제 크기) ----------------
            var inRoot = new GameObject("P_B_Interior");
            var im = inner.transform; im.name = "Model (내부)";
            im.SetParent(inRoot.transform, false);
            float floorY = 0f;
            var floor = im.Find("Floor");
            if (floor) floorY = floor.GetComponent<Renderer>().bounds.max.y;
            var b = new Bounds(); bool has = false;
            foreach (var r in im.GetComponentsInChildren<Renderer>()) { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }

            var start = new GameObject("StartPoint (B 내부 시작)").transform;
            start.SetParent(inRoot.transform, false);
            start.localPosition = new Vector3(0f, floorY, 0.6f);       // 가운데 객실, 기관실(뒤쪽 +z) 을 봄
            start.localRotation = Quaternion.identity;

            var lights = new GameObject("Lights (내부 조명)").transform;
            lights.SetParent(inRoot.transform, false);
            float[] zs = { b.min.z + 2.0f, b.center.z, b.max.z - 2.0f };
            for (int i = 0; i < zs.Length; i++)
            {
                var lg = new GameObject("PointLight_" + (i + 1));
                lg.transform.SetParent(lights, false);
                lg.transform.localPosition = new Vector3(0f, floorY + 2.3f, zs[i]);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point; l.range = 6.5f; l.intensity = 2.2f;
                l.color = new Color(1f, 0.85f, 0.62f);
                l.shadows = LightShadows.None;
            }
            BuildRepairs(inRoot.transform, im, floorY);

            var inPath = PrefabDir + "/P_B_Interior.prefab";
            PrefabUtility.SaveAsPrefabAsset(inRoot, inPath);
            Object.DestroyImmediate(inRoot);

            // 작업대 모형 프리팹에 내부 프리팹 연결
            var pf = PrefabUtility.LoadPrefabContents(shipPath);
            pf.GetComponent<AirshipRepair>().interiorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(inPath);
            PrefabUtility.SaveAsPrefabAsset(pf, shipPath);
            PrefabUtility.UnloadPrefabContents(pf);
            AssetDatabase.SaveAssets();
            // 메시를 새로 만들면 메모리의 옛 프리팹이 빈 참조를 들고 있음 → 다시 읽기
            AssetDatabase.ImportAsset(inPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(shipPath, ImportAssetOptions.ForceUpdate);
            Debug.Log($"[Airship] 모형 B 비행선 만들기 완료: {shipPath}, {inPath} (내부 바닥 높이 {floorY:0.00}, 크기 {b.size})");
        }

        // ==================================================================
        // 내부 수리 3개 (레버·조타 핸들·톱니) + 엔진 회전
        // ==================================================================
        const string GhostMat = "Assets/_Miniature/Taesin/완성/A_건물/Materials/M_A_Ghost.mat";
        const float TableTop = 0.795f;

        static void BuildRepairs(Transform inRoot, Transform im, float floorY)
        {
            // 엔진 회전: 톱니는 앞(+z, 기관실 쪽을 볼 때)에서 A 시계·B·C 반시계, 1.2 rad/s × 잇수 비 (A12 B9 C10)
            AirshipSpinner Spin(string n, Vector3 worldAxis, float radPerSec)
            {
                var t = im.Find(n);
                if (!t) { Debug.LogWarning("[Airship] 없음: " + n); return null; }
                var sp = t.gameObject.AddComponent<AirshipSpinner>();
                sp.localAxis = Quaternion.Inverse(t.rotation) * worldAxis;
                sp.degreesPerSecond = radPerSec * Mathf.Rad2Deg;
                return sp;
            }
            var gA = Spin("Gear_A", Vector3.forward, -1.2f);
            var gB = Spin("Gear_B", Vector3.forward, 1.2f * 12f / 9f);
            var gC = Spin("Gear_C_Repaired", Vector3.forward, 1.2f * 12f / 10f);
            var fly = im.Find("Engine_Flywheel");
            AirshipSpinner fw = null;
            if (fly) { fw = fly.gameObject.AddComponent<AirshipSpinner>(); fw.localAxis = Vector3.right; fw.degreesPerSecond = 2.5f * Mathf.Rad2Deg; }

            var rep = inRoot.gameObject.AddComponent<AirshipInteriorRepair>();
            rep.ghostMaterial = AssetDatabase.LoadAssetAtPath<Material>(GhostMat);
            var body = im.Find("Engine_Body");
            if (body) rep.stuckAreas = new[] { body.GetComponent<Renderer>() };

            // 수리_1 레버: 패널 레버 3개 중 가운데 통로 쪽(Unity x 가 가장 작은 것) 하나를 떼어 냄
            var levers = im.Find("Throttle_Levers");
            var leverPiece = SplitLever(levers);
            var s1 = MakeSlot(inRoot, "수리_1 레버", leverPiece, "레버", 0.2f);
            Rest(leverPiece, Quaternion.Euler(0f, 35f, 90f), new Vector3(0.9f, 0f, -4.45f), floorY);

            // 수리_2 조타 핸들: 기둥에서 빠져 객실 탁자 위 (지도·병이 없는 앞쪽 끝)
            var helm = im.Find("Helm_Wheel");
            var s2 = MakeSlot(inRoot, "수리_2 조타 핸들", helm, "조타 핸들", 0.3f);
            Rest(helm, Quaternion.Euler(90f, 20f, 0f), new Vector3(0f, 0f, -1.85f), TableTop);

            // 수리_3 톱니: 엔진 앞 왼쪽 위 큰 톱니(Gear_A) 가 바닥에
            var gear = im.Find("Gear_A");
            var s3 = MakeSlot(inRoot, "수리_3 톱니", gear, "톱니", 0.3f);
            Rest(gear, Quaternion.Euler(0f, 15f, 0f), new Vector3(0.6f, 0f, 2.95f), floorY);
            s3.spinOnPlaced = new[] { gA, gB, gC, fw };
            s3.spinShipPropellers = true;

            rep.slots = new[] { s1, s2, s3 };
        }

        /// 부품이 원래 있던 자리 = 끼울 자리(Target). 부품은 수리 그룹 아래로 옮기고 잡을 수 있게
        static AirshipInteriorRepair.Slot MakeSlot(Transform inRoot, string group, Transform piece, string title, float snap)
        {
            var g = new GameObject(group).transform;
            g.SetParent(inRoot, false);
            var target = new GameObject("자리 (끼울 곳)").transform;
            target.SetParent(g, false);
            target.SetPositionAndRotation(piece.position, piece.rotation);
            piece.SetParent(g, true);
            piece.name = "부품 " + title + " (" + piece.name + ")";
            foreach (var mc in piece.GetComponents<MeshCollider>()) Object.DestroyImmediate(mc);
            var b = piece.GetComponent<MeshFilter>().sharedMesh.bounds;
            var col = piece.gameObject.AddComponent<BoxCollider>();
            col.center = b.center; col.size = Vector3.Max(b.size, Vector3.one * 0.04f);
            var rb = piece.gameObject.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var grab = piece.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            grab.movementType = UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable.MovementType.Instantaneous;
            grab.useDynamicAttach = true;
            grab.throwOnDetach = false;
            var ap = piece.gameObject.AddComponent<AirshipPiece>();
            return new AirshipInteriorRepair.Slot { title = title, piece = ap, target = target, snapDistance = snap };
        }

        /// 부품을 바닥/탁자 위에 눕혀 놓음 (아랫면이 높이 y 에 닿게)
        static void Rest(Transform piece, Quaternion rot, Vector3 pos, float y)
        {
            var mesh = piece.GetComponent<MeshFilter>().sharedMesh;
            float minY = float.MaxValue;
            foreach (var v in mesh.vertices) minY = Mathf.Min(minY, (rot * v).y);
            piece.SetPositionAndRotation(new Vector3(pos.x, y - minY + 0.005f, pos.z), rot);
        }

        /// Throttle_Levers 메시에서 레버 하나(x 가 가장 작은 쪽)를 떼어 새 오브젝트로. 나머지는 원래 오브젝트에 남김
        static Transform SplitLever(Transform levers)
        {
            var src = levers.GetComponent<MeshFilter>().sharedMesh;
            var V = src.vertices; var N = src.normals; var UV = src.uv;
            float minX = float.MaxValue, maxX = float.MinValue;
            foreach (var v in V) { minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x); }
            float cut = minX + (maxX - minX) / 3f;   // 왼쪽 1/3 = 레버 하나
            var keepTris = new List<int[]>(); var takeTris = new List<int[]>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var t = src.GetTriangles(s); var k = new List<int>(); var g = new List<int>();
                for (int i = 0; i < t.Length; i += 3)
                {
                    bool take = V[t[i]].x < cut && V[t[i + 1]].x < cut && V[t[i + 2]].x < cut;
                    (take ? g : k).AddRange(new[] { t[i], t[i + 1], t[i + 2] });
                }
                keepTris.Add(k.ToArray()); takeTris.Add(g.ToArray());
            }
            Mesh Make(string name, List<int[]> tris, Vector3 offset)
            {
                var m = new Mesh { name = name };
                var vs = new Vector3[V.Length];
                for (int i = 0; i < V.Length; i++) vs[i] = V[i] - offset;
                m.vertices = vs; m.normals = N; m.uv = UV;
                m.subMeshCount = tris.Count;
                for (int s = 0; s < tris.Count; s++) m.SetTriangles(tris[s], s);
                m.RecalculateBounds();
                var ap = MeshDir + "/" + name + ".asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(ap)) AssetDatabase.DeleteAsset(ap);
                AssetDatabase.CreateAsset(m, ap);
                return m;
            }
            // 레버 피벗 = 레버 아래 끝(홈에 꽂히는 곳) 가운데
            float bx = 0, bz = 0, by = float.MaxValue; int cnt = 0;
            foreach (var tri in takeTris) foreach (int i in tri) { bx += V[i].x; bz += V[i].z; by = Mathf.Min(by, V[i].y); cnt++; }
            var center = new Vector3(bx / cnt, by, bz / cnt);
            var rest = Make("Interior_Throttle_Levers_Rest", keepTris, Vector3.zero);
            var lever = Make("Interior_Lever_Piece", takeTris, center);
            levers.GetComponent<MeshFilter>().sharedMesh = rest;
            var mc = levers.GetComponent<MeshCollider>(); if (mc) mc.sharedMesh = rest;

            var go = new GameObject("Lever_3");
            go.transform.SetParent(levers.parent, false);
            go.transform.SetPositionAndRotation(levers.TransformPoint(center), levers.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = lever;
            go.AddComponent<MeshRenderer>().sharedMaterials = levers.GetComponent<MeshRenderer>().sharedMaterials;
            return go.transform;
        }

        // ==================================================================
        // GLB 읽기 (이 두 파일에 필요한 만큼만: 위치·법선·UV, 색 머티리얼)
        // ==================================================================
        [System.Serializable] class GRoot { public GNode[] nodes; public GMesh[] meshes; public GAcc[] accessors; public GView[] bufferViews; public GMat[] materials; public GScene[] scenes; }
        [System.Serializable] class GScene { public int[] nodes; }
        [System.Serializable] class GNode { public string name; public int mesh = -1; public int[] children; public float[] translation; public float[] rotation; public float[] scale; }
        [System.Serializable] class GMesh { public string name; public GPrim[] primitives; }
        [System.Serializable] class GPrim { public GAttr attributes; public int indices = -1; public int material = -1; }
        [System.Serializable] class GAttr { public int POSITION = -1; public int NORMAL = -1; public int TEXCOORD_0 = -1; }
        [System.Serializable] class GAcc { public int bufferView = -1; public int byteOffset; public int componentType; public int count; public string type; }
        [System.Serializable] class GView { public int byteOffset; public int byteLength; public int byteStride; }
        [System.Serializable] class GMat { public string name; public GPbr pbrMetallicRoughness; public float[] emissiveFactor; public GMatExt extensions; }
        [System.Serializable] class GPbr { public float[] baseColorFactor; public float metallicFactor = 1f; public float roughnessFactor = 1f; }
        [System.Serializable] class GMatExt { public GEm KHR_materials_emissive_strength; }
        [System.Serializable] class GEm { public float emissiveStrength = 1f; }

        static GameObject LoadGlb(string path, string prefix, Dictionary<string, Material> mats, bool colliders)
        {
            var bytes = File.ReadAllBytes(path);
            int jsonLen = System.BitConverter.ToInt32(bytes, 12);
            var g = JsonUtility.FromJson<GRoot>(Encoding.UTF8.GetString(bytes, 20, jsonLen));
            int binStart = 20 + jsonLen + 8;

            var meshAssets = new Mesh[g.meshes.Length];
            var meshMats = new Material[g.meshes.Length][];
            for (int m = 0; m < g.meshes.Length; m++)
            {
                var gm = g.meshes[m];
                var pos = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>();
                var subs = new List<int[]>(); var sm = new List<Material>();
                foreach (var p in gm.primitives)
                {
                    int bas = pos.Count;
                    var P = ReadF(g, bytes, binStart, p.attributes.POSITION, 3);
                    var N = p.attributes.NORMAL >= 0 ? ReadF(g, bytes, binStart, p.attributes.NORMAL, 3) : null;
                    var T = p.attributes.TEXCOORD_0 >= 0 ? ReadF(g, bytes, binStart, p.attributes.TEXCOORD_0, 2) : null;
                    int n = P.Length / 3;
                    for (int i = 0; i < n; i++)
                    {
                        pos.Add(new Vector3(-P[i * 3], P[i * 3 + 1], P[i * 3 + 2]));
                        nrm.Add(N != null ? new Vector3(-N[i * 3], N[i * 3 + 1], N[i * 3 + 2]) : Vector3.up);
                        uv.Add(T != null ? new Vector2(T[i * 2], 1f - T[i * 2 + 1]) : Vector2.zero);
                    }
                    var idx = ReadIdx(g, bytes, binStart, p.indices, n);
                    var tri = new int[idx.Length];
                    for (int i = 0; i < idx.Length; i += 3) { tri[i] = bas + idx[i]; tri[i + 1] = bas + idx[i + 2]; tri[i + 2] = bas + idx[i + 1]; }
                    subs.Add(tri);
                    sm.Add(GetMat(g, p.material, mats));
                }
                var mesh = new Mesh { name = prefix + "_" + gm.name };
                if (pos.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(pos); mesh.SetNormals(nrm); mesh.SetUVs(0, uv);
                mesh.subMeshCount = subs.Count;
                for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
                mesh.RecalculateBounds();
                var ap = MeshDir + "/" + mesh.name + ".asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(ap)) AssetDatabase.DeleteAsset(ap);   // 덮어쓰지 말고 새로 (편집 화면 갱신 문제)
                AssetDatabase.CreateAsset(mesh, ap);
                meshAssets[m] = mesh; meshMats[m] = sm.ToArray();
            }

            var root = new GameObject(prefix);
            foreach (int ni in g.scenes[0].nodes) MakeNode(g, ni, root.transform, meshAssets, meshMats, colliders);
            return root;
        }

        static void MakeNode(GRoot g, int ni, Transform parent, Mesh[] meshes, Material[][] mm, bool colliders)
        {
            var n = g.nodes[ni];
            var go = new GameObject(n.name);
            var t = go.transform;
            t.SetParent(parent, false);
            if (n.translation != null && n.translation.Length == 3) t.localPosition = new Vector3(-n.translation[0], n.translation[1], n.translation[2]);
            if (n.rotation != null && n.rotation.Length == 4) t.localRotation = new Quaternion(n.rotation[0], -n.rotation[1], -n.rotation[2], n.rotation[3]);
            if (n.scale != null && n.scale.Length == 3) t.localScale = new Vector3(n.scale[0], n.scale[1], n.scale[2]);
            if (n.mesh >= 0)
            {
                go.AddComponent<MeshFilter>().sharedMesh = meshes[n.mesh];
                go.AddComponent<MeshRenderer>().sharedMaterials = mm[n.mesh];
                if (colliders) go.AddComponent<MeshCollider>().sharedMesh = meshes[n.mesh];
            }
            if (n.children != null) foreach (int c in n.children) MakeNode(g, c, t, meshes, mm, colliders);
        }

        static Material GetMat(GRoot g, int mi, Dictionary<string, Material> cache)
        {
            var gm = (mi >= 0 && g.materials != null && mi < g.materials.Length) ? g.materials[mi] : null;
            string name = gm != null ? gm.name : "Default";
            if (cache.TryGetValue(name, out var m)) return m;
            var path = MatDir + "/M_B_" + name + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = !m;
            if (isNew) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var pbr = gm?.pbrMetallicRoughness;
            var bc = pbr != null && pbr.baseColorFactor != null && pbr.baseColorFactor.Length == 4
                ? new Color(pbr.baseColorFactor[0], pbr.baseColorFactor[1], pbr.baseColorFactor[2], 1f) : Color.gray;
            m.SetColor("_BaseColor", bc.gamma);          // glTF 색은 선형값 → 머티리얼 색(감마)으로
            m.SetFloat("_Metallic", pbr != null ? pbr.metallicFactor : 0f);
            m.SetFloat("_Smoothness", pbr != null ? 1f - pbr.roughnessFactor : 0.2f);
            var e = gm?.emissiveFactor;
            if (e != null && e.Length == 3 && (e[0] + e[1] + e[2]) > 0f)
            {
                float k = gm.extensions?.KHR_materials_emissive_strength?.emissiveStrength ?? 1f;
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetColor("_EmissionColor", new Color(e[0], e[1], e[2]).gamma * Mathf.Max(1f, k));
            }
            if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            cache[name] = m;
            return m;
        }

        static float[] ReadF(GRoot g, byte[] b, int bin, int ai, int comps)
        {
            var a = g.accessors[ai]; var v = g.bufferViews[a.bufferView];
            int stride = v.byteStride > 0 ? v.byteStride : comps * 4;
            int off = bin + v.byteOffset + a.byteOffset;
            var r = new float[a.count * comps];
            for (int i = 0; i < a.count; i++)
                for (int c = 0; c < comps; c++) r[i * comps + c] = System.BitConverter.ToSingle(b, off + i * stride + c * 4);
            return r;
        }

        static int[] ReadIdx(GRoot g, byte[] b, int bin, int ai, int vcount)
        {
            if (ai < 0) { var seq = new int[vcount]; for (int i = 0; i < vcount; i++) seq[i] = i; return seq; }
            var a = g.accessors[ai]; var v = g.bufferViews[a.bufferView];
            int off = bin + v.byteOffset + a.byteOffset;
            var r = new int[a.count];
            for (int i = 0; i < a.count; i++)
                r[i] = a.componentType == 5125 ? (int)System.BitConverter.ToUInt32(b, off + i * 4)
                     : a.componentType == 5123 ? System.BitConverter.ToUInt16(b, off + i * 2)
                     : b[off + i];
            return r;
        }
    }
}
#endif
