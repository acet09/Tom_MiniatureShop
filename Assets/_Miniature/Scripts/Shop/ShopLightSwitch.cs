using System.Collections;
using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 가게 조명 스위치 (1204 오프닝). PressButton 으로 누르면 가게 조명이 차례로 켜지고/꺼진다.
    /// 조명 목록은 ShopFlow.shopLights 를 그대로 쓴다.
    /// </summary>
    [RequireComponent(typeof(PressButton))]
    public class ShopLightSwitch : MonoBehaviour
    {
        public ShopFlow flow;
        [Tooltip("위/아래로 젖혀지는 스위치 손잡이")] public Transform toggle;
        public float onAngle = 20f, offAngle = -20f;
        [Tooltip("꺼진 상태에서는 누를 수 있어도 켜기만 (오프닝 중 끄기 방지)")] public bool allowTurnOff = true;

        public bool IsOn { get; private set; } = true;
        public event System.Action Changed;

        PressButton button;

        void Awake()
        {
            button = GetComponent<PressButton>();
            button.onPressed.AddListener(Toggle);
        }

        public void Press() => button.Press();

        public void Toggle()
        {
            if (IsOn && !allowTurnOff) return;
            SetOn(!IsOn, true);
        }

        public void SetOn(bool on, bool animated)
        {
            IsOn = on;
            if (toggle) toggle.localRotation = Quaternion.Euler(on ? onAngle : offAngle, 0f, 0f);
            StopAllCoroutines();
            if (animated && isActiveAndEnabled) StartCoroutine(Sweep(on));
            else Apply(on);
            Changed?.Invoke();
        }

        void Apply(bool on)
        {
            if (flow == null || flow.shopLights == null) return;
            foreach (var l in flow.shopLights) if (l) l.enabled = on;
        }

        IEnumerator Sweep(bool on)
        {
            if (flow == null || flow.shopLights == null) yield break;
            foreach (var l in flow.shopLights)
            {
                if (!l) continue;
                l.enabled = on;
                ShopSfx.Play(ShopSfx.Tick, 0.4f);
                yield return new WaitForSeconds(0.07f);
            }
        }
    }
}
