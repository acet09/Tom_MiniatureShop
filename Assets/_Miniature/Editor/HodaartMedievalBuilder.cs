using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Hodaart Casual Character Collection 3 캐릭터를 중세풍 복장으로 (1201).
///  ① 몸 메쉬 복사본의 삼각형을 피부·머리·손·소매·몸통·허리·하의·신발로 나눠 새 색 팔레트 칸으로 다시 칠함 (원본 파일은 그대로)
///  ② 치마·가운·앞치마·두건·모자·투구·판금·칼 등을 뼈에 붙여 덧입힘
///  뼈대·몸 동작·표정 동작은 원본 그대로 → 결과는 원본 프리팹의 Variant
/// 계층: 평민 · 성직자 · 상인 · 귀족 · 병사 · 기사(사슬) · 기사(판금)
/// 메뉴: Tools/Miniature/Build Hodaart Medieval (중세 복장)
/// </summary>
public static class HodaartMedievalBuilder
{
    const string Src = "Assets/_Miniature/Characters/Hodaart/CasualCharacterCollection3/";
    const string Out = "Assets/_Miniature/Characters/Hodaart_Medieval/";
    const int Cell = 8, Grid = 32; // 256px 팔레트, 칸 8px

    enum Part { Skin, Hair, Cover, Glove, Sleeve, Torso, Belt, Legs, Feet, Cuff, Collar, Boot }

    public class Recipe
    {
        public string id, name, group, src;
        public Color sleeve, torso, belt, legs, feet;
        public bool gloves; public Color gloveC;
        public bool quilt;                       // 누빔 줄무늬 (갬비슨)
        public int skirtTo;                      // 0 없음 · 1 발목 · 2 종아리 · 3 무릎 · 4 허벅지
        public float flare = 1f; public Color skirtC;
        public bool apron; public Color apronC;
        public bool leatherApron; public Color leatherC;
        public bool shawl; public Color shawlC;  // 숄·모피 깃·두건 어깨·목가리개
        public bool coif, hood; public Color headC;   // 머리쓰개: 머리 모양을 그대로 따라 칠함 (1201 보완)
        public bool fullCover;                       // 앞머리까지 덮음 (사슬 두건·투구·위플)
        public bool liripipe;                        // 두건 뒤 꼬리
        public bool strawHat, beret, hennin, kettle; public Color hatC;
        // ---- 디테일 (1201 2차 보완) ----
        public bool trim; public Color trimC;        // 소매 끝·목둘레·치맛단 색 띠
        public float boot;                           // 장화 높이 (발목 위 m)
        public int metal;                            // 0 없음 · 1 사슬(팔다리·두건) · 2 판금(전신) → 금속 재질
        public bool lacing, buttons, pouch, ropeEnd; // 끈 여밈 · 단추 · 허리 주머니 · 밧줄 끝
        public Color buckleC = new Color(0.56f, 0.59f, 0.62f);
        public bool plate; public Color plateC;
        public bool plume, sword, quiver, cross; public Color crossC;
        public bool visor, sallet;                   // 풀 플레이트 병사: 닫힌 바이저 투구 · 개방형 투구(코가리개+볏)
    }

    static Color C(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }

    public static readonly Recipe[] Recipes =
    {
        // ---------------- 평민 ----------------
        new Recipe { id = "Peasant_Woman", name = "아낙", group = "평민", src = "03",
            sleeve = C("E8DCC0"), torso = C("3F5B3A"), belt = C("5A3A22"), legs = C("6B4A2E"), feet = C("4A3020"),
            skirtTo = 1, skirtC = C("7A5232"), apron = true, apronC = C("EDE4CC"), coif = true, headC = C("F2EEE2") },
        new Recipe { id = "Maid", name = "하녀", group = "평민", src = "01",
            sleeve = C("E8DCC0"), torso = C("5B6E8C"), belt = C("4A3020"), legs = C("5B6E8C"), feet = C("3A2A1C"),
            skirtTo = 1, skirtC = C("5B6E8C"), apron = true, apronC = C("EDE4CC"), coif = true, headC = C("F2EEE2") },
        new Recipe { id = "Farmer", name = "농부", group = "평민", src = "02",
            sleeve = C("A88E68"), torso = C("9C8460"), belt = C("7A6040"), legs = C("5B4A3A"), feet = C("3E2A1C"),
            skirtTo = 4, skirtC = C("9C8460"), strawHat = true, hatC = C("D8B66A") },
        new Recipe { id = "Peasant_Boy", name = "소년", group = "평민", src = "10",
            sleeve = C("B59A6A"), torso = C("8C6B3F"), belt = C("4A3020"), legs = C("6A5A45"), feet = C("3E2A1C"),
            skirtTo = 4, skirtC = C("8C6B3F"), hood = true, liripipe = true, headC = C("8A4B2A"), shawl = true, shawlC = C("8A4B2A") },
        new Recipe { id = "Smith", name = "대장장이", group = "평민", src = "08",
            sleeve = C("D9CDB2"), torso = C("CFC2A5"), belt = C("3B2A1C"), legs = C("3F3A36"), feet = C("2F2218"),
            leatherApron = true, leatherC = C("6B4527") },
        new Recipe { id = "Grandma", name = "할머니", group = "평민", src = "07",
            sleeve = C("8C8478"), torso = C("4E3B2C"), belt = C("3A2A1C"), legs = C("4E3B2C"), feet = C("2E2218"),
            skirtTo = 1, skirtC = C("4E3B2C"), apron = true, apronC = C("D6CFBE"), hood = true, headC = C("5C5048"), shawl = true, shawlC = C("6A5A4C") },
        // ---------------- 상인 · 성직자 ----------------
        new Recipe { id = "Merchant", name = "상인", group = "상인·성직자", src = "04",
            sleeve = C("5E1E22"), torso = C("8A2A2E"), belt = C("2B1A10"), legs = C("2A2A30"), feet = C("3A2518"),
            skirtTo = 4, skirtC = C("8A2A2E"), beret = true, hatC = C("23324F") },
        new Recipe { id = "Monk", name = "수도사", group = "상인·성직자", src = "09",
            sleeve = C("5A4634"), torso = C("5A4634"), belt = C("D8C9A0"), legs = C("5A4634"), feet = C("4A3020"),
            skirtTo = 1, flare = 0.7f, skirtC = C("5A4634"), shawl = true, shawlC = C("4A3828") },
        // ---------------- 귀족 ----------------
        new Recipe { id = "Noble_Lady", name = "귀족 부인", group = "귀족", src = "06",
            sleeve = C("8E1B2B"), torso = C("8E1B2B"), belt = C("C9A227"), legs = C("8E1B2B"), feet = C("3A1A1A"),
            skirtTo = 1, flare = 1.5f, skirtC = C("8E1B2B"), shawl = true, shawlC = C("F0E8D8"), hennin = true, hatC = C("8E1B2B"), coif = true, fullCover = true, headC = C("F2EEE2") },
        new Recipe { id = "Noble_Lord", name = "귀족 남성", group = "귀족", src = "09",
            sleeve = C("1F3A6E"), torso = C("1F3A6E"), belt = C("C9A227"), legs = C("2A2A40"), feet = C("2A1A12"),
            skirtTo = 2, flare = 1.1f, skirtC = C("1F3A6E"), shawl = true, shawlC = C("EDE3CF"), beret = true, hatC = C("5B2A6E") },
        // ---------------- 병사 ----------------
        new Recipe { id = "Soldier", name = "보병", group = "병사", src = "08",
            sleeve = C("D9C79A"), torso = C("D9C79A"), belt = C("4A3020"), legs = C("6A5A45"), feet = C("3A2A1C"),
            quilt = true, skirtTo = 4, skirtC = C("D2BF90"), coif = true, headC = C("E0D3B0"), kettle = true, hatC = C("8E969E"),
            gloves = true, gloveC = C("5A3A22"), sword = true },
        new Recipe { id = "Archer", name = "궁수", group = "병사", src = "02",
            sleeve = C("4E6B3A"), torso = C("3F5B3A"), belt = C("4A3020"), legs = C("5B4A3A"), feet = C("3A2A1C"),
            skirtTo = 4, skirtC = C("3F5B3A"), hood = true, liripipe = true, headC = C("35502F"), shawl = true, shawlC = C("35502F"),
            gloves = true, gloveC = C("5A3A22"), quiver = true },
        new Recipe { id = "Soldier_PlateA", name = "중장 보병 (바이저 투구)", group = "병사", src = "08",
            sleeve = C("8F98A2"), torso = C("8F98A2"), belt = C("3A2A1C"), legs = C("8F98A2"), feet = C("767E88"),
            plate = true, plateC = C("A4ADB7"), hood = true, fullCover = true, headC = C("9AA3AD"),
            gloves = true, gloveC = C("808993"), visor = true, sword = true },
        new Recipe { id = "Soldier_PlateB", name = "중장 보병 (개방형 투구)", group = "병사", src = "09",
            sleeve = C("5E656E"), torso = C("5E656E"), belt = C("3A2A1C"), legs = C("5E656E"), feet = C("4A5058"),
            plate = true, plateC = C("6E7680"), hood = true, fullCover = true, headC = C("666E78"),
            gloves = true, gloveC = C("555C65"), sallet = true, sword = true },
        // ---------------- 기사 ----------------
        new Recipe { id = "Knight_Mail", name = "기사 (사슬 갑옷)", group = "기사", src = "04",
            sleeve = C("6C7480"), torso = C("F2EEE2"), belt = C("5A3A22"), legs = C("6C7480"), feet = C("5A626C"),
            skirtTo = 3, flare = 0.8f, skirtC = C("F2EEE2"), hood = true, fullCover = true, headC = C("6C7480"), shawl = true, shawlC = C("6C7480"),
            gloves = true, gloveC = C("6C7480"), cross = true, crossC = C("A01818"), sword = true },
        new Recipe { id = "Knight_Plate", name = "기사 (판금 갑옷)", group = "기사", src = "02",
            sleeve = C("A9B2BC"), torso = C("A9B2BC"), belt = C("5A3A22"), legs = C("A9B2BC"), feet = C("8E969E"),
            plate = true, plateC = C("C3CBD3"), hood = true, fullCover = true, headC = C("B4BCC5"), shawl = true, shawlC = C("9AA3AD"),
            gloves = true, gloveC = C("9AA3AD"), plume = true, sword = true },
    };

