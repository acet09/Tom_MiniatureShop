using System.IO;
using UnityEditor;
using UnityEngine;

namespace Miniature.EditorTools
{
    /// 1205: 자동 시연 검사 기록 폴더 (프로젝트 폴더/DemoReports) 열기
    public static class DemoWatchMenu
    {
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "DemoReports"));

        [MenuItem("Tools/Miniature/시연 기록 폴더 열기")]
        static void Open()
        {
            Directory.CreateDirectory(Root);
            var latest = Directory.GetDirectories(Root);
            System.Array.Sort(latest);
            EditorUtility.RevealInFinder(latest.Length > 0 ? latest[latest.Length - 1] : Root);
        }
    }
}
