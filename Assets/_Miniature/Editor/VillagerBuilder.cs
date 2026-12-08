using System.Collections.Generic;
using System.IO;
using System.Linq;
using Miniature;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// 주민 캐릭터 빌더 — Toony Tiny 몸·머리 위에 자체 텍스처·헤어·옷 소품을 입힌다.
/// - 손: 손 뼈를 따르는 정점은 항상 피부색 (소매가 손을 덮지 않음)
/// - 머리: 여자 머리의 헤어밴드(밝은 색 삼각형)를 머리카락 색으로 바꾼 자체 머리 + 자체 헤어 메쉬(쪽머리·땋은 머리 등)
/// - 치마·튜닉 자락: 몸 단면을 재서 허리에 딱 맞게 시작 → 배·가슴에서 튀어나오지 않음
/// - 망토/숄은 몸 텍스처에 그려서 애니메이션과 함께 움직임
/// 메뉴: Tools/Miniature/Build Villagers (주민 캐릭터). 다시 실행해도 같은 결과(같은 파일을 덮어씀).
/// </summary>
public static class VillagerBuilder
{
    const string Root = "Assets/_Miniature/Characters/Villagers";
    const string BaseAtlas = "Assets/_Miniature/Characters/Toony_Medieval/Textures/T_Medieval2_W_Bodice.png";
    const string FemalePrefab = "Assets/ToonyTinyPeople/TT_demo/prefabs/TT_demo_female.prefab";
    const string MalePrefab = "Assets/ToonyTinyPeople/TT_demo/prefabs/TT_demo_male_B.prefab";
    const string FemaleCtrl = "Assets/_Miniature/Characters/_Controllers/AC_Toony_Female.controller";
    const string MaleCtrl = "Assets/_Miniature/Characters/_Controllers/AC_Toony_Male.controller";
    const string LineupName = "--주민 캐릭터 (빌더 · 1128)--";
    const int TS = 2048;

    // ---------------------------------------------------------------- 색
    static Color C(float r, float g, float b) => new Color(r, g, b);
    static readonly Color Clear = new Color(0, 0, 0, 0);
    static readonly Color SkinLight = C(0.98f, 0.80f, 0.66f), SkinMedium = C(0.93f, 0.66f, 0.47f), SkinTan = C(0.78f, 0.52f, 0.34f), SkinDark = C(0.55f, 0.36f, 0.24f);
    static readonly Color HBrown = C(0.33f, 0.21f, 0.14f), HDark = C(0.20f, 0.13f, 0.09f), HBlack = C(0.10f, 0.09f, 0.09f), HBlonde = C(0.86f, 0.69f, 0.40f), HRed = C(0.62f, 0.26f, 0.12f), HGray = C(0.62f, 0.62f, 0.62f), HWhite = C(0.88f, 0.88f, 0.86f);
    static readonly Color Linen = C(0.93f, 0.89f, 0.80f), Leather = C(0.36f, 0.24f, 0.15f), DarkLeather = C(0.20f, 0.14f, 0.10f), Gold = C(0.93f, 0.74f, 0.30f), Silver = C(0.80f, 0.82f, 0.85f), Rope = C(0.72f, 0.62f, 0.42f), Wood = C(0.45f, 0.31f, 0.19f), Straw = C(0.90f, 0.78f, 0.46f), Lace = C(0.97f, 0.96f, 0.93f);
    static readonly Color Steel = C(0.74f, 0.76f, 0.80f), DarkSteel = C(0.36f, 0.38f, 0.42f), Crimson = C(0.66f, 0.10f, 0.13f);

    enum Body { Female, Male }
    enum Age { Child, Adult, Elder }
    enum Top { Plain, LacedBodice, Tunic, Doublet, Vest, Robe, Plate }
    enum Neck { Round, Square, VNeck, Ruff }
    enum Sleeve { Long, Rolled, Short }
    enum HairStyle { Original, Bun, DoubleBun, Braids, Pigtails, BaldTop }
    enum Hat { None, Coif, Kerchief, Straw, VelvetCap, Helmet }

    class Recipe
    {
        public string id, label; public Body body; public bool femaleHead; public Age age = Age.Adult; public bool noble;
        public Color skin = SkinMedium, hair = HBrown; public HairStyle hairStyle = HairStyle.Original;
        public Hat hat = Hat.None; public Color hatColor = Linen, feather = Clear;
        public Top top = Top.Plain; public Color topColor = Linen, shirt = Linen, sleeveColor = Linen, trim = Clear, cuff = Clear;
        public Neck neck = Neck.Round; public Sleeve sleeve = Sleeve.Long;
        public Color shawl = Clear, belt = Clear, buckle = Silver, necklace = Clear;
        public Color legs = C(0.35f, 0.27f, 0.19f), shoes = Leather; public float bootTop = 0.10f;
        public Color skirt = Clear, skirtHem = Clear; public float skirtBottom = 0.02f, skirtFlare = 0.06f;
        public Color apron = Clear;
        public Color tunicHem = Clear, tunicHemTrim = Clear; public float tunicBottom = 0.30f, tunicFlare = 0.025f; public bool tunicFromWaist;
        public Color cape = Clear;
        public Color beard = Clear;
        public bool cane; public Color caneTop = Clear;
        public string[] lines = { "안녕하세요!" };
        public Color armor = Clear, gloves = Clear;
        public bool halberd, sword;
    }

    static readonly Dictionary<string, string[]> Lines = new Dictionary<string, string[]>
    {
        { "W_Commoner", new[] { "어서 오세요! 빵 냄새 좋죠?", "우물가 물이 오늘따라 시원해요." } },
        { "M_Farmer", new[] { "올해 밀은 풍년이라오!", "밭일 끝나고 한숨 돌리는 중이오." } },
        { "M_Craftsman", new[] { "망치 소리 들리시죠? 일이 한창이에요.", "고칠 물건 있으면 언제든 오세요." } },
        { "C_Girl", new[] { "안녕! 같이 놀래?", "꽃 따러 갈 건데 같이 가요!" } },
        { "C_Boy", new[] { "나 달리기 엄청 빨라요!", "저기 고양이 봤어요?" } },
        { "E_Grandma", new[] { "아이고, 젊은이 반갑구먼.", "허리가 예전 같지 않네…" } },
        { "E_Grandpa", new[] { "허허, 이 다리는 내가 젊을 때 놓았지.", "천천히 다니게, 젊은이." } },
        { "N_Lady", new[] { "어머, 수리점 주인이시군요.", "오늘 저녁 무도회에 간답니다." } },
        { "N_Lord", new[] { "영지의 평안을 위하여!", "자네 솜씨가 좋다고 들었네." } },
        { "N_Girl", new[] { "제 드레스 예쁘죠?", "아빠가 새 인형을 사 주셨어요!" } },
        { "N_Elder", new[] { "이 마을을 잘 부탁하오.", "시계탑 종소리가 그립구려." } },
        { "S_Knight", new[] { "성을 지키는 게 내 임무요.", "수상한 자는 이 앞을 못 지나가오!" } },
    };

    static List<Recipe> Recipes() => new List<Recipe>
    {
        new Recipe { id = "W_Commoner", label = "평민 아낙", body = Body.Female, femaleHead = true, skin = SkinMedium, hair = HBrown, hairStyle = HairStyle.Braids,
            hat = Hat.Coif, hatColor = Linen, top = Top.LacedBodice, topColor = C(0.38f, 0.23f, 0.14f), shirt = Linen, sleeveColor = Linen, sleeve = Sleeve.Rolled,
            legs = C(0.80f, 0.76f, 0.68f), skirt = C(0.22f, 0.42f, 0.42f), skirtHem = C(0.15f, 0.30f, 0.30f), apron = C(0.90f, 0.85f, 0.72f) },
        new Recipe { id = "M_Farmer", label = "평민 농부", body = Body.Male, skin = SkinTan, hair = HDark, hat = Hat.Straw, hatColor = Straw,
            top = Top.Tunic, topColor = C(0.78f, 0.68f, 0.47f), sleeveColor = C(0.78f, 0.68f, 0.47f), shirt = Linen, sleeve = Sleeve.Rolled, belt = Rope, buckle = Rope,
            tunicHem = C(0.74f, 0.64f, 0.44f), tunicBottom = 0.30f, legs = C(0.36f, 0.27f, 0.19f), shoes = DarkLeather, bootTop = 0.17f },
        new Recipe { id = "M_Craftsman", label = "평민 장인", body = Body.Male, skin = SkinDark, hair = HBlack,
            top = Top.Vest, topColor = C(0.22f, 0.34f, 0.25f), shirt = Linen, sleeveColor = Linen, sleeve = Sleeve.Rolled, belt = Leather, buckle = Silver,
            legs = C(0.26f, 0.25f, 0.24f), shoes = DarkLeather, bootTop = 0.18f },
        new Recipe { id = "C_Girl", label = "평민 소녀", body = Body.Male, femaleHead = true, age = Age.Child, skin = SkinLight, hair = HBlonde, hairStyle = HairStyle.Pigtails,
            top = Top.Plain, topColor = C(0.82f, 0.47f, 0.50f), sleeveColor = Linen, sleeve = Sleeve.Short, neck = Neck.Round,
            legs = C(0.95f, 0.93f, 0.88f), shoes = C(0.50f, 0.24f, 0.18f), skirt = C(0.82f, 0.47f, 0.50f), skirtHem = C(0.95f, 0.93f, 0.88f), skirtBottom = 0.17f, skirtFlare = 0.07f },
        new Recipe { id = "C_Boy", label = "평민 소년", body = Body.Male, age = Age.Child, skin = SkinMedium, hair = HBrown,
            top = Top.Tunic, topColor = C(0.33f, 0.47f, 0.64f), sleeveColor = C(0.33f, 0.47f, 0.64f), belt = Rope, buckle = Rope,
            tunicHem = C(0.33f, 0.47f, 0.64f), tunicBottom = 0.32f, legs = C(0.42f, 0.32f, 0.22f), shoes = Leather },
        new Recipe { id = "E_Grandma", label = "할머니", body = Body.Female, femaleHead = true, age = Age.Elder, skin = SkinLight, hair = HGray, hairStyle = HairStyle.Bun,
            top = Top.Plain, topColor = C(0.30f, 0.24f, 0.20f), sleeveColor = C(0.30f, 0.24f, 0.20f), shawl = C(0.46f, 0.38f, 0.52f),
            legs = C(0.25f, 0.23f, 0.22f), shoes = DarkLeather, skirt = C(0.28f, 0.27f, 0.31f), skirtHem = C(0.20f, 0.19f, 0.22f), apron = C(0.76f, 0.73f, 0.66f), cane = true },
        new Recipe { id = "E_Grandpa", label = "할아버지", body = Body.Male, age = Age.Elder, skin = SkinMedium, hair = HWhite, hairStyle = HairStyle.BaldTop, beard = HWhite,
            top = Top.Robe, topColor = C(0.46f, 0.34f, 0.23f), sleeveColor = C(0.46f, 0.34f, 0.23f), belt = Rope, buckle = Rope,
            tunicHem = C(0.46f, 0.34f, 0.23f), tunicBottom = 0.09f, tunicFlare = 0.05f, legs = C(0.30f, 0.22f, 0.15f), shoes = DarkLeather, cane = true },
        new Recipe { id = "N_Lady", label = "귀족 부인", body = Body.Female, femaleHead = true, noble = true, skin = SkinLight, hair = HBlonde, hairStyle = HairStyle.DoubleBun,
            top = Top.Plain, topColor = C(0.55f, 0.10f, 0.15f), sleeveColor = C(0.55f, 0.10f, 0.15f), shirt = Lace, neck = Neck.Square, trim = Gold, cuff = Gold, necklace = Gold,
            legs = C(0.55f, 0.10f, 0.15f), shoes = C(0.45f, 0.08f, 0.12f), skirt = C(0.55f, 0.10f, 0.15f), skirtHem = Gold, skirtFlare = 0.11f },
        new Recipe { id = "N_Lord", label = "귀족 남성", body = Body.Male, noble = true, skin = SkinMedium, hair = HBrown, hat = Hat.VelvetCap, hatColor = C(0.12f, 0.14f, 0.32f), feather = Lace,
            top = Top.Doublet, topColor = C(0.16f, 0.24f, 0.52f), sleeveColor = C(0.16f, 0.24f, 0.52f), shirt = Lace, neck = Neck.Ruff, trim = Gold, cuff = Lace,
            belt = C(0.10f, 0.09f, 0.09f), buckle = Gold, tunicHem = C(0.16f, 0.24f, 0.52f), tunicHemTrim = Gold, tunicBottom = 0.36f, tunicFlare = 0.03f, tunicFromWaist = true,
            shawl = C(0.62f, 0.15f, 0.22f), legs = C(0.10f, 0.10f, 0.12f), shoes = C(0.08f, 0.07f, 0.07f), bootTop = 0.21f },
        new Recipe { id = "N_Girl", label = "귀족 아가씨", body = Body.Male, femaleHead = true, age = Age.Child, noble = true, skin = SkinLight, hair = HRed, hairStyle = HairStyle.Braids,
            top = Top.Plain, topColor = C(0.55f, 0.70f, 0.88f), sleeveColor = C(0.55f, 0.70f, 0.88f), shirt = Lace, neck = Neck.Square, trim = Lace, cuff = Lace, necklace = Gold,
            legs = C(0.95f, 0.95f, 0.95f), shoes = Lace, skirt = C(0.55f, 0.70f, 0.88f), skirtHem = Lace, skirtBottom = 0.09f, skirtFlare = 0.09f },
        new Recipe { id = "N_Elder", label = "영주 어르신", body = Body.Male, age = Age.Elder, noble = true, skin = SkinLight, hair = HGray, beard = HGray,
            hat = Hat.VelvetCap, hatColor = C(0.30f, 0.12f, 0.36f), feather = Gold,
            top = Top.Robe, topColor = C(0.33f, 0.14f, 0.40f), sleeveColor = C(0.33f, 0.14f, 0.40f), trim = C(0.94f, 0.92f, 0.88f), cuff = C(0.94f, 0.92f, 0.88f), necklace = Gold, belt = Gold, buckle = Gold,
            tunicHem = C(0.33f, 0.14f, 0.40f), tunicHemTrim = C(0.94f, 0.92f, 0.88f), tunicBottom = 0.06f, tunicFlare = 0.06f, legs = C(0.20f, 0.10f, 0.24f), shoes = C(0.15f, 0.08f, 0.17f),
            cane = true, caneTop = Gold },
        new Recipe { id = "S_Knight", label = "판금 갑옷 병사", body = Body.Male, skin = SkinMedium, hair = HBrown, hat = Hat.Helmet, hatColor = Steel, feather = Crimson,
            top = Top.Plate, armor = Steel, gloves = DarkSteel, topColor = Steel, sleeveColor = Steel, shirt = Steel,
            legs = Steel, shoes = DarkSteel, bootTop = 0.15f, halberd = true, sword = true },
    };

