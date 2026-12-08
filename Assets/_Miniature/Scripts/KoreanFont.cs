using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 프로젝트 공용 한글 폰트 (G마켓 산스, SIL OFL).
    /// Assets/_Miniature/Resources/Fonts/GmarketSans(.ttf) 가 있으면 그걸, 없으면 Unity 기본 폰트를 씀.
    /// </summary>
    public static class KoreanFont
    {
        static Font cached, cachedBold;

        public static Font Get(bool bold = false)
        {
            if (bold)
            {
                if (!cachedBold) cachedBold = Resources.Load<Font>("Fonts/GmarketSansBold");
                if (cachedBold) return cachedBold;
            }
            if (!cached) cached = Resources.Load<Font>("Fonts/GmarketSans");
            return cached ? cached : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public static bool IsBuiltin(Font f) => f && (f.name == "LegacyRuntime" || f.name == "Arial");
    }
}
