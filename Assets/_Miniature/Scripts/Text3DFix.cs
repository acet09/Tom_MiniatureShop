using UnityEngine;

namespace VRPark
{
    /// <summary>
    /// 3D TextMesh가 깊이 테스트되는 재질(VRPark/Text3D)을 쓸 때, 폰트 글자 텍스처가 다시 만들어져도
    /// 재질이 항상 최신 폰트 텍스처를 쓰도록 맞춰 준다. (한글 글자가 깨지거나 사라지는 것 방지)
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(TextMesh))]
    public class Text3DFix : MonoBehaviour
    {
        TextMesh tm;
        MeshRenderer mr;

        void OnEnable()
        {
            tm = GetComponent<TextMesh>();
            mr = GetComponent<MeshRenderer>();
            Font.textureRebuilt += OnRebuilt;
            Sync();
        }

        void OnDisable() => Font.textureRebuilt -= OnRebuilt;

        void OnRebuilt(Font f)
        {
            if (tm && f == tm.font) Sync();
        }

        void Sync()
        {
            if (!tm || !mr || !tm.font || !mr.sharedMaterial) return;
            var tex = tm.font.material.mainTexture;
            if (mr.sharedMaterial.mainTexture != tex) mr.sharedMaterial.mainTexture = tex;
        }
    }
}
