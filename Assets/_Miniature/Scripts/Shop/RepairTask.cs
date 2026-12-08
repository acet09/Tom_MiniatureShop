using UnityEngine;
using UnityEngine.Events;

namespace Miniature
{
    /// <summary>
    /// 수리 지점 1곳. 미션이 끝나면 Complete() 를 부르면 된다 (RotaryHandle·RepairSocket 의 task 칸에 넣어도 됨).
    /// RepairWorld 가 완료 개수를 세서 체크리스트·색 복원·귀환 발판을 처리한다.
    /// </summary>
    public class RepairTask : MonoBehaviour
    {
        [Tooltip("체크리스트에 보일 이름 (예: 다리)")] public string title = "수리 지점";
        [Tooltip("완료되면 켜질 컴포넌트 (예: 마을 안 TeleportationArea). 시작할 때 자동으로 꺼 둠")] public Behaviour[] enableOnComplete;
        [Tooltip("완료되면 나타날 오브젝트 (시작할 때 꺼 둠)")] public GameObject[] showOnComplete;
        [Tooltip("완료되면 사라질 오브젝트")] public GameObject[] hideOnComplete;
        public UnityEvent onCompleted;

        public bool Done { get; private set; }
        public RepairWorld World { get; internal set; }

        internal void PrepareLocks()
        {
            if (enableOnComplete != null) foreach (var b in enableOnComplete) if (b) b.enabled = false;
            if (showOnComplete != null) foreach (var g in showOnComplete) if (g) g.SetActive(false);
        }

        public void Complete()
        {
            if (Done) return;
            Done = true;
            if (enableOnComplete != null) foreach (var b in enableOnComplete) if (b) b.enabled = true;
            if (showOnComplete != null) foreach (var g in showOnComplete) if (g) g.SetActive(true);
            if (hideOnComplete != null) foreach (var g in hideOnComplete) if (g) g.SetActive(false);
            onCompleted?.Invoke();
            if (World) World.NotifyTaskDone(this);
        }
    }
}
