using UnityEngine;

namespace Miniature
{
    /// <summary>
    /// 1208c: 수리 안내 최소화 공용 도우미.
    ///  · Minimal — 켜면 수리 중 긴 안내 글 대신 시각 신호 + (실수할 때 / 막혔을 때만) 짧은 한 줄 (PlanTutorial.minimalRepairText 가 정함)
    ///  · NeedTool("펜치") → "펜치가 필요해요" (+ 가방을 아직 한 번도 안 열었으면 "(왼손 Y)")
    ///  · Burst(위치) — 완료 반짝임 + 효과음 (글 대신)
    /// </summary>
    public static class RepairCue
    {
        public static bool Minimal = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Minimal = true; }

        /// 받침 있는 글자면 "이", 없으면 "가"
        public static string IGa(string word)
        {
            if (string.IsNullOrEmpty(word)) return "가";
            char c = word[word.Length - 1];
            if (c < 0xAC00 || c > 0xD7A3) return "가";
            return (c - 0xAC00) % 28 != 0 ? "이" : "가";
        }

        public static string NeedTool(string label)
        {
            var s = label + IGa(label) + " 필요해요";
            if (!ToolBag.EverOpened) s += "\n(공구 가방 = 왼손 Y)";
            return s;
        }

        /// 완료 반짝임: 금색 작은 빛 조각이 퍼졌다 사라짐 + 성공 소리
        public static void Burst(Vector3 at, float size = 1f, bool sound = true)
        {
            if (sound) ShopSfx.PlayAt(ShopSfx.Success, at, 0.6f);
            var go = new GameObject("RepairCue Burst (완료 반짝임)");
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.6f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f * size, 0.7f * size);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f * size, 0.03f * size);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.45f), new Color(1f, 1f, 0.85f));
            main.gravityModifier = 0.15f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(28 * Mathf.Clamp(size, 0.5f, 2f))) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.04f * size;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var sha = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sha) { var m = new Material(sha); m.SetColor("_BaseColor", Color.white); r.sharedMaterial = m; }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }
    }
}