    static HodaartMedievalBuilder()
    {
        void Set(string id, System.Action<Recipe> f) { foreach (var r in Recipes) if (r.id == id) f(r); }
        var gold = C("C9A227");
        Set("Peasant_Woman", r => { r.trim = true; r.trimC = C("D8CBA8"); r.lacing = true; });
        Set("Maid", r => { r.trim = true; r.trimC = C("F2EEE2"); r.lacing = true; });
        Set("Farmer", r => { r.trim = true; r.trimC = C("7A6040"); r.pouch = true; r.boot = 0.12f; });
        Set("Peasant_Boy", r => { r.trim = true; r.trimC = C("6A4A2A"); r.boot = 0.1f; });
        Set("Smith", r => { r.trim = true; r.trimC = C("B8AA8C"); r.boot = 0.14f; });
        Set("Grandma", r => { r.trim = true; r.trimC = C("6A5A4C"); });
        Set("Merchant", r => { r.trim = true; r.trimC = gold; r.buttons = true; r.pouch = true; r.boot = 0.14f; r.buckleC = gold; });
        Set("Monk", r => { r.ropeEnd = true; r.buckleC = C("D8C9A0"); });
        Set("Noble_Lady", r => { r.trim = true; r.trimC = C("F0E8D8"); r.buckleC = gold; });
        Set("Noble_Lord", r => { r.trim = true; r.trimC = C("EDE3CF"); r.buckleC = gold; r.boot = 0.12f; });
        Set("Soldier", r => { r.trim = true; r.trimC = C("8A7A52"); r.boot = 0.2f; });
        Set("Archer", r => { r.trim = true; r.trimC = C("2A3F25"); r.boot = 0.2f; r.pouch = true; });
        Set("Knight_Mail", r => { r.metal = 1; r.buckleC = gold; });
        Set("Knight_Plate", r => { r.metal = 2; });
        Set("Soldier_PlateA", r => { r.metal = 2; });
        Set("Soldier_PlateB", r => { r.metal = 2; r.buckleC = C("B08A2E"); });
    }

    [MenuItem("Tools/Miniature/Build Hodaart Medieval (중세 복장)")]
    public static void BuildAll()
    {
        foreach (var d in new[] { "Meshes", "Textures", "Materials", "Prefabs" })
            Directory.CreateDirectory(Out + d);
        foreach (var r in Recipes) Build(r);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[HodaartMedieval] 완료: " + Recipes.Length + "명");
    }

    // ------------------------------------------------------------------
    class Palette
    {
        public readonly Texture2D tex = new Texture2D(Grid * Cell, Grid * Cell, TextureFormat.RGBA32, false);
        readonly Dictionary<Color32, int> map = new Dictionary<Color32, int>();
        public Vector2 UV(Color c)
        {
            c.a = 1f;
            Color32 k = c;
            if (!map.TryGetValue(k, out int i))
            {
                i = map.Count;
                if (i >= Grid * Grid) i = Grid * Grid - 1;
                map[k] = i;
                int x0 = (i % Grid) * Cell, y0 = (i / Grid) * Cell;
                for (int y = 0; y < Cell; y++) for (int x = 0; x < Cell; x++) tex.SetPixel(x0 + x, y0 + y, c);
            }
            return new Vector2(((i % Grid) + 0.5f) * Cell / tex.width, ((i / Grid) + 0.5f) * Cell / tex.height);
        }
    }

