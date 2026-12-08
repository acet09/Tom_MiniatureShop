using System.Collections;
using UnityEngine;
using VRPark;

namespace Miniature
{
    /// <summary>
    /// 눈앞에 잠깐 떠오르는 안내 문구 (카메라에 붙은 글자판 + 반투명 배경).
    /// GuideMessage.Show("문구", 초, 좋은소식?) 으로 호출.
    /// </summary>
    public class GuideMessage : MonoBehaviour
    {
        public static GuideMessage Instance { get; private set; }
        /// 지금 떠 있는 안내 (3인칭 관전 카메라가 자막으로 따라 그림)
        public static string CurrentText { get; private set; } = "";
        public static float CurrentAlpha { get; private set; }
        public static bool CurrentPositive { get; private set; }

        [Tooltip("글자 머티리얼 (M_Text3D, 깜빡일 때 대비용)")] public Material textMaterial;
        [Tooltip("항상 맨 위에 그리는 셰이더 (VRPark/HudOverlay)")] public Shader overlayShader;
        [Tooltip("눈앞 거리 (m)")] public float distance = 0.8f;
        [Tooltip("눈높이보다 위(+)/아래(-) (m)")] public float up = 0.04f;
        [Range(0f, 1f)] public float volume = 0.6f;

        Transform root;
        TextMesh text;
        Transform bg;
        Material bgMat;
        AudioSource sfx;
        AudioClip alertClip, okClip;
        Coroutine running;

        void Awake()
        {
            Instance = this;
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;
            alertClip = Beep("sfx_alert", new[] { 330f, 262f }, 0.16f);
            okClip = Beep("sfx_ok", new[] { 660f, 880f, 1320f }, 0.11f);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// 1130: 화면 글자창(안내·목표·말풍선) 전부 끄기. ShopFlow.hideTextUi 로 켜고 끔
        public static bool HideAll;

        public static void Show(string message, float seconds = 4f, bool positive = false)
        {
            if (HideAll) { Debug.Log("[Guide] " + message); return; }
            if (Instance) Instance.ShowMessage(message, seconds, positive);
            else Debug.Log("[Guide] " + message);
        }

        void ShowMessage(string message, float seconds, bool positive)
        {
            if (!root) Build();
            if (!root) return;
            text.text = message;
            CurrentText = message;
            CurrentPositive = positive;
            text.color = positive ? new Color(0.75f, 1f, 0.7f) : new Color(1f, 0.85f, 0.55f);
            // 배경 크기를 글자에 맞춤
            var lines = message.Split('\n');
            int maxLen = 0;
            foreach (var l in lines) maxLen = Mathf.Max(maxLen, l.Length);
            bg.localScale = new Vector3(0.03f * maxLen + 0.08f, 0.055f * lines.Length + 0.05f, 1f);
            sfx.PlayOneShot(positive ? okClip : alertClip, volume);
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Run(seconds));
        }

        IEnumerator Run(float seconds)
        {
            root.gameObject.SetActive(true);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float a = Mathf.Min(1f, Mathf.Min(t / 0.2f, (seconds - t) / 0.4f));
                SetAlpha(a);
                yield return null;
            }
            root.gameObject.SetActive(false);
            CurrentAlpha = 0f;
            running = null;
        }

        void SetAlpha(float a)
        {
            CurrentAlpha = a;
            var c = text.color;
            c.a = a;
            text.color = c;
            bgMat.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.08f, 0.65f * a));
        }

        void LateUpdate()
        {
            if (!root || !root.gameObject.activeSelf) return;
            root.localPosition = new Vector3(0f, up, distance);
            if (root.gameObject.layer != 5) foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5; // UI: 관전 카메라엔 안 보임
            root.localRotation = Quaternion.identity;
        }

        void Build()
        {
            var cam = Camera.main;
            if (!cam) return;
            root = new GameObject("GuideMessage (HUD)").transform;
            root.SetParent(cam.transform, false);

            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "Bg";
            bg = q.transform;
            bg.SetParent(root, false);
            bg.localPosition = new Vector3(0f, 0f, 0.002f);
            if (!overlayShader) overlayShader = Shader.Find("VRPark/HudOverlay");
            // 깊이 무시(ZTest Always) + 화면 페이드(4000)보다 늦게 → 지형·손에 가리지 않음
            bgMat = overlayShader ? new Material(overlayShader) : MiniatureTravel.CreateFadeMaterial();
            bgMat.renderQueue = 4010;
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = bgMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var go = new GameObject("Text");
            go.transform.SetParent(root, false);
            text = go.AddComponent<TextMesh>();
            var font = Miniature.KoreanFont.Get();
            text.font = font;
            text.fontSize = 64;
            text.characterSize = 0.0045f;
            text.lineSpacing = 1.1f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            var mr = go.GetComponent<MeshRenderer>();
            var tmat = overlayShader ? new Material(overlayShader) : new Material(textMaterial ? textMaterial : font.material);
            tmat.mainTexture = font.material.mainTexture;
            tmat.renderQueue = 4011; // 배경 위
            mr.sharedMaterial = tmat;
            go.AddComponent<Text3DFix>(); // 폰트 텍스처가 다시 만들어져도 한글이 깨지지 않게

            root.gameObject.SetActive(false);
        }

        static AudioClip Beep(string name, float[] notes, float noteLen)
        {
            const int rate = 22050;
            int per = (int)(noteLen * rate);
            int n = per * notes.Length + rate / 10;
            var d = new float[n];
            for (int k = 0; k < notes.Length; k++)
            for (int i = 0; i < per; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Clamp01(t * 200f) * Mathf.Exp(-t * 9f);
                d[k * per + i] += Mathf.Sin(2f * Mathf.PI * notes[k] * t) * env * 0.5f
                                + Mathf.Sin(4f * Mathf.PI * notes[k] * t) * env * 0.12f;
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}
