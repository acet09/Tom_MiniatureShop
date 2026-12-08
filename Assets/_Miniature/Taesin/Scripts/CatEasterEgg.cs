using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions
{
    /// <summary>이스터에그: 우물 뒤에 숨은 투구 쓴 고양이. 선택하면 "냐옹" 하고 폴짝.</summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class CatEasterEgg : MonoBehaviour
    {
        bool found, busy;

        void Awake()
        {
            var si = GetComponent<XRSimpleInteractable>();
            si.selectEntered.AddListener(a => Poke(a.interactorObject.transform));
            si.activated.AddListener(a => Poke(a.interactorObject.transform));
        }

        public void Poke(Transform who = null)
        {
            if (busy) return;
            StartCoroutine(Hop());
            ShopSfx.Play(ShopSfx.Meow, 1f);
            XRFeedback.Pulse(who, 0.3f, 0.1f);
            GuideMessage.Show(found ? "냐옹~" : "숨어 있던 투구 쓴 고양이를 찾았어요!\n(이스터에그)", 3f, true);
            found = true;
        }

        IEnumerator Hop()
        {
            busy = true;
            var p0 = transform.localPosition;
            for (float t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                transform.localPosition = p0 + Vector3.up * Mathf.Sin(t / 0.45f * Mathf.PI) * 0.35f;
                yield return null;
            }
            transform.localPosition = p0;
            busy = false;
        }
    }
}