    static void Build(Recipe r)
    {
        var srcPath = Src + "Prefabs/Characters/Character " + r.src + ".prefab";
        var srcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(srcPath);
        if (!srcPrefab) { Debug.LogError("없음: " + srcPath); return; }
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(srcPrefab);
        inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        inst.name = "P_HM_" + r.id;
        var an = inst.GetComponent<Animator>();
        SkinnedMeshRenderer body = null;
        foreach (var s in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (s.name.StartsWith("Character")) body = s;

        // 현대 소품 숨김
        foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("Glasses") || t.name.StartsWith("Hat ")) t.gameObject.SetActive(false);

        // 원본 팔레트 (픽셀 읽기용)
        var srcMat = body.sharedMaterial;
        var srcTexPath = AssetDatabase.GetAssetPath(srcMat.GetTexture("_BaseMap") ? srcMat.GetTexture("_BaseMap") : srcMat.mainTexture);
        var srcPal = new Texture2D(2, 2); srcPal.LoadImage(File.ReadAllBytes(srcTexPath));

        // 뼈 위치 (루트가 원점)
        Vector3 B(HumanBodyBones b) { var t = an.GetBoneTransform(b); return t ? t.position : Vector3.zero; }
        float hipsY = B(HumanBodyBones.Hips).y, neckY = B(HumanBodyBones.Neck).y, headY = B(HumanBodyBones.Head).y;
        float ankleY = B(HumanBodyBones.LeftFoot).y + 0.035f, kneeY = B(HumanBodyBones.LeftLowerLeg).y;
        float chestY = B(HumanBodyBones.Chest).y;
        float shoulderX = Mathf.Abs(B(HumanBodyBones.LeftUpperArm).x), handX = Mathf.Abs(B(HumanBodyBones.LeftHand).x);

        // 현재 자세(T자세)로 굽기
        var baked = new Mesh(); body.BakeMesh(baked, true);
        var src = body.sharedMesh;
        var bv = baked.vertices; var l2w = body.transform.localToWorldMatrix;
        var W = new Vector3[bv.Length]; for (int i = 0; i < bv.Length; i++) W[i] = l2w.MultiplyPoint3x4(bv[i]);
        var uv = src.uv; var tris = src.triangles;

        // 피부색 표본: 손 + 얼굴 앞
        float headFrontZ = float.MinValue; for (int i = 0; i < W.Length; i++) if (W[i].y > headY + 0.03f && Mathf.Abs(W[i].x) < 0.05f) headFrontZ = Mathf.Max(headFrontZ, W[i].z);
        var skin = new List<Color>();
        Color TriCol(int t) { var u = (uv[tris[t]] + uv[tris[t + 1]] + uv[tris[t + 2]]) / 3f; return srcPal.GetPixelBilinear(u.x, u.y); }
        Vector3 Cen(int t) => (W[tris[t]] + W[tris[t + 1]] + W[tris[t + 2]]) / 3f;
        // 1) 손에서 피부색을 먼저 잡고  2) 얼굴에서는 손 색과 비슷한 색만 추가 (수염·머리카락 색이 피부로 등록되지 않게)
        for (int pass = 0; pass < 2; pass++)
        {
            int handCount = skin.Count;
            for (int t = 0; t < tris.Length; t += 3)
            {
                var c = Cen(t);
                bool hand = Mathf.Abs(c.x) > handX + 0.04f; // 손목 소매 끝은 빼고 손바닥·손가락만
                bool face = c.y > headY + 0.04f && c.y < headY + 0.16f && Mathf.Abs(c.x) < 0.05f && c.z > headFrontZ - 0.035f;
                if (pass == 0 ? !hand : !face) continue;
                var col = TriCol(t); if (!SkinLike(col)) continue;
                if (pass == 1) { bool near = handCount == 0; for (int i = 0; i < handCount; i++) if (Dist(skin[i], col) < 0.18f) near = true; if (!near) continue; }
                bool dup = false; foreach (var s0 in skin) if (Dist(s0, col) < 0.01f) dup = true; if (!dup) skin.Add(col);
            }
        }
        bool IsSkin(Color col) { if (!SkinLike(col)) return false; foreach (var s in skin) if (Dist(s, col) < 0.03f) return true; return false; }

        // 눈 위치·간격 = 얼굴 크기 기준 (머리쓰개가 덮는 범위를 정함)
        float eyeY = headY + 0.12f, eyeZ = headFrontZ, eyeD = 0.12f;
        {
            Renderer le = null, re = null;
            foreach (var rr in inst.GetComponentsInChildren<Renderer>(true)) { if (rr.name == "L Eye") le = rr; if (rr.name == "R Eye") re = rr; }
            if (le && re) { eyeY = (le.bounds.center.y + re.bounds.center.y) / 2f; eyeZ = (le.bounds.center.z + re.bounds.center.z) / 2f; eyeD = Mathf.Max(0.06f, Mathf.Abs(le.bounds.center.x - re.bounds.center.x)); }
        }
        bool cover = r.coif || r.hood;

        // 삼각형별 부위
        var pal = new Palette();
        int T = tris.Length / 3;
        var parts = new Part[T]; var tcol = new Color[T]; var tsk = new bool[T];
        for (int ti = 0; ti < T; ti++)
        {
            int t = ti * 3; var c = Cen(t); var col = TriCol(t);
            bool sk = IsSkin(col), headZone = Mathf.Abs(c.x) < shoulderX + 0.02f || c.y > neckY + 0.09f; // 머리가 어깨보다 넓어서 팔 높이 위는 전부 머리
            Part p;
            if (sk && Mathf.Abs(c.x) > handX - 0.01f) p = r.gloves ? Part.Glove : Part.Skin;   // 손
            else if (sk && headZone && c.y > neckY - 0.04f)                                     // 얼굴·목 (머리쓰개: 정수리·귀·뒤통수는 덮음)
                p = cover && c.y > neckY + 0.03f && (c.z < eyeZ - eyeD * 1.6f || (c.y > eyeY + eyeD * 2.4f && c.z < eyeZ - eyeD * 0.5f)) ? Part.Cover : Part.Skin; // 이마·관자놀이·볼은 항상 피부 (1201: 금속이 얼굴로 번지던 문제)
            else if (!sk && headZone && c.y > neckY + 0.01f)                                    // 머리카락·수염
            {
                bool beard = c.y < eyeY - eyeD * 0.25f && c.z > eyeZ - eyeD * 1.2f && Mathf.Abs(c.x) < eyeD * 1.0f;
                bool fringe = c.z > eyeZ - eyeD * 0.6f && c.y < eyeY + eyeD * 0.85f; // 이마 바로 위 앞머리만
                p = cover && !beard && !fringe ? Part.Cover : Part.Hair; // 앞머리는 항상 머리카락으로 남김
            }
            else if (c.y < ankleY) p = Part.Feet;                                               // 그 밖은 맨살이어도 옷으로 덮음
            else if (c.y < hipsY - 0.015f) p = Part.Legs;
            else if (c.y < hipsY + 0.045f) p = Part.Belt;
            else if (Mathf.Abs(c.x) > shoulderX + 0.03f) p = Part.Sleeve;
            else p = Part.Torso;
            parts[ti] = p; tcol[ti] = col; tsk[ti] = sk;
        }
        // 외톨이 삼각형 정리: 이웃 둘 이상이 같은 다른 부위면 따라감 (경계가 덜 들쭉날쭉)
        {
            var sv = src.vertices;
            long Key(int vi) { var v = sv[vi]; return (Mathf.RoundToInt(v.x * 5000f) * 73856093L) ^ (Mathf.RoundToInt(v.y * 5000f) * 19349663L) ^ (Mathf.RoundToInt(v.z * 5000f) * 83492791L); }
            var edges = new Dictionary<(long, long), List<int>>();
            for (int ti = 0; ti < T; ti++)
                for (int k = 0; k < 3; k++)
                {
                    long a = Key(tris[ti * 3 + k]), b2 = Key(tris[ti * 3 + (k + 1) % 3]); var e = a < b2 ? (a, b2) : (b2, a);
                    if (!edges.TryGetValue(e, out var l)) edges[e] = l = new List<int>(2);
                    l.Add(ti);
                }
            int Fam(Part p) => p == Part.Cover || p == Part.Hair ? 1 : p == Part.Sleeve || p == Part.Torso || p == Part.Belt || p == Part.Legs || p == Part.Feet ? 2 : 0;
            for (int pass = 0; pass < 3; pass++)
            {
                var next = (Part[])parts.Clone();
                for (int ti = 0; ti < T; ti++)
                {
                    int fam = Fam(parts[ti]); if (fam == 0) continue;
                    var nb = new List<Part>(3);
                    for (int k = 0; k < 3; k++)
                    {
                        long a = Key(tris[ti * 3 + k]), b2 = Key(tris[ti * 3 + (k + 1) % 3]); var e = a < b2 ? (a, b2) : (b2, a);
                        foreach (var o in edges[e]) if (o != ti) { nb.Add(parts[o]); break; }
                    }
                    foreach (var q in nb)
                    {
                        if (q == parts[ti] || Fam(q) != fam) continue;
                        int cnt = 0; foreach (var q2 in nb) if (q2 == q) cnt++;
                        if (cnt >= 2) { next[ti] = q; break; }
                    }
                }
                parts = next;
            }
        }
        bool IsMetal(Part p) => r.metal == 2 ? p == Part.Sleeve || p == Part.Torso || p == Part.Legs || p == Part.Feet || p == Part.Boot || p == Part.Glove || p == Part.Cover
                              : r.metal == 1 && (p == Part.Sleeve || p == Part.Legs || p == Part.Feet || p == Part.Boot || p == Part.Glove || p == Part.Cover);

        // 색 칠하기 + 새 UV
        var vtxUV = new Dictionary<int, Vector2>();
        var verts = new List<Vector3>(src.vertices); var norms = new List<Vector3>(src.normals); var tans = new List<Vector4>(src.tangents);
        var bws = new List<BoneWeight>(src.boneWeights); var newUV = new List<Vector2>(uv);
        var tri0 = new List<int>(); var tri1 = new List<int>();
        var dupOf = new Dictionary<(int, Vector2), int>();
        for (int ti = 0; ti < T; ti++)
        {
            int t = ti * 3; var c = Cen(t); var col = tcol[ti]; var p = parts[ti];
            // 디테일 부위
            if (p == Part.Sleeve && r.trim && Mathf.Abs(c.x) > handX - 0.075f) p = Part.Cuff;
            else if (p == Part.Legs && r.boot > 0f && c.y < ankleY + r.boot) p = Part.Boot;
            Color nc = p switch
            {
                Part.Cover => r.headC, Part.Glove => r.gloveC, Part.Sleeve => r.sleeve, Part.Torso => r.torso, Part.Belt => r.belt, Part.Legs => r.legs,
                Part.Feet => r.feet, Part.Boot => r.feet * 1.12f, Part.Cuff => r.trimC, Part.Collar => r.trimC,
                _ => col, // 피부·머리카락은 원래 색
            };
            bool metal = IsMetal(p);
            if (p != Part.Skin && p != Part.Hair)
            {
                float l = tsk[ti] ? 0.5f : col.grayscale; nc *= Mathf.Lerp(1f, Mathf.Clamp(0.75f + l * 0.5f, 0.9f, 1.06f), 0.25f);
                if (r.quilt && (p == Part.Sleeve || p == Part.Torso) && Mathf.FloorToInt((c.x + 2f) / 0.04f) % 2 == 0) nc *= 0.88f; // 누빔 줄
                if (r.metal == 1 && metal && ((Mathf.FloorToInt(c.x / 0.022f) + Mathf.FloorToInt(c.y / 0.022f) + Mathf.FloorToInt(c.z / 0.022f)) & 1) == 0) nc *= 0.93f; // 사슬 고리 느낌 (약하게)
                nc.r = Quant(nc.r); nc.g = Quant(nc.g); nc.b = Quant(nc.b); nc.a = 1f;
            }
            var u2 = pal.UV(nc); var dst = metal ? tri1 : tri0;
            for (int k = 0; k < 3; k++)
            {
                int vi = tris[t + k];
                if (!vtxUV.TryGetValue(vi, out var have)) { vtxUV[vi] = u2; newUV[vi] = u2; dst.Add(vi); }
                else if (have == u2) dst.Add(vi);
                else
                {
                    if (!dupOf.TryGetValue((vi, u2), out int nv))
                    {
                        nv = verts.Count; verts.Add(verts[vi]); norms.Add(norms[vi]); if (tans.Count > vi) tans.Add(tans[vi]); bws.Add(bws[vi]); newUV.Add(u2);
                        dupOf[(vi, u2)] = nv;
                    }
                    dst.Add(nv);
                }
            }
        }
        bool bodyMetal = tri1.Count > 0;
        var mesh = new Mesh { name = "M_HM_" + r.id };
        mesh.SetVertices(verts); mesh.SetNormals(norms); if (tans.Count == verts.Count) mesh.SetTangents(tans);
        mesh.SetUVs(0, newUV); mesh.boneWeights = bws.ToArray(); mesh.bindposes = src.bindposes;
        mesh.subMeshCount = bodyMetal ? 2 : 1; mesh.SetTriangles(tri0, 0); if (bodyMetal) mesh.SetTriangles(tri1, 1);
        mesh.RecalculateBounds();

        // ---------------- 덧입는 옷 ----------------
        Transform Bone(HumanBodyBones b) => an.GetBoneTransform(b);
        var hips = Bone(HumanBodyBones.Hips);
        var chestB = Bone(HumanBodyBones.Chest) ?? Bone(HumanBodyBones.Spine);
        var head = Bone(HumanBodyBones.Head);

        // 몸 단면 (팔 제외)
        (float cx, float rx, float cz, float rz) Section(float y, float band = 0.03f)
        {
            float x0 = 9, x1 = -9, z0 = 9, z1 = -9; int n = 0;
            for (int i = 0; i < W.Length; i++)
            {
                var v = W[i]; if (Mathf.Abs(v.y - y) > band) continue;
                if (Mathf.Abs(v.x) > shoulderX + 0.02f && y > hipsY) continue;
                x0 = Mathf.Min(x0, v.x); x1 = Mathf.Max(x1, v.x); z0 = Mathf.Min(z0, v.z); z1 = Mathf.Max(z1, v.z); n++;
            }
            if (n == 0) return (0, 0.15f, 0, 0.12f);
            return ((x0 + x1) / 2, (x1 - x0) / 2, (z0 + z1) / 2, (z1 - z0) / 2);
        }
        Vector3 hMin = Vector3.one * 9, hMax = -Vector3.one * 9;
        for (int i = 0; i < W.Length; i++) if (W[i].y > neckY + 0.03f && (Mathf.Abs(W[i].x) < shoulderX + 0.02f || W[i].y > neckY + 0.09f)) { hMin = Vector3.Min(hMin, W[i]); hMax = Vector3.Max(hMax, W[i]); }
        Vector3 hc = (hMin + hMax) / 2, he = (hMax - hMin) / 2;
        float hr = Mathf.Max(he.x, he.z);

        var meshes = new List<Mesh>(); var rends = new List<(MeshRenderer mr, bool metal)>();
        void Attach(string n, Transform bone, Mesh m, bool metal = false)
        {
            if (!bone || m == null) return;
            var vs = m.vertices; for (int i = 0; i < vs.Length; i++) vs[i] = bone.InverseTransformPoint(vs[i]);
            m.vertices = vs; m.RecalculateNormals(); m.RecalculateBounds(); m.name = "HM_" + r.id + "_" + n;
            var go = new GameObject(n); go.transform.SetParent(bone, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            rends.Add((go.AddComponent<MeshRenderer>(), metal || n.StartsWith("Kettle") || n.StartsWith("Plate_") || n == "Helm"));
            meshes.Add(m);
        }
        List<(float y, float cx, float rx, float cz, float rz)> Rings(params (float y, float r)[] rr)
        {
            var l = new List<(float, float, float, float, float)>();
            foreach (var x in rr) l.Add((x.y, hc.x, x.r, hc.z, x.r));
            return l;
        }

        float waistY = hipsY + 0.05f;
        if (r.skirtTo > 0)
        {
            float bottom = r.skirtTo == 1 ? ankleY + 0.02f : r.skirtTo == 2 ? (kneeY + ankleY) / 2f : r.skirtTo == 3 ? kneeY - 0.04f : (hipsY + kneeY) / 2f;
            float frac = (waistY - bottom) / (waistY - ankleY) * r.flare;
            var rings = new List<(float y, float cx, float rx, float cz, float rz)>();
            int R = 9; float prx = 0, prz = 0;
            for (int k = 0; k <= R; k++)
            {
                float t = k / (float)R, y = Mathf.Lerp(waistY, bottom, t);
                var s = Section(y, 0.06f);
                float fx = 0.10f * frac * Mathf.Pow(t, 1.6f), fz = 0.08f * frac * Mathf.Pow(t, 1.6f);
                float rx = k == 0 ? s.rx + 0.018f : Mathf.Max(s.rx + 0.025f, prx) + fx;
                float rz = k == 0 ? s.rz + 0.018f : Mathf.Max(s.rz + 0.025f, prz) + fz;
                prx = rx - fx; prz = rz - fz;
                rings.Add((y, s.cx, rx, s.cz, rz));
            }
            float amp = r.skirtTo == 1 ? 0.05f : r.skirtTo == 2 ? 0.04f : 0.028f; // 천 주름
            Attach("Skirt", hips, Lathe(rings, 48, 0, 360, pal.UV(r.skirtC), true, k => amp * k / R, 10));
            if (r.trim)
            {
                // 치맛단 색 띠
                var ra = rings[R - 1]; var rb = rings[R]; float f = Mathf.Clamp01(1f - 0.055f / Mathf.Max(0.001f, ra.y - rb.y));
                var hem = new List<(float y, float cx, float rx, float cz, float rz)> {
                    (Mathf.Lerp(ra.y, rb.y, f), Mathf.Lerp(ra.cx, rb.cx, f), Mathf.Lerp(ra.rx, rb.rx, f) + 0.007f, Mathf.Lerp(ra.cz, rb.cz, f), Mathf.Lerp(ra.rz, rb.rz, f) + 0.007f),
                    (rb.y - 0.004f, rb.cx, rb.rx + 0.007f, rb.cz, rb.rz + 0.007f) };
                Attach("Skirt_Hem", hips, Lathe(hem, 48, 0, 360, pal.UV(r.trimC), true, k => amp * (k == 0 ? (R - 1 + f) / R : 1f), 10));
            }
            if (r.apron)
            {
                var ar = new List<(float y, float cx, float rx, float cz, float rz)>();
                for (int k = 0; k <= 6; k++) { var rr = rings[k]; ar.Add((rr.y + 0.004f, rr.cx, rr.rx + 0.03f, rr.cz, rr.rz + 0.035f)); }
                Attach("Apron", hips, Lathe(ar, 12, 90 - 58, 90 + 58, pal.UV(r.apronC), false));
            }
        }
        if (r.leatherApron)
        {
            var top = new List<(float y, float cx, float rx, float cz, float rz)>();
            float y0 = Mathf.Lerp(chestY, neckY, 0.55f);
            for (int k = 0; k <= 5; k++) { float y = Mathf.Lerp(y0, waistY, k / 5f); var s = Section(y, 0.025f); top.Add((y, s.cx, s.rx + 0.018f, s.cz, s.rz + 0.018f)); }
            Attach("LeatherApron_Bib", chestB, Lathe(top, 10, 90 - 42, 90 + 42, pal.UV(r.leatherC), false));
            var low = new List<(float y, float cx, float rx, float cz, float rz)>();
            float y1 = kneeY - 0.06f;
            for (int k = 0; k <= 6; k++) { float y = Mathf.Lerp(waistY, y1, k / 6f); var s = Section(y); low.Add((y, s.cx, s.rx + 0.025f + 0.02f * k / 6f, s.cz, s.rz + 0.025f + 0.03f * k / 6f)); }
            Attach("LeatherApron_Low", hips, Lathe(low, 12, 90 - 50, 90 + 50, pal.UV(r.leatherC), false));
        }
        if (!r.plate)
        {
            // 허리띠(들쭉날쭉한 허리 경계를 가림) + 버클 + 소품
            // 뒤·옆은 몸에 붙이고, 앞만 앞치마 두께만큼 띄움 (뒤에서 고리처럼 떠 보이지 않게)
            var s = Section(waistY, 0.06f); float offB = 0.03f, offS = 0.034f, off = r.apron ? 0.078f : r.leatherApron ? 0.06f : r.skirtTo > 0 ? 0.04f : 0.03f;
            float bcz = s.cz + (off - offB) / 2f, brz = s.rz + (off + offB) / 2f;
            var br = new List<(float y, float cx, float rx, float cz, float rz)> { (waistY + 0.032f, s.cx, s.rx + offS, bcz, brz), (waistY - 0.03f, s.cx, s.rx + offS, bcz, brz) };
            Attach("Belt", hips, Lathe(br, 28, 0, 360, pal.UV(r.belt * 0.92f), true));
            var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>(); float fz = s.cz + s.rz + off;
            if (!r.ropeEnd) AddBox(v, u, t, new Vector3(s.cx, waistY, fz + 0.004f), new Vector3(0.058f, 0.074f, 0.016f), Quaternion.identity, pal.UV(r.buckleC));
            else
            {   // 밧줄 매듭 + 늘어진 끝
                AddBox(v, u, t, new Vector3(s.cx - 0.05f, waistY, fz + 0.006f), new Vector3(0.045f, 0.05f, 0.03f), Quaternion.identity, pal.UV(r.buckleC));
                AddBox(v, u, t, new Vector3(s.cx - 0.06f, waistY - 0.17f, fz + 0.012f), new Vector3(0.022f, 0.3f, 0.022f), Quaternion.Euler(0, 0, 4f), pal.UV(r.buckleC));
                AddBox(v, u, t, new Vector3(s.cx - 0.035f, waistY - 0.13f, fz + 0.012f), new Vector3(0.022f, 0.22f, 0.022f), Quaternion.Euler(0, 0, -5f), pal.UV(r.buckleC));
            }
            if (r.pouch)
            {
                var pq = Quaternion.Euler(0, -38f, 0); var pc0 = new Vector3(s.cx + (s.rx + offS) * 0.74f, waistY - 0.085f, bcz + brz * 0.66f + 0.012f);
                AddBox(v, u, t, pc0, new Vector3(0.095f, 0.11f, 0.05f), pq, pal.UV(C("6B4527")));
                AddBox(v, u, t, pc0 + new Vector3(0, 0.035f, 0) + pq * new Vector3(0, 0, 0.006f), new Vector3(0.1f, 0.05f, 0.05f), pq, pal.UV(C("4A2E1C")));
                AddBox(v, u, t, pc0 + new Vector3(0, 0.012f, 0) + pq * new Vector3(0, 0, 0.03f), new Vector3(0.018f, 0.018f, 0.012f), pq, pal.UV(C("C9A227")));
            }
            Attach("Belt_Details", hips, ToMesh(v, u, t));
        }
        if (r.lacing || r.buttons)
        {
            var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
            if (r.lacing)
                for (int i = 0; i < 3; i++)
                {
                    float y = Mathf.Lerp(waistY + 0.085f, chestY + 0.02f, i / 2f); var s = Section(y, 0.03f); var c0 = new Vector3(s.cx, y, s.cz + s.rz + 0.01f);
                    AddBox(v, u, t, c0, new Vector3(0.078f, 0.011f, 0.008f), Quaternion.Euler(0, 0, 38f), pal.UV(C("EFE6CC")));
                    AddBox(v, u, t, c0, new Vector3(0.078f, 0.011f, 0.008f), Quaternion.Euler(0, 0, -38f), pal.UV(C("EFE6CC")));
                }
            if (r.buttons)
                for (int i = 0; i < 4; i++)
                {
                    float y = Mathf.Lerp(waistY + 0.075f, neckY - 0.1f, i / 3f); var s = Section(y, 0.03f);
                    AddBox(v, u, t, new Vector3(s.cx, y, s.cz + s.rz + 0.008f), new Vector3(0.024f, 0.024f, 0.014f), Quaternion.Euler(0, 0, 45f), pal.UV(C("C9A227")));
                }
            Attach("Front_Details", chestB, ToMesh(v, u, t));
        }
        if (r.plate)
            foreach (var side in new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm })
                Attach("Plate_Elbow", Bone(side), Ellipsoid(B(side), new Vector3(0.062f, 0.066f, 0.066f), Quaternion.identity, pal.UV(r.plateC)));
        if (r.plate)
        {
            var pc = pal.UV(r.plateC);
            var cu = new List<(float y, float cx, float rx, float cz, float rz)>();
            for (int k = 0; k <= 6; k++) { float y = Mathf.Lerp(neckY - 0.035f, waistY, k / 6f); var s = Section(y, 0.025f); float bulge = 0.02f * Mathf.Sin(Mathf.PI * k / 6f); cu.Add((y, s.cx, s.rx + 0.03f, s.cz + bulge * 0.5f, s.rz + 0.035f + bulge)); }
            Attach("Plate_Cuirass", chestB, Lathe(cu, 24, 0, 360, pc, true));
            var fa = new List<(float y, float cx, float rx, float cz, float rz)>();
            for (int k = 0; k <= 3; k++) { float y = Mathf.Lerp(waistY, hipsY - 0.12f, k / 3f); var s = Section(y); fa.Add((y, s.cx, s.rx + 0.035f + 0.025f * k / 3f, s.cz, s.rz + 0.035f + 0.025f * k / 3f)); }
            Attach("Plate_Fauld", hips, Lathe(fa, 24, 0, 360, pal.UV(r.plateC * 0.9f), true));
            foreach (var side in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm })
            {
                var p = B(side); float sg = Mathf.Sign(p.x);
                Attach("Plate_Pauldron", Bone(side), Ellipsoid(p + new Vector3(sg * 0.035f, 0.02f, 0), new Vector3(0.125f, 0.09f, 0.115f), Quaternion.identity, pc));
            }
            foreach (var side in new[] { (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftUpperLeg), (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightUpperLeg) })
                Attach("Plate_Knee", Bone(side.Item2), Ellipsoid(B(side.Item1) + new Vector3(0, 0, 0.045f), new Vector3(0.07f, 0.08f, 0.065f), Quaternion.identity, pc));
        }
        if (r.shawl)
        {
            var sr = new List<(float y, float cx, float rx, float cz, float rz)>();
            // 목에서 좁고 어깨로 퍼지는 깃 (원통이면 앞에서 네모 판처럼 보임)
            float y0 = neckY + 0.03f, y1 = Mathf.Lerp(chestY, neckY, 0.45f);
            float pad = r.plate ? 0.045f : 0f; var lowS = Section(y1, 0.03f); var nk = Section(neckY + 0.03f, 0.02f);
            float nr = Mathf.Clamp(Mathf.Min(nk.rx, nk.rz), 0.05f, 0.09f) + 0.02f;
            for (int k = 0; k <= 5; k++)
            {
                float t = k / 5f, e = Mathf.Sin(t * Mathf.PI * 0.5f), y = Mathf.Lerp(y0, y1, t * t);
                sr.Add((y, 0f, Mathf.Lerp(nr, shoulderX + 0.075f + pad, e), Mathf.Lerp(nk.cz, lowS.cz, t), Mathf.Lerp(nr, lowS.rz + 0.05f + pad, e)));
            }
            Attach("Shawl", chestB, Lathe(sr, 28, 0, 360, pal.UV(r.shawlC), true), r.metal > 0);
        }
        if (r.cross)
        {
            float cy = Mathf.Lerp(waistY, chestY, 0.75f); var s = Section(cy, 0.06f); float fz = s.cz + s.rz + 0.022f;
            var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>(); var cu = pal.UV(r.crossC);
            AddBox(v, u, t, new Vector3(0, cy - 0.02f, fz), new Vector3(0.045f, 0.22f, 0.012f), Quaternion.identity, cu);
            AddBox(v, u, t, new Vector3(0, cy + 0.025f, fz), new Vector3(0.16f, 0.045f, 0.012f), Quaternion.identity, cu);
            Attach("Cross", chestB, ToMesh(v, u, t));
        }
        if (r.coif && r.fullCover)
        {
            // 위플: 올림머리 굴곡이 안 보이게 매끈한 흰 천 한 겹
            Attach("Wimple", head, Dome(hc + new Vector3(0, he.y * 0.02f, -he.z * 0.02f), he * 1.05f + Vector3.one * 0.006f, 50f, 150f, pal.UV(r.headC)));
        }
        if (r.hood && r.fullCover)
        {
            // 사슬 두건·투구: 머리카락 굴곡이 안 보이게 머리에 딱 맞는 매끈한 껍데기를 한 겹 더
            Attach("Helm", head, Dome(hc + new Vector3(0, he.y * 0.02f, -he.z * 0.02f), he * 1.05f + Vector3.one * 0.006f, 56f, 138f, pal.UV(r.headC)));
        }
        if (r.visor || r.sallet)
        {
            // 1201 3차: 실물 투구(클로즈 헬름 / 샐릿+턱받이) 참고. 앞이 세로 모서리(용골)로 접힌 쐐기형 판을 층층이 겹침
            var pc = pal.UV(r.plateC); var pcD = pal.UV(r.plateC * 0.84f); var dk = pal.UV(C("0E1013")); var brass = pal.UV(C("B08A2E"));
            float hx = he.x, hy = he.y, hz = he.z, z0 = hc.z - hz * 0.1f;
            float browY = eyeY + hy * 0.42f, chinY = Mathf.Max(hMin.y + hy * 0.05f, eyeY - hy * 0.95f);
            System.Func<float, float, float, float, Vector3> onProw = (sx, y, rx, zt) => new Vector3(hc.x + sx * rx, y, z0 + (zt - z0) * Mathf.Pow(1f - Mathf.Abs(sx), 0.75f));
            var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
            if (r.visor)
            {
                // 클로즈 헬름: 이마 챙 → 눈구멍(어두운 틈) → 뾰족한 바이저 → 한 단 넓은 턱받이
                Attach("Helm_Brow", head, Prow(new List<(float y, float rx, float zt)> { (browY + hy * 0.12f, hx * 1.03f, hc.z + hz * 1.02f), (eyeY + hy * 0.17f, hx * 1.07f, hc.z + hz * 1.34f) }, hc.x, z0, pc), true);
                Attach("Helm_Slit", head, Prow(new List<(float y, float rx, float zt)> { (eyeY + hy * 0.18f, hx * 1.03f, hc.z + hz * 1.27f), (eyeY + hy * 0.08f, hx * 1.03f, hc.z + hz * 1.27f) }, hc.x, z0, dk));
                Attach("Helm_Visor", head, Prow(new List<(float y, float rx, float zt)> { (eyeY + hy * 0.1f, hx * 1.06f, hc.z + hz * 1.33f), (eyeY - hy * 0.15f, hx * 1.06f, hc.z + hz * 1.5f), (eyeY - hy * 0.46f, hx * 1.06f, hc.z + hz * 1.56f) }, hc.x, z0, pc), true);
                Attach("Helm_Bevor", head, Prow(new List<(float y, float rx, float zt)> { (eyeY - hy * 0.4f, hx * 1.09f, hc.z + hz * 1.46f), (eyeY - hy * 0.72f, hx * 1.08f, hc.z + hz * 1.4f), (chinY, hx * 0.96f, hc.z + hz * 1.12f) }, hc.x, z0, pcD), true);
                for (int row = 0; row < 3; row++) for (int k = 0; k < 3 - (row == 2 ? 1 : 0); k++)   // 오른쪽 숨구멍 무리
                {
                    float sx = -(0.3f + 0.11f * k + 0.05f * row), y = eyeY - hy * (0.2f + 0.09f * row);
                    AddBox(v, u, t, onProw(sx, y, hx * 1.065f, hc.z + hz * 1.53f), new Vector3(0.014f, 0.014f, 0.014f), Quaternion.Euler(0, -48f, 0), dk);
                }
                Attach("Helm_Back", head, Lathe(new List<(float y, float cx, float rx, float cz, float rz)> { (eyeY + hy * 0.25f, hc.x, hx * 1.04f, hc.z, hz * 1.05f), (eyeY - hy * 0.5f, hc.x, hx * 1.05f, hc.z, hz * 1.04f), (chinY, hc.x, hx * 0.93f, hc.z, hz * 0.95f) }, 20, 170f, 370f, pc, true), true);
                Attach("Helm_Holes", head, ToMesh(v, u, t)); v = new List<Vector3>(); u = new List<Vector2>(); t = new List<int>();
            }
            else
            {
                // 샐릿 + 턱받이: 눈 위로 내민 챙, 옆·뒤를 감싸는 띠, 뒤로 길게 빠지는 목덜미 꼬리, 코 아래를 가리는 턱받이 (눈·코는 보임)
                Attach("Helm_Brow", head, Prow(new List<(float y, float rx, float zt)> { (browY + hy * 0.14f, hx * 1.04f, hc.z + hz * 1.03f), (eyeY + hy * 0.3f, hx * 1.1f, hc.z + hz * 1.34f) }, hc.x, z0, pc), true);
                Attach("Helm_Side", head, Lathe(new List<(float y, float cx, float rx, float cz, float rz)> { (browY + hy * 0.1f, hc.x, hx * 0.97f, hc.z, hz * 0.98f), (eyeY + hy * 0.2f, hc.x, hx * 1.07f, hc.z, hz * 1.08f), (eyeY - hy * 0.08f, hc.x, hx * 1.09f, hc.z, hz * 1.1f) }, 22, 150f, 390f, pc, true), true);
                Attach("Helm_Back", head, Lathe(new List<(float y, float cx, float rx, float cz, float rz)> { (eyeY - hy * 0.05f, hc.x, hx * 1.02f, hc.z, hz * 1.02f), (chinY, hc.x, hx * 0.92f, hc.z, hz * 0.94f) }, 20, 170f, 370f, pal.UV(r.plateC * 0.7f), true), true);
                Attach("Helm_Tail", head, Lathe(new List<(float y, float cx, float rx, float cz, float rz)> { (eyeY - hy * 0.06f, hc.x, hx * 1.09f, hc.z, hz * 1.1f), (eyeY - hy * 0.3f, hc.x, hx * 1.12f, hc.z, hz * 1.32f), (eyeY - hy * 0.5f, hc.x, hx * 1.14f, hc.z, hz * 1.62f) }, 20, 180f, 360f, pcD, true), true);
                Attach("Helm_Bevor", head, Prow(new List<(float y, float rx, float zt)> { (eyeY - hy * 0.36f, hx * 1.07f, hc.z + hz * 1.36f), (eyeY - hy * 0.7f, hx * 1.07f, hc.z + hz * 1.36f), (chinY, hx * 0.95f, hc.z + hz * 1.1f) }, hc.x, z0, pcD), true);
            }
            // 목가리개: 아래로 퍼지는 판 2단 + 황동 리벳
            float gcz = hc.z + hz * 0.05f;
            Attach("Helm_Gorget", head, Lathe(new List<(float y, float cx, float rx, float cz, float rz)> { (chinY + 0.035f, hc.x, hx * 0.9f, gcz, hz * 0.98f), (chinY - 0.045f, hc.x, hx * 1.1f, gcz, hz * 1.2f) }, 24, 0, 360, pc, true), true);
            Attach("Helm_Gorget", head, Lathe(new List<(float y, float cx, float rx, float cz, float rz)> { (chinY - 0.03f, hc.x, hx * 1.07f, gcz, hz * 1.16f), (chinY - 0.11f, hc.x, hx * 1.3f, gcz, hz * 1.4f) }, 24, 0, 360, pcD, true), true);
            for (int k = 0; k < 12; k++)
            {
                float a = (k + 0.5f) / 12f * Mathf.PI * 2f;
                AddBox(v, u, t, new Vector3(hc.x + Mathf.Cos(a) * hx * 1.27f, chinY - 0.098f, gcz + Mathf.Sin(a) * hz * 1.37f), new Vector3(0.016f, 0.016f, 0.016f), Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), brass);
            }
            for (int sg = -1; sg <= 1; sg += 2) // 바이저 축 리벳
                AddBox(v, u, t, new Vector3(hc.x + sg * hx * 1.09f, eyeY + hy * 0.12f, hc.z), new Vector3(0.02f, 0.03f, 0.03f), Quaternion.Euler(45f, 0, 0), brass);
            Attach("Helm_Rivets", head, ToMesh(v, u, t));
            // 정수리 볏: 앞이마에서 뒤통수까지 이어지는 얇은 날
            Attach("Helm_Comb", head, Ellipsoid(new Vector3(hc.x, hc.y + hy * 0.12f, hc.z - hz * 0.22f), new Vector3(0.015f, hy * 1.08f, hz * 0.98f), Quaternion.identity, pc), true);
        }
        if (r.liripipe)
        {
            // 두건 뒤 꼬리: 뒤통수 위에서 뒤·아래로 늘어짐
            float ty = hc.y + he.y * 0.35f, tz = hMin.z + 0.04f;
            var tail = new List<(float y, float cx, float rx, float cz, float rz)> { (ty, hc.x, 0.075f, tz + 0.03f, 0.06f), (ty - 0.12f, hc.x, 0.05f, tz - 0.035f, 0.045f), (ty - 0.27f, hc.x, 0.03f, tz - 0.06f, 0.028f), (ty - 0.4f, hc.x, 0.008f, tz - 0.065f, 0.008f) };
            Attach("Liripipe", head, Lathe(tail, 12, 0, 360, pal.UV(r.headC * 0.92f), false));
        }
        if (r.strawHat)
        {
            float topY = hMax.y, baseY = hMax.y - he.y * 0.42f, rr = hr * 1.06f; var hu = pal.UV(r.hatC);
            Attach("StrawHat_Crown", head, Lathe(Rings((baseY, rr), (topY + 0.03f, rr * 0.86f), (topY + 0.06f, rr * 0.55f), (topY + 0.065f, 0.001f)), 20, 0, 360, hu, false));
            Attach("StrawHat_Brim", head, Lathe(Rings((baseY + 0.002f, rr * 0.98f), (baseY - 0.03f, rr * 2.05f)), 24, 0, 360, hu, true));
            Attach("StrawHat_Band", head, Lathe(Rings((baseY + 0.045f, rr), (baseY + 0.005f, rr * 1.01f)), 20, 0, 360, pal.UV(C("7A3E22")), true));
        }
        if (r.kettle)
        {
            float topY = hMax.y + he.y * 0.08f, baseY = hMax.y - he.y * 0.35f, rr = hr * 1.1f; var hu = pal.UV(r.hatC);
            Attach("Kettle_Crown", head, Lathe(Rings((baseY, rr), (Mathf.Lerp(baseY, topY, 0.6f), rr * 0.9f), (topY, rr * 0.62f), (topY + 0.035f, rr * 0.3f), (topY + 0.04f, 0.001f)), 20, 0, 360, hu, false));
            Attach("Kettle_Brim", head, Lathe(Rings((baseY + 0.002f, rr * 0.98f), (baseY - 0.07f, rr * 1.6f)), 24, 0, 360, pal.UV(r.hatC * 0.88f), true));
        }
        if (r.beret)
        {
            var c0 = new Vector3(hc.x + he.x * 0.12f, hMax.y - he.y * 0.08f, hc.z - he.z * 0.05f);
            Attach("Beret", head, Ellipsoid(c0, new Vector3(he.x * 1.18f, he.y * 0.32f, he.z * 1.15f), Quaternion.Euler(0, 0, -10f), pal.UV(r.hatC)));
        }
        if (r.hennin)
        {
            // 정수리 뒤쪽에서 뒤로 기운 원뿔 (머리카락은 흰 천으로 덮음) + 금 띠 + 끝에서 늘어지는 베일
            var pb = new Vector3(hc.x, hMax.y - he.y * 0.6f, hc.z - he.z * 0.14f); var q = Quaternion.Euler(-30f, 0, 0);
            float r0 = hr * 0.84f, len = 0.56f; // 정수리 전체를 덮는 넓은 밑동
            float ConeR(float dy) => Mathf.Lerp(r0, 0.012f, (dy + 0.05f) / (len + 0.05f));
            var cone = new List<(float y, float cx, float rx, float cz, float rz)>();
            for (int k = 0; k <= 5; k++) { float t = k / 5f; float rad = Mathf.Lerp(r0, 0.012f, t); cone.Add((pb.y - 0.05f + (len + 0.05f) * t, pb.x, rad, pb.z, rad)); }
            Attach("Hennin", head, Rot(Lathe(cone, 18, 0, 360, pal.UV(r.hatC), false), pb, q));
            var band = new List<(float y, float cx, float rx, float cz, float rz)> { (pb.y + 0.16f, pb.x, ConeR(0.16f) + 0.005f, pb.z, ConeR(0.16f) + 0.005f), (pb.y + 0.115f, pb.x, ConeR(0.115f) + 0.005f, pb.z, ConeR(0.115f) + 0.005f) }; // 원뿔 표면에 딱 붙는 띠
            Attach("Hennin_Band", head, Rot(Lathe(band, 18, 0, 360, pal.UV(C("C9A227")), true), pb, q));
        }
        if (r.plume)
            Attach("Plume", head, Ellipsoid(new Vector3(hc.x, hMax.y + he.y * 0.3f, hc.z - he.z * 0.45f), new Vector3(0.035f, 0.13f, 0.15f), Quaternion.Euler(-25f, 0, 0), pal.UV(C("B01E1E"))));
        if (r.sword)
        {
            var s = Section(waistY); float pad = r.plate ? 0.11f : r.skirtTo > 0 ? 0.08f : 0.05f;
            var top = new Vector3(-(s.rx + pad), waistY - 0.02f, 0.02f); var q = Quaternion.Euler(22f, 0, 6f); var up = q * Vector3.up;
            var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
            AddBox(v, u, t, top - up * 0.31f, new Vector3(0.028f, 0.62f, 0.055f), q, pal.UV(C("3A2618")));   // 칼집
            AddBox(v, u, t, top - up * 0.61f, new Vector3(0.032f, 0.05f, 0.06f), q, pal.UV(C("B08A2E")));    // 칼집 끝
            AddBox(v, u, t, top + up * 0.012f, new Vector3(0.03f, 0.024f, 0.17f), q, pal.UV(C("B08A2E")));   // 가드
            AddBox(v, u, t, top + up * 0.085f, new Vector3(0.024f, 0.12f, 0.03f), q, pal.UV(C("4A2E1C")));   // 손잡이
            AddBox(v, u, t, top + up * 0.16f, new Vector3(0.04f, 0.04f, 0.04f), q, pal.UV(C("B08A2E")));     // 폼멜
            Attach("Sword", hips, ToMesh(v, u, t));
        }
        if (r.quiver)
        {
            float cy = chestY + 0.03f; var s = Section(cy, 0.04f); var q = Quaternion.Euler(0, 0, -24f); var up = q * Vector3.up;
            var c0 = new Vector3(0.03f, cy, s.cz - s.rz - 0.075f);
            var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
            AddBox(v, u, t, c0, new Vector3(0.095f, 0.46f, 0.085f), q, pal.UV(C("6B4527")));
            AddBox(v, u, t, c0 + up * 0.19f, new Vector3(0.1f, 0.03f, 0.09f), q, pal.UV(C("3A2618")));
            for (int k = 0; k < 3; k++) AddBox(v, u, t, c0 + up * 0.28f + q * new Vector3((k - 1) * 0.025f, 0, (k % 2) * 0.02f - 0.01f), new Vector3(0.022f, 0.12f, 0.022f), q, pal.UV(k == 1 ? C("D8D2C0") : C("B33A2A")));
            Attach("Quiver", chestB, ToMesh(v, u, t));
        }

        // ---------------- 저장 ----------------
        pal.tex.Apply();
        var texPath = Out + "Textures/T_HM_" + r.id + ".png";
        File.WriteAllBytes(texPath, pal.tex.EncodeToPNG());
        AssetDatabase.ImportAsset(texPath);
        var timp = (TextureImporter)AssetImporter.GetAtPath(texPath);
        timp.filterMode = FilterMode.Point; timp.mipmapEnabled = false; timp.textureCompression = TextureImporterCompression.Uncompressed; timp.SaveAndReimport();
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

        var mat = new Material(srcMat) { name = "MAT_HM_" + r.id };
        mat.SetTexture("_BaseMap", tex); mat.mainTexture = tex;
        var matPath = Out + "Materials/MAT_HM_" + r.id + ".mat";
        AssetDatabase.DeleteAsset(matPath); AssetDatabase.CreateAsset(mat, matPath);
        // 금속 재질 (사슬·판금·투구): 같은 팔레트, 금속성·광택만 다름
        Material matMetal = null; bool anyMetal = bodyMetal; foreach (var x in rends) anyMetal |= x.metal;
        var metalPath = Out + "Materials/MAT_HM_" + r.id + "_Metal.mat"; AssetDatabase.DeleteAsset(metalPath);
        if (anyMetal)
        {
            matMetal = new Material(mat) { name = "MAT_HM_" + r.id + "_Metal" };
            matMetal.SetFloat("_Metallic", r.metal == 1 ? 0.35f : 0.65f); matMetal.SetFloat("_Smoothness", r.metal == 1 ? 0.3f : 0.5f);
            AssetDatabase.CreateAsset(matMetal, metalPath);
        }

        var meshPath = Out + "Meshes/HM_" + r.id + ".asset";
        AssetDatabase.DeleteAsset(meshPath); AssetDatabase.CreateAsset(mesh, meshPath);
        foreach (var m in meshes) AssetDatabase.AddObjectToAsset(m, meshPath);
        body.sharedMesh = mesh; body.sharedMaterials = bodyMetal ? new[] { mat, matMetal } : new[] { mat };
        int extra = 0; foreach (var m in meshes) extra += m.triangles.Length / 3;
        foreach (var x in rends) x.mr.sharedMaterial = x.metal ? matMetal : mat;

        PrefabUtility.SaveAsPrefabAsset(inst, Out + "Prefabs/P_HM_" + r.id + ".prefab");
        Object.DestroyImmediate(inst);
        Debug.Log($"[HodaartMedieval] {r.group} / {r.name} — 피부색 {skin.Count}개 · 몸 {tris.Length / 3} + 옷 {extra} 삼각형");
    }

    /// 피부 같은 색: 붉은 기 > 초록 > 파랑, 너무 어둡거나 회색이 아님
    static bool SkinLike(Color c) => c.r > c.g && c.g > c.b && c.r - c.b > 0.12f && c.r > 0.25f;
    static float Dist(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);
    static float Quant(float v) => Mathf.Round(Mathf.Clamp01(v) * 64f) / 64f;

    // 단면 고리를 이어 만든 띠 (각도: 0 = +x, 90 = +z 앞쪽). pleat(고리 번호) = 주름 깊이(반지름 비율)
    static Mesh Lathe(List<(float y, float cx, float rx, float cz, float rz)> rings, int seg, float a0, float a1, Vector2 uv, bool closed, System.Func<int, float> pleat = null, int pleatN = 10)
    {
        var v = new List<Vector3>(); var t = new List<int>(); var u = new List<Vector2>();
        int cols = closed ? seg : seg + 1;
        for (int k = 0; k < rings.Count; k++)
        {
            var r = rings[k]; float amp = pleat != null ? pleat(k) : 0f;
            for (int i = 0; i < cols; i++)
            {
                float a = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, i / (float)seg);
                float m = 1f + amp * Mathf.Cos(pleatN * a);
                v.Add(new Vector3(r.cx + Mathf.Cos(a) * r.rx * m, r.y, r.cz + Mathf.Sin(a) * r.rz * m)); u.Add(uv);
            }
        }
        for (int k = 0; k < rings.Count - 1; k++)
            for (int i = 0; i < seg; i++)
            {
                int i1 = closed ? (i + 1) % seg : i + 1;
                int a = k * cols + i, b = k * cols + i1, c = (k + 1) * cols + i, d = (k + 1) * cols + i1;
                t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c);
            }
        return TwoSided(v, u, t);
    }

    /// 머리에 씌우는 둥근 천. 위에서부터 덮는 각도가 방향마다 다름: 앞(+z) front 도, 뒤 back 도
    static Mesh Dome(Vector3 c, Vector3 r, float front, float back, Vector2 uv)
    {
        var v = new List<Vector3>(); var t = new List<int>(); var u = new List<Vector2>();
        int lat = 12, lon = 28;
        for (int i = 0; i <= lat; i++)
            for (int j = 0; j <= lon; j++)
            {
                float ph = 2 * Mathf.PI * j / lon;
                float k = (1f - Mathf.Sin(ph)) * 0.5f;            // 앞 0 → 뒤 1
                float maxP = Mathf.Lerp(front, back, Mathf.SmoothStep(0f, 1f, k));
                float th = Mathf.Deg2Rad * maxP * i / lat;
                var p = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                v.Add(c + Vector3.Scale(p, r)); u.Add(uv);
            }
        int w = lon + 1;
        for (int i = 0; i < lat; i++)
            for (int j = 0; j < lon; j++)
            {
                int a = i * w + j, b = a + 1, cc = a + w, d = cc + 1;
                t.Add(a); t.Add(b); t.Add(cc); t.Add(b); t.Add(d); t.Add(cc);
            }
        return TwoSided(v, u, t);
    }

    /// 얇은 천: 앞·뒤 면을 따로 만들어 둘 다 보이게
    static Mesh TwoSided(List<Vector3> v, List<Vector2> u, List<int> t)
    {
        int n = v.Count, tc = t.Count;
        for (int i = 0; i < n; i++) { v.Add(v[i]); u.Add(u[i]); }
        for (int i = 0; i < tc; i += 3) { t.Add(t[i] + n); t.Add(t[i + 2] + n); t.Add(t[i + 1] + n); }
        return ToMesh(v, u, t);
    }

    /// 메쉬를 pivot 기준으로 돌림 (기운 원뿔 등)
    /// 앞이 세로 모서리로 접힌 쐐기형 판 (투구 바이저·턱받이). 옆(귀 위치 z0)에서 시작해 앞 끝 zt 로 모임
    static Mesh Prow(List<(float y, float rx, float zt)> rings, float cx, float z0, Vector2 uv, int n = 16)
    {
        var v = new List<Vector3>(); var t = new List<int>(); var u = new List<Vector2>();
        foreach (var g in rings)
            for (int i = 0; i <= n; i++)
            {
                float sx = Mathf.Lerp(-1f, 1f, i / (float)n);
                v.Add(new Vector3(cx + sx * g.rx, g.y, z0 + (g.zt - z0) * Mathf.Pow(1f - Mathf.Abs(sx), 0.75f))); u.Add(uv);
            }
        int w = n + 1;
        for (int k = 0; k < rings.Count - 1; k++)
            for (int i = 0; i < n; i++)
            {
                int a = k * w + i, b = a + 1, c = a + w, d = c + 1;
                t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c);
            }
        return TwoSided(v, u, t);
    }

    static Mesh Rot(Mesh m, Vector3 pivot, Quaternion q)
    {
        var v = m.vertices; for (int i = 0; i < v.Length; i++) v[i] = pivot + q * (v[i] - pivot);
        m.vertices = v; return m;
    }

    static Mesh ToMesh(List<Vector3> v, List<Vector2> u, List<int> t)
    {
        var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0);
        return m;
    }

    static Mesh Ellipsoid(Vector3 c, Vector3 r, Quaternion rot, Vector2 uv)
    {
        var v = new List<Vector3>(); var t = new List<int>(); var u = new List<Vector2>();
        int lat = 8, lon = 20;
        for (int i = 0; i <= lat; i++)
            for (int j = 0; j <= lon; j++)
            {
                float th = Mathf.PI * i / lat, ph = 2 * Mathf.PI * j / lon;
                var p = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                v.Add(c + rot * Vector3.Scale(p, r)); u.Add(uv);
            }
        int w = lon + 1;
        for (int i = 0; i < lat; i++)
            for (int j = 0; j < lon; j++)
            {
                int a = i * w + j, b = a + 1, cc = a + w, d = cc + 1;
                t.Add(a); t.Add(b); t.Add(cc); t.Add(b); t.Add(d); t.Add(cc);
            }
        return ToMesh(v, u, t);
    }

    /// 상자 (면마다 정점을 따로 → 각진 면)
    static void AddBox(List<Vector3> v, List<Vector2> u, List<int> t, Vector3 c, Vector3 size, Quaternion q, Vector2 uv)
    {
        Vector3[] ns = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (var n in ns)
        {
            var a = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
            var b = Vector3.Cross(n, a);
            int i0 = v.Count;
            foreach (var s in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            { v.Add(c + q * Vector3.Scale(n + a * s.Item1 + b * s.Item2, size * 0.5f)); u.Add(uv); }
            t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2); t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 3);
        }
    }
}
