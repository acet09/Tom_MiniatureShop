using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 글자판이 항상 플레이어 쪽을 보도록 좌우로만 돌린다 (TextMesh 는 forward 가 카메라 반대쪽일 때 바로 읽힘).
    /// </summary>
    public class FaceCamera : MonoBehaviour
    {
        void LateUpdate()
        {
            var cam = Camera.main;
            if (!cam) return;
            var d = transform.position - cam.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(d);
        }
    }
}
