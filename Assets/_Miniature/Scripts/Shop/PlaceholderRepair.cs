using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 임시 수리 지점: 아직 만들지 않은 미션 자리. 선택하면 돌면서 사라지고 수리 완료로 처리된다.
    /// 실제 미션(태신 담당)을 만들면 이 오브젝트를 지우고 같은 RepairTask 의 Complete() 를 부르면 된다.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class PlaceholderRepair : MonoBehaviour
    {
        public RepairTask task;
        public Transform spin;

        bool used;

        void Awake()
        {
            GetComponent<XRSimpleInteractable>().selectEntered.AddListener(a =>
            {
                if (used) return;
                used = true;
                XRFeedback.Pulse(a.interactorObject, 0.6f, 0.15f);
                StartCoroutine(Run());
            });
        }

        void Update()
        {
            if (spin && !used) spin.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);
        }

        /// 자동 시연·테스트용: 선택한 것과 같은 효과
        public void Trigger()
        {
            if (used) return;
            used = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            ShopSfx.Play(ShopSfx.Tick);
            var t = spin ? spin : transform;
            Vector3 s0 = t.localScale;
            for (float k = 0f; k < 0.6f; k += Time.deltaTime)
            {
                t.Rotate(0f, 720f * Time.deltaTime, 0f, Space.World);
                t.localScale = s0 * (1f - k / 0.6f);
                yield return null;
            }
            if (task) task.Complete();
            gameObject.SetActive(false);
        }
    }
}
