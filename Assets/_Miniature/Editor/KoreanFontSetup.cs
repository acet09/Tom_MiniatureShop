using System.Collections.Generic;
using System.IO;
using System.Linq;
using Miniature;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRPark;

/// <summary>
/// G마켓 산스 폰트 적용: 프로젝트 어디에든 GmarketSans*.ttf/otf 를 넣고 메뉴 실행
/// → Resources/Fonts 로 복사 → 씬·프리팹의 모든 TextMesh 글꼴 교체.
/// </summary>
public static class KoreanFontSetup
{
    const string ResDir = "Assets/_Miniature/Resources/Fonts";

    [MenuItem("Tools/Miniature/Apply Korean Font (G마켓 산스)")]
    public static void Apply()
    {
        var all = AssetDatabase.FindAssets("t:Font").Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => Path.GetFileName(p).ToLower().Contains("gmarket") && !p.StartsWith(ResDir)).ToList();
        string Pick(string w) => all.FirstOrDefault(p => Path.GetFileNameWithoutExtension(p).ToLower().Contains(w));
        var medium = Pick("medium") ?? Pick("light") ?? all.FirstOrDefault();
        var bold = Pick("bold");
        if (medium == null && !AssetDatabase.LoadAssetAtPath<Font>(ResDir + "/GmarketSans.ttf") && !AssetDatabase.LoadAssetAtPath<Font>(ResDir + "/GmarketSans.otf"))
        {
            EditorUtility.DisplayDialog("한글 폰트", "프로젝트에서 G마켓 산스 폰트 파일(GmarketSans*.ttf)을 찾지 못했습니다.\nhttps://corp.gmarket.com/fonts/ 에서 받아 Assets 아래에 넣어 주세요.", "확인");
            return;
        }
        Directory.CreateDirectory(ResDir);
        AssetDatabase.Refresh();
        if (medium != null) Copy(medium, "GmarketSans");
        if (bold != null) Copy(bold, "GmarketSansBold");
        AssetDatabase.Refresh();

        var font = KoreanFontReload();
        if (!font || KoreanFont.IsBuiltin(font)) { Debug.LogError("[Font] 폰트 로드 실패"); return; }

        int n = 0;
        // 씬
        foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(tm.gameObject);
            if (src && TaesinArea.Contains(AssetDatabase.GetAssetPath(src))) continue; // 태신 영역
            if (Swap(tm, font)) n++;
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        // 프리팹
        int pf = 0;
        foreach (var path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Miniature" }).Select(AssetDatabase.GUIDToAssetPath))
        {
            if (TaesinArea.Contains(path)) continue; // 태신 영역은 태신이 직접 (글자는 KoreanFont.Get() 사용)
            var root = PrefabUtility.LoadPrefabContents(path);
            bool changed = false;
            foreach (var tm in root.GetComponentsInChildren<TextMesh>(true)) changed |= Swap(tm, font);
            if (changed) { PrefabUtility.SaveAsPrefabAsset(root, path); pf++; }
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Font] G마켓 산스 적용: 씬 글자 {n}개, 프리팹 {pf}개");
    }

    static void Copy(string src, string name)
    {
        string dst = $"{ResDir}/{name}{Path.GetExtension(src).ToLower()}";
        if (!AssetDatabase.LoadAssetAtPath<Font>(dst)) AssetDatabase.CopyAsset(src, dst);
        var imp = (TrueTypeFontImporter)AssetImporter.GetAtPath(dst);
        imp.fontTextureCase = FontTextureCase.Dynamic;
        imp.includeFontData = true;
        imp.fontRenderingMode = FontRenderingMode.Smooth;
        imp.SaveAndReimport();
    }

    static Font KoreanFontReload()
    {
        foreach (var ext in new[] { ".ttf", ".otf" })
        {
            var f = AssetDatabase.LoadAssetAtPath<Font>(ResDir + "/GmarketSans" + ext);
            if (f) return f;
        }
        return null;
    }

    static bool Swap(TextMesh tm, Font font)
    {
        if (!tm || tm.font == font) return false;
        if (tm.font && !KoreanFont.IsBuiltin(tm.font)) return false; // 일부러 다른 폰트를 쓴 글자는 그대로
        var old = tm.font;
        tm.font = font;
        var mr = tm.GetComponent<MeshRenderer>();
        if (mr)
        {
            var m = mr.sharedMaterial;
            if (!m || (old && m == old.material) || m.name == "Font Material") mr.sharedMaterial = font.material;
            else if (m.HasProperty("_MainTex") || m.HasProperty("_BaseMap"))
            {
                if (!tm.GetComponent<Text3DFix>()) tm.gameObject.AddComponent<Text3DFix>();
            }
        }
        EditorUtility.SetDirty(tm);
        return true;
    }
}
