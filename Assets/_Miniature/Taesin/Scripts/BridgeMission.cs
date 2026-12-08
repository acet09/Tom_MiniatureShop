using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace Miniature.Missions
{
    /// <summary>
    /// #1 마을 밖 다리: 판자 3장을 빈자리에 끼우고(소켓) 망치로 3번씩 고정 → 끊어진 밧줄 난간을 건너편 기둥에 연결 → 다리 완성.
    /// 고정한 판자는 바로 밟고 지나갈 수 있음 (다음 빈자리에 손이 닿도록).
    /// </summary>
    public class BridgeMission : MonoBehaviour
    {
        public RepairTask task;
        public RepairSocket[] slots;
        public Hammerable[] nails;
        public GameObject[] slotMarkers;
        public RepairSocket ropeSocket;
        public GameObject ropeMarker;
        public Transform ropeAnchor, ropeEnd;
        public LineRenderer rope;

        BridgeRepair bridge;
        bool ropeDone, finished;

        void Start()
        {
            if (!task) task = GetComponent<RepairTask>();
            var set = GetComponentInParent<MissionSet>();
            bridge = set && set.World ? set.World.GetComponentInChildren<BridgeRepair>(true) : null;
            // 예전 안내(볼트·드라이버 수리 구역, 파손 라벨, 반투명 안내판)는 숨김 — 이제 주황 표시로 안내
            if (set && set.World)
                foreach (var path in new[] { "Bridge (파손 B)/RepairZone (수리 구역)", "Bridge (파손 B)/Label_파손 B", "Bridge (파손 B)/RepairGhost (부품 자리 안내)" })
                {
                    var t = set.World.Find(path);
                    if (t) t.gameObject.SetActive(false);
                }
            if (bridge)
            {
                bridge.ghost = null;
                bridge.task = task;
                bridge.requireScrewdriver = false;
                bridge.skipScrew = true;
                bridge.arrivalHint = "";
                if (bridge.repairSpot) bridge.repairSpot.gameObject.SetActive(false);
                if (bridge.completeMessage)
                    foreach (var tm in bridge.completeMessage.GetComponentsInChildren<TextMesh>(true))
                        if (tm.text.Contains("진입로")) tm.text = "이제 다리를 건너 마을로 갈 수 있어요";
            }
            for (int i = 0; i < slots.Length; i++)
            {
                int k = i;
                if (nails[k]) nails[k].ready = false;
                slots[k].onPlaced.AddListener(() => OnPlank(k));
                nails[k].onFixed.AddListener(() => OnNailed(k));
            }
            ropeSocket.onPlaced.AddListener(() =>
            {
                ropeDone = true;
                if (ropeMarker) ropeMarker.SetActive(false);
                ShopSfx.Play(ShopSfx.Plank, 0.8f);
                GuideMessage.Show("밧줄 난간 연결 완료!", 2.5f, true);
                Check();
            });
        }

        void OnPlank(int k)
        {
            ShopSfx.Play(ShopSfx.Plank, 0.9f);
            nails[k].ready = true;
            GuideMessage.Show("판자를 끼웠어요! 망치로 3번 두드려 고정하세요\n(왼손 Y 버튼 = 공구 가방)", 3.5f, true);
        }

        void OnNailed(int k)
        {
            if (slotMarkers[k]) slotMarkers[k].SetActive(false);
            // 고정된 판자는 밟을 수 있게
            var plank = slots[k].transform.GetComponentInChildren<RepairPart>();
            if (plank)
            {
                foreach (var c in plank.GetComponentsInChildren<Collider>()) c.isTrigger = false;
                if (!plank.GetComponent<TeleportationArea>()) plank.gameObject.AddComponent<TeleportationArea>();
            }
            int n = 0;
            foreach (var h in nails) if (h && h.Done) n++;
            GuideMessage.Show(n < nails.Length ? $"판자 고정! ({n}/{nails.Length}) — 고정한 판자 위로 올라갈 수 있어요" : "판자 3장 완료! 이제 끊어진 밧줄 난간을 건너편 기둥에 연결하세요", 3.5f, true);
            Check();
        }

        void Check()
        {
            if (finished || !ropeDone) return;
            foreach (var h in nails) if (!h || !h.Done) return;
            finished = true;
            StartCoroutine(Finish());
        }

        IEnumerator Finish()
        {
            yield return new WaitForSeconds(0.6f);
            if (bridge)
            {
                // 판자·난간은 플레이어가 직접 고친 것을 그대로 쓰고, 파편 정리·바닥 연결만 BridgeRepair 연출로
                bridge.deckPlanks = new Transform[0];
                bridge.deckRails = null;
                if (bridge.repairedDeck)
                    foreach (var r in bridge.repairedDeck.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                bridge.TryRepair(true); // 끝나면 task.Complete()
            }
            else task.Complete();
        }

        void LateUpdate()
        {
            if (!rope || !ropeAnchor) return;
            Vector3 a = ropeAnchor.position, b = ropeDone ? ropeSocket.transform.position : ropeEnd.position;
            const int n = 12;
            rope.positionCount = n;
            float sag = ropeDone ? 0.18f : 0.35f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                rope.SetPosition(i, Vector3.Lerp(a, b, t) + Vector3.down * sag * 4f * t * (1f - t));
            }
        }
    }
}
