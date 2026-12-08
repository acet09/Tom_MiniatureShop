using System.Collections.Generic;
using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 코드로 만드는 임시 효과음 모음 + 2D 재생. 실제 효과음이 생기면 각 컴포넌트의 Clip 칸에 넣으면 된다.
    /// ShopSfx.Play(ShopSfx.Success) 처럼 사용.
    /// </summary>
    public static class ShopSfx
    {
        static AudioSource src;
        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        public static void Play(AudioClip clip, float volume = 0.8f)
        {
            if (!clip) return;
            if (!src)
            {
                var go = new GameObject("ShopSfx (2D)");
                src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
            }
            src.PlayOneShot(clip, volume);
        }

        public static AudioClip Tick => Get("tick", () => Noise("tick", 0.035f, 160f, 0.25f, 3000f));
        public static AudioClip Click => Get("click", () => Tone("click", new[] { 1400f }, 0.05f, 60f, 0.5f));
        public static AudioClip Paper => Get("paper", () => Noise("paper", 0.35f, 9f, 0.6f, 0f));
        public static AudioClip Accept => Get("accept", () => Tone("accept", new[] { 523f, 659f, 784f }, 0.12f, 7f, 0.5f));
        public static AudioClip Success => Get("success", () => Tone("success", new[] { 659f, 784f, 1046f, 1318f }, 0.11f, 6f, 0.45f));
        public static AudioClip Fail => Get("fail", () => Tone("fail", new[] { 196f, 147f }, 0.2f, 9f, 0.7f, square: true));
        public static AudioClip PowerUp => Get("power", () => Sweep("power", 220f, 880f, 0.7f));
        public static AudioClip Shrink => Get("shrink", () => Sweep("shrink", 900f, 140f, 1.0f));
        public static AudioClip Bell => Get("bell", () => BridgeRepair.Bell("sfx_bell_shop"));
        public static AudioClip Hammer => Get("hammer", () => Noise("hammer", 0.16f, 26f, 0.95f, 170f));
        public static AudioClip Plank => Get("plank", () => Noise("plank", 0.1f, 40f, 0.7f, 420f));
        public static AudioClip Stone => Get("stone", () => Noise("stone", 0.25f, 14f, 0.8f, 95f));
        public static AudioClip Metal => Get("metal", () => Tone("metal", new[] { 880f, 1320f }, 0.09f, 18f, 0.4f, square: true));
        public static AudioClip Portal => Get("portal", () => Sweep("portal", 180f, 720f, 1.4f));
        public static AudioClip Meow => Get("meow", () => Sweep("meow", 820f, 520f, 0.4f));
        public static AudioClip Water => Get("water", () => Noise("water", 1.6f, 1.2f, 0.45f, 0f));
        public static AudioClip Lock => Get("lock", () => Noise("lock", 0.12f, 30f, 0.8f, 600f));
        /// 1205: 가게 문 종 = 녹음한 실제 종소리 (Resources/Sfx/Door/shop_door_bell), 없으면 예전 합성음
        public static AudioClip DoorBell => Get("door", () => Resources.Load<AudioClip>("Sfx/Door/shop_door_bell") ?? Tone("door", new[] { 1318f, 1046f }, 0.28f, 3.5f, 0.45f, bellish: true));
        /// 1205: 문 여는 소리 / 닫는 소리 — 두 개 중 하나를 랜덤으로
        public static AudioClip DoorOpen => Pick("Sfx/Door/door_open_1", "Sfx/Door/door_open_2");
        public static AudioClip DoorClose => Pick("Sfx/Door/door_close_1", "Sfx/Door/door_close_2");
        static AudioClip Pick(string a, string b)
        {
            var ca = Get(a, () => Resources.Load<AudioClip>(a));
            var cb = Get(b, () => Resources.Load<AudioClip>(b));
            if (!ca) return cb; if (!cb) return ca;
            return Random.value < 0.5f ? ca : cb;
        }
        /// 그 자리에서 나는 소리 (가까울수록 크게 · 방향감 있음)
        public static void PlayAt(AudioClip clip, Vector3 pos, float volume = 0.9f)
        {
            if (!clip) return;
            var go = new GameObject("Sfx3D " + clip.name);
            go.transform.position = pos;
            var a = go.AddComponent<AudioSource>();
            a.clip = clip; a.volume = volume; a.spatialBlend = 0.85f; a.minDistance = 1.5f; a.maxDistance = 25f;
            a.rolloffMode = AudioRolloffMode.Linear; a.dopplerLevel = 0f;
            a.Play();
            Object.Destroy(go, clip.length + 0.2f);
        }

        static AudioClip Get(string key, System.Func<AudioClip> make)
        {
            if (cache.TryGetValue(key, out var c) && c) return c;
            c = make();
            cache[key] = c;
            return c;
        }

        const int Rate = 22050;

        static AudioClip Make(string name, float[] d)
        {
            var clip = AudioClip.Create("sfx_" + name, d.Length, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        static AudioClip Tone(string name, float[] notes, float len, float decay, float vol, bool square = false, bool bellish = false)
        {
            int per = (int)(len * Rate);
            int tail = bellish ? Rate : Rate / 8;
            var d = new float[per * notes.Length + tail];
            for (int k = 0; k < notes.Length; k++)
            {
                int i0 = k * per;
                for (int i = i0; i < d.Length; i++)
                {
                    float t = (i - i0) / (float)Rate;
                    if (!bellish && t > len * 1.6f) break;
                    float env = Mathf.Clamp01(t * 300f) * Mathf.Exp(-t * decay);
                    float ph = 2f * Mathf.PI * notes[k] * t;
                    float v = square ? Mathf.Sign(Mathf.Sin(ph)) * 0.5f + Mathf.Sin(ph) * 0.5f : Mathf.Sin(ph);
                    if (bellish) v += 0.35f * Mathf.Sin(ph * 2.76f) * Mathf.Exp(-t * decay * 2f);
                    d[i] += v * env * vol;
                }
            }
            for (int i = 0; i < d.Length; i++) d[i] = Mathf.Clamp(d[i], -1f, 1f);
            return Make(name, d);
        }

        static AudioClip Noise(string name, float len, float decay, float vol, float ringHz)
        {
            int n = (int)(len * Rate);
            var d = new float[n];
            var r = new System.Random(name.GetHashCode());
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Clamp01(t * 400f) * Mathf.Exp(-t * decay);
                y = Mathf.Lerp(y, (float)(r.NextDouble() * 2 - 1), 0.5f);
                float v = y;
                if (ringHz > 0f) v = v * 0.6f + Mathf.Sin(2f * Mathf.PI * ringHz * t) * 0.4f;
                d[i] = v * env * vol;
            }
            return Make(name, d);
        }

        static AudioClip Sweep(string name, float f0, float f1, float len)
        {
            int n = (int)(len * Rate);
            var d = new float[n];
            var r = new System.Random(7);
            float ph = 0f, y = 0f;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n;
                float f = Mathf.Lerp(f0, f1, k * k);
                ph += 2f * Mathf.PI * f / Rate;
                y = Mathf.Lerp((float)(r.NextDouble() * 2 - 1), y, 0.85f);
                float env = Mathf.Sin(Mathf.PI * k);
                d[i] = (Mathf.Sin(ph) * 0.35f + y * 0.3f) * env;
            }
            return Make(name, d);
        }
    }
}
