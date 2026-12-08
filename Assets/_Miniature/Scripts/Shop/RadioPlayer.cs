using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace Miniature
{
    /// <summary>
    /// 공방 라디오 (1204 오프닝). 누르면 켜지고/꺼진다. 음악 파일이 없으면 오르골풍 루프를 직접 만들어 튼다.
    /// 1208g: 곡 3개 (1 오르골 · 2 느린 재즈 · 3 왈츠 — 비우면 코드로 만듦) + 볼륨 다이얼 + 다음 곡 노브
    ///  · Knob_Vol = 잡고 손목을 돌려 볼륨 (RadioDial)
    ///  · Knob_Tune = 누르면 다음 곡 (PressButton)
    ///  노브 부품은 Play 때 코드로 붙임 → 씬 저장 필요 없음
    /// </summary>
    [RequireComponent(typeof(PressButton))]
    [RequireComponent(typeof(AudioSource))]
    public class RadioPlayer : MonoBehaviour
    {
        [Tooltip("비우면 자체 생성 음악 (1번 곡 · 오르골)")] public AudioClip music;
        [Tooltip("1208g: 2·3번 곡 (비우면 자체 생성: 느린 재즈 · 왈츠)")] public AudioClip[] moreTracks = new AudioClip[2];
        [Tooltip("1208g: 곡 이름 (다음 곡으로 넘길 때 잠깐 보임)")] public string[] trackNames = { "오르골", "느린 재즈", "왈츠" };
        [Range(0f, 1f)] public float volume = 0.45f;
        [Tooltip("켜지면 빛나는 다이얼")] public Renderer dial;
        [Header("1208g: 노브 (비우면 자식 Knob_Vol · Knob_Tune)")]
        public Transform volumeKnob;
        public Transform tuneKnob;
        [Tooltip("다음 곡으로 넘길 때 곡 이름 안내")] public bool showTrackName = true;

        public bool IsOn { get; private set; }
        public event System.Action Changed;

        public const int TrackCount = 3;
        /// 지금 곡 (0 ~ 2)
        public int Track { get; private set; }
        public string TrackName => trackNames != null && Track < trackNames.Length ? trackNames[Track] : (Track + 1) + "번 곡";
        public RadioDial VolumeDial { get; private set; }
        public PressButton TuneButton { get; private set; }

        AudioSource src;
        PressButton button;
        Material dialMat;
        Color dialEmission;
        readonly AudioClip[] clips = new AudioClip[TrackCount];
        // 1208g: 곡 만들기(0.2~0.3초)는 Play 시작 때 뒤에서(다른 스레드) 미리 → 처음 켤 때·곡 넘길 때 화면이 끊기지 않게
        readonly System.Threading.Tasks.Task<float[]>[] gen = new System.Threading.Tasks.Task<float[]>[TrackCount];
        const int Rate = 22050;
        static readonly string[] ClipNames = { "RadioTune", "RadioJazz", "RadioWaltz" };
        Transform tunePivot;
        Coroutine tuneAnim;

        void Awake()
        {
            src = GetComponent<AudioSource>();
            src.playOnAwake = false; src.loop = true; src.spatialBlend = 0.85f; src.minDistance = 1.2f; src.maxDistance = 14f;
            button = GetComponent<PressButton>();
            button.onPressed.AddListener(Toggle);
            for (int i = 0; i < TrackCount; i++)
            {
                if (Assigned(i)) continue;
                int k = i;
                gen[i] = System.Threading.Tasks.Task.Run(() => Generate(k));
            }
            if (dial)
            {
                dialMat = dial.material;
                dialMat.EnableKeyword("_EMISSION");
                dialEmission = dialMat.GetColor("_EmissionColor");
                dialMat.SetColor("_EmissionColor", Color.black);
            }
        }

        // 모든 Awake 뒤 (라디오 본체의 잡기 판정이 자기 콜라이더만 챙긴 다음) 노브를 따로 붙임
        void Start() => SetupKnobs();

        public void Press() => button.Press();
        public void Toggle() => SetOn(!IsOn);

        public void SetOn(bool on)
        {
            IsOn = on;
            if (on)
            {
                src.clip = Clip(Track); src.volume = volume; src.Play();
            }
            else src.Stop();
            if (dialMat) dialMat.SetColor("_EmissionColor", on ? dialEmission * 1.6f : Color.black);
            Changed?.Invoke();
        }

        /// 1208g: 볼륨 (0~1). 다이얼이 부름
        public void SetVolume(float v)
        {
            volume = Mathf.Clamp01(v);
            if (src) src.volume = volume;
        }

        /// 1208g: 다음 곡 (꺼져 있으면 곡만 바꿔 두고, 켜면 그 곡부터)
        public void NextTrack() => SetTrack((Track + 1) % TrackCount);

        public void SetTrack(int i)
        {
            Track = ((i % TrackCount) + TrackCount) % TrackCount;
            if (IsOn) { src.clip = Clip(Track); src.time = 0f; src.Play(); }
            if (tunePivot)
            {
                if (tuneAnim != null) StopCoroutine(tuneAnim);
                tuneAnim = StartCoroutine(TurnTo(tunePivot, -60f * Track));
            }
            if (showTrackName) HintToast.Show("라디오 " + (Track + 1) + "번 곡\n" + TrackName, 1.8f);
            Changed?.Invoke();
        }

        AudioClip Assigned(int i) => i == 0 ? music : (moreTracks != null && moreTracks.Length >= i ? moreTracks[i - 1] : null);

        AudioClip Clip(int i)
        {
            if (clips[i]) return clips[i];
            var c = Assigned(i);
            if (!c)
            {
                float[] data = null;
                try { if (gen[i] != null) data = gen[i].Result; } catch (System.Exception e) { Debug.LogWarning("[RadioPlayer] 곡 미리 만들기 실패 → 지금 만듦: " + e.Message); }
                if (data == null) data = Generate(i);
                c = AudioClip.Create(ClipNames[i], data.Length, 1, Rate, false);
                c.SetData(data, 0);
            }
            return clips[i] = c;
        }

        static float[] Generate(int i) => i == 0 ? TuneData() : i == 1 ? JazzData() : WaltzData();

        // ------------------------------------------------------------------ 노브 (1208g)
        void SetupKnobs()
        {
            if (!volumeKnob) volumeKnob = transform.Find("Knob_Vol");
            if (!tuneKnob) tuneKnob = transform.Find("Knob_Tune");
            if (volumeKnob && !VolumeDial)
            {
                var p = MakePivot(volumeKnob, "VolumeDial (잡고 돌려 볼륨)", 0.046f);
                VolumeDial = p.gameObject.AddComponent<RadioDial>();
                VolumeDial.radio = this;
                VolumeDial.SetValue(volume);
            }
            if (tuneKnob && !TuneButton)
            {
                tunePivot = MakePivot(tuneKnob, "TuneKnob (누르면 다음 곡)", 0.04f);
                TuneButton = tunePivot.gameObject.AddComponent<PressButton>();
                TuneButton.cap = tuneKnob;
                TuneButton.pressOffset = new Vector3(0f, 0f, -0.004f);   // 라디오 안쪽으로 살짝 눌림
                if (TuneButton.onPressed == null) TuneButton.onPressed = new UnityEvent();
                TuneButton.onPressed.AddListener(NextTrack);
            }
        }

        /// 노브 가운데에 라디오와 같은 방향(로컬 +Z = 라디오 앞)의 축을 만들고, 노브를 그 아래로 옮김 + 흰 표시줄 + 잡기 판정(조금 크게)
        Transform MakePivot(Transform knob, string name, float width)
        {
            var r = knob.GetComponent<Renderer>();
            var b = r ? r.bounds : new Bounds(knob.position, Vector3.one * 0.03f);
            var p = new GameObject(name).transform;
            p.SetParent(transform, false);
            p.SetPositionAndRotation(b.center, transform.rotation);
            knob.SetParent(p, true);
            var ext = p.InverseTransformVector(b.extents);
            ext = new Vector3(Mathf.Abs(ext.x), Mathf.Abs(ext.y), Mathf.Abs(ext.z));
            float radius = Mathf.Min(ext.x, ext.y);
            // 돌아간 정도가 보이게 앞면에 흰 줄
            var mark = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(mark.GetComponent<Collider>());   // 바로 지움 (늦게 지우면 노브 잡기 판정 목록에 빈 칸이 남음)
            mark.name = "표시줄";
            mark.transform.SetParent(p, false);
            mark.transform.localPosition = new Vector3(0f, radius * 0.5f, ext.z + 0.0012f);
            mark.transform.localScale = new Vector3(0.0035f, radius * 0.9f, 0.002f);
            var mr = mark.GetComponent<Renderer>();
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh) { var m = new Material(sh); m.SetColor("_BaseColor", new Color(0.95f, 0.93f, 0.85f)); mr.sharedMaterial = m; }
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // 잡기·누르기 판정: 작은 노브라 조금 크게 (옆 노브와 겹치지 않게 폭 제한)
            var bc = p.gameObject.AddComponent<BoxCollider>();
            bc.size = new Vector3(width, Mathf.Max(0.05f, ext.y * 2f + 0.01f), Mathf.Max(0.04f, ext.z * 2f + 0.012f));
            bc.center = Vector3.zero;
            return p;
        }

        IEnumerator TurnTo(Transform t, float deg)
        {
            var r0 = t.localRotation; var r1 = Quaternion.AngleAxis(deg, Vector3.forward);
            for (float k = 0f; k < 0.25f; k += Time.deltaTime) { t.localRotation = Quaternion.Slerp(r0, r1, Mathf.SmoothStep(0f, 1f, k / 0.25f)); yield return null; }
            t.localRotation = r1;
            tuneAnim = null;
        }

        // ---- 1번 곡: 오르골 + 낮은 베이스, 라디오처럼 살짝 지글거리는 16마디 루프 ----
        static float[] TuneData()
        {
            const int rate = Rate;
            float bpm = 92f, beat = 60f / bpm;
            int[][] chords = { new[] { 60, 64, 67, 71 }, new[] { 57, 60, 64, 67 }, new[] { 53, 57, 60, 64 }, new[] { 55, 59, 62, 65 } };
            int[] arp = { 0, 1, 2, 3, 2, 1, 2, 3 };
            int bars = 8; float len = bars * 4 * beat;
            int n = Mathf.CeilToInt(len * rate);
            var d = new float[n];
            for (int b = 0; b < bars; b++)
            {
                var ch = chords[b % 4];
                float t0 = b * 4 * beat;
                for (int k = 0; k < 8; k++) Note(d, rate, t0 + k * beat * 0.5f, Midi(ch[arp[k]] + 12), 1.1f, 0.16f, 3.2f, true);
                Note(d, rate, t0, Midi(ch[0] - 12), 4 * beat, 0.16f, 0.9f, false);
                Note(d, rate, t0 + 2 * beat, Midi(ch[2] - 12), 2 * beat, 0.1f, 1.2f, false);
                if (b % 2 == 1) Note(d, rate, t0 + 3 * beat, Midi(ch[3] + 24), 0.8f, 0.07f, 4f, true);
            }
            return RadioSound(d, 7, 0.35f);
        }

        // ---- 1208g 2번 곡: 느린 재즈 — 스윙 8분, 워킹 베이스, 일렉 피아노 컴핑, 브러시 (ii-V-I-VI 8마디) ----
        static float[] JazzData()
        {
            const int rate = Rate;
            float beat = 60f / 84f;
            // 코드 (베이스 4음 = 워킹, 피아노 보이싱)
            int[][] bass = { new[] { 50, 53, 57, 55 }, new[] { 43, 47, 50, 49 }, new[] { 48, 52, 55, 46 }, new[] { 45, 49, 52, 51 } };
            int[][] voic = { new[] { 53, 57, 60, 64 }, new[] { 53, 59, 64 }, new[] { 52, 55, 59, 62 }, new[] { 55, 61, 64 } };
            // 멜로디 (박, 음, 길이) — 마디마다, 4마디 두 번 (두 번째는 끝을 바꿈)
            float[][] mel =
            {
                new float[] { 0f, 69, 1f,   1.66f, 72, 0.34f,   2f, 76, 1.4f },
                new float[] { 0.66f, 77, 0.34f,   1f, 76, 0.66f,   1.66f, 74, 0.34f,   2f, 71, 1.6f },
                new float[] { 0f, 72, 1.4f,   2f, 71, 0.66f,   2.66f, 67, 0.34f,   3f, 64, 0.9f },
                new float[] { 0.66f, 67, 0.34f,   1f, 69, 0.66f,   1.66f, 73, 0.34f,   2f, 76, 1.6f },
                new float[] { 0f, 77, 1f,   1.66f, 76, 0.34f,   2f, 74, 1.4f },
                new float[] { 0f, 71, 0.66f,   0.66f, 74, 0.34f,   1f, 77, 1f,   2.66f, 76, 0.34f,   3f, 74, 0.9f },
                new float[] { 0f, 76, 2.6f,   3f, 72, 0.9f },
                new float[] { 0f, 73, 1f,   1.66f, 76, 0.34f,   2f, 74, 1.8f },
            };
            int bars = 8; float len = bars * 4 * beat;
            int n = Mathf.CeilToInt(len * rate);
            var d = new float[n];
            var rng = new System.Random(11);
            for (int b = 0; b < bars; b++)
            {
                int c = b % 4; float t0 = b * 4 * beat;
                for (int k = 0; k < 4; k++) Pluck(d, rate, t0 + k * beat, Midi(bass[c][k] - 12), beat * 0.95f, 0.22f);   // 워킹 베이스
                foreach (var m in voic[c])
                {
                    EPiano(d, rate, t0, Midi(m), beat * 1.3f, 0.055f);                    // 1박
                    EPiano(d, rate, t0 + beat * 2.66f, Midi(m), beat * 0.9f, 0.045f);    // 3박 엇박
                }
                var ml = mel[b];
                for (int k = 0; k + 2 < ml.Length; k += 3) Vibe(d, rate, t0 + ml[k] * beat, Midi((int)ml[k + 1]), ml[k + 2] * beat, 0.11f);
                // 브러시: 2·4박 스네어 쓸기 + 스윙 라이드
                Noise(d, rate, rng, t0 + beat, 0.22f, 0.05f, 10f);
                Noise(d, rate, rng, t0 + 3 * beat, 0.22f, 0.05f, 10f);
                foreach (var rb in new[] { 0f, 1f, 1.66f, 2f, 3f, 3.66f }) Noise(d, rate, rng, t0 + rb * beat, 0.12f, 0.018f, 28f);
            }
            return RadioSound(d, 13, 0.4f);
        }

        // ---- 1208g 3번 곡: 왈츠 — 쿵짝짝 + 아코디언풍 멜로디 (F장조 16마디) ----
        static float[] WaltzData()
        {
            const int rate = Rate;
            float beat = 60f / 156f;
            int[] roots = { 41, 36, 36, 41, 46, 41, 36, 41 };                         // F C7 C7 F Bb F C7 F
            int[][] chord = { new[] { 57, 60, 65 }, new[] { 58, 60, 64 }, new[] { 58, 60, 64 }, new[] { 57, 60, 65 }, new[] { 58, 62, 65 }, new[] { 57, 60, 65 }, new[] { 58, 60, 64 }, new[] { 57, 60, 65 } };
            float[][] mel =
            {
                new float[] { 0f, 69, 1f,   1f, 72, 1f,   2f, 69, 1f },
                new float[] { 0f, 67, 1.5f,   1.5f, 65, 0.5f,   2f, 64, 1f },
                new float[] { 0f, 67, 1f,   1f, 70, 1f,   2f, 67, 1f },
                new float[] { 0f, 69, 3f },
                new float[] { 0f, 74, 1f,   1f, 72, 1f,   2f, 70, 1f },
                new float[] { 0f, 69, 1.5f,   1.5f, 67, 0.5f,   2f, 65, 1f },
                new float[] { 0f, 64, 1f,   1f, 67, 1f,   2f, 70, 1f },
                new float[] { 0f, 65, 3f },
            };
            int bars = 16; float len = bars * 3 * beat;
            int n = Mathf.CeilToInt(len * rate);
            var d = new float[n];
            for (int b = 0; b < bars; b++)
            {
                int c = b % 8; float t0 = b * 3 * beat;
                Pluck(d, rate, t0, Midi(roots[c]), beat * 0.9f, 0.24f);                 // 쿵
                foreach (var m in chord[c])
                {
                    Note(d, rate, t0 + beat, Midi(m), beat * 0.7f, 0.04f, 5f, false);   // 짝
                    Note(d, rate, t0 + 2 * beat, Midi(m), beat * 0.7f, 0.035f, 5f, false);   // 짝
                }
                var ml = mel[c];
                int up = b >= 8 ? 12 : 0;                                              // 두 번째는 한 옥타브 위
                for (int k = 0; k + 2 < ml.Length; k += 3) Reed(d, rate, t0 + ml[k] * beat, Midi((int)ml[k + 1] + up), ml[k + 2] * beat * 0.95f, up > 0 ? 0.075f : 0.095f);
            }
            return RadioSound(d, 17, 0.32f);
        }

        /// 라디오 대역 느낌(저역 통과) + 살짝 지글거림 + 세 곡 크기 맞춤 (스레드에서 돌아도 됨: 유니티 오브젝트 안 씀)
        static float[] RadioSound(float[] d, int seed, float lpk)
        {
            var rng = new System.Random(seed);
            float lp = 0f, peak = 0f; double sum = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float hiss = (float)(rng.NextDouble() * 2 - 1) * 0.012f;
                if (rng.NextDouble() < 0.0004) hiss += 0.08f;
                lp += (d[i] + hiss - lp) * lpk;
                d[i] = lp;
                peak = Mathf.Max(peak, Mathf.Abs(lp));
                sum += lp * lp;
            }
            float rms = d.Length > 0 ? (float)System.Math.Sqrt(sum / d.Length) : 0f;
            float g = rms > 1e-4f ? TargetRms / rms : 1f;            // 곡마다 들리는 크기를 비슷하게
            if (peak * g > 0.95f) g = 0.95f / Mathf.Max(peak, 1e-4f);   // 찢어지는 소리 방지
            for (int i = 0; i < d.Length; i++) d[i] = Mathf.Clamp(d[i] * g, -1f, 1f);
            return d;
        }
        const float TargetRms = 0.09f;

        static float Midi(int m) => 440f * Mathf.Pow(2f, (m - 69) / 12f);

        static void Note(float[] d, int rate, float start, float f, float dur, float amp, float decay, bool bell)
        {
            int s = (int)(start * rate), e = Mathf.Min(d.Length, s + (int)(dur * rate));
            for (int i = Mathf.Max(0, s); i < e; i++)
            {
                float t = (i - s) / (float)rate;
                float env = Mathf.Exp(-t * decay) * Mathf.Min(1f, t * 200f);
                float w = Mathf.Sin(2 * Mathf.PI * f * t);
                if (bell) w += 0.35f * Mathf.Sin(2 * Mathf.PI * f * 2.01f * t) * Mathf.Exp(-t * 6f);
                else w += 0.25f * Mathf.Sin(2 * Mathf.PI * f * 2f * t);
                d[i] += w * env * amp;
            }
        }

        // 1208g: 악기 소리 몇 가지 (사인파 합성)
        static void Pluck(float[] d, int rate, float start, float f, float dur, float amp)   // 콘트라베이스 비슷하게 퉁
        {
            int s = (int)(start * rate), e = Mathf.Min(d.Length, s + (int)(dur * rate));
            for (int i = Mathf.Max(0, s); i < e; i++)
            {
                float t = (i - s) / (float)rate;
                float env = Mathf.Exp(-t * 3.5f) * Mathf.Min(1f, t * 300f) * Mathf.Min(1f, (e - i) / (rate * 0.02f));
                float w = Mathf.Sin(2 * Mathf.PI * f * t) + 0.45f * Mathf.Sin(2 * Mathf.PI * f * 2f * t) * Mathf.Exp(-t * 8f) + 0.2f * Mathf.Sin(2 * Mathf.PI * f * 3f * t) * Mathf.Exp(-t * 14f);
                d[i] += w * env * amp;
            }
        }

        static void EPiano(float[] d, int rate, float start, float f, float dur, float amp)   // 일렉 피아노
        {
            int s = (int)(start * rate), e = Mathf.Min(d.Length, s + (int)(dur * rate));
            for (int i = Mathf.Max(0, s); i < e; i++)
            {
                float t = (i - s) / (float)rate;
                float env = Mathf.Exp(-t * 1.6f) * Mathf.Min(1f, t * 150f) * Mathf.Min(1f, (e - i) / (rate * 0.03f));
                float trem = 1f + 0.12f * Mathf.Sin(2 * Mathf.PI * 4.5f * t);
                float w = Mathf.Sin(2 * Mathf.PI * f * t + 0.6f * Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t * 4f));
                d[i] += w * env * amp * trem;
            }
        }

        static void Vibe(float[] d, int rate, float start, float f, float dur, float amp)   // 비브라폰
        {
            int s = (int)(start * rate), e = Mathf.Min(d.Length, s + (int)((dur + 0.6f) * rate));
            for (int i = Mathf.Max(0, s); i < e; i++)
            {
                float t = (i - s) / (float)rate;
                float env = Mathf.Exp(-t * (t < dur ? 1.4f : 5f)) * Mathf.Min(1f, t * 250f);
                float trem = 1f + 0.25f * Mathf.Sin(2 * Mathf.PI * 5.5f * t);
                float w = Mathf.Sin(2 * Mathf.PI * f * t) + 0.18f * Mathf.Sin(2 * Mathf.PI * f * 4f * t) * Mathf.Exp(-t * 9f);
                d[i] += w * env * amp * trem;
            }
        }

        static void Reed(float[] d, int rate, float start, float f, float dur, float amp)   // 아코디언 비슷한 리드 (살짝 어긋난 두 음)
        {
            int s = (int)(start * rate), e = Mathf.Min(d.Length, s + (int)(dur * rate));
            for (int i = Mathf.Max(0, s); i < e; i++)
            {
                float t = (i - s) / (float)rate;
                float env = Mathf.Min(1f, t * 25f) * Mathf.Min(1f, (e - i) / (rate * 0.04f)) * (0.85f + 0.15f * Mathf.Exp(-t * 3f));
                float w = 0f;
                for (int h = 1; h <= 4; h++)
                {
                    float a = 1f / h;
                    w += a * Mathf.Sin(2 * Mathf.PI * f * h * t) + a * 0.7f * Mathf.Sin(2 * Mathf.PI * f * 1.004f * h * t);
                }
                d[i] += w * env * amp * 0.5f;
            }
        }

        static void Noise(float[] d, int rate, System.Random rng, float start, float dur, float amp, float decay)   // 브러시·심벌
        {
            int s = (int)(start * rate), e = Mathf.Min(d.Length, s + (int)(dur * rate));
            float hp = 0f, prev = 0f;
            for (int i = Mathf.Max(0, s); i < e; i++)
            {
                float t = (i - s) / (float)rate;
                float x = (float)(rng.NextDouble() * 2 - 1);
                hp = 0.85f * (hp + x - prev); prev = x;   // 높은 소리만
                d[i] += hp * Mathf.Exp(-t * decay) * Mathf.Min(1f, t * 400f) * amp;
            }
        }
    }
}
