using UnityEngine;

namespace Miniature.Missions
{
    /// <summary>
    /// ① 중세 마을 · 다리 미션: 도르래 손잡이(RotaryHandle)를 다 돌리면 마을의 BridgeRepair 연출(판자 내려앉기)을 실행.
    /// BridgeRepair 는 마을(P_TownA) 안에 있으므로 실행 중에 찾아서 연결한다.
    /// </summary>
    public class BridgeCrankLink : MonoBehaviour
    {
        public RotaryHandle crank;
        public RepairTask task;

        BridgeRepair bridge;

        void Start()
        {
            if (!task) task = GetComponent<RepairTask>();
            var set = GetComponentInParent<MissionSet>();
            bridge = set && set.World ? set.World.GetComponentInChildren<BridgeRepair>(true) : null;
            if (bridge)
            {
                bridge.task = task;          // 연출이 끝나면 task.Complete()
                bridge.requireScrewdriver = false;
                bridge.skipScrew = true;
                bridge.arrivalHint = "";
                if (bridge.repairSpot) bridge.repairSpot.gameObject.SetActive(false);
                if (bridge.completeMessage)
                    foreach (var tm in bridge.completeMessage.GetComponentsInChildren<TextMesh>(true))
                        if (tm.text.Contains("진입로")) tm.text = "이제 다리를 건너 성 쪽으로 갈 수 있어요";
            }
            if (crank) crank.onCompleted.AddListener(OnCrankDone);
        }

        void OnCrankDone()
        {
            if (bridge) bridge.TryRepair(true);
            else if (task) task.Complete();
        }
    }
}
