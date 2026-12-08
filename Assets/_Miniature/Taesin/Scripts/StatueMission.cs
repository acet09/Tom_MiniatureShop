using System.Collections;
using UnityEngine;

namespace Miniature.Missions
{
    /// <summary>
    /// #3 광장 조각상: 팔·방패·투구 장식 조각 3개를 맞는 자리에 끼우고(안 맞으면 튕김) 이음매 3곳을 망치로 고정 → 분수에서 물이 솟음.
    /// </summary>
    public class StatueMission : MonoBehaviour
    {
        public RepairTask task;
        public RepairSocket[] sockets;
        public Hammerable[] seams;
        public GameObject marker, water;
        public ParticleSystem jets;

        int placed;

        void Start()
        {
            if (!task) task = GetComponent<RepairTask>();
            foreach (var h in seams) { h.ready = false; h.gameObject.SetActive(false); }
            foreach (var s in sockets) s.onPlaced.AddListener(OnPiece);
            foreach (var h in seams) h.onFixed.AddListener(Check);
            if (water) water.SetActive(false);
        }

        void OnPiece()
        {
            placed++;
            ShopSfx.Play(ShopSfx.Stone, 0.9f);
            if (placed < sockets.Length) { GuideMessage.Show($"딱 맞았어요! ({placed}/{sockets.Length})", 2f, true); return; }
            foreach (var h in seams) { h.gameObject.SetActive(true); h.ready = true; }
            GuideMessage.Show("조각을 모두 끼웠어요!\n빛나는 이음매 3곳을 망치로 두드려 고정하세요", 4f, true);
        }

        void Check()
        {
            ShopSfx.Play(ShopSfx.Stone, 1f);
            XRFeedback.PulseBoth(0.9f, 0.2f);
            foreach (var h in seams) if (!h.Done) return;
            StartCoroutine(Finish());
        }

        IEnumerator Finish()
        {
            if (marker) marker.SetActive(false);
            yield return new WaitForSeconds(0.5f);
            if (water)
            {
                water.SetActive(true);
                var t = water.transform;
                var p1 = t.localPosition; var p0 = p1 + Vector3.down * 0.35f;
                for (float k = 0f; k < 1.5f; k += Time.deltaTime) { t.localPosition = Vector3.Lerp(p0, p1, k / 1.5f); yield return null; }
            }
            if (jets) jets.Play();
            ShopSfx.Play(ShopSfx.Water, 0.8f);
            task.Complete();
        }
    }
}
