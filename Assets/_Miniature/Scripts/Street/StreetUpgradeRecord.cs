using UnityEngine;

namespace Miniature
{
    /// <summary>거리 품질 올리기(1204)에서 바꾼 것의 원래 값 (되돌리기용). 실행 중에는 아무 일도 안 함.</summary>
    public class StreetUpgradeRecord : MonoBehaviour
    {
        public Mesh bodyMesh;
        public Material[] bodyMaterials;
        public Renderer[] windowRenderers;
        public Material[] windowMaterials;
    }
}
