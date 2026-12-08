using UnityEngine;
using UnityEngine.XR.Management;

namespace Miniature
{
    /// <summary>
    /// 1208: 실제 VR 헤드셋(OpenXR)이 켜져 있으면 XR Device Simulator 를 자동으로 끔.
    ///  시뮬레이터가 켜진 채 헤드셋을 쓰면 가짜 머리 입력이 섞여 화면이 흔들리고
    ///  고개 방향이 반대로 도는 문제(멀미)가 생김. 헤드셋 없이 테스트할 때는 그대로 둠.
    /// </summary>
    public class SimulatorGuard : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            new GameObject("SimulatorGuard (헤드셋이면 시뮬레이터 끔)").AddComponent<SimulatorGuard>();
        }

        float checkFor = 10f;   // XR 초기화가 늦게 끝나는 경우를 위해 처음 10초 동안 확인

        void Update()
        {
            checkFor -= Time.unscaledDeltaTime;
            if (checkFor < 0f) { Destroy(gameObject); return; }
            var gs = XRGeneralSettings.Instance;
            bool hmd = gs && gs.Manager && gs.Manager.activeLoader != null && UnityEngine.XR.XRSettings.isDeviceActive;
            if (!hmd) return;
            int n = 0;
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!mb) continue;
                var tn = mb.GetType().Name;
                if (tn == "XRDeviceSimulator" || tn == "XRInteractionSimulator") { mb.gameObject.SetActive(false); n++; }
            }
            if (n > 0) Debug.Log("[SimulatorGuard] 헤드셋 연결됨 → XR Device Simulator 끔 (" + n + ")");
            Destroy(gameObject);
        }
    }
}
