using System;
using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 기말 프로젝트 진행 단계 (플레이 중에만 유지).
    ///  0 : 시작 — 진입 핀 1(사거리)만 열림
    ///  1 : 다리 수리 완료 — 진입 핀 1, 2(다리 서쪽) 열림
    ///  2 : (다음 미션용) — 진입 핀 3(성 앞)까지 열림
    /// MiniatureEntryPoint.unlockStage 와 비교해서 핀을 켜고 끈다.
    /// </summary>
    public class QuestProgress : MonoBehaviour
    {
        public static QuestProgress Instance { get; private set; }

        [Tooltip("시작 단계 (테스트용으로 올려볼 수 있음)")]
        [SerializeField] int stage = 0;

        public int Stage => stage;

        /// 단계가 바뀔 때 (이전 단계, 새 단계)
        public static event Action<int, int> StageChanged;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// 단계 올리기 (내려가지는 않음)
        public void Advance(int newStage)
        {
            if (newStage <= stage) return;
            int prev = stage;
            stage = newStage;
            Debug.Log($"[Quest] 단계 {prev} → {stage}");
            StageChanged?.Invoke(prev, stage);
        }

        public static int Current => Instance ? Instance.stage : 0;
    }
}
