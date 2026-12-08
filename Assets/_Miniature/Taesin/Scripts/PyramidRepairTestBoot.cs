using UnityEngine;

namespace Miniature.Missions
{
    /// <summary>
    /// 피라미드 수리 테스트용: Play 를 누르면 Resources 의 P_PyramidRepairTest 를 작업대 위에 놓고,
    /// 작업대의 기존 미니어처(DioramaCarrier)를 잠깐 끈다. 씬 파일은 바꾸지 않으므로 Play 를 끄면 원래대로.
    /// 끄려면: P_PyramidRepairTest 프리팹의 PyramidRepair → testOnPlay 체크 해제.
    /// </summary>
    public static class PyramidRepairTestBoot
    {
        public const string PrefabPath = "PyramidRepairTest/P_PyramidRepairTest";
        const string BenchPath = "--WORKSHOP (수리점)--/Workbench (작업대)";
        const string CarrierName = "DioramaCarrier (미니어처 운반)";
        const string PortalPath = "--SHOP FLOW (용성)--/BenchPortal (작업대 포탈)";

        public static PyramidRepair Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var pf = Resources.Load<GameObject>(PrefabPath);
            if (!pf) return;
            var cfg = pf.GetComponent<PyramidRepair>();
            if (!cfg || !cfg.testOnPlay) return;

            var bench = GameObject.Find(BenchPath);
            if (!bench) { Debug.LogWarning("[PyramidTest] 작업대를 못 찾음: " + BenchPath); return; }

            if (cfg.hideOldMiniature)
            {
                var car = bench.transform.Find(CarrierName);
                if (car) car.gameObject.SetActive(false);
            }
            if (cfg.hideBenchPortal)
            {
                var portal = GameObject.Find(PortalPath);
                if (portal) portal.SetActive(false);
            }

            var go = Object.Instantiate(pf, bench.transform.position, bench.transform.rotation);
            go.name = pf.name + " (테스트)";
            Instance = go.GetComponent<PyramidRepair>();
            Debug.Log("[PyramidTest] 피라미드 수리 테스트를 작업대에 놓았어요 (기존 미니어처는 Play 동안만 꺼짐). F6 = 다음 층 자동 끼우기");
        }
    }
}
