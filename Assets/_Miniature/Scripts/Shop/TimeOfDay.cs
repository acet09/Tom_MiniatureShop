using System;
using UnityEngine;

namespace Miniature
{
    /// <summary>아침 → 점심 → 저녁 → 밤. 해(Directional Light)·환경광·하늘 색을 바꾼다.</summary>
    public class TimeOfDay : MonoBehaviour
    {
        [Serializable]
        public class Preset
        {
            public string name;
            public Vector3 sunEuler;
            public Color sunColor = Color.white;
            public float sunIntensity = 1f;
            public Color ambient = new Color(0.3f, 0.28f, 0.25f);
            public float skyExposure = 1f;
            public Color skyTint = new Color(0.5f, 0.5f, 0.5f);
            [Tooltip("창문·등불(팔레트 발광) 밝기")] public float windowGlow = 0.5f;
        }

        public Light sun;
        [Tooltip("창문 불빛이 켜지는 머티리얼 (_EmissionColor 조절)")] public Material[] glowMaterials;
        [Tooltip("미니어처 세계 안(야외)일 때 환경광 배율")] public float outdoorAmbient = 1.5f;
        public bool Outdoor { get; private set; }
        // 1130: 전체적으로 밝게 (환경광 약 2배, 해 1.3배)
        public Preset[] presets =
        {
            new Preset { name = "아침", sunEuler = new Vector3(22, 65, 0), sunColor = new Color(1f, 0.9f, 0.76f), sunIntensity = 1.35f, ambient = new Color(0.40f, 0.37f, 0.33f), skyExposure = 1.2f, skyTint = new Color(0.6f, 0.56f, 0.54f), windowGlow = 0.22f },
            new Preset { name = "점심", sunEuler = new Vector3(55, 140, 0), sunColor = new Color(1f, 0.93f, 0.8f), sunIntensity = 1.5f, ambient = new Color(0.46f, 0.42f, 0.37f), skyExposure = 1.4f, skyTint = new Color(0.55f, 0.53f, 0.55f), windowGlow = 0.12f },
            new Preset { name = "저녁", sunEuler = new Vector3(9, 250, 0), sunColor = new Color(1f, 0.5f, 0.24f), sunIntensity = 1.05f, ambient = new Color(0.32f, 0.23f, 0.18f), skyExposure = 0.9f, skyTint = new Color(0.8f, 0.42f, 0.3f), windowGlow = 1.0f },
            new Preset { name = "밤", sunEuler = new Vector3(38, 300, 0), sunColor = new Color(0.5f, 0.6f, 1f), sunIntensity = 0.22f, ambient = new Color(0.15f, 0.15f, 0.21f), skyExposure = 0.25f, skyTint = new Color(0.18f, 0.22f, 0.42f), windowGlow = 1.7f },
        };

        public int Current { get; private set; }
        public string CurrentName => presets[Mathf.Clamp(Current, 0, presets.Length - 1)].name;

        Material sky;
        Color[] glowBase;

        void Awake()
        {
            if (!sun)
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional) { sun = l; break; }
            if (glowMaterials != null)
            {
                glowBase = new Color[glowMaterials.Length];
                for (int i = 0; i < glowMaterials.Length; i++)
                    if (glowMaterials[i]) glowBase[i] = glowMaterials[i].GetColor("_EmissionColor");
            }
            if (RenderSettings.skybox)
            {
                sky = new Material(RenderSettings.skybox);
                RenderSettings.skybox = sky;
            }
        }

        /// 미니어처 세계 안(야외) ↔ 수리점(실내)
        public void SetOutdoor(bool on)
        {
            Outdoor = on;
            ApplyBlend(Blend);
        }

        // 에셋 머티리얼을 바꾸므로 종료할 때 원래 값으로 돌려 둠
        void OnDestroy()
        {
            if (glowMaterials == null || glowBase == null) return;
            for (int i = 0; i < glowMaterials.Length; i++)
                if (glowMaterials[i]) glowMaterials[i].SetColor("_EmissionColor", glowBase[i]);
        }

        public void Apply(int i) => ApplyBlend(i);

        /// 1205h: 시간대를 소수로 (0 아침 · 1 점심 · 2 저녁 · 3 밤, 1.45 = 늦은 점심) — 두 프리셋 사이를 섞음
        public float Blend { get; private set; }
        Coroutine fadeCo;
        public void FadeTo(float target, float seconds)
        {
            if (fadeCo != null) StopCoroutine(fadeCo);
            if (!isActiveAndEnabled || seconds <= 0f) { ApplyBlend(target); return; }
            fadeCo = StartCoroutine(FadeCo(Blend, target, seconds));
        }
        System.Collections.IEnumerator FadeCo(float a, float b, float sec)
        {
            for (float t = 0f; t < sec; t += Time.deltaTime) { ApplyBlend(Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t / sec))); yield return null; }
            ApplyBlend(b); fadeCo = null;
        }

        static Preset Mix(Preset a, Preset b, float t)
        {
            return new Preset
            {
                name = t < 0.5f ? a.name : b.name,
                sunEuler = Quaternion.Slerp(Quaternion.Euler(a.sunEuler), Quaternion.Euler(b.sunEuler), t).eulerAngles,
                sunColor = Color.Lerp(a.sunColor, b.sunColor, t),
                sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
                ambient = Color.Lerp(a.ambient, b.ambient, t),
                skyExposure = Mathf.Lerp(a.skyExposure, b.skyExposure, t),
                skyTint = Color.Lerp(a.skyTint, b.skyTint, t),
                windowGlow = Mathf.Lerp(a.windowGlow, b.windowGlow, t),
            };
        }

        public void ApplyBlend(float f)
        {
            f = Mathf.Clamp(f, 0f, presets.Length - 1);
            Blend = f;
            int i0 = Mathf.FloorToInt(f), i1 = Mathf.Min(i0 + 1, presets.Length - 1);
            Current = Mathf.RoundToInt(f);
            var p = Mix(presets[i0], presets[i1], f - i0);
            if (sun)
            {
                sun.transform.rotation = Quaternion.Euler(p.sunEuler);
                sun.color = p.sunColor;
                sun.intensity = p.sunIntensity;
            }
            RenderSettings.ambientLight = p.ambient * (Outdoor ? outdoorAmbient : 1f);
            if (glowMaterials != null && glowBase != null)
                for (int g = 0; g < glowMaterials.Length; g++)
                    if (glowMaterials[g]) glowMaterials[g].SetColor("_EmissionColor", glowBase[g] * p.windowGlow);
            if (sky)
            {
                if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", p.skyExposure);
                if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", p.skyTint);
                if (sky.HasProperty("_Tint")) sky.SetColor("_Tint", p.skyTint);
            }
            var cam = Camera.main;
            if (cam && cam.clearFlags == CameraClearFlags.SolidColor) cam.backgroundColor = p.skyTint * p.skyExposure;
            if (fadeCo == null || Time.unscaledTime - lastGI > 0.3f) { lastGI = Time.unscaledTime; DynamicGI.UpdateEnvironment(); }
        }
        float lastGI = -9f;
    }
}
