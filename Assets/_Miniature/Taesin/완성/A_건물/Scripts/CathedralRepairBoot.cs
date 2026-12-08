using UnityEngine;

namespace Miniature.Missions
{
    /// <summary>
    /// 모형 A (성당) 수리: Play 를 누르면 Resources 의 P_A_Cathedral 을 작업대 위에 놓고,
    /// 작업대의 마을 모형(DioramaCarrier)과 마을 진입 표시를 Play 동안만 끈다.
    /// 씬 파일은 바꾸지 않으므로 Play 를 끄면 원래대로.
    /// 끄려면: P_A_Cathedral 프리팹의 AssemblyRepair → testOnPlay 체크 해제.
    /// </summary>
    public static class CathedralRepairBoot
    {
        public const string PrefabPath = "A_Cathedral/P_A_Cathedral";
        const string BenchPath = "--WORKSHOP (수리점)--/Workbench (작업대)";
        const string CarrierName = "DioramaCarrier (미니어처 운반)";
        public const string DisplayCathedralPath = "--진열 모형 (Miniature Models)--/진열장 윗면 — 대표 디오라마/Model_Cathedral_Gothic";
        public static AssemblyRepair Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var pf = Resources.Load<GameObject>(PrefabPath);
            if (!pf) return;
            var cfg = pf.GetComponent<AssemblyRepair>();
            if (!cfg || !cfg.testOnPlay) return;

            var bench = GameObject.Find(BenchPath);
            if (!bench) { Debug.LogWarning("[Cathedral] 작업대를 못 찾음: " + BenchPath); return; }

            if (cfg.hideOldMiniature)
            {
                var car = bench.transform.Find(CarrierName);
                if (car) car.gameObject.SetActive(false);
                Village1Entry.Suspended = true;   // 마을 진입 표시도 숨김 (포탈 숨기기는 그대로)
            }
            // 진열장 맨 위의 성당 모형(용성 원본, 사용자 요청으로 숨김). 작업대의 A 성당과는 다른 것
            var display = GameObject.Find(DisplayCathedralPath);
            if (display) display.SetActive(false);
            var go = Object.Instantiate(pf, bench.transform.position, bench.transform.rotation);
            go.name = pf.name + " (작업대)";
            Instance = go.GetComponent<AssemblyRepair>();
            if (cfg.testNextOnComplete)
            {
                var rep = Instance;
                var carrier = bench.transform.Find(CarrierName);
                rep.onCompleted.AddListener(() => rep.StartCoroutine(GoNext(rep, carrier)));
            }
            Debug.Log("[Cathedral] 성당 수리를 작업대에 놓았어요 (중세마을 1 모형은 성당을 다 고칠 때까지 꺼짐). F7 = 다음 부품 자동 끼우기");
        }

        /// 테스트용: 성당을 다 고치면 성당을 치우고 다음 수리(작업대의 중세마을 1 모형)를 다시 보여 줌.
        /// 순서: A 성당 → B 비행선(AirshipRepair) → 중세마을_1 → 중세마을_2. 정식 흐름 연결은 용성(ShopFlow) 담당
        static System.Collections.IEnumerator GoNext(AssemblyRepair rep, Transform carrier)
        {
            yield return new WaitForSeconds(rep.testNextDelay);
            var t = rep.transform.Find("Diorama (성당)") ?? rep.transform;   // 성당이 제자리에서 작아지며 사라짐
            Vector3 s0 = t.localScale;
            for (float k = 0f; k < 0.6f; k += Time.deltaTime)
            {
                t.localScale = s0 * (1f - Mathf.SmoothStep(0f, 1f, k / 0.6f));
                yield return null;
            }
            // 다음: B 비행선 (없거나 꺼 두면 바로 중세마을 1)
            var bench = GameObject.Find(BenchPath);
            if (AirshipRepair.Begin(bench ? bench.transform : null, carrier))
                Debug.Log("[Cathedral] 성당 완료 → 다음 수리(B 비행선)로 넘어감");
            else
                ShowVillage(carrier);
            Object.Destroy(rep.gameObject);
        }

        /// 작업대에 중세마을 1 모형을 다시 보여 주고 진입 표시를 켬 (B 비행선이 끝난 뒤에도 부름)
        public static void ShowVillage(Transform carrier)
        {
            if (!carrier)
            {
                var bench = GameObject.Find(BenchPath);
                if (bench) carrier = bench.transform.Find(CarrierName);
            }
            Village1Entry.Suspended = false;
            if (carrier)
            {
                carrier.gameObject.SetActive(true);
                foreach (var r in carrier.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false;
            }
            ShopSfx.Play(ShopSfx.Success, 0.6f);
            GuideMessage.Show("다음 수리: 중세마을 1\n작업대의 마을을 고쳐 주세요", 4f, true);
            Debug.Log("[Cathedral] 다음 수리(중세마을 1)로 넘어감");
        }
    }
}
