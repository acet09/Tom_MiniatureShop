// 태신 영역 (임시): 용성 공통 부품(GuideMessage, GoalHud)은 고치지 않고 Play 때 공개 값만 바꿈
//  - 가운데 안내 문구: 조금 작게 보이도록 눈앞 거리를 늘림 (0.8 → messageDistance)
//  - 목표창: 시야 왼쪽 위 구석으로 (goalOffset), 글자 조금 작게
// 끄려면 이 파일의 Enabled 를 false. 마음에 들면 용성에게 기본값 변경 요청
using UnityEngine;

namespace Miniature.Missions
{
    public class TaesinHudTweak : MonoBehaviour
    {
        public static bool Enabled = true;
        public static float messageDistance = 1.15f;                         // 원래 0.8 (멀수록 작게 보임)
        public static Vector3 goalOffset = new Vector3(-0.98f, 0.47f, 0.9f);   // 원래 (-0.5, 0.2, 0.9)
        public static float goalCharSize = 0.0022f;                           // 원래 0.0026

        bool msgDone, goalDone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Enabled) return;
            var g = new GameObject("TaesinHudTweak (안내 문구·목표창 크기)");
            g.AddComponent<TaesinHudTweak>().Update();   // 목표창 글자는 처음 만들 때 크기가 정해짐 → Start 전에 바로 적용
            MiniatureHierarchy.Put(g, MiniatureHierarchy.Common);
        }

        void Update()
        {
            if (!msgDone && GuideMessage.Instance) { GuideMessage.Instance.distance = messageDistance; msgDone = true; }
            if (!goalDone && GoalHud.Instance)
            {
                GoalHud.Instance.offset = goalOffset;
                GoalHud.Instance.charSize = goalCharSize;
                goalDone = true;
            }
            if (msgDone && goalDone) enabled = false;
        }
    }
}
