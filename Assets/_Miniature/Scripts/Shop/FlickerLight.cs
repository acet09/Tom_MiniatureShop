using UnityEngine;

namespace Miniature
{
    /// <summary>촛불·횃불처럼 밝기가 살짝 일렁이는 조명</summary>
    [RequireComponent(typeof(Light))]
    public class FlickerLight : MonoBehaviour
    {
        [Range(0f, 1f)] public float amount = 0.18f;
        public float speed = 7f;
        Light l;
        float baseI, seed;

        void Awake()
        {
            l = GetComponent<Light>();
            baseI = l.intensity;
            seed = Random.value * 100f;
        }

        void Update()
        {
            float n = Mathf.PerlinNoise(seed, Time.time * speed) * 2f - 1f;
            l.intensity = baseI * (1f + n * amount);
        }
    }
}
