using System.Collections;
using UnityEngine;

namespace Miniature.Missions
{
    /// <summary>
    /// #2 마을 골목 + 촌장 이야기: 다리 완성 → 촌장이 감사·조각상 부탁 → 바닥 표지를 따라 광장
    /// → 조각상 완성 → 촌장이 톱니 건넴 → 시계탑 완성 → 촌장 인사 → 시계탑 앞 포탈 열림.
    /// </summary>
    public class VillageStory : MonoBehaviour
    {
        public SimpleNPC chief;
        public RepairTask bridgeTask, statueTask, clockTask;
        public Transform chiefMeet, chiefPlaza, chiefTower;
        public GameObject arrows, gear, portal;

        [TextArea] public string lineBridge = "다리를 고쳐 주셔서 고맙습니다.\n광장의 기사 조각상도 부탁드려요.";
        [TextArea] public string lineGear = "시계탑의 빠진 톱니예요.\n이걸 끼우면 시계가 다시 움직일 거예요!";
        [TextArea] public string lineThanks = "덕분에 마을이 다시 살아났어요!\n정말 고맙습니다.";

        void Start()
        {
            if (chief) chief.gameObject.SetActive(false);
            if (arrows) arrows.SetActive(false);
            if (gear) gear.SetActive(false);
            if (portal) portal.SetActive(false);
            StartCoroutine(Story());
        }

        Vector3 Player => MiniatureTravel.Instance ? MiniatureTravel.Instance.PlayerFloor : Vector3.zero;

        IEnumerator Story()
        {
            while (!bridgeTask.Done) yield return null;
            yield return new WaitForSeconds(2f);
            chief.gameObject.SetActive(true);
            yield return chief.WalkTo(chiefMeet.position, chiefMeet.eulerAngles.y);
            while ((Player - chief.transform.position).magnitude > 4.5f) yield return null;
            yield return chief.FacePoint(Player);
            chief.Say(lineBridge, 6f);
            yield return new WaitForSeconds(2.5f);
            if (arrows) arrows.SetActive(true);
            yield return chief.WalkTo(chiefPlaza.position, chiefPlaza.eulerAngles.y);

            while (!statueTask.Done) yield return null;
            if (arrows) arrows.SetActive(false);
            yield return new WaitForSeconds(2.5f);
            var to = Player - chief.transform.position; to.y = 0f;
            if (to.magnitude > 1.6f) yield return chief.WalkTo(Player - to.normalized * 1.3f);
            yield return chief.FacePoint(Player);
            chief.Say(lineGear, 6f);
            if (gear)
            {
                var cam = Camera.main;
                var f = cam ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
                gear.transform.position = (cam ? cam.transform.position : chief.transform.position + Vector3.up * 1.4f) + f * 0.55f + Vector3.down * 0.3f;
                gear.SetActive(true);
                ShopSfx.Play(ShopSfx.Metal, 0.9f);
            }
            yield return new WaitForSeconds(2f);
            yield return chief.WalkTo(chiefTower.position, chiefTower.eulerAngles.y);

            while (!clockTask.Done) yield return null;
            yield return new WaitForSeconds(4f);
            yield return chief.FacePoint(Player);
            chief.Say(lineThanks, 5f);
            yield return new WaitForSeconds(3f);
            if (portal) portal.SetActive(true);
            GuideMessage.Show("시계탑 앞 포탈에 손을 대\n수리점으로 돌아가세요", 6f, true);
        }
    }
}
