using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>S4 소인화 장치: 잡고 트리거 → 미니어처로 빛줄기 → 페이드 → 미니어처 안으로 (ShopFlow 가 처리)</summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class ShrinkDevice : MonoBehaviour
    {
        public Transform muzzle;
        [Tooltip("켜지면 빛나는 부분")] public Renderer coreRenderer;
        public Color onColor = new Color(0.3f, 0.9f, 1f);

        bool powered;
        Material coreMat;
        LineRenderer beam;

        public bool Powered
        {
            get => powered;
            set
            {
                powered = value;
                if (coreMat) coreMat.SetColor("_EmissionColor", value ? onColor * 2f : Color.black);
            }
        }

        void Awake()
        {
            if (coreRenderer)
            {
                coreMat = coreRenderer.material;
                coreMat.EnableKeyword("_EMISSION");
            }
            Powered = false;
            GetComponent<XRGrabInteractable>().activated.AddListener(a =>
            {
                if (ShopFlow.Instance) ShopFlow.Instance.OnDeviceActivated(this, a.interactorObject.transform);
            });
            beam = gameObject.AddComponent<LineRenderer>();
            beam.positionCount = 2;
            beam.widthMultiplier = 0.012f;
            beam.useWorldSpace = true;
            beam.material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            beam.material.SetColor("_BaseColor", onColor);
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam.enabled = false;
        }

        void Update()
        {
            if (powered && coreMat)
                coreMat.SetColor("_EmissionColor", onColor * (1.4f + 0.8f * Mathf.Sin(Time.time * 6f)));
        }

        public IEnumerator Beam(Vector3 target, float time)
        {
            beam.enabled = true;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                var a = muzzle ? muzzle.position : transform.position;
                beam.SetPosition(0, a);
                beam.SetPosition(1, Vector3.Lerp(a, target, Mathf.Clamp01(t / (time * 0.4f))));
                beam.widthMultiplier = 0.008f + 0.01f * Mathf.Abs(Mathf.Sin(t * 30f));
                yield return null;
            }
            beam.enabled = false;
        }
    }
}