    // ---------------------------------------------------------------- 메뉴
    [MenuItem("Tools/Miniature/Build Villagers (주민 캐릭터)")]
    public static void BuildAllMenu() { BuildAll(); PlaceLineup(); }

    public static List<string> BuildAll()
    {
        Ensure(Root + "/Prefabs"); Ensure(Root + "/Textures"); Ensure(Root + "/Materials/Props"); Ensure(Root + "/Meshes");
        propMats.Clear(); detailTex.Clear(); repacked.Clear(); femaleHeadCache = null;
        var made = new List<string>();
        foreach (var r in Recipes()) made.Add(Build(r));
        AssetDatabase.SaveAssets();
        Debug.Log($"[Villagers] {made.Count}종 만듦 → {Root}/Prefabs");
        return made;
    }

    // ---------------------------------------------------------------- 몸 측정
    enum Region { Torso, Hips, Leg, Foot, UpperArm, Forearm, Hand, Neck }

    class Frame
    {
        public Vector3[] pos, nrm; public Region[] reg; public Vector2[] uv; public int[] tri;
        public float neckY, shoulderY, waistY, hipY, kneeY, ankleY, zc;
        public Vector3 shoulderL, shoulderR, handL, handR;
        public Transform pelvis, spine, neck, head, handBoneR;
    }

    static Region RegionOf(string bone)
    {
        if (bone.Contains("Hand") || bone.Contains("Finger")) return Region.Hand;
        if (bone.Contains("Forearm")) return Region.Forearm;
        if (bone.Contains("UpperArm") || bone.Contains("Clavicle")) return Region.UpperArm;
        if (bone.Contains("Foot") || bone.Contains("Toe")) return Region.Foot;
        if (bone.Contains("Thigh") || bone.Contains("Calf")) return Region.Leg;
        if (bone.Contains("Neck") || bone.Contains("Head")) return Region.Neck;
        if (bone.Contains("Pelvis")) return Region.Hips;
        return Region.Torso;
    }

    static Transform Bone(GameObject g, string name) => g.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

    static Frame Measure(GameObject g, SkinnedMeshRenderer smr)
    {
        var f = new Frame();
        var baked = new Mesh();
        smr.BakeMesh(baked, true);
        var m = smr.sharedMesh;
        var l2w = smr.transform.localToWorldMatrix;
        var w2r = g.transform.worldToLocalMatrix;
        var bv = baked.vertices; var bn = baked.normals;
        f.pos = new Vector3[bv.Length]; f.nrm = new Vector3[bv.Length]; f.reg = new Region[bv.Length];
        var bw = m.boneWeights; var bones = smr.bones;
        for (int i = 0; i < bv.Length; i++)
        {
            f.pos[i] = w2r.MultiplyPoint3x4(l2w.MultiplyPoint3x4(bv[i]));
            f.nrm[i] = w2r.MultiplyVector(l2w.MultiplyVector(bn[i])).normalized;
            var w = bw[i]; int bi = w.boneIndex0; float best = w.weight0;
            if (w.weight1 > best) { best = w.weight1; bi = w.boneIndex1; }
            if (w.weight2 > best) { best = w.weight2; bi = w.boneIndex2; }
            if (w.weight3 > best) { bi = w.boneIndex3; }
            f.reg[i] = RegionOf(bones[bi].name);
        }
        Object.DestroyImmediate(baked);
        f.uv = m.uv; f.tri = m.triangles;
        Vector3 P(string n) { var t = Bone(g, n); return t ? g.transform.InverseTransformPoint(t.position) : Vector3.zero; }
        f.neckY = P("Bip001 Neck").y; f.shoulderY = P("Bip001 L UpperArm").y; f.waistY = P("Bip001 Spine").y + 0.03f; f.hipY = P("Bip001 Pelvis").y;
        f.kneeY = P("Bip001 L Calf").y; f.ankleY = P("Bip001 L Foot").y;
        f.shoulderL = P("Bip001 L UpperArm"); f.shoulderR = P("Bip001 R UpperArm"); f.handL = P("Bip001 L Hand"); f.handR = P("Bip001 R Hand");
        f.pelvis = Bone(g, "Bip001 Pelvis"); f.spine = Bone(g, "Bip001 Spine"); f.neck = Bone(g, "Bip001 Neck"); f.head = Bone(g, "Bip001 Head"); f.handBoneR = Bone(g, "Bip001 R Hand");
        float zs = 0; int nz = 0;
        for (int i = 0; i < f.pos.Length; i++) if (f.reg[i] == Region.Hips || f.reg[i] == Region.Torso) { zs += f.pos[i].z; nz++; }
        f.zc = nz > 0 ? zs / nz : 0;
        return f;
    }

    // 높이 h 근처 몸(팔 제외)의 방향별 최대 반지름 (섹터 n개)
    static float[] Profile(Frame f, float h, int n, float band, float armX = 0f)
    {
        var r = new float[n];
        for (int i = 0; i < f.pos.Length; i++)
        {
            var rg = f.reg[i]; var p = f.pos[i];
            if (rg == Region.Forearm || rg == Region.Hand || rg == Region.Neck) continue;
            if (rg == Region.UpperArm && Mathf.Abs(p.x) > armX) continue; // armX 안쪽의 어깨 살은 몸통으로 침
            if (Mathf.Abs(p.y - h) > band) continue;
            float dx = p.x, dz = p.z - f.zc; float d = Mathf.Sqrt(dx * dx + dz * dz);
            int s = Mathf.FloorToInt((Mathf.Atan2(dx, dz) / (2 * Mathf.PI) + 1f) * n + 0.5f) % n;
            if (d > r[s]) r[s] = d;
        }
        // 빈 섹터 메우기 + 부드럽게 (양옆 최대)
        var o = new float[n];
        for (int k = 0; k < 3; k++)
        {
            for (int s = 0; s < n; s++) o[s] = Mathf.Max(r[s], Mathf.Max(r[(s + 1) % n], r[(s + n - 1) % n]) * (k == 0 ? 0.97f : 0.99f));
            System.Array.Copy(o, r, n);
        }
        return r;
    }

    // ---------------------------------------------------------------- 빌드 1종
    static string Build(Recipe r)
    {
        bool fBody = r.body == Body.Female;
        var basePf = AssetDatabase.LoadAssetAtPath<GameObject>(fBody ? FemalePrefab : MalePrefab);
        var g = (GameObject)PrefabUtility.InstantiatePrefab(basePf);
        PrefabUtility.UnpackPrefabInstance(g, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        g.name = "P_V_" + r.id;
        g.transform.position = Vector3.zero; g.transform.rotation = Quaternion.identity; g.transform.localScale = Vector3.one;
        try
        {
            foreach (var t in g.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("w_")).ToList()) Object.DestroyImmediate(t.gameObject);
            var smr = g.GetComponentInChildren<SkinnedMeshRenderer>(true);
            smr.sharedMesh = RepackBody(smr.sharedMesh, Measure(g, smr), fBody ? "Female" : "Male");
            var f = Measure(g, smr);
            var container = Bone(g, "HEAD_CONTAINER");
            var headR = container.GetComponentInChildren<MeshRenderer>(true);

            // 머리: 여자 머리(헤어밴드 없는 자체 버전) 또는 남자 머리
            Mesh headMesh; Vector2 hairUV;
            if (r.femaleHead)
            {
                headMesh = FemaleHeadNoBand(out hairUV);
                if (!fBody)
                {
                    // 남자 몸에 여자 머리: 여자 프리팹에서의 (머리뼈 기준) 배치를 그대로 옮김
                    var fp = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FemalePrefab));
                    var fh = Bone(fp, "Bip001 Head"); var fm = Bone(fp, "HEAD_CONTAINER").GetComponentInChildren<MeshRenderer>(true).transform;
                    var rel = fh.worldToLocalMatrix * fm.localToWorldMatrix;
                    Object.DestroyImmediate(fp);
                    var w = f.head.localToWorldMatrix * rel;
                    headR.transform.position = w.GetColumn(3);
                    headR.transform.rotation = w.rotation;
                    var ls = w.lossyScale; var ps = headR.transform.parent.lossyScale;
                    headR.transform.localScale = new Vector3(ls.x / ps.x, ls.y / ps.y, ls.z / ps.z) * 0.92f;
                    headR.name = "f_head_noband";
                }
                headR.GetComponent<MeshFilter>().sharedMesh = headMesh;
            }
            else
            {
                headMesh = headR.GetComponent<MeshFilter>().sharedMesh;
                hairUV = TopHairUV(headMesh);
                if (r.hairStyle == HairStyle.BaldTop) { headMesh = MaleHeadBald(headMesh); headR.GetComponent<MeshFilter>().sharedMesh = headMesh; }
            }

            // 텍스처
            var tex = PaintTexture(r, f, headMesh, hairUV);
            string texPath = $"{Root}/Textures/T_V_{r.id}.png";
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
            if (ti.maxTextureSize != 2048 || ti.filterMode != FilterMode.Bilinear) { ti.maxTextureSize = 2048; ti.filterMode = FilterMode.Bilinear; ti.SaveAndReimport(); }
            var mat = LitMat($"{Root}/Materials/M_V_{r.id}.mat", Color.white, AssetDatabase.LoadAssetAtPath<Texture2D>(texPath), false, 0.12f, 0f);
            smr.sharedMaterial = mat; headR.sharedMaterial = mat;

            // 소품
            var hb = headMesh.bounds;
            BuildHeadProps(r, headR.transform, hb, headMesh);
            BuildBodyProps(r, g, f);

            // 애니메이터
            var an = g.GetComponentInChildren<Animator>();
            if (an) an.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(fBody ? FemaleCtrl : MaleCtrl);

            // 나이
            if (r.age == Age.Child)
            {
                g.transform.localScale = Vector3.one * 0.64f;
                container.localScale *= 1.14f;
            }
            if (r.age == Age.Elder)
            {
                var pose = g.AddComponent<VillagerPose>();
                pose.spine = f.spine; pose.spineOffset = ForwardAxis(f.spine, f.neck, g.transform) * 11f;
                pose.neck = f.neck; pose.neckOffset = -ForwardAxis(f.neck, f.head, g.transform) * 7f;
            }

