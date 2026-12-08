using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Miniature
{
    /// <summary>
    /// 미니어처 안에서 올려다보면 보이는 "거대한 수리점".
    /// 수리점 렌더러들을 (작업대 모형 → 실제 크기 세계) 비율로 키워서 실행 중에 한 번 복사한다 (에셋 파일 없음).
    /// 머티리얼별로 메쉬를 합쳐서 가볍게, 그림자는 끔. 수리점 조명도 같은 비율로 복사.
    /// </summary>
    public class SkyShop : MonoBehaviour
    {
        public Transform miniRoot, bigRoot;
        [Tooltip("복사할 수리점 루트들")] public Transform[] sources;
        [Tooltip("복사하지 않을 것 (작업대 위 미니어처들 등)")] public Transform[] exclude;
        public bool copyLights = true;

        bool built;

        void OnEnable()
        {
            if (!built && miniRoot && bigRoot) Build();
        }

        bool Excluded(Transform t)
        {
            if (exclude == null) return false;
            foreach (var e in exclude) if (e && t.IsChildOf(e)) return true;
            return false;
        }

        void Build()
        {
            built = true;
            Matrix4x4 M = bigRoot.localToWorldMatrix * miniRoot.worldToLocalMatrix;
            float k = bigRoot.lossyScale.x / Mathf.Max(1e-6f, miniRoot.lossyScale.x);
            var groups = new Dictionary<Material, List<CombineInstance>>();
            int copies = 0;
            foreach (var src in sources)
            {
                if (!src) continue;
                foreach (var mr in src.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!mr.enabled || Excluded(mr.transform) || mr.GetComponent<TextMesh>() || mr.isPartOfStaticBatch) continue;
                    var mf = mr.GetComponent<MeshFilter>();
                    if (!mf || !mf.sharedMesh) continue;
                    var mesh = mf.sharedMesh;
                    var m = M * mr.localToWorldMatrix;
                    var mats = mr.sharedMaterials;
                    if (!mesh.isReadable)
                    {
                        // 읽기 금지 메쉬는 그대로 복사 오브젝트로
                        var go = new GameObject("Sky_" + mr.name);
                        go.transform.SetParent(transform, false);
                        go.transform.SetPositionAndRotation(m.GetColumn(3), m.rotation);
                        go.transform.localScale = m.lossyScale;
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var r = go.AddComponent<MeshRenderer>();
                        r.sharedMaterials = mats;
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        copies++;
                        continue;
                    }
                    for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                    {
                        if (!mats[s]) continue;
                        if (!groups.TryGetValue(mats[s], out var list)) groups[mats[s]] = list = new List<CombineInstance>();
                        list.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = m });
                    }
                }
                if (copyLights)
                {
                    foreach (var l in src.GetComponentsInChildren<Light>())
                    {
                        if (l.type == LightType.Directional || !l.enabled || Excluded(l.transform)) continue;
                        var go = new GameObject("SkyLight_" + l.name);
                        go.transform.SetParent(transform, false);
                        go.transform.SetPositionAndRotation(M.MultiplyPoint(l.transform.position), M.rotation * l.transform.rotation);
                        var c = go.AddComponent<Light>();
                        c.type = l.type;
                        c.color = l.color;
                        c.range = l.range * k;
                        c.intensity = l.intensity * k * k * 0.6f;
                        c.spotAngle = l.spotAngle;
                        c.shadows = LightShadows.None;
                    }
                }
            }
            foreach (var kv in groups)
            {
                var mesh = new Mesh { name = "SkyShop_" + kv.Key.name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                var go = new GameObject("Sky_" + kv.Key.name);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = kv.Key;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            Debug.Log($"[SkyShop] {name}: 머티리얼 {groups.Count}개로 합침 + 개별 {copies}개, 배율 x{k:F0}");
        }
    }
}
