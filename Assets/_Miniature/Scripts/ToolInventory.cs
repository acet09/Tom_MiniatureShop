using System;

namespace Miniature
{
    /// <summary>
    /// 플레이어가 들고 있는 공구 (플레이 중에만 유지).
    /// 드라이버가 있어야 미니어처에 들어갈 수 있다.
    /// </summary>
    public static class ToolInventory
    {
        public static bool HasScrewdriver { get; private set; }
        /// 공구 없이 진입을 시도했을 때 (공구세트 강조용)
        public static bool Requested { get; private set; }

        public static event Action Changed;

        public static void GiveScrewdriver()
        {
            if (HasScrewdriver) return;
            HasScrewdriver = true;
            Requested = false;
            Changed?.Invoke();
        }

        public static void Request()
        {
            Requested = true;
            Changed?.Invoke();
        }

        // 플레이 모드를 다시 시작할 때 초기화 (Enter Play Mode 옵션에서 도메인 리로드를 꺼도 안전하게)
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            HasScrewdriver = false;
            Requested = false;
            Changed = null;
        }
    }
}
