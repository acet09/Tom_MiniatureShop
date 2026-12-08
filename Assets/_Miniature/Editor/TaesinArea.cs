using UnityEditor;

/// <summary>
/// 태신 영역 = Assets/_Miniature/Taesin/ (프로젝트의 미니어처 전부).
/// 용성 쪽 에디터 메뉴는 이 폴더의 파일을 새로 만들거나 덮어쓰지 않는다.
/// 꼭 다시 만들어야 하면 Confirm() 으로 확인을 받는다 (태신과 합의 후에만).
/// </summary>
public static class TaesinArea
{
    public const string Root = "Assets/_Miniature/Taesin";
    public const string TownPrefab = Root + "/Town/P_TownA.prefab";          // 중세 마을 (작업대 1/40 + 실제 크기 공용)
    public const string TownMeshDir = Root + "/Town/Meshes";
    public const string TownLightsPrefab = Root + "/Town/P_TownLights.prefab"; // 실제 크기 마을 등불
    public const string DisplayPrefab = Root + "/Displays/P_DisplayMiniatures.prefab"; // 진열장 미니어처
    public const string DisplayMeshDir = Root + "/Displays/Meshes";
    public const string MissionDir = Root + "/Missions";
    public const string MissionModelDir = Root + "/Missions/Models";
    public const string WorldDir = Root + "/Worlds";
    public const string NpcDir = Root + "/NPC";
    public const string NpcMeshDir = Root + "/NPC/Meshes";

    public static bool Contains(string assetPath) =>
        !string.IsNullOrEmpty(assetPath) && assetPath.Replace('\\', '/').StartsWith(Root + "/");

    public static bool Confirm(string what) =>
        EditorUtility.DisplayDialog("태신 영역 덮어쓰기",
            what + "\n\n태신 영역(Assets/_Miniature/Taesin)의 파일을 새로 만들어 덮어씁니다.\n태신이 고친 내용이 사라질 수 있으니 태신과 합의했을 때만 진행하세요.",
            "덮어쓰기", "취소");
}
