using UnityEngine;
using VRPark;

namespace Miniature
{
    /// <summary>
    /// 시선 왼쪽에 항상 떠 있는 목표·체크리스트 창 (지형·손에 가리지 않음).
    /// GoalHud.Instance.Set("목표 문장", "체크리스트 여러 줄")
    /// </summary>
    public class GoalHud : MonoBehaviour
    {
        public static GoalHud Instance { get; private set; }
        /// 목표창 내용 (3인칭 관전 카메라용)
        public string CurrentText { get; private set; } = "";
        public bool Visible => visible;

        public Shader overlayShader;
        [Tooltip("카메라 기준 위치 (왼쪽·위·앞)")] public Vector3 offset = new Vector3(-0.5f, 0.2f, 0.9f);
        public float charSize = 0.0026f;

        Transform root, bg;
        TextMesh text;
        Material bgMat;
        string goal = "", list = "";
        bool visible = true;
        float flash;

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        public void Set(string goalText, string checklist = null)
        {
            if (goalText != null && goalText != goal) flash = 1f;
            if (goalText != null) goal = goalText;
            if (checklist != null) list = checklist;
            Refresh();
        }

        public void Show(bool on)
        {
            visible = on;
            if (root) root.gameObject.SetActive(on && !GuideMessage.HideAll);
        }

        void Refresh()
        {
            if (!root) Build();
            if (!root) return;
            string s = "<b>목표</b>\n" + goal;
            if (!string.IsNullOrEmpty(list)) s += "\n\n" + list;
            text.text = s;
            CurrentText = s;
            var lines = s.Split('\n');
            int maxLen = 0;
            foreach (var l in lines) maxLen = Mathf.Max(maxLen, StripTags(l).Length);
            float w = charSize * 6.9f * maxLen + 0.03f;
            float h = charSize * 13.5f * lines.Length + 0.03f;
            bg.localScale = new Vector3(w, h, 1f);
            bg.localPosition = new Vector3(w * 0.5f - 0.015f, -h * 0.5f + 0.015f, 0.002f);
            root.gameObject.SetActive(visible && !GuideMessage.HideAll);
        }

        static string StripTags(string s) => System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", "");

        void LateUpdate()
        {
            if (!root) return;
            root.localPosition = offset;
            root.localRotation = Quaternion.Euler(0f, -28f, 0f); // 살짝 안쪽을 향함
            if (flash > 0f)
            {
                flash = Mathf.Max(0f, flash - Time.deltaTime * 0.6f);
                bgMat.SetColor("_BaseColor", Color.Lerp(new Color(0.05f, 0.05f, 0.08f, 0.6f), new Color(0.6f, 0.45f, 0.1f, 0.75f), flash));
            }
        }

        void Build()
        {
            var cam = Camera.main;
            if (!cam) return;
            if (!overlayShader) overlayShader = Shader.Find("VRPark/HudOverlay");
            root = new GameObject("GoalHud (목표창)").transform;
            root.SetParent(cam.transform, false);

            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "Bg";
            bg = q.transform;
            bg.SetParent(root, false);
            bgMat = new Material(overlayShader) { renderQueue = 4005 };
            bgMat.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.08f, 0.6f));
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = bgMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var go = new GameObject("Text");
            go.transform.SetParent(root, false);
            text = go.AddComponent<TextMesh>();
            var font = Miniature.KoreanFont.Get();
            text.font = font;
            text.fontSize = 64;
            text.characterSize = charSize;
            text.lineSpacing = 1.05f;
            text.anchor = TextAnchor.UpperLeft;
            text.alignment = TextAlignment.Left;
            text.richText = true;
            text.color = new Color(1f, 0.95f, 0.85f);
            var tm = new Material(overlayShader) { renderQueue = 4006, mainTexture = font.material.mainTexture };
            go.GetComponent<MeshRenderer>().sharedMaterial = tm;
            go.AddComponent<Text3DFix>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5; // UI
        }
    }
}
