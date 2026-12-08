using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Miniature
{
    /// <summary>망치로 n번 두드리면 고정되는 곳 (판자·이음매). Ready 일 때만 맞음.</summary>
    public class Hammerable : MonoBehaviour
    {
        public int hitsNeeded = 3;
        [Tooltip("맞을 때 살짝 눌리는 부분 (비우면 이 오브젝트)")] public Transform visual;
        [Tooltip("맞을 수 있는 상태 (예: 판자를 끼운 뒤)")] public bool ready = true;
        public UnityEvent onFixed;

        public int Hits { get; private set; }
        public bool Done { get; private set; }

        static readonly List<Hammerable> all = new List<Hammerable>();
        Hammer.Target target;   // 1208d: 휘둘러 맞추기 판정 대상
        void OnEnable()
        {
            all.Add(this);
            target ??= new Hammer.Target { pos = () => transform.position, active = () => this && !Done && ready && isActiveAndEnabled, radius = 0.03f, onHit = Hit };
            Hammer.Targets.Add(target);
        }
        void OnDisable() { all.Remove(this); Hammer.Targets.Remove(target); }

        public static Hammerable Nearest(Vector3 p, float r)
        {
            Hammerable best = null;
            float bd = r * r;
            foreach (var h in all)
            {
                if (!h || h.Done || !h.ready || !h.isActiveAndEnabled) continue;
                float d = (h.transform.position - p).sqrMagnitude;
                if (d < bd) { bd = d; best = h; }
            }
            return best;
        }

        public void Hit()
        {
            if (Done || !ready) return;
            Hits++;
            StartCoroutine(Bump());
            if (Hits >= hitsNeeded)
            {
                Done = true;
                ShopSfx.Play(ShopSfx.Success, 0.6f);
                onFixed?.Invoke();
            }
            else GuideMessage.Show($"쾅! ({Hits}/{hitsNeeded})", 0.8f, true);
        }

        IEnumerator Bump()
        {
            var v = visual ? visual : transform;
            var p0 = v.localPosition;
            v.localPosition = p0 + Vector3.down * 0.015f / Mathf.Max(0.001f, v.lossyScale.y) * v.localScale.y;
            yield return new WaitForSeconds(0.06f);
            v.localPosition = p0;
        }
    }
}