            // 행동 (대기·돌아다니기·플레이어 반응)
            float headTop = 0f;
            foreach (var rr in headR.GetComponentsInChildren<Renderer>(true)) headTop = Mathf.Max(headTop, rr.bounds.max.y);
            var beh = g.AddComponent<VillagerBehaviour>();
            beh.displayName = r.label;
            beh.lines = Lines.TryGetValue(r.id, out var lineSet) ? lineSet : r.lines;
            beh.walkAnimSpeed = r.age == Age.Elder ? 0.40f : r.age == Age.Child ? 0.75f : 0.55f;
            beh.idleTime = r.age == Age.Elder ? new Vector2(5f, 10f) : r.age == Age.Child ? new Vector2(1.5f, 4f) : new Vector2(3f, 7f);
            beh.bubbleHeight = headTop / Mathf.Max(0.01f, g.transform.lossyScale.y) + 0.14f;
            beh.headBone = f.head;
            beh.nodAxis = ForwardAxis(f.head, Bone(g, "Bip001 HeadNub"), g.transform);
            var cap = g.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0, 0.85f, 0); cap.height = 1.7f; cap.radius = 0.3f;
            g.AddComponent<XRSimpleInteractable>();
            g.layer = 2; // Ignore Raycast: 3인칭 카메라가 몸에 막히지 않게 (다른 NPC와 같음)

            string path = $"{Root}/Prefabs/P_V_{r.id}.prefab";
            PrefabUtility.SaveAsPrefabAsset(g, path);
            return path;
        }
        finally { Object.DestroyImmediate(g); }
    }

    // 뼈를 숙였을 때 자식이 앞으로(+z) 가는 축
    static Vector3 ForwardAxis(Transform bone, Transform child, Transform root)
    {
        if (!bone || !child) return Vector3.zero;
        var q0 = bone.localRotation; Vector3 best = Vector3.right; float bestD = float.MinValue;
        foreach (var ax in new[] { Vector3.right, Vector3.up, Vector3.forward, Vector3.left, Vector3.down, Vector3.back })
        {
            float z0 = root.InverseTransformPoint(child.position + child.up * 0.0f).z;
            bone.localRotation = q0 * Quaternion.Euler(ax * 10f);
            float d = root.InverseTransformPoint(child.position).z - root.InverseTransformPoint(bone.position).z;
            bone.localRotation = q0;
            float d0 = root.InverseTransformPoint(child.position).z - root.InverseTransformPoint(bone.position).z;
            if (d - d0 > bestD) { bestD = d - d0; best = ax; }
        }
        return best;
    }

    // ---------------------------------------------------------------- 몸 UV 겹침 풀기
    // Toony 몸은 서로 다른 부위(예: 어깨와 허리)가 텍스처의 같은 자리를 함께 씀 → 부위별로 다른 색을 칠할 수 없음.
    // 겹치는 삼각형(좌우 대칭 짝은 제외)을 찾아 텍스처의 빈 곳(아래쪽 절반)에 자기 자리를 따로 줌.
    static readonly Dictionary<string, Mesh> repacked = new Dictionary<string, Mesh>();
    static Mesh RepackBody(Mesh src, Frame f0, string key)
    {
        if (repacked.TryGetValue(key, out var cached) && cached) return cached;
        const int R = 512;
        var owner = new int[R * R]; for (int i = 0; i < owner.Length; i++) owner[i] = -1;
        var uv = src.uv; var t = src.triangles; int nt = t.Length / 3;
        var cen = new Vector3[nt];
        for (int k = 0; k < nt; k++) { var c = (f0.pos[t[3 * k]] + f0.pos[t[3 * k + 1]] + f0.pos[t[3 * k + 2]]) / 3f; cen[k] = new Vector3(Mathf.Abs(c.x), c.y, c.z); }
        var move = new bool[nt]; int moved = 0;
        for (int k = 0; k < nt; k++)
        {
            Vector2 a = uv[t[3 * k]], b = uv[t[3 * k + 1]], c = uv[t[3 * k + 2]];
            var tile = new Vector2(Mathf.Floor((a.x + b.x + c.x) / 3f), Mathf.Floor((a.y + b.y + c.y) / 3f));
            Vector2 A = (a - tile) * R, B = (b - tile) * R, C2 = (c - tile) * R;
            float den = (B.y - C2.y) * (A.x - C2.x) + (C2.x - B.x) * (A.y - C2.y);
            int total = 0, bad = 0; var mine = new List<int>();
            int x0 = Mathf.Max(0, (int)Mathf.Min(A.x, Mathf.Min(B.x, C2.x))), x1 = Mathf.Min(R - 1, (int)Mathf.Max(A.x, Mathf.Max(B.x, C2.x)) + 1);
            int y0 = Mathf.Max(0, (int)Mathf.Min(A.y, Mathf.Min(B.y, C2.y))), y1 = Mathf.Min(R - 1, (int)Mathf.Max(A.y, Mathf.Max(B.y, C2.y)) + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    bool inside;
                    if (Mathf.Abs(den) < 1e-5f) inside = true;
                    else
                    {
                        float qx = x + 0.5f, qy = y + 0.5f;
                        float w0 = ((B.y - C2.y) * (qx - C2.x) + (C2.x - B.x) * (qy - C2.y)) / den;
                        float w1 = ((C2.y - A.y) * (qx - C2.x) + (A.x - C2.x) * (qy - C2.y)) / den;
                        inside = w0 >= 0 && w1 >= 0 && 1 - w0 - w1 >= 0;
                    }
                    if (!inside) continue;
                    total++; int o = owner[y * R + x];
                    if (o >= 0 && Vector3.Distance(cen[o], cen[k]) > 0.10f) bad++;
                    if (o < 0) mine.Add(y * R + x);
                }
            float areaPx = Mathf.Abs(den) * 0.5f * (TS / (float)R) * (TS / (float)R); // 2048 기준 넓이
            if ((total > 0 && bad > total * 0.25f) || areaPx < 60f) { move[k] = true; moved++; continue; }
            foreach (var q in mine) owner[q] = k;
        }
        var m = Object.Instantiate(src); m.name = "Body_" + key + "_Repacked";
        var v = new List<Vector3>(); m.GetVertices(v); var n = new List<Vector3>(); m.GetNormals(n); var tg = new List<Vector4>(); m.GetTangents(tg);
        var u2 = new List<Vector2>(); m.GetUVs(0, u2); var bw = m.boneWeights.ToList();
        int cell = 22, cx = 8, cy = 8; // 2048 기준 픽셀, 아래쪽 절반에 칸을 채움
        for (int k = 0; k < nt; k++)
        {
            if (!move[k]) continue;
            Vector2 a = uv[t[3 * k]], b = uv[t[3 * k + 1]], c = uv[t[3 * k + 2]];
            var mn = Vector2.Min(a, Vector2.Min(b, c)); var mx = Vector2.Max(a, Vector2.Max(b, c)); var sz = mx - mn;
            float sc = (cell - 6) / (float)TS / Mathf.Max(1e-4f, Mathf.Max(sz.x, sz.y));
            var org = new Vector2((cx + 3) / (float)TS, (cy + 3) / (float)TS);
            // 3D 위치로 칠하므로 모양은 상관없음 → 칸마다 같은 직각삼각형 (가는 조각이 생기지 않게)
            Vector2[] nu = { org, org + new Vector2((cell - 6) / (float)TS, 0), org + new Vector2(0, (cell - 6) / (float)TS) };
            for (int j = 0; j < 3; j++)
            {
                int vi = t[3 * k + j];
                v.Add(v[vi]); n.Add(n.Count > vi ? n[vi] : Vector3.up); if (tg.Count > 0) tg.Add(tg[vi]); u2.Add(nu[j]); bw.Add(bw[vi]);
                t[3 * k + j] = v.Count - 1;
            }
            cx += cell; if (cx + cell > TS - 8) { cx = 8; cy += cell; }
            if (cy > TS / 2 - cell) Debug.LogWarning("[Villagers] UV 빈 공간 부족");
        }
        m.SetVertices(v); m.SetNormals(n); if (tg.Count == v.Count) m.SetTangents(tg); m.SetUVs(0, u2); m.boneWeights = bw.ToArray();
        m.SetTriangles(t, 0); m.RecalculateBounds();
        string path = $"{Root}/Meshes/Body_{key}_Repacked.asset";
        var ex = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (ex)
        {   // 덮어쓸 때는 비우고 하나씩 다시 넣음 (CopySerialized 로 덮으면 스킨 정보가 깨져 안 보임)
            ex.Clear();
            ex.SetVertices(v); ex.SetNormals(n); if (tg.Count == v.Count) ex.SetTangents(tg); ex.SetUVs(0, u2);
            ex.bindposes = m.bindposes; ex.boneWeights = bw.ToArray();
            ex.SetTriangles(t, 0); ex.RecalculateBounds(); ex.name = m.name;
            EditorUtility.SetDirty(ex); AssetDatabase.SaveAssetIfDirty(ex);
            Object.DestroyImmediate(m); m = ex;
        }
        else AssetDatabase.CreateAsset(m, path);
        Debug.Log($"[Villagers] {key} 몸: UV 겹친 삼각형 {moved}개를 따로 배치");
        repacked[key] = m;
        return m;
    }

    // ---------------------------------------------------------------- 여자 머리 (헤어밴드 제거)
    static Mesh femaleHeadCache;
    static Vector2 femaleHairUV;

    static Texture2D LoadAtlas()
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(BaseAtlas));
        return t;
    }

    static bool IsLight(Color c) => c.r > 0.75f && c.g > 0.70f;
    static bool IsSkin(Color c) => c.r > 0.75f && c.g < 0.70f;

    static Vector2 TopHairUV(Mesh m)
    {
        var atlas = LoadAtlas();
        var uv = m.uv; var t = m.triangles; var v = m.vertices; float bestZ = float.MinValue; Vector2 best = uv[0];
        for (int i = 0; i < t.Length; i += 3)
        {
            var c = (uv[t[i]] + uv[t[i + 1]] + uv[t[i + 2]]) / 3f; var col = atlas.GetPixelBilinear(c.x, c.y);
            if (IsLight(col) || IsSkin(col)) continue;
            float z = (v[t[i]].z + v[t[i + 1]].z + v[t[i + 2]].z) / 3f;
            if (z > bestZ) { bestZ = z; best = c; }
        }
        Object.DestroyImmediate(atlas);
        return best;
    }

    static Mesh FemaleHeadNoBand(out Vector2 hairUV)
    {
        string path = $"{Root}/Meshes/Head_Female_NoBand.asset";
        if (femaleHeadCache) { hairUV = femaleHairUV; return femaleHeadCache; }
        Mesh src = AssetDatabase.LoadAllAssetsAtPath("Assets/ToonyTinyPeople/TT_demo/models/TT_demo_female.FBX").OfType<Mesh>().First(m => m.name == "f_head_07");
        hairUV = TopHairUV(src);
        var atlas = LoadAtlas();
        var v = src.vertices.ToList(); var n = src.normals.ToList(); var uv = src.uv.ToList(); var t = src.triangles;
        int removed = 0;
        for (int i = 0; i < t.Length; i += 3)
        {
            var c = (uv[t[i]] + uv[t[i + 1]] + uv[t[i + 2]]) / 3f;
            if (!IsLight(atlas.GetPixelBilinear(c.x, c.y))) continue;
            for (int k = 0; k < 3; k++)
            {   // 정점을 복제해서 이 삼각형만 머리카락 색 자리로
                v.Add(v[t[i + k]]); n.Add(n[t[i + k]]); uv.Add(hairUV); t[i + k] = v.Count - 1;
            }
            removed++;
        }
        Object.DestroyImmediate(atlas);
        var m2 = new Mesh { name = "Head_Female_NoBand" };
        m2.SetVertices(v); m2.SetNormals(n); m2.SetUVs(0, uv); m2.SetTriangles(t, 0); m2.RecalculateBounds();
        femaleHeadCache = SaveMesh(m2, path); femaleHairUV = hairUV;
        Debug.Log($"[Villagers] 헤어밴드 삼각형 {removed}개 → 머리카락 색");
        return femaleHeadCache;
    }

    static Mesh MaleHeadBald(Mesh src)
    {
        var atlas = LoadAtlas();
        var v = src.vertices.ToList(); var n = src.normals.ToList(); var uv = src.uv.ToList(); var t = src.triangles;
        var b = src.bounds; Vector2 skinUV = uv[0]; float best = -1;
        for (int i = 0; i < t.Length; i += 3)
        {   // 얼굴 가운데 피부 자리
            var c = (uv[t[i]] + uv[t[i + 1]] + uv[t[i + 2]]) / 3f; var col = atlas.GetPixelBilinear(c.x, c.y);
            var p = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
            if (IsSkin(col) && -p.y > best) { best = -p.y; skinUV = c; }
        }
        float zCut = b.center.z + b.extents.z * 0.30f, yFace = b.min.y + b.extents.y * 0.35f;
        for (int i = 0; i < t.Length; i += 3)
        {
            var p = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
            if (p.z < zCut || p.y < yFace && p.z < b.max.z - b.extents.z * 0.25f) continue;
            for (int k = 0; k < 3; k++) { v.Add(v[t[i + k]]); n.Add(n[t[i + k]]); uv.Add(skinUV); t[i + k] = v.Count - 1; }
        }
        Object.DestroyImmediate(atlas);
        var m2 = new Mesh { name = "Head_Male_Bald" };
        m2.SetVertices(v); m2.SetNormals(n); m2.SetUVs(0, uv); m2.SetTriangles(t, 0); m2.RecalculateBounds();
        return SaveMesh(m2, $"{Root}/Meshes/Head_Male_Bald.asset");
    }

    // ---------------------------------------------------------------- 텍스처
    static Texture2D PaintTexture(Recipe r, Frame f, Mesh head, Vector2 hairUV)
    {
        var tex = LoadAtlas();
        var px = tex.GetPixels32();
        var painted = new bool[TS * TS];

        // 몸: 삼각형마다 UV 안을 채움 (픽셀마다 3D 위치·법선 보간)
        int x0 = TS, y0 = TS, x1 = 0, y1 = 0;
        for (int pass = 0; pass < 2; pass++)
        for (int i = 0; i < f.tri.Length; i += 3)
        {
            int a = f.tri[i], b = f.tri[i + 1], c = f.tri[i + 2];
            var tile = new Vector2(Mathf.Floor((f.uv[a].x + f.uv[b].x + f.uv[c].x) / 3f), Mathf.Floor((f.uv[a].y + f.uv[b].y + f.uv[c].y) / 3f)); // 0~1 밖(반복) UV
            Vector2 A = (f.uv[a] - tile) * TS, B = (f.uv[b] - tile) * TS, Cc = (f.uv[c] - tile) * TS;
            int bx0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, Mathf.Min(B.x, Cc.x)))), bx1 = Mathf.Min(TS - 1, Mathf.CeilToInt(Mathf.Max(A.x, Mathf.Max(B.x, Cc.x))));
            int by0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.y, Mathf.Min(B.y, Cc.y)))), by1 = Mathf.Min(TS - 1, Mathf.CeilToInt(Mathf.Max(A.y, Mathf.Max(B.y, Cc.y))));
            x0 = Mathf.Min(x0, bx0); y0 = Mathf.Min(y0, by0); x1 = Mathf.Max(x1, bx1); y1 = Mathf.Max(y1, by1);
            float den = (B.y - Cc.y) * (A.x - Cc.x) + (Cc.x - B.x) * (A.y - Cc.y);
            bool degenerate = Mathf.Abs(den) < 0.5f;
            if (degenerate != (pass == 0)) continue;
            if (degenerate)
            {   // UV가 선·점으로 접힌 삼각형: 꼭짓점 자리 1픽셀만 (일반 삼각형이 나중에 덮어씀)
                var Pm = (f.pos[a] + f.pos[b] + f.pos[c]) / 3f; var Nm = (f.nrm[a] + f.nrm[b] + f.nrm[c]).normalized;
                var cm = Shade(r, f, f.reg[a], Pm, Nm); cm.a = 1;
                foreach (var q in new[] { A, B, Cc, (A + B + Cc) / 3f })
                    for (int dy = 0; dy <= 0; dy++) for (int dx = 0; dx <= 0; dx++)
                    {
                        int xx = Mathf.Clamp((int)q.x + dx, 0, TS - 1), yy = Mathf.Clamp((int)q.y + dy, 0, TS - 1);
                        px[yy * TS + xx] = cm; painted[yy * TS + xx] = true;
                    }
                continue;
            }
            for (int y = by0; y <= by1; y++)
                for (int x = bx0; x <= bx1; x++)
                {
                    float qx = x + 0.5f, qy = y + 0.5f;
                    float w0 = ((B.y - Cc.y) * (qx - Cc.x) + (Cc.x - B.x) * (qy - Cc.y)) / den;
                    float w1 = ((Cc.y - A.y) * (qx - Cc.x) + (A.x - Cc.x) * (qy - Cc.y)) / den;
                    float w2 = 1 - w0 - w1;
                    if (w0 < -0.001f || w1 < -0.001f || w2 < -0.001f) continue;
                    var P = f.pos[a] * w0 + f.pos[b] * w1 + f.pos[c] * w2;
                    var N = (f.nrm[a] * w0 + f.nrm[b] * w1 + f.nrm[c] * w2).normalized;
                    var rg = w0 >= w1 && w0 >= w2 ? f.reg[a] : (w1 >= w2 ? f.reg[b] : f.reg[c]);
                    var col = Shade(r, f, rg, P, N);
                    float noise = 0.93f + 0.09f * Mathf.PerlinNoise(P.x * 38f + P.z * 21f + 7.3f, P.y * 38f + 3.1f);
                    if (rg == Region.Hand || col == r.skin) noise = 0.97f + 0.03f * noise;
                    float shade = Mathf.Lerp(0.90f, 1.0f, Mathf.Clamp01(P.y / Mathf.Max(0.1f, f.neckY)));
                    col = col * noise * shade; col.a = 1;
                    px[y * TS + x] = col; painted[y * TS + x] = true;
                }
        }
        // 이음새 메우기 (몸 영역 안에서 5픽셀 번짐)
        x0 = Mathf.Max(1, x0 - 6); y0 = Mathf.Max(1, y0 - 6); x1 = Mathf.Min(TS - 2, x1 + 6); y1 = Mathf.Min(TS - 2, y1 + 6);
        for (int it = 0; it < 5; it++)
        {
            var add = new List<int>();
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int k = y * TS + x; if (painted[k]) continue;
                    int src = painted[k - 1] ? k - 1 : painted[k + 1] ? k + 1 : painted[k - TS] ? k - TS : painted[k + TS] ? k + TS : -1;
                    if (src >= 0) { px[k] = px[src]; add.Add(k); }
                }
            foreach (var k in add) painted[k] = true;
        }

        // 머리: 머리카락·피부 색 바꾸기 (이 머리가 쓰는 UV 영역 안에서만)
        var hmask = new bool[TS * TS];
        var huv = head.uv; var ht = head.triangles;
        for (int i = 0; i < ht.Length; i += 3)
        {
            Vector2 A = huv[ht[i]] * TS, B = huv[ht[i + 1]] * TS, Cc = huv[ht[i + 2]] * TS;
            float den = (B.y - Cc.y) * (A.x - Cc.x) + (Cc.x - B.x) * (A.y - Cc.y);
            int bx0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, Mathf.Min(B.x, Cc.x))) - 2), bx1 = Mathf.Min(TS - 1, Mathf.CeilToInt(Mathf.Max(A.x, Mathf.Max(B.x, Cc.x))) + 2);
            int by0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.y, Mathf.Min(B.y, Cc.y))) - 2), by1 = Mathf.Min(TS - 1, Mathf.CeilToInt(Mathf.Max(A.y, Mathf.Max(B.y, Cc.y))) + 2);
            for (int y = by0; y <= by1; y++)
                for (int x = bx0; x <= bx1; x++)
                {
                    if (Mathf.Abs(den) < 1e-6f) { hmask[y * TS + x] = true; continue; }
                    float qx = x + 0.5f, qy = y + 0.5f;
                    float w0 = ((B.y - Cc.y) * (qx - Cc.x) + (Cc.x - B.x) * (qy - Cc.y)) / den;
                    float w1 = ((Cc.y - A.y) * (qx - Cc.x) + (A.x - Cc.x) * (qy - Cc.y)) / den;
                    float w2 = 1 - w0 - w1;
                    if (w0 > -0.06f && w1 > -0.06f && w2 > -0.06f) hmask[y * TS + x] = true;
                }
        }
        Color hairRef = tex.GetPixelBilinear(hairUV.x, hairUV.y);
        Color skinRef = SkinRef(tex, head);
        for (int k = 0; k < px.Length; k++)
        {
            if (!hmask[k] || painted[k]) continue;
            Color c = px[k];
            if (Dist(c, hairRef) < 0.17f)
            {
                float l = Lum(c) / Mathf.Max(0.02f, Lum(hairRef));
                var nc = r.hair * Mathf.Clamp(l, 0.6f, 1.35f); nc.a = 1; px[k] = nc;
            }
            else if (Dist(c, skinRef) < 0.22f)
            {
                var nc = new Color(c.r * r.skin.r / skinRef.r, c.g * r.skin.g / skinRef.g, c.b * r.skin.b / skinRef.b, 1); px[k] = nc;
            }
            else
            {   // 머리카락과 피부 사이의 경계 픽셀: 두 색 사이로 섞음 (원래 갈색이 점처럼 남지 않게)
                var H = new Vector3(hairRef.r, hairRef.g, hairRef.b); var S = new Vector3(skinRef.r, skinRef.g, skinRef.b); var Pc = new Vector3(c.r, c.g, c.b);
                var d = S - H; float tt = Mathf.Clamp01(Vector3.Dot(Pc - H, d) / Mathf.Max(1e-4f, d.sqrMagnitude));
                if ((Pc - (H + d * tt)).magnitude < 0.11f) { var nc = Color.Lerp(r.hair, r.skin, tt); nc.a = 1; px[k] = nc; }
            }
        }
        tex.SetPixels32(px); tex.Apply();
        return tex;
    }

    static float Dist(Color a, Color b) => Mathf.Sqrt((a.r - b.r) * (a.r - b.r) + (a.g - b.g) * (a.g - b.g) + (a.b - b.b) * (a.b - b.b));
    static float Lum(Color c) => 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;

    static Color SkinRef(Texture2D tex, Mesh head)
    {
        var uv = head.uv; var t = head.triangles; Color sum = Color.black; int n = 0;
        for (int i = 0; i < t.Length; i += 3)
        {
            var c = (uv[t[i]] + uv[t[i + 1]] + uv[t[i + 2]]) / 3f; var col = tex.GetPixelBilinear(c.x, c.y);
            if (IsSkin(col)) { sum += col; n++; }
        }
        return n > 0 ? sum / n : C(0.92f, 0.6f, 0.4f);
    }

    static float Frac(float v) => v - Mathf.Floor(v);

    // 부위·위치별 색
    static Color Shade(Recipe r, Frame f, Region rg, Vector3 P, Vector3 N)
    {
        float ax = Mathf.Abs(P.x), y = P.y;
        bool front = N.z > 0.2f && P.z > f.zc - 0.01f;
        if (rg == Region.Hand || rg == Region.UpperArm || rg == Region.Forearm)
        {
            var sh0 = P.x < 0 ? f.shoulderL : f.shoulderR; var hd0 = P.x < 0 ? f.handL : f.handR;
            var d0 = hd0 - sh0; float t0 = Vector3.Dot(P - sh0, d0) / d0.sqrMagnitude;
            if (t0 > 0.965f) return r.gloves.a > 0 ? r.gloves : r.skin;
            if (rg == Region.Hand) rg = Region.Forearm;
        }
        if (rg == Region.Neck)
        {
            if (r.neck == Neck.Ruff && y < f.neckY + 0.06f) return RuffColor(P);
            return r.skin;
        }
        if (r.top == Top.Plate && (rg == Region.UpperArm || rg == Region.Forearm))
        {
            var shp = P.x < 0 ? f.shoulderL : f.shoulderR; var hdp = P.x < 0 ? f.handL : f.handR;
            var dd = hdp - shp; float tp = Vector3.Dot(P - shp, dd) / dd.sqrMagnitude;
            if (tp > 0.86f) return r.gloves;
            if (Mathf.Abs(tp - 0.5f) < 0.025f || Mathf.Abs(tp - 0.24f) < 0.012f) return Shade2(r.armor, 0.55f);
            return r.armor;
        }
        if (rg == Region.UpperArm || rg == Region.Forearm)
        {
            var sh = P.x < 0 ? f.shoulderL : f.shoulderR; var hd = P.x < 0 ? f.handL : f.handR;
            var dir = hd - sh; float t = Vector3.Dot(P - sh, dir) / dir.sqrMagnitude;
            if (r.shawl.a > 0 && t < 0.38f && y > f.shoulderY - 0.07f) return ShawlEdge(r, y, f.shoulderY - 0.07f);
            switch (r.sleeve)
            {
                case Sleeve.Short: if (t > 0.42f) return r.skin; if (t > 0.36f) return Shade2(r.sleeveColor, 0.88f); break;
                case Sleeve.Rolled: if (t > 0.62f) return r.skin; if (t > 0.54f) return Shade2(r.shirt, 0.92f); break;
            }
            if (r.cuff.a > 0 && t > 0.86f) return r.cuff;
            if (r.top == Top.Doublet && t < 0.42f)
            {   // 귀족: 어깨 쪽 소매에 트임(안쪽 흰 천)
                float ang = Mathf.Atan2(P.z - f.zc, P.y - sh.y);
                if (Frac(ang * 2.2f) < 0.28f) return r.shirt;
            }
            if (r.top == Top.Vest || r.top == Top.LacedBodice) return r.shirt; // 조끼·보디스는 소매 없음 → 셔츠 소매
            return r.sleeveColor;
        }

        // 다리·발
        if (y < f.ankleY - 0.01f || rg == Region.Foot) return r.shoes;
        if (y < r.bootTop) return y > r.bootTop - 0.015f ? Shade2(r.shoes, 1.25f) : r.shoes;
        bool robe = r.top == Top.Robe;
        if (r.top == Top.Plate && (rg == Region.Leg || y < f.hipY - 0.03f))
        {
            if (Mathf.Abs(y - f.kneeY) < 0.014f || Mathf.Abs(y - (f.kneeY + 0.06f)) < 0.006f) return Shade2(r.armor, 0.55f);
            return r.legs;
        }
        if ((rg == Region.Leg || y < f.hipY - 0.03f) && !robe)
        {
            if (r.skirt.a > 0 && y > r.skirtBottom) return r.skirt;
            return r.legs;
        }

        // 몸통
        Color col = r.topColor;
        if (r.top == Top.Plate) return Mathf.Abs(y - f.waistY) < 0.01f ? Shade2(r.armor, 0.55f) : r.armor;
        if (r.skirt.a > 0 && y < f.waistY + 0.03f) return r.skirt;
        float neckTop = f.shoulderY + 0.09f;
        // 숄 (어깨·윗가슴·등을 덮음)
        if (r.shawl.a > 0 && y > neckTop - 0.17f && !(r.neck == Neck.Ruff && y > neckTop - 0.03f && front)) return ShawlEdge(r, y, neckTop - 0.17f);

        // 목선
        if (front)
        {
            switch (r.neck)
            {
                case Neck.Round:
                    if (ax * ax + (y - neckTop) * (y - neckTop) * 1.6f < 0.105f * 0.105f) return r.skin;
                    break;
                case Neck.Square:
                    if (ax < 0.12f && y > neckTop - 0.15f)
                    {
                        if (r.trim.a > 0 && (ax > 0.105f || y < neckTop - 0.135f)) return r.trim;
                        if (y < neckTop - 0.115f) return r.shirt; // 레이스 단
                        return r.skin;
                    }
                    break;
                case Neck.VNeck:
                    if (ax < (y - (neckTop - 0.16f)) * 0.7f) return r.skin;
                    break;
                case Neck.Ruff:
                    if (y > neckTop - 0.03f) return RuffColor(P);
                    break;
            }
        }
        if (!front && r.neck == Neck.Ruff && y > neckTop - 0.03f) return RuffColor(P);

        // 목걸이
        if (r.necklace.a > 0 && front)
        {
            float yc = neckTop - 0.055f - 2.4f * P.x * P.x;
            if (ax < 0.13f && Mathf.Abs(y - yc) < 0.006f) return Frac(P.x * 60f) < 0.6f ? r.necklace : Shade2(r.necklace, 0.75f);
            if (ax < 0.014f && y < yc && y > yc - 0.028f) return r.necklace;
        }

        // 허리띠
        if (r.belt.a > 0 && Mathf.Abs(y - f.waistY) < 0.018f)
        {
            if (front && ax < 0.028f) return Mathf.Abs(y - f.waistY) < 0.012f && ax < 0.02f ? Shade2(r.buckle, 0.8f) : r.buckle;
            return r.belt;
        }

        switch (r.top)
        {
            case Top.LacedBodice:
                if (y > neckTop - 0.12f) return r.shirt; // 보디스 위로 슈미즈
                if (front && ax < 0.034f && y > f.waistY - 0.02f)
                {
                    float s = (y - f.waistY) / 0.03f; float tri = Mathf.Abs(Frac(s) - 0.5f) * 2f; // 0..1
                    float lx = 0.028f * tri;
                    if (Mathf.Abs(ax - lx) < 0.004f) return C(0.10f, 0.07f, 0.05f);
                    if (ax > 0.026f) return Shade2(col, 0.75f);
                    return Shade2(r.shirt, 0.9f);
                }
                if (y < f.waistY + 0.02f && y > f.waistY - 0.0f) return Shade2(col, 0.8f);
                break;
            case Top.Tunic:
                if (front && ax < 0.006f && y > neckTop - 0.16f) return Shade2(col, 0.45f);
                if (front && ax < 0.02f && y > neckTop - 0.16f && Frac((y - neckTop) / 0.026f) < 0.22f) return Shade2(col, 0.55f);
                break;
            case Top.Doublet:
                if (front && ax < 0.016f && Frac((y - f.waistY) / 0.045f) > 0.35f && Frac((y - f.waistY) / 0.045f) < 0.75f) return r.trim;
                if (front && ax > 0.022f && ax < 0.03f) return r.trim;
                if (r.trim.a > 0 && y < f.hipY + 0.035f && y > f.hipY + 0.012f) return r.trim;
                // 가로 누빔 줄
                if (Frac(y / 0.05f) < 0.08f) return Shade2(col, 0.82f);
                break;
            case Top.Vest:
                if (front && ax < 0.05f + (neckTop - y) * 0.05f) return ax > 0.046f + (neckTop - y) * 0.05f ? Shade2(col, 0.7f) : r.shirt;
                break;
            case Top.Robe:
                if (r.trim.a > 0 && front && ax < 0.016f) return r.trim;
                if (r.trim.a > 0 && y > neckTop - 0.05f) return r.trim;
                break;
        }
        return col;
    }

    static Color ShawlEdge(Recipe r, float y, float edge) => r.noble && r.trim.a > 0 && y < edge + 0.014f ? r.trim : Fringe(r.shawl, y, edge);
    static Color Shade2(Color c, float k) { var o = c * k; o.a = 1; return o; }
    static Color Fringe(Color c, float y, float edge) => y < edge + 0.012f ? (Frac(y * 0 + edge) > -1 && Mathf.Repeat(y * 400f, 1f) < 0.5f ? Shade2(c, 0.75f) : Shade2(c, 0.9f)) : c;
    static Color RuffColor(Vector3 P) => Frac(Mathf.Atan2(P.x, P.z) * 6f) < 0.5f ? Lace : C(0.85f, 0.84f, 0.80f);

    // ---------------------------------------------------------------- 소품 메쉬
    class MB
    {
        public List<Vector3> v = new List<Vector3>(); public List<int> t = new List<int>();
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0) { var s = b; b = c; c = s; }
            int i = v.Count; v.Add(a); v.Add(b); v.Add(c); t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }
        public void TriC(Vector3 a, Vector3 b, Vector3 c, Vector3 center) => Tri(a, b, c, (a + b + c) / 3f - center);
        // 타원체 (keep: 단위구 좌표로 남길지)
        public void Ellipsoid(Vector3 c, Vector3 r, int seg, int rings, System.Func<Vector3, bool> keep = null, Quaternion? rot = null)
        {
            var q = rot ?? Quaternion.identity;
            Vector3 S(int i, int j) { float th = Mathf.PI * j / rings, ph = 2 * Mathf.PI * i / seg; return new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)); }
            Vector3 W(Vector3 u) => c + q * Vector3.Scale(u, r);
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < seg; i++)
                {
                    Vector3 a = S(i, j), b = S(i + 1, j), d = S(i, j + 1), e = S(i + 1, j + 1);
                    var mid = (a + b + d + e).normalized;
                    if (keep != null && !keep(mid)) continue;
                    if (j > 0) TriC(W(a), W(b), W(e), c);
                    if (j < rings - 1 || true) TriC(W(a), W(e), W(d), c);
                }
        }
        // 링 사이 띠 (rings[k][s] = 점, axis 기준 바깥쪽)
        public void Bands(List<Vector3[]> rings, Vector3 axisPoint, bool closed, int from = 0, int to = -1)
        {
            if (to < 0) to = rings.Count - 1;
            for (int k = from; k < to; k++)
            {
                var A = rings[k]; var B = rings[k + 1]; int n = A.Length;
                for (int s = 0; s < (closed ? n : n - 1); s++)
                {
                    int s2 = (s + 1) % n;
                    var ctr = new Vector3(axisPoint.x, (A[s].y + B[s].y) * 0.5f, axisPoint.z);
                    TriC(A[s], A[s2], B[s2], ctr); TriC(A[s], B[s2], B[s], ctr);
                }
            }
        }
        // 초타원체: p 가 클수록 상자에 가까움 (p=2 이면 타원체)
        public void SuperEllipsoid(Vector3 c, Vector3 r, int seg, int rings, float p, System.Func<Vector3, bool> keep = null, Quaternion? rot = null)
        {
            var q = rot ?? Quaternion.identity;
            Vector3 S(int i, int j)
            {
                float th = Mathf.PI * j / rings, ph = 2 * Mathf.PI * i / seg;
                var u = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                float k = Mathf.Pow(Mathf.Pow(Mathf.Abs(u.x), p) + Mathf.Pow(Mathf.Abs(u.y), p) + Mathf.Pow(Mathf.Abs(u.z), p), -1f / p);
                return u * k;
            }
            Vector3 W(Vector3 u) => c + q * Vector3.Scale(u, r);
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < seg; i++)
                {
                    Vector3 a = S(i, j), b = S(i + 1, j), d = S(i, j + 1), e = S(i + 1, j + 1);
                    if (keep != null && !keep((a + b + d + e).normalized)) continue;
                    if (j > 0) TriC(W(a), W(b), W(e), c);
                    TriC(W(a), W(e), W(d), c);
                }
        }
        public void Cylinder(Vector3 a, Vector3 b, float r0, float r1, int seg)
        {
            var axis = (b - a).normalized; var u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var w = Vector3.Cross(axis, u);
            for (int i = 0; i < seg; i++)
            {
                float p0 = 2 * Mathf.PI * i / seg, p1 = 2 * Mathf.PI * (i + 1) / seg;
                Vector3 d0 = u * Mathf.Cos(p0) + w * Mathf.Sin(p0), d1 = u * Mathf.Cos(p1) + w * Mathf.Sin(p1);
                var A0 = a + d0 * r0; var A1 = a + d1 * r0; var B0 = b + d0 * r1; var B1 = b + d1 * r1;
                Tri(A0, A1, B1, d0 + d1); Tri(A0, B1, B0, d0 + d1);
                Tri(a, A1, A0, -axis); Tri(b, B0, B1, axis);
            }
        }
        public void Tube(Vector3 a, Vector3 b, float r0, float r1, int seg, float flatten = 1f)
        {   // 뚜껑 없는 관 (팔·다리 판금). flatten < 1 이면 앞뒤로 납작
            var axis = (b - a).normalized; var u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var w = Vector3.Cross(axis, u);
            for (int i = 0; i < seg; i++)
            {
                float p0 = 2 * Mathf.PI * i / seg, p1 = 2 * Mathf.PI * (i + 1) / seg;
                Vector3 d0 = u * Mathf.Cos(p0) + w * Mathf.Sin(p0) * flatten, d1 = u * Mathf.Cos(p1) + w * Mathf.Sin(p1) * flatten;
                Tri(a + d0 * r0, a + d1 * r0, b + d1 * r1, d0 + d1); Tri(a + d0 * r0, b + d1 * r1, b + d0 * r1, d0 + d1);
            }
        }
        /// 같은 자리 정점끼리 각도가 smoothAngle 안이면 법선을 평균 → 각지지 않게. UV는 면 방향 박스 투영(uvScale = 1m당 반복 수)
        public Mesh ToMesh(string name, float smoothAngle = 65f, float uvScale = 5f)
        {
            int n = v.Count; var fn = new Vector3[n / 3];
            for (int i = 0; i < n; i += 3) fn[i / 3] = Vector3.Cross(v[i + 1] - v[i], v[i + 2] - v[i]).normalized;
            var groups = new Dictionary<Vector3Int, List<int>>();
            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 20000f), Mathf.RoundToInt(p.y * 20000f), Mathf.RoundToInt(p.z * 20000f));
            for (int i = 0; i < n; i++) { var k = Key(v[i]); if (!groups.TryGetValue(k, out var l)) groups[k] = l = new List<int>(); l.Add(i); }
            float cos = Mathf.Cos(smoothAngle * Mathf.Deg2Rad);
            var nrm = new Vector3[n]; var uv = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                var f0 = fn[i / 3]; var sum = Vector3.zero;
                foreach (var j in groups[Key(v[i])]) { var fj = fn[j / 3]; if (Vector3.Dot(fj, f0) >= cos) sum += fj; }
                nrm[i] = sum.sqrMagnitude > 1e-8f ? sum.normalized : f0;
                var a = fn[i / 3]; var q = v[i] * uvScale; float ax = Mathf.Abs(a.x), ay = Mathf.Abs(a.y), az = Mathf.Abs(a.z);
                uv[i] = ax >= ay && ax >= az ? new Vector2(q.z, q.y) : ay >= az ? new Vector2(q.x, q.z) : new Vector2(q.x, q.y);
            }
            var m = new Mesh { name = name }; m.SetVertices(v); m.SetNormals(nrm); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }
    }

    static void Part(Transform parent, string name, MB mb, Color col, string meshPath, bool metal = false) => Part(parent, name, mb, col, meshPath, metal ? "metal" : "linen");
    static void Part(Transform parent, string name, MB mb, Color col, string meshPath, string kind)
    {
        if (mb.v.Count == 0) return;
        var mesh = SaveMesh(mb.ToMesh(name), meshPath);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = PropMat(col, kind);
    }

    // 몸(루트) 좌표로 만든 메쉬를 뼈에 붙임
    static void PartOnBone(GameObject root, Transform bone, string name, MB mb, Color col, string meshPath, bool metal = false) => PartOnBone(root, bone, name, mb, col, meshPath, metal ? "metal" : "linen");
    static void PartOnBone(GameObject root, Transform bone, string name, MB mb, Color col, string meshPath, string kind)
    {
        if (mb.v.Count == 0) return;
        var mesh = SaveMesh(mb.ToMesh(name), meshPath);
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = PropMat(col, kind);
        go.transform.SetParent(bone, true);
    }

    // 머리 소품 (머리 메쉬 좌표: x 좌우, -y 앞, +z 위)
    static void BuildHeadProps(Recipe r, Transform head, Bounds hb, Mesh headMesh)
    {
        var grp = new GameObject("Hair_Hat").transform; grp.SetParent(head, false);
        Vector3 c = hb.center, e = hb.extents; float s = e.x / 0.44f; // 여자 머리 기준 크기
        string mp = $"{Root}/Meshes/{r.id}_";
        float top = hb.max.z, back = hb.max.y, frontY = hb.min.y;
        Color hairDark = Shade2(r.hair, 0.88f);
        var Up = Quaternion.Euler(90, 0, 0); // 타원체 (x, 위, 앞) → 머리 (x, -y 앞, +z 위)
        Vector3 HR(float rx, float rUp, float rFront) => new Vector3(rx, rUp, rFront);

        var hair = new MB();
        switch (r.hairStyle)
        {
            case HairStyle.Bun:
                hair.Ellipsoid(new Vector3(0, back * 0.80f, c.z + e.z * 0.55f), new Vector3(0.17f, 0.15f, 0.16f) * s, 10, 6);
                break;
            case HairStyle.DoubleBun:
                hair.Ellipsoid(new Vector3(-0.24f * s, back * 0.98f, c.z + e.z * 0.62f), new Vector3(0.15f, 0.14f, 0.15f) * s, 10, 6);
                hair.Ellipsoid(new Vector3(0.24f * s, back * 0.98f, c.z + e.z * 0.62f), new Vector3(0.15f, 0.14f, 0.15f) * s, 10, 6);
                break;
            case HairStyle.Braids:
                foreach (var sx in new[] { -1f, 1f })
                    for (int k = 0; k < 6; k++)
                    {
                        float rr = (0.075f - k * 0.004f) * s;
                        hair.Ellipsoid(new Vector3(sx * (0.34f - k * 0.012f) * s, 0.05f * s - k * 0.025f * s, c.z - e.z * 0.35f - k * 0.10f * s), new Vector3(rr, rr * 0.9f, rr * 1.25f), 8, 5);
                    }
                break;
            case HairStyle.Pigtails:
                foreach (var sx in new[] { -1f, 1f })
                {
                    hair.Ellipsoid(new Vector3(sx * (e.x + 0.06f * s), c.y + 0.10f * s, c.z + e.z * 0.25f), new Vector3(0.10f, 0.10f, 0.12f) * s, 8, 5);
                    hair.Ellipsoid(new Vector3(sx * (e.x + 0.12f * s), c.y + 0.12f * s, c.z - 0.02f * s), new Vector3(0.07f, 0.07f, 0.16f) * s, 8, 5);
                }
                break;
            case HairStyle.BaldTop:
                break;
        }
        Part(grp, "Hair", hair, r.hair, mp + "Hair.asset", "hair");

        if (r.beard.a > 0)
        {
            var bd = new MB(); var ms = new MB();
            BuildBeard(bd, ms, hb, headMesh);
            Part(grp, "Beard", bd, r.beard, mp + "Beard.asset", "hair");
            Part(grp, "Mustache", ms, Shade2(r.beard, 0.94f), mp + "Mustache.asset", "hair");
        }

        var hat = new MB(); var hat2 = new MB();
        switch (r.hat)
        {
            case Hat.Coif:
                // 뒷머리·정수리를 감싸는 둥근 두건 (이마·앞머리는 보임)
                hat.Ellipsoid(c + new Vector3(0, 0.03f * s, 0.03f * s), HR(e.x * 1.07f, e.z * 1.06f, e.y * 1.07f), 16, 9,
                    u => u.y > -0.25f && u.z < -0.05f, Up); // 뒤통수만 감싸는 두건 (이마 쪽은 덮지 않음 → 띠처럼 보이지 않게)
                break;
            case Hat.Kerchief:
                hat.Ellipsoid(c + new Vector3(0, 0.02f * s, 0.02f * s), HR(e.x * 1.07f, e.z * 1.06f, e.y * 1.07f), 16, 9,
                    u => u.y > -0.10f && u.z < 0.55f, Up);
                hat.Ellipsoid(new Vector3(0, back + 0.02f * s, c.z - e.z * 0.35f), new Vector3(0.09f, 0.06f, 0.08f) * s, 8, 5);
                break;
            case Hat.Straw:
                {
                    float rCrown = e.x * 0.80f, rBrim = e.x * 1.45f, zb = top - 0.12f * s;
                    hat.Cylinder(new Vector3(0, c.y + 0.02f, zb), new Vector3(0, c.y + 0.02f, zb + 0.20f * s), rCrown, rCrown * 0.85f, 12);
                    hat.Cylinder(new Vector3(0, c.y + 0.02f, zb - 0.015f * s), new Vector3(0, c.y + 0.02f, zb + 0.015f * s), rBrim, rBrim * 0.98f, 16);
                    hat2.Cylinder(new Vector3(0, c.y + 0.02f, zb + 0.015f * s), new Vector3(0, c.y + 0.02f, zb + 0.06f * s), rCrown * 1.01f, rCrown * 0.98f, 12);
                    Part(grp, "HatBand", hat2, C(0.55f, 0.20f, 0.15f), mp + "HatBand.asset");
                    break;
                }
            case Hat.VelvetCap:
                {
                    var cc = new Vector3(0, c.y - 0.02f * s, top - 0.02f * s);
                    hat.Ellipsoid(cc, HR(e.x * 1.05f, 0.10f * s, e.y * 1.05f), 14, 6, null, Up);
                    hat.Cylinder(cc + new Vector3(0, 0, -0.06f * s), cc + new Vector3(0, 0, 0.0f), e.x * 0.98f, e.x * 1.0f, 14);
                    if (r.feather.a > 0)
                    {
                        hat2.Ellipsoid(cc + new Vector3(e.x * 0.75f, e.y * 0.25f, 0.12f * s), HR(0.05f, 0.24f, 0.05f) * s, 8, 6, null, Quaternion.Euler(60, 0, -20));
                        Part(grp, "Feather", hat2, r.feather, mp + "Feather.asset", "hair");
                    }
                    break;
                }
            case Hat.Helmet:
                {   // 바시넷 투구: 머리 전체를 감싸고 얼굴만 트임 + 가운데 볏 + 붉은 깃털 장식
                    hat.SuperEllipsoid(c + new Vector3(0, 0.01f * s, 0.04f * s), HR(e.x * 1.10f, e.z * 1.10f, e.y * 1.08f), 32, 18, 3.2f,
                        u => u.y > -0.62f && (u.z < 0.30f || u.y > 0.42f), Up);
                    hat2.Ellipsoid(new Vector3(0, c.y, top + 0.06f * s), HR(0.035f * s, 0.07f * s, e.y * 0.95f), 10, 8, null, Up);
                    Part(grp, "HelmetCrest", hat2, Shade2(r.hatColor, 0.9f), mp + "HelmetCrest.asset", "metal");
                    var plume = new MB();
                    plume.Ellipsoid(new Vector3(0, c.y + e.y * 0.55f, top + 0.10f * s), HR(0.07f * s, 0.20f * s, 0.09f * s), 12, 9, null, Quaternion.Euler(125, 0, 0));
                    Part(grp, "Plume", plume, r.feather, mp + "Plume.asset", "hair");
                    break;
                }
        }
        string hatKind = r.hat == Hat.Straw ? "straw" : r.hat == Hat.VelvetCap ? "velvet" : r.hat == Hat.Helmet ? "metal" : "linen";
        Part(grp, "Hat", hat, r.hatColor, mp + "Hat.asset", hatKind);
    }

    // 얼굴 표면 거리: 높이 z 근처 머리 정점 중 방향 d(가로면)로 가장 먼 거리
    static float Support(Vector3[] hv, Vector3 c, Vector2 d, float z, float band = 0.022f)
    {
        float best = -1f;
        for (int k = 0; k < 3 && best < 0; k++, band *= 2f)
            foreach (var v in hv)
                if (Mathf.Abs(v.z - z) < band) best = Mathf.Max(best, (v.x - c.x) * d.x + (v.y - c.y) * d.y);
        return Mathf.Max(best, 0.05f);
    }

    // 턱수염: 구레나룻에서 턱선을 따라 내려와 턱 아래에서 둥글게 모이는 껍질 (아래 가장자리는 털 뭉치처럼 들쭉날쭉)
    // 콧수염: 좌우 두 덩어리, 끝이 살짝 처짐. 입술은 그 사이로 보임
    static void BuildBeard(MB bd, MB ms, Bounds hb, Mesh head)
    {
        var hv = head.vertices; Vector3 c = hb.center, e = hb.extents;
        float mouthZ = c.z - e.z * 0.62f, chinZ = hb.min.z, sideTop = c.z - e.z * 0.22f;
        float k = e.z / 0.30f; // 머리 크기 비율 (남자 머리 기준 1)
        float faceD = c.y - hb.min.y;
        const int NU = 14, NV = 6;
        var outer = new Vector3[NU + 1, NV + 1]; var inner = new Vector3[NU + 1, NV + 1]; var dirs = new Vector3[NU + 1, NV + 1];
        for (int i = 0; i <= NU; i++)
        {
            float t = -1f + 2f * i / NU, at = Mathf.Abs(t), tip = 1f - at;
            float a = t * Mathf.PI * 0.43f;
            var d2 = new Vector2(Mathf.Sin(a), -Mathf.Cos(a)); // 0 = 정면(-y)
            float zTop = Mathf.Lerp(mouthZ - 0.035f * k, sideTop, Mathf.SmoothStep(0f, 1f, Mathf.Pow(at, 1.2f)));
            float zBot = Mathf.Lerp(chinZ + 0.05f * k, chinZ - 0.13f * k, Mathf.Pow(tip, 1.3f));
            if (i % 2 == 1 && i != NU / 2) zBot += 0.028f * k * (0.5f + tip); // 털 뭉치
            for (int j = 0; j <= NV; j++)
            {
                float v = j / (float)NV, z = Mathf.Lerp(zTop, zBot, v);
                // 둥근 사각형(초타원) 얼굴 윤곽: 매끈하게. 턱 쪽으로 갈수록 살짝 좁아짐
                float zz = Mathf.Clamp01((z - chinZ) / Mathf.Max(0.01f, sideTop - chinZ));
                float W = e.x * 0.97f * Mathf.Lerp(0.90f, 1f, zz), D = faceD * Mathf.Lerp(0.94f, 1f, zz);
                float sup = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(d2.x) / W, 4f) + Mathf.Pow(Mathf.Abs(d2.y) / D, 4f), 0.25f);
                var dir = new Vector3(d2.x, d2.y, 0);
                var p = new Vector3(c.x, c.y, z) + dir * sup;
                if (z < chinZ) p.x *= 1f - Mathf.Clamp01((chinZ - z) / (0.20f * k)) * 0.55f; // 턱 아래로 갈수록 좁게
                float off = (0.002f + 0.05f * Mathf.Pow(v, 1.15f) * (0.55f + 0.45f * tip)) * k; // 윗가장자리는 피부에 붙음
                outer[i, j] = p + dir * off; inner[i, j] = p - dir * 0.035f * k; dirs[i, j] = dir;
            }
        }
        for (int i = 0; i < NU; i++)
            for (int j = 0; j < NV; j++)
            {
                var o = (dirs[i, j] + dirs[i + 1, j + 1]).normalized;
                bd.Tri(outer[i, j], outer[i + 1, j], outer[i + 1, j + 1], o); bd.Tri(outer[i, j], outer[i + 1, j + 1], outer[i, j + 1], o);
                bd.Tri(inner[i, j], inner[i + 1, j + 1], inner[i + 1, j], -o); bd.Tri(inner[i, j], inner[i, j + 1], inner[i + 1, j + 1], -o);
            }
        for (int i = 0; i < NU; i++)
        {   // 위·아래 가장자리 닫기
            bd.Tri(outer[i, 0], inner[i, 0], inner[i + 1, 0], Vector3.forward); bd.Tri(outer[i, 0], inner[i + 1, 0], outer[i + 1, 0], Vector3.forward);
            bd.Tri(outer[i, NV], outer[i + 1, NV], inner[i + 1, NV], Vector3.back); bd.Tri(outer[i, NV], inner[i + 1, NV], inner[i, NV], Vector3.back);
        }
        for (int j = 0; j < NV; j++)
            foreach (int i in new[] { 0, NU })
            {   // 양 옆(구레나룻 끝) 닫기
                var side = i == 0 ? Vector3.left : Vector3.right;
                bd.Tri(outer[i, j], inner[i, j], inner[i, j + 1], side); bd.Tri(outer[i, j], inner[i, j + 1], outer[i, j + 1], side);
            }

        // 콧수염
        float mz = mouthZ + 0.03f * k;
        float fy = hb.min.y;
        foreach (var sx in new[] { -1f, 1f })
        {
            ms.Ellipsoid(new Vector3(sx * 0.062f * k, fy - 0.014f * k, mz), new Vector3(0.068f, 0.024f, 0.028f) * k, 8, 5, null, Quaternion.Euler(0, sx * 22f, 0));
            ms.Ellipsoid(new Vector3(sx * 0.125f * k, fy - 0.004f * k, mz - 0.03f * k), new Vector3(0.028f, 0.018f, 0.03f) * k, 6, 4, null, Quaternion.Euler(0, sx * 50f, 0));
        }
    }

    // 몸 소품 (루트 좌표, 몸 단면에 맞춤)
    static void BuildBodyProps(Recipe r, GameObject g, Frame f)
    {
        string mp = $"{Root}/Meshes/{r.id}_";
        const int N = 20;
        var axis = new Vector3(0, 0, f.zc);

        List<Vector3[]> Rings(float yTop, float yBot, float flare, float clearTop, int count, bool tuck = false)
        {
            var list = new List<Vector3[]>(); float[] prev = null; float[] raw0 = null;
            for (int k = 0; k < count; k++)
            {
                float tt = k / (float)(count - 1);
                float h = Mathf.Lerp(yTop, yBot, tt);
                if (tuck && k == 0) h = yTop + 0.035f;
                var prof = Profile(f, h, N, k == 0 ? 0.015f : 0.05f);
                if (k == 0) raw0 = prof;
                var ring = new Vector3[N]; var cur = new float[N];
                for (int s = 0; s < N; s++)
                {
                    float rad = prof[s] + Mathf.Lerp(clearTop, clearTop + 0.02f, tt) + flare * tt * tt;
                    if (tuck && k == 0) rad = prof[s] * 0.96f;
                    if (tuck && k >= 1) rad = Mathf.Max(rad, raw0[s] + clearTop + 0.004f);
                    if (prev != null && !(tuck && k == 1)) rad = Mathf.Max(rad, prev[s] + 0.002f);
                    if (k > 0) rad += (s % 2 == 0 ? 0.006f : -0.004f) * tt; // 주름
                    cur[s] = rad;
                    float a = 2 * Mathf.PI * s / N;
                    ring[s] = new Vector3(Mathf.Sin(a) * rad, h, f.zc + Mathf.Cos(a) * rad);
                }
                // 다리 사이 오목한 곳 메우기: 볼록하게
                for (int it = 0; it < 2; it++) for (int s = 0; s < N; s++) cur[s] = Mathf.Max(cur[s], (cur[(s + 1) % N] + cur[(s + N - 1) % N]) * 0.5f);
                for (int s = 0; s < N; s++) { float a = 2 * Mathf.PI * s / N; ring[s] = new Vector3(Mathf.Sin(a) * cur[s], h, f.zc + Mathf.Cos(a) * cur[s]); }
                prev = cur; list.Add(ring);
            }
            return list;
        }

        Vector3[] Offset(Vector3[] ring, float d, float dy = 0)
        {
            var o = new Vector3[ring.Length];
            for (int s = 0; s < ring.Length; s++) { var dir = ring[s] - new Vector3(0, ring[s].y, f.zc); dir.y = 0; o[s] = ring[s] + dir.normalized * d + Vector3.up * dy; }
            return o;
        }

        // ---- 매끈한 옷: 높이마다 몸 단면을 앞·뒤가 다른 타원으로 맞추고 48조각으로 둥글게
        const int SEG = 48;
        float armX = 0f;
        Vector3 Axes(float h)
        {
            var prof = Profile(f, h, 24, 0.035f, armX);
            float rx = 0.05f, rf = 0.05f, rb = 0.05f;
            for (int q = 0; q < 24; q++)
            {
                float an = 2 * Mathf.PI * q / 24, sn = Mathf.Sin(an), cs = Mathf.Cos(an);
                rx = Mathf.Max(rx, prof[q] * Mathf.Abs(sn));
                if (cs > 0) rf = Mathf.Max(rf, prof[q] * cs); else rb = Mathf.Max(rb, -prof[q] * cs);
            }
            float m = (rx + (rf + rb) * 0.5f) * 0.5f; // 원에 가깝게 (몸보다 안으로는 안 들어감)
            return new Vector3(Mathf.Max(rx, Mathf.Lerp(rx, m, 0.4f)), Mathf.Max(rf, Mathf.Lerp(rf, m, 0.4f)), Mathf.Max(rb, Mathf.Lerp(rb, m, 0.4f)));
        }
        Vector3 Pt(Vector3 ax, float add, float th, float h)
        {
            float cs = Mathf.Cos(th);
            return new Vector3(Mathf.Sin(th) * (ax.x + add), h, f.zc + cs * ((cs >= 0 ? ax.y : ax.z) + add));
        }
        List<Vector3[]> Garment(float yTop, float yBot, float flare, float clear, int rows, int folds, float foldAmp, bool tuck,
            float th0 = 0f, float th1 = 2 * Mathf.PI, int segs = SEG, bool closed = true, bool grow = true)
        {
            var axes = new Vector3[rows]; var hs = new float[rows];
            for (int k = 0; k < rows; k++) { hs[k] = Mathf.Lerp(yTop, yBot, k / (float)(rows - 1)); axes[k] = Axes(Mathf.Max(hs[k], 0.12f)); }
            if (grow) for (int k = 1; k < rows; k++) axes[k] = Vector3.Max(axes[k], axes[k - 1]); // 아래로 오므라들지 않게
            for (int it = 0; it < 3; it++) for (int k = 1; k < rows - 1; k++) axes[k] = Vector3.Max(axes[k], (axes[k - 1] + axes[k + 1]) * 0.5f); // 옆선을 매끈하게
            var list = new List<Vector3[]>();
            int len = closed ? segs : segs + 1;
            if (tuck)
            {   // 첫 줄은 몸 안쪽에 숨겨 이음새가 안 보이게
                var r0 = new Vector3[len]; var ax0 = Axes(yTop + 0.035f) * 0.94f;
                for (int q = 0; q < len; q++) r0[q] = Pt(ax0, 0, Mathf.Lerp(th0, th1, q / (float)segs), yTop + 0.035f);
                list.Add(r0);
            }
            for (int k = 0; k < rows; k++)
            {
                float v = k / (float)(rows - 1);
                var ring = new Vector3[len];
                for (int q = 0; q < len; q++)
                {
                    float th = Mathf.Lerp(th0, th1, q / (float)segs);
                    float fold = foldAmp * Mathf.Pow(v, 1.3f) * Mathf.Cos(th * folds);            // 부드러운 물결 주름
                    float add = clear + 0.01f * v + flare * Mathf.Pow(v, 1.6f) + fold;
                    float h = hs[k] + (k == rows - 1 ? foldAmp * 0.5f * Mathf.Cos(th * folds) : 0f); // 밑단도 살짝 물결
                    ring[q] = Pt(axes[k], add, th, h);
                }
                list.Add(ring);
            }
            return list;
        }
        Vector3 Out(Vector3 pnt) { var d = pnt - new Vector3(0, pnt.y, f.zc); d.y = 0; return d.normalized; }
        List<Vector3[]> Roll(Vector3[] edge, float up, float outw)
        {   // 둥글게 말린 단 (3줄)
            int n2 = edge.Length; var a1 = new Vector3[n2]; var a2 = new Vector3[n2]; var a3 = new Vector3[n2];
            for (int q = 0; q < n2; q++) { var d = Out(edge[q]); a1[q] = edge[q] + d * outw * 0.6f + Vector3.up * up; a2[q] = edge[q] + d * outw * 1.5f + Vector3.up * up * 0.5f; a3[q] = edge[q] + d * outw * 0.6f - Vector3.up * 0.003f; }
            return new List<Vector3[]> { a1, a2, a3 };
        }
        Vector3[] At(List<Vector3[]> rings, float yy)
        {
            for (int k = 0; k < rings.Count - 1; k++)
                if (rings[k][0].y >= yy && rings[k + 1][0].y <= yy)
                {
                    float u = (rings[k][0].y - yy) / Mathf.Max(1e-4f, rings[k][0].y - rings[k + 1][0].y);
                    var o = new Vector3[rings[k].Length]; for (int q = 0; q < o.Length; q++) o[q] = Vector3.Lerp(rings[k][q], rings[k + 1][q], u); return o;
                }
            return rings[rings.Count - 1];
        }
        Vector3[] Push(Vector3[] ring, float d) { var o = new Vector3[ring.Length]; for (int q = 0; q < o.Length; q++) o[q] = ring[q] + Out(ring[q]) * d; return o; }
        Vector3 BP(string n) { var t = Bone(g, n); return t ? g.transform.InverseTransformPoint(t.position) : Vector3.zero; }
        string Fab(Color c) => r.noble ? "velvet" : "wool";

        if (r.skirt.a > 0)
        {
            var rings = Garment(f.waistY + 0.05f, r.skirtBottom, r.skirtFlare, 0.012f, 12, r.noble ? 10 : 8, r.noble ? 0.010f : 0.008f, true);
            var mb = new MB(); mb.Bands(rings, axis, true);
            PartOnBone(g, f.pelvis, "Skirt", mb, r.skirt, mp + "Skirt.asset", Fab(r.skirt));
            if (r.skirtHem.a > 0)
            {
                var hem = new MB(); hem.Bands(Roll(rings[rings.Count - 1], 0.03f, 0.006f), axis, true);
                PartOnBone(g, f.pelvis, "SkirtHem", hem, r.skirtHem, mp + "SkirtHem.asset", r.skirtHem == Gold ? "metal" : Fab(r.skirtHem));
            }
            if (r.apron.a > 0)
            {
                float apBot = Mathf.Max(r.skirtBottom + 0.10f, f.kneeY - 0.04f);
                var ap = Garment(f.waistY + 0.045f, apBot, r.skirtFlare * 0.8f, 0.026f, 9, 5, 0.004f, false, -0.85f, 0.85f, 18, false);
                var am = new MB(); am.Bands(ap, axis, false);
                PartOnBone(g, f.pelvis, "Apron", am, r.apron, mp + "Apron.asset", "linen");
                var tie = new MB(); var tr0 = Garment(f.waistY + 0.062f, f.waistY + 0.040f, 0f, 0.020f, 2, 1, 0f, false);
                tie.Bands(new List<Vector3[]> { tr0[0], Push(At(tr0, (f.waistY + 0.051f)), 0.004f), tr0[1] }, axis, true);
                PartOnBone(g, f.pelvis, "ApronTie", tie, Shade2(r.apron, 0.95f), mp + "ApronTie.asset", "linen");
            }
        }

        if (r.tunicHem.a > 0)
        {
            float tTop = r.tunicFromWaist ? f.waistY - 0.01f : f.waistY + 0.09f;
            var rings = Garment(tTop, r.tunicBottom, r.tunicFlare, 0.010f, 10, 7, 0.006f, true);
            var mb = new MB(); mb.Bands(rings, axis, true);
            PartOnBone(g, f.pelvis, "TunicHem", mb, r.tunicHem, mp + "TunicHem.asset", Fab(r.tunicHem));
            if (r.tunicHemTrim.a > 0)
            {
                var tr = new MB(); tr.Bands(Roll(rings[rings.Count - 1], 0.028f, 0.005f), axis, true);
                PartOnBone(g, f.pelvis, "TunicHemTrim", tr, r.tunicHemTrim, mp + "TunicHemTrim.asset", r.tunicHemTrim == Gold ? "metal" : "velvet");
            }
            if (r.belt.a > 0)
            {   // 자락 위에 두르는 둥근 허리띠
                var b0 = Push(At(rings, f.waistY + 0.016f), 0.005f); var b1 = Push(At(rings, f.waistY), 0.010f); var b2 = Push(At(rings, f.waistY - 0.016f), 0.005f);
                var bm = new MB(); bm.Bands(new List<Vector3[]> { b0, b1, b2 }, axis, true);
                string bk = r.belt == Gold ? "metal" : r.belt == Rope ? "straw" : "leather";
                PartOnBone(g, f.pelvis, "Belt", bm, r.belt, mp + "Belt.asset", bk);
                var bu = new MB(); bu.Ellipsoid(b1[0] + new Vector3(0, 0, 0.006f), new Vector3(0.028f, 0.022f, 0.010f), 12, 8);
                PartOnBone(g, f.pelvis, "Buckle", bu, r.buckle, mp + "Buckle.asset", r.buckle == Rope ? "straw" : "metal");
            }
        }

        if (r.cape.a > 0)
        {   // 등 뒤 망토 (매끈한 판)
            var cp = Garment(f.shoulderY + 0.02f, 0.30f, 0.05f, 0.035f, 9, 6, 0.010f, false, Mathf.PI - 1.25f, Mathf.PI + 1.25f, 24, false);
            var mb = new MB(); mb.Bands(cp, axis, false);
            PartOnBone(g, f.spine, "Cape", mb, r.cape, mp + "Cape.asset", "velvet");
        }

        if (r.top == Top.Plate)
        {
            Color st = r.armor, dk = Shade2(r.armor, 0.62f);
            // 몸 표면을 법선 방향으로 부풀린 판금 껍데기 (몸 모양에 딱 맞음)
            MB Shell(System.Func<int, bool> sel, float off)
            {
                var acc = new Dictionary<Vector3Int, Vector3>();
                Vector3Int K(Vector3 pp) => new Vector3Int(Mathf.RoundToInt(pp.x * 5000), Mathf.RoundToInt(pp.y * 5000), Mathf.RoundToInt(pp.z * 5000));
                for (int i = 0; i < f.tri.Length; i += 3)
                {
                    if (!sel(i)) continue;
                    for (int j = 0; j < 3; j++) { int vi = f.tri[i + j]; var k = K(f.pos[vi]); acc[k] = (acc.TryGetValue(k, out var s0) ? s0 : Vector3.zero) + f.nrm[vi]; }
                }
                var mbs = new MB();
                Vector3 Pp(int vi) => f.pos[vi] + acc[K(f.pos[vi])].normalized * off;
                for (int i = 0; i < f.tri.Length; i += 3)
                {
                    if (!sel(i)) continue;
                    int a0 = f.tri[i], a1 = f.tri[i + 1], a2 = f.tri[i + 2];
                    mbs.Tri(Pp(a0), Pp(a1), Pp(a2), f.nrm[a0] + f.nrm[a1] + f.nrm[a2]);
                }
                return mbs;
            }
            bool All(int i, System.Func<int, bool> ok) => ok(f.tri[i]) && ok(f.tri[i + 1]) && ok(f.tri[i + 2]);
            float Cy(int i) => (f.pos[f.tri[i]].y + f.pos[f.tri[i + 1]].y + f.pos[f.tri[i + 2]].y) / 3f;
            float shX = Mathf.Abs(f.shoulderL.x);
            // 흉갑: 몸통 + 어깨 안쪽, 허리까지
            var cm = Shell(i => Cy(i) > f.waistY - 0.05f && All(i, vi => f.reg[vi] == Region.Torso || f.reg[vi] == Region.Hips || (f.reg[vi] == Region.UpperArm && Mathf.Abs(f.pos[vi].x) < shX * 0.9f)), 0.022f);
            PartOnBone(g, f.spine, "Cuirass", cm, st, mp + "Cuirass.asset", "metal");
            // 허리 판 (폴드): 허리 아래~엉덩이
            var fm = Shell(i => Cy(i) <= f.waistY - 0.03f && Cy(i) > f.hipY - 0.10f && All(i, vi => f.reg[vi] == Region.Hips || f.reg[vi] == Region.Torso), 0.030f);
            PartOnBone(g, f.pelvis, "Fauld", fm, Shade2(st, 0.94f), mp + "Fauld.asset", "metal");
            var np = BP("Bip001 Neck");
            // 목 가리개 (고짓)
            var gr = new List<Vector3[]>();
            foreach (var (yy, rr) in new[] { (f.shoulderY + 0.035f, 0.165f), (f.shoulderY + 0.08f, 0.13f), (f.shoulderY + 0.125f, 0.11f) })
            {
                var ring = new Vector3[SEG];
                for (int q = 0; q < SEG; q++) { float th = 2 * Mathf.PI * q / SEG; ring[q] = new Vector3(Mathf.Sin(th) * rr, yy, np.z + Mathf.Cos(th) * rr * 0.92f); }
                gr.Insert(0, ring);
            }
            var gm = new MB(); gm.Bands(gr, axis, true);
            PartOnBone(g, f.spine, "Gorget", gm, dk, mp + "Gorget.asset", "metal");

            float LimbR(Vector3 a0, Vector3 b0, bool arm)
            {
                float best = 0.03f; var d = b0 - a0;
                for (int i = 0; i < f.pos.Length; i++)
                {
                    var rg = f.reg[i];
                    if (arm ? !(rg == Region.UpperArm || rg == Region.Forearm) : rg != Region.Leg) continue;
                    var pp = f.pos[i]; if (Mathf.Sign(pp.x) != Mathf.Sign(a0.x)) continue;
                    float tq = Vector3.Dot(pp - a0, d) / d.sqrMagnitude; if (tq < 0.15f || tq > 0.85f) continue;
                    best = Mathf.Max(best, Vector3.Distance(pp, a0 + d * tq));
                }
                return best;
            }
            foreach (var side in new[] { "L", "R" })
            {
                var sh = BP($"Bip001 {side} UpperArm"); var el = BP($"Bip001 {side} Forearm"); var wr = BP($"Bip001 {side} Hand");
                var th = BP($"Bip001 {side} Thigh"); var kn = BP($"Bip001 {side} Calf"); var an = BP($"Bip001 {side} Foot");
                var bU = Bone(g, $"Bip001 {side} UpperArm"); var bF = Bone(g, $"Bip001 {side} Forearm"); var bT = Bone(g, $"Bip001 {side} Thigh"); var bC = Bone(g, $"Bip001 {side} Calf");
                float rU = LimbR(sh, el, true) + 0.014f, rF = LimbR(el, wr, true) + 0.012f, rT = LimbR(th, kn, false) + 0.014f, rC = LimbR(kn, an, false) + 0.012f;
                float sx = Mathf.Sign(sh.x);
                // 어깨 (폴드론): 어깨~위팔 윗부분을 부풀린 껍데기 2겹
                var dUE = el - sh;
                float Ta(int vi) => Vector3.Dot(f.pos[vi] - sh, dUE) / dUE.sqrMagnitude;
                var pa = Shell(i => All(i, vi => (f.reg[vi] == Region.UpperArm || f.reg[vi] == Region.Torso) && Mathf.Sign(f.pos[vi].x) == sx && Mathf.Abs(f.pos[vi].x) > shX * 0.62f && Ta(vi) < 0.45f && f.pos[vi].y > sh.y - 0.10f), 0.036f);
                PartOnBone(g, bU, "Pauldron_" + side, pa, st, mp + "Pauldron_" + side + ".asset", "metal");
                var pb = Shell(i => All(i, vi => f.reg[vi] == Region.UpperArm && Mathf.Sign(f.pos[vi].x) == sx && Ta(vi) > 0.15f && Ta(vi) < 0.55f), 0.026f);
                PartOnBone(g, bU, "PauldronLame_" + side, pb, Shade2(st, 0.9f), mp + "PauldronLame_" + side + ".asset", "metal");
                // 위팔·아래팔 (리어브레이스·뱀브레이스) + 팔꿈치 (쿠터)
                var ra = new MB(); ra.Tube(sh + (el - sh) * 0.30f, el - (el - sh) * 0.06f, rU, rU * 0.94f, 20);
                PartOnBone(g, bU, "Rerebrace_" + side, ra, st, mp + "Rerebrace_" + side + ".asset", "metal");
                var va = new MB(); va.Tube(el + (wr - el) * 0.10f, wr - (wr - el) * 0.10f, rF * 1.04f, rF * 0.90f, 20);
                PartOnBone(g, bF, "Vambrace_" + side, va, st, mp + "Vambrace_" + side + ".asset", "metal");
                var co = new MB(); co.Ellipsoid(el + new Vector3(0, 0, -rF * 0.35f), new Vector3(rF * 0.75f, rF * 0.75f, rF * 0.55f), 16, 10, u => u.z < 0.1f);
                PartOnBone(g, bF, "Couter_" + side, co, dk, mp + "Couter_" + side + ".asset", "metal");
                // 허벅지·정강이 (퀴스·그리브) + 무릎 (폴레인)
                var cs2 = new MB(); cs2.Tube(th + (kn - th) * 0.35f, kn + (th - kn) * 0.10f, rT * 1.02f, rT * 0.92f, 20);
                PartOnBone(g, bT, "Cuisse_" + side, cs2, st, mp + "Cuisse_" + side + ".asset", "metal");
                var gv = new MB(); gv.Tube(kn + (an - kn) * 0.12f, an + (kn - an) * 0.18f, rC * 1.04f, rC * 0.88f, 20);
                PartOnBone(g, bC, "Greave_" + side, gv, st, mp + "Greave_" + side + ".asset", "metal");
                var po = new MB(); po.Ellipsoid(kn + new Vector3(0, 0, rC * 0.3f), new Vector3(rC * 0.8f, rC * 0.85f, rC * 0.6f), 16, 10, u => u.z > 0.0f);
                PartOnBone(g, bC, "Poleyn_" + side, po, dk, mp + "Poleyn_" + side + ".asset", "metal");
            }
        }

        if (r.halberd)
        {   // 미늘창: 나무 자루 + 도끼날 + 창끝
            var hp = f.handR;
            var a0 = new Vector3(hp.x + 0.02f, 0.02f, hp.z + 0.10f); var b0 = new Vector3(hp.x, hp.y + 1.05f, hp.z + 0.03f);
            var dir = (b0 - a0).normalized;
            var sm = new MB(); sm.Cylinder(a0, b0, 0.018f, 0.016f, 12);
            PartOnBone(g, f.handBoneR, "HalberdShaft", sm, Wood, mp + "HalberdShaft.asset", "wood");
            var hm = new MB();
            hm.Ellipsoid(b0 - dir * 0.10f + new Vector3(0, 0, 0.075f), new Vector3(0.010f, 0.11f, 0.085f), 14, 10);
            hm.Ellipsoid(b0 - dir * 0.10f + new Vector3(0, 0, -0.05f), new Vector3(0.008f, 0.025f, 0.05f), 10, 6);
            hm.Cylinder(b0, b0 + dir * 0.20f, 0.022f, 0.002f, 10);
            hm.Cylinder(b0 - dir * 0.20f, b0, 0.022f, 0.022f, 10);
            PartOnBone(g, f.handBoneR, "HalberdHead", hm, Steel, mp + "HalberdHead.asset", "metal");
        }

        if (r.sword)
        {   // 왼쪽 허리의 칼집 + 손잡이
            var a0 = new Vector3(-0.25f, f.hipY - 0.01f, f.zc + 0.03f); var b0 = a0 + new Vector3(-0.03f, -0.30f, -0.14f);
            var sc = new MB(); sc.Cylinder(a0, b0, 0.024f, 0.018f, 12);
            PartOnBone(g, f.pelvis, "Scabbard", sc, DarkLeather, mp + "Scabbard.asset", "leather");
            var up = (a0 - b0).normalized;
            var hi = new MB();
            hi.Cylinder(a0 + Vector3.forward * -0.07f, a0 + Vector3.forward * 0.07f, 0.011f, 0.011f, 8);
            hi.Ellipsoid(a0 + up * 0.13f, new Vector3(0.022f, 0.022f, 0.022f), 10, 7);
            PartOnBone(g, f.pelvis, "SwordGuard", hi, Gold, mp + "SwordGuard.asset", "metal");
            var gp = new MB(); gp.Cylinder(a0, a0 + up * 0.12f, 0.013f, 0.012f, 10);
            PartOnBone(g, f.pelvis, "SwordGrip", gp, DarkLeather, mp + "SwordGrip.asset", "leather");
        }

        if (r.cane)
        {
            var hp = f.handR; var mb = new MB();
            var a = new Vector3(hp.x + 0.03f, 0.0f, hp.z + 0.12f); var b = new Vector3(hp.x + 0.01f, hp.y + 0.03f, hp.z + 0.05f);
            mb.Cylinder(a, b, 0.016f, 0.018f, 10);
            PartOnBone(g, f.handBoneR, "Cane", mb, Wood, mp + "Cane.asset", "wood");
            var top = new MB(); top.Ellipsoid(b + new Vector3(0, 0.02f, 0), new Vector3(0.026f, 0.022f, 0.026f), 12, 8);
            PartOnBone(g, f.handBoneR, "CaneTop", top, r.caneTop.a > 0 ? r.caneTop : Shade2(Wood, 0.8f), mp + "CaneTop.asset", r.caneTop == Gold ? "metal" : "wood");
        }
    }

    // ---------------------------------------------------------------- 에셋 저장
    static Mesh SaveMesh(Mesh m, string path)
    {
        var ex = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (ex)
        {
            ex.Clear(); ex.SetVertices(m.vertices); ex.SetNormals(m.normals);
            if (m.uv != null && m.uv.Length == m.vertexCount) ex.SetUVs(0, m.uv);
            ex.SetTriangles(m.triangles, 0); ex.RecalculateBounds(); ex.name = m.name;
            EditorUtility.SetDirty(ex); Object.DestroyImmediate(m); return ex;
        }
        AssetDatabase.CreateAsset(m, path); return m;
    }

    static readonly Dictionary<string, Material> propMats = new Dictionary<string, Material>();
    static Material PropMat(Color c, bool metal) => PropMat(c, metal ? "metal" : "linen");
    static Material PropMat(Color c, string kind)
    {
        string key = ColorUtility.ToHtmlStringRGB(c) + "_" + kind;
        if (propMats.TryGetValue(key, out var m) && m) return m;
        var (alb, nrm, bump) = DetailTex(kind);
        float smooth = kind == "metal" ? 0.62f : kind == "velvet" ? 0.22f : kind == "leather" ? 0.32f : kind == "hair" ? 0.28f : kind == "wood" ? 0.25f : kind == "straw" ? 0.12f : 0.06f;
        m = LitMat($"{Root}/Materials/Props/M_VP_{key}.mat", c, alb, true, smooth, kind == "metal" ? 0.65f : 0f);
        m.SetTexture("_BumpMap", nrm); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(m);
        propMats[key] = m; return m;
    }

    // ---------------------------------------------------------------- 재질 상세 텍스처 (반복 무늬 + 높이 → 노멀맵)
    static readonly Dictionary<string, (Texture2D, Texture2D, float)> detailTex = new Dictionary<string, (Texture2D, Texture2D, float)>();
    static float Fr(float v) => v - Mathf.Floor(v);
    // 이어 붙여도 이음새가 없는 노이즈 (x, y 는 0~1)
    static float TN(float x, float y, float fx, float fy, float seed)
    {
        float S = 100f + seed * 7.13f, T = 200f + seed * 3.71f;
        float a = Mathf.PerlinNoise(x * fx + S, y * fy + T), b = Mathf.PerlinNoise((x - 1) * fx + S, y * fy + T);
        float c = Mathf.PerlinNoise(x * fx + S, (y - 1) * fy + T), d = Mathf.PerlinNoise((x - 1) * fx + S, (y - 1) * fy + T);
        return Mathf.Lerp(Mathf.Lerp(a, b, x), Mathf.Lerp(c, d, x), y);
    }
    static (Texture2D, Texture2D, float) DetailTex(string kind)
    {
        if (detailTex.TryGetValue(kind, out var cached) && cached.Item1) return cached;
        string dir = Root + "/Textures/Detail"; Ensure(dir);
        string pa = $"{dir}/T_VD_{kind}.png", pn = $"{dir}/T_VD_{kind}_N.png";
        float bump = kind == "metal" ? 0.35f : kind == "velvet" ? 0.3f : kind == "hair" ? 0.6f : 0.9f;
        if (!File.Exists(pa) || !File.Exists(pn))
        {
            const int R = 512; var alb = new float[R * R]; var hgt = new float[R * R]; float sum = 0;
            for (int j = 0; j < R; j++)
                for (int i = 0; i < R; i++)
                {
                    float x = i / (float)R, y = j / (float)R, a, h;
                    switch (kind)
                    {
                        case "linen":
                            {   // 평직: 날실·씨실이 번갈아 위로
                                float F = 48, fx = x * F, fy = y * F; bool over = (((int)fx + (int)fy) & 1) == 0;
                                float th = over ? Mathf.Sin(Fr(fx) * Mathf.PI) : Mathf.Sin(Fr(fy) * Mathf.PI);
                                float n = TN(x, y, 8, 8, 1), fine = TN(x, y, 96, 96, 2);
                                h = th * 0.8f + n * 0.2f; a = 0.80f + 0.12f * th + 0.10f * (n - 0.5f) + 0.06f * (fine - 0.5f); break;
                            }
                        case "wool":
                            {   // 능직(사선) + 보풀
                                float F = 36, band = Fr((x + y) * F * 0.5f), th = Mathf.Sin(band * Mathf.PI);
                                float fuzz = TN(x, y, 120, 120, 3), n = TN(x, y, 6, 6, 4);
                                h = th * 0.6f + fuzz * 0.4f; a = 0.78f + 0.12f * th + 0.12f * (fuzz - 0.5f) + 0.10f * (n - 0.5f); break;
                            }
                        case "velvet":
                            {   // 부드럽고 은은한 결
                                float n = TN(x, y, 5, 5, 5), n2 = TN(x, y, 40, 40, 6);
                                h = n * 0.5f + n2 * 0.2f; a = 0.90f + 0.14f * (n - 0.5f) + 0.05f * (n2 - 0.5f); break;
                            }
                        case "leather":
                            {   // 잔주름 + 모공
                                float cr = Mathf.Abs(TN(x, y, 22, 22, 7) - 0.5f) * 2f, cr2 = Mathf.Abs(TN(x, y, 55, 55, 8) - 0.5f) * 2f, n = TN(x, y, 4, 4, 9);
                                h = 0.5f * cr + 0.3f * cr2 + 0.2f * n; a = 0.80f + 0.12f * cr + 0.06f * cr2 + 0.10f * (n - 0.5f); break;
                            }
                        case "metal":
                            {   // 가로로 쓸린 결 + 드문 흠집
                                float st = TN(x, y, 2, 160, 10), n = TN(x, y, 6, 6, 11), sc = TN(x, y, 30, 30, 12);
                                float scratch = sc > 0.72f ? (sc - 0.72f) * 3f : 0f;
                                h = st * 0.6f + scratch * 0.4f; a = 0.88f + 0.10f * (st - 0.5f) + 0.06f * (n - 0.5f) - 0.15f * scratch; break;
                            }
                        case "straw":
                            {   // 엮은 밀짚 띠 + 섬유 줄
                                float F = 14, fx = x * F, fy = y * F; bool over = (((int)fx + (int)fy) & 1) == 0;
                                float th = over ? Mathf.Sin(Fr(fx) * Mathf.PI) : Mathf.Sin(Fr(fy) * Mathf.PI);
                                float fib = over ? TN(x, y, 3, 160, 13) : TN(x, y, 160, 3, 14);
                                h = th * 0.7f + fib * 0.3f; a = 0.72f + 0.20f * th + 0.12f * (fib - 0.5f); break;
                            }
                        case "hair":
                            {   // 머리카락 가닥
                                float st = TN(x, y, 140, 3, 15), st2 = TN(x, y, 60, 2, 16);
                                h = st * 0.7f + st2 * 0.3f; a = 0.74f + 0.30f * (st - 0.5f) + 0.18f * (st2 - 0.5f) + 0.1f; break;
                            }
                        default: // wood
                            {   // 나뭇결
                                float v = Fr(y * 8f + TN(x, y, 2, 4, 17) * 2.5f), ring = Mathf.SmoothStep(0, 1, Mathf.Abs(v - 0.5f) * 2f);
                                float fib = TN(x, y, 3, 90, 18);
                                h = ring * 0.4f + fib * 0.6f; a = 0.74f + 0.18f * ring + 0.10f * (fib - 0.5f); break;
                            }
                    }
                    alb[j * R + i] = a; hgt[j * R + i] = Mathf.Clamp01(h); sum += a;
                }
            float k = 0.97f / (sum / (R * R)); // 평균 밝기를 0.97로 맞춤 (색이 어두워지지 않게)
            var ta = new Texture2D(R, R, TextureFormat.RGB24, false); var th2 = new Texture2D(R, R, TextureFormat.RGB24, false);
            var ca = new Color[R * R]; var ch = new Color[R * R];
            for (int q = 0; q < ca.Length; q++) { float v = Mathf.Clamp01(alb[q] * k); ca[q] = new Color(v, v, v); ch[q] = new Color(hgt[q], hgt[q], hgt[q]); }
            ta.SetPixels(ca); th2.SetPixels(ch); ta.Apply(); th2.Apply();
            File.WriteAllBytes(pa, ta.EncodeToPNG()); File.WriteAllBytes(pn, th2.EncodeToPNG());
            Object.DestroyImmediate(ta); Object.DestroyImmediate(th2);
            AssetDatabase.ImportAsset(pa); AssetDatabase.ImportAsset(pn);
            var ia = (TextureImporter)AssetImporter.GetAtPath(pa); ia.wrapMode = TextureWrapMode.Repeat; ia.mipmapEnabled = true; ia.anisoLevel = 4; ia.SaveAndReimport();
            var inn = (TextureImporter)AssetImporter.GetAtPath(pn); inn.textureType = TextureImporterType.NormalMap; inn.convertToNormalmap = true;
            inn.heightmapScale = kind == "metal" ? 0.05f : kind == "velvet" ? 0.04f : 0.12f; inn.normalmapFilter = TextureImporterNormalFilter.Sobel;
            inn.wrapMode = TextureWrapMode.Repeat; inn.anisoLevel = 4; inn.SaveAndReimport();
        }
        var res = (AssetDatabase.LoadAssetAtPath<Texture2D>(pa), AssetDatabase.LoadAssetAtPath<Texture2D>(pn), bump);
        detailTex[kind] = res; return res;
    }

    static Material LitMat(string path, Color c, Texture tex, bool twoSided, float smooth, float metal)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = !m;
        if (isNew) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        if (tex) m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        m.SetFloat("_Cull", twoSided ? 0 : 2);
        m.doubleSidedGI = twoSided;
        if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
        return m;
    }

    static void Ensure(string path)
    {
        var parts = path.Split('/'); string cur = parts[0];
        for (int i = 1; i < parts.Length; i++) { string nx = cur + "/" + parts[i]; if (!AssetDatabase.IsValidFolder(nx)) AssetDatabase.CreateFolder(cur, parts[i]); cur = nx; }
    }

    // ---------------------------------------------------------------- 씬 배치 (저장은 하지 않음)
    public static void PlaceLineup()
    {
        var scene = EditorSceneManager.GetActiveScene();
        foreach (var go in scene.GetRootGameObjects().Where(o => o.name == LineupName).ToList()) Object.DestroyImmediate(go);
        var root = new GameObject(LineupName);
        var area = new Vector3(-12.3f, 0f, -42.6f);   // 돌아다니는 구역 중심 (전시 줄 바로 뒤 빈 바닥)
        var areaSize = new Vector2(12f, 7f);
        var list = Recipes();
        float gap = 1.1f, x0 = -12.3f - (list.Count - 1) * gap * 0.5f;
        int i = 0;
        foreach (var r in list)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/P_V_{r.id}.prefab");
            if (!pf) continue;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf, root.transform);
            inst.transform.position = new Vector3(x0 + i * gap, 0, -38.6f);   // 처음엔 전시 줄에 서 있음
            inst.transform.rotation = Quaternion.Euler(0, 150, 0);
            var beh = inst.GetComponent<VillagerBehaviour>();
            if (beh) { beh.areaCenter = area; beh.areaSize = areaSize; }
            i++;
        }
        // 구역 표시 (에디터에서만 보이는 빈 오브젝트)
        var zone = new GameObject("WanderZone (돌아다니는 구역 12x7m)");
        zone.transform.SetParent(root.transform, false); zone.transform.position = area;
        EditorSceneManager.MarkSceneDirty(scene);
    }

    // ---------------------------------------------------------------- 확인용 렌더 (Play 없이)
    public static void RenderCheck(string folder, float yaw, string file, float camY, float lookY, float fov, int from = 0, int count = 99)
    {
        Directory.CreateDirectory(folder);
        var root = new GameObject("__villager_shot"); root.transform.position = new Vector3(0, -800, 0);
        try
        {
            var lg = new GameObject("L"); lg.transform.SetParent(root.transform, false); var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.25f; lg.transform.rotation = Quaternion.Euler(35, 160, 0);
            var lg2 = new GameObject("L2"); lg2.transform.SetParent(root.transform, false); var l2 = lg2.AddComponent<Light>(); l2.type = LightType.Directional; l2.intensity = 0.45f; lg2.transform.rotation = Quaternion.Euler(20, -30, 0);
            var cg = new GameObject("C"); cg.transform.SetParent(root.transform, false); var cam = cg.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.56f, 0.6f); cam.fieldOfView = fov; cam.nearClipPlane = 0.05f;
            var list = Recipes().Skip(from).Take(count).ToList();
            float gap = 1.05f; int i = 0;
            foreach (var r in list)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/P_V_{r.id}.prefab"); if (!pf) continue;
                var gi = (GameObject)PrefabUtility.InstantiatePrefab(pf); gi.transform.SetParent(root.transform, false);
                gi.transform.localPosition = new Vector3((i - (list.Count - 1) * 0.5f) * gap, 0, 0); gi.transform.localRotation = Quaternion.Euler(0, yaw, 0); i++;
            }
            int W = 1800, H = 760;
            var rt = new RenderTexture(W, H, 24); cam.targetTexture = rt;
            float dist = (list.Count * gap * 0.5f + 0.6f) / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) / ((float)W / H);
            cg.transform.position = root.transform.position + new Vector3(0, camY, -Mathf.Max(dist, 3f));
            cg.transform.LookAt(root.transform.position + new Vector3(0, lookY, 0));
            cam.Render();
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(); RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(folder, file), tex.EncodeToPNG());
            cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        }
        finally { Object.DestroyImmediate(root); }
    }
}
