using System.Collections;
using UnityEngine;

namespace Miniature.Missions
{
    /// <summary>
    /// 중세마을 1 수리(석상·다리·집 벽)를 모두 끝내면 30초 뒤 자동으로 가게로 나감 (그 전에 귀환 발판·나가기 창으로 직접 나가도 됨).
    /// 다 끝난 뒤에는 작업대 입구(Village1Entry)로 다시 들어갈 수 없음.
    /// </summary>
    public class Village1AutoReturn : MonoBehaviour
    {
        [Tooltip("모두 끝나고 자동으로 나갈 때까지 (초)")] public float delay = 30f;
        [TextArea] public string waitText = "마을 수리를 모두 마쳤어요!\n{0}초 뒤 가게로 돌아가요 (지금 나가려면 왼손 X 버튼)";
        [TextArea] public string countText = "{0}초 뒤 가게로 돌아가요";

        Coroutine running;

        void OnEnable() => RepairWorld.WorldCompleted += OnWorld;
        void OnDisable() => RepairWorld.WorldCompleted -= OnWorld;

        void OnWorld(RepairWorld w)
        {
            var ms = GetComponentInParent<MissionSet>();
            if (w && w.missions && ms && w.missions != ms) return;
            Village1Entry.Suspended = true;   // 다 끝나면 다시 못 들어감
            if (running == null) running = StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            yield return new WaitForSeconds(6.5f);   // "수리 완료" 안내가 끝난 뒤
            float end = Time.time + delay;            // 안내에 나온 숫자(30초) 그대로 세기 시작
            var tr = MiniatureTravel.Instance;
            if (tr && tr.InMiniature) GuideMessage.Show(string.Format(waitText, Mathf.RoundToInt(delay)), 5f, true);
            while (Time.time < end)
            {
                if (!tr || !tr.InMiniature) { running = null; yield break; }   // 이미 나감
                float left = end - Time.time;
                if (left <= 5.05f)
                {
                    GuideMessage.Show(string.Format(countText, Mathf.Max(1, Mathf.RoundToInt(left))), 1.1f);
                    yield return new WaitForSeconds(Mathf.Min(1f, left));
                    continue;
                }
                yield return null;
            }
            while (tr && tr.Busy) yield return null;
            if (tr && tr.InMiniature) tr.ExitToWorkshop();
            running = null;
        }
    }
}
