using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Miniature
{
    /// <summary>컨트롤러 진동 도우미. XRFeedback.Pulse(args.interactorObject, 0.5f, 0.1f)</summary>
    public static class XRFeedback
    {
        public static void Pulse(IXRInteractor interactor, float amplitude, float duration)
        {
            if (interactor == null) return;
            Pulse(interactor.transform, amplitude, duration);
        }

        /// 양손 모두 진동 (종소리·포탈 등)
        public static void PulseBoth(float amplitude, float duration)
        {
            foreach (var p in Object.FindObjectsByType<HapticImpulsePlayer>(FindObjectsSortMode.None))
                p.SendHapticImpulse(Mathf.Clamp01(amplitude), duration);
        }

        public static void Pulse(Transform t, float amplitude, float duration)
        {
            if (!t) { PulseBoth(amplitude * 0.6f, duration); return; }
            var p = t.GetComponentInParent<HapticImpulsePlayer>();
            if (p) p.SendHapticImpulse(Mathf.Clamp01(amplitude), duration);
        }
    }
}
