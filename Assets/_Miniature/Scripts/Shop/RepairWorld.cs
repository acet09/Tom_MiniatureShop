using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Miniature
{
    /// <summary>
    /// 미니어처 1개 (= 들어가는 세계 1개). 작업대 위 모형(miniRoot)과 실제 크기 세계(bigRoot), 시작 지점, 수리 3곳, 귀환 발판.
    ///  - 세계 안은 회색(로컬 볼륨) → 수리할 때마다 색이 돌아옴
    ///  - 3곳 다 고치면 귀환 발판이 나타남
    ///  - 작업대 모형은 회색 → 완료하고 돌아오면 색 복원 (ShopFlow 가 처리)
    /// </summary>
    public class RepairWorld : MonoBehaviour
    {
        public string worldName = "중세 마을";
        [Tooltip("이 세계를 끝내고 돌아오면 바뀔 시간대 이름")] public string timeAfter = "점심";
        public Transform miniRoot;
        public Transform bigRoot;
        [Tooltip("들어갔을 때 서 있을 위치·방향 (실제 크기 세계 안)")] public Transform startPoint;
        [Tooltip("다 고치면 나타나는 귀환 발판 (MiniatureReturnPoint)")] public GameObject returnPad;
        public RepairTask[] tasks;
        [Tooltip("태신 영역: 미션 묶음 (MissionSet 프리팹 인스턴스). 있으면 시작 지점·귀환 발판 위치·수리 목록을 여기서 가져옴")] public MissionSet missions;
        [Tooltip("처음 들어왔을 때 안내 (무엇을 하면 되는지)")] [TextArea] public string arrivalHint;
        [Tooltip("세계 안을 회색으로 만드는 로컬 볼륨 (채도 -100)")] public Volume greyVolume;
        [Tooltip("작업대 모형 회색 처리")] public GreySwap miniGrey;
        [Tooltip("세계 안에 있을 때만 켤 것 (하늘 수리점 등)")] public GameObject[] activeWhileInside;
        [Tooltip("다 고치면 귀환 발판을 바로 보여줄지 (미션이 직접 보여주면 끔)")] public bool autoShowReturn = true;

        public int Index { get; set; }
        public int DoneCount { get; private set; }
        public bool Completed => tasks != null && tasks.Length > 0 && DoneCount >= tasks.Length;

        public static event Action<RepairWorld, RepairTask> TaskCompleted;
        public static event Action<RepairWorld> WorldCompleted;

        float volTarget = 1f;

        void Awake()
        {
            if (missions)
            {
                var found = missions.Tasks;
                if (found.Length > 0) tasks = found;
                if (missions.StartPoint) startPoint = missions.StartPoint;
                if (missions.ReturnPadPoint && returnPad) returnPad.transform.position = missions.ReturnPadPoint.position;
                if (!string.IsNullOrEmpty(missions.arrivalHint)) arrivalHint = missions.arrivalHint;
            }
            if (tasks != null)
                foreach (var t in tasks)
                    if (t) { t.World = this; t.PrepareLocks(); }
            if (returnPad) returnPad.SetActive(false);
            if (greyVolume) greyVolume.weight = 1f;
            SetInside(false);
        }

        public void SetInside(bool inside)
        {
            if (activeWhileInside == null) return;
            foreach (var g in activeWhileInside) if (g) g.SetActive(inside);
        }

        internal void NotifyTaskDone(RepairTask t)
        {
            int n = 0;
            foreach (var x in tasks) if (x && x.Done) n++;
            DoneCount = n;
            volTarget = 1f - DoneCount / (float)tasks.Length;
            ShopSfx.Play(ShopSfx.Success, 0.7f);
            TaskCompleted?.Invoke(this, t);
            if (Completed)
            {
                if (autoShowReturn)
                {
                    if (returnPad) returnPad.SetActive(true);
                    GuideMessage.Show($"{worldName} 수리 완료!\n빛나는 귀환 발판에 서서 수리점으로 돌아가세요", 6f, true);
                }
                WorldCompleted?.Invoke(this);
            }
            else GuideMessage.Show($"{t.title} 수리 완료!  ({DoneCount}/{tasks.Length})", 4f, true);
        }

        void Update()
        {
            if (greyVolume) greyVolume.weight = Mathf.MoveTowards(greyVolume.weight, volTarget, Time.deltaTime * 0.5f);
        }

        /// 테스트용: 남은 수리를 모두 완료
        public void CompleteAll()
        {
            if (tasks == null) return;
            foreach (var t in tasks) if (t && !t.Done) t.Complete();
        }
    }
}
