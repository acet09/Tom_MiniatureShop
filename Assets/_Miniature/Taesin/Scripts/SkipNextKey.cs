// 태신 영역: F9 = 다음 수리로 한 단계 넘김 (시험용). 순서 A 성당 → B 비행선 → 중세마을 1. 들어가기는 직접
// - 성당이 남아 있으면 다 끼우고 작업대에 B 비행선이 나오면 멈춤
// - 다시 F9: 비행선을 완료 처리(안에 있으면 나옴)하고 작업대에 중세마을 1 + 가게 흐름을 작업대 단계까지. 이후 F9 는 안 씀
// - 마을 안 수리(석상·다리·집 벽)는 건너뛰지 않음. 화면 메시지 없음
// 용성의 AutoDemo(F9 자동 시연)는 바뀐 흐름에 안 맞아서 Play 동안만 꺼 둔다 (씬은 바뀌지 않음)
using System.Collections;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Miniature.Missions
{
    public class SkipNextKey : MonoBehaviour
    {
        bool busy, used;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!ShopFlow.Instance || FindAnyObjectByType<SkipNextKey>()) return;
            new GameObject("SkipNextKey (태신, F9 = 중세마을 1 로)").AddComponent<SkipNextKey>();
        }

        void Start()
        {
            foreach (var d in FindObjectsByType<AutoDemo>(FindObjectsInactive.Include, FindObjectsSortMode.None)) d.enabled = false;
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.f9Key.wasPressedThisFrame && !busy && !used) StartCoroutine(Next());
#endif
        }

        public IEnumerator Next()
        {
            var flow = ShopFlow.Instance;
            var tr = MiniatureTravel.Instance;
            if (busy || used || !flow || !tr || tr.Busy || tr.InMiniature || AirshipRepair.Busy || flow.CurrentStage >= ShopFlow.Stage.Inside) yield break;
            busy = true;

            // 1) 성당(A) 다 끼우기 → 작업대에 비행선(B)이 나오면 이번 F9 는 여기까지
            var cat = CathedralRepairBoot.Instance;
            if (cat && !cat.Done)
            {
                int guard = 0;
                while (!cat.Done && guard++ < 50) cat.Place(cat.steps[cat.Next].piece, true);
                float t = 0f;
                while (!AirshipRepair.Instance && Village1Entry.Suspended && t < 6f) { t += Time.deltaTime; yield return null; }
                if (AirshipRepair.Instance) { busy = false; Debug.Log("[SkipNext] F9: 성당 건너뜀 → 작업대에 B 비행선"); yield break; }
                yield return new WaitForSeconds(0.3f);
            }

            // 2) 비행선(B) 완료 처리 (안에 있으면 바로 나옴) → 작업대에 마을이 다시 나올 때까지 기다림
            var ship = AirshipRepair.Instance;
            if (ship)
            {
                ship.SkipNow();
                float t = 0f;
                while (Village1Entry.Suspended && t < 12f) { t += Time.deltaTime; yield return null; }
                yield return new WaitForSeconds(0.3f);
            }

            // 가게 흐름을 작업대 단계까지 → 마을 안으로
            // 손님 입장·걷기 등 시간이 걸리는 단계가 있어서, 최대 25초 동안 단계가 멈추면 한 번씩 더 넘김
            float until = Time.time + 25f;
            while (flow.CurrentStage < ShopFlow.Stage.OnBench && Time.time < until)
            {
                var before = flow.CurrentStage;
                yield return flow.SkipStep();
                float wait = Time.time + 1.2f;
                while (flow.CurrentStage == before && Time.time < wait) yield return null;
            }
            if (flow.CurrentStage < ShopFlow.Stage.OnBench) { busy = false; Debug.LogWarning("[SkipNext] 작업대 단계까지 못 감 — F9 를 한 번 더 눌러 주세요"); yield break; }
            // 들어가기는 하지 않음: 작업대 위 마을을 보고, 성문 앞 노란 표시에 손을 대서 들어감
            used = true;
            busy = false;
            Debug.Log("[SkipNext] F9: 성당 건너뜀 → 작업대에 중세마을 1");
        }
    }
}
