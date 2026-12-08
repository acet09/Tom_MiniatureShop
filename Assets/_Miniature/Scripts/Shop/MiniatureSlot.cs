using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 미니어처 자리 (용성 영역). prefab 칸에 태신이 만든 미니어처 에셋을 넣으면 가안(placeholder) 대신 그것을 씀.
    /// 에셋에 MiniatureKit 가 없으면 붙이고 이름 규칙으로 자동 연결.
    /// </summary>
    public class MiniatureSlot : MonoBehaviour
    {
        public string slotId = "slot";
        [Tooltip("태신이 완성한 미니어처 프리팹 (비우면 가안 사용)")] public GameObject prefab;
        [Tooltip("가안 미니어처 (씬 안의 자식)")] public MiniatureKit placeholder;
        [Tooltip("내부 공간(Interior)을 옮겨 둘 먼 곳")] public Transform interiorAnchor;

        public MiniatureKit Kit { get; private set; }
        public bool UsingPrefab { get; private set; }

        void Awake()
        {
            if (prefab)
            {
                var go = Instantiate(prefab, transform);
                go.name = prefab.name;
                Kit = go.GetComponent<MiniatureKit>();
                if (!Kit) { Kit = go.AddComponent<MiniatureKit>(); Kit.kitId = slotId; Kit.AutoBind(); }
                if (placeholder)
                {
                    if (placeholder.interiorRoot) placeholder.interiorRoot.gameObject.SetActive(false);
                    placeholder.gameObject.SetActive(false);
                }
                UsingPrefab = true;
            }
            else Kit = placeholder;
            if (!Kit) return;
            if (Kit.interiorRoot && interiorAnchor)
            {
                Kit.interiorRoot.SetParent(interiorAnchor, false);
                Kit.interiorRoot.localPosition = Vector3.zero; Kit.interiorRoot.localRotation = Quaternion.identity;
            }
            Kit.ResetState();
        }
    }
}
