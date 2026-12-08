using UnityEngine;
using UnityEngine.InputSystem;

namespace Miniature
{
    /// <summary>
    /// 컨트롤러 입력: 왼손 Y = 공구 가방 (XR Device Simulator 에서는 왼손 선택 후 B 키)
    /// 키보드 단축키(N/B/Space)는 시뮬레이터 키와 겹쳐서 쓰지 않음. 점프는 XRI 기본 점프 입력, 시점은 V 키(SpectatorCamera)
    /// </summary>
    public class Hotkeys : MonoBehaviour
    {
        InputAction bagXR;

        void OnEnable()
        {
            bagXR = new InputAction("BagXR", InputActionType.Button, "<XRController>{LeftHand}/secondaryButton");
            bagXR.performed += _ => ToolBag.Instance?.Toggle();
            bagXR.Enable();
        }

        void OnDisable() { bagXR?.Disable(); bagXR?.Dispose(); }
    }
}
