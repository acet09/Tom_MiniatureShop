using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions
{
    /// <summary>
    /// #4 시계탑: 기계실 빈자리에 톱니를 끼우고 → 태엽 손잡이를 돌리면 시계가 다시 움직이고 종이 울림
    /// → 주민들이 광장으로 나오고 저녁이 됨.
    /// </summary>
    public class ClockTowerMission : MonoBehaviour
    {
        public RepairTask task;
        public RepairSocket gearSocket;
        public RotaryHandle crank;
        public Transform hourHand, minuteHand;
        public SimpleNPC[] villagers;
        public Transform[] gatherPoints;
        public GameObject marker;

        bool running;

        void Start()
        {
            if (!task) task = GetComponent<RepairTask>();
            SetCrank(false);
            gearSocket.onPlaced.AddListener(() =>
            {
                ShopSfx.Play(ShopSfx.Metal, 1f);
                SetCrank(true);
                GuideMessage.Show("톱니가 맞물렸어요!\n태엽 손잡이를 잡고 돌려 시계를 움직이세요", 4f, true);
            });
            crank.onCompleted.AddListener(() => StartCoroutine(Restart()));
            foreach (var v in villagers) if (v) v.gameObject.SetActive(false);
        }

        void SetCrank(bool on)
        {
            if (!crank) return;
            crank.enabled = on;
            var si = crank.GetComponent<XRSimpleInteractable>();
            if (si) si.enabled = on;
            var hg = crank.GetComponent<HoverGlow>();
            if (hg) hg.attention = on;
        }

        IEnumerator Restart()
        {
            if (marker) marker.SetActive(false);
            running = true;
            for (int i = 0; i < 3; i++)
            {
                ShopSfx.Play(ShopSfx.Bell, 1f);
                XRFeedback.PulseBoth(0.8f, 0.35f);
                yield return new WaitForSeconds(1.1f);
            }
            for (int i = 0; i < villagers.Length; i++)
            {
                var v = villagers[i];
                if (!v) continue;
                v.gameObject.SetActive(true);
                if (gatherPoints != null && i < gatherPoints.Length) StartCoroutine(v.WalkTo(gatherPoints[i].position, gatherPoints[i].eulerAngles.y));
            }
            var tod = FindFirstObjectByType<TimeOfDay>();
            if (tod) tod.Apply(2); // 저녁
            GuideMessage.Show("시계탑이 다시 움직여요!\n하늘의 수리점이 노을빛으로 물들었어요", 4f, true);
            task.Complete();
        }

        void Update()
        {
            if (!running) return;
            if (minuteHand) minuteHand.Rotate(0f, 0f, -60f * Time.deltaTime, Space.Self);
            if (hourHand) hourHand.Rotate(0f, 0f, -5f * Time.deltaTime, Space.Self);
        }
    }
}
