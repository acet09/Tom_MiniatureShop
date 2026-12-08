// 태신 영역: 미니어처 세계 안에서 왼손 주 버튼(Quest 의 X, 시뮬레이터: Shift 로 왼손 → B 키) → 눈앞에 "미니어처 세계 나가기" 창
// [나가기] = 원래 크기(가게)로 돌아감, [취소] = 창 닫기. 버튼은 레이로 클릭하거나 손으로 누름
// Play 때 스스로 만들어짐 (씬 저장 없음)
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature.Missions
{
    public class MiniatureExitMenu : MonoBehaviour
    {
        InputAction leftB;
        Transform panel;
        int openedFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!MiniatureTravel.Instance || FindAnyObjectByType<MiniatureExitMenu>()) return;
            new GameObject("MiniatureExitMenu (태신, 왼손 B = 나가기 창)").AddComponent<MiniatureExitMenu>();
        }

        void OnEnable()
        {
            leftB = new InputAction("ExitMenuLeftB", InputActionType.Button, "<XRController>{LeftHand}/primaryButton");
            leftB.performed += _ => OnLeftB();
            leftB.Enable();
        }

        void OnDisable() { leftB?.Disable(); leftB?.Dispose(); }

        public void OnLeftB()
        {
            if (!InWorld()) return;
            if (panel && panel.gameObject.activeSelf) Close(); else Open();
        }

        System.Collections.IEnumerator CloseBagNextFrame() { yield return null; ToolBag.Instance?.Close(); }

        void Update()
        {
            if (panel && panel.gameObject.activeSelf && !InWorld()) Close();
        }

        /// 미니어처 안(중세마을 = MiniatureTravel, B 비행선 = AirshipRepair)이고 이동 중이 아님
        static bool InWorld()
        {
            var tr = MiniatureTravel.Instance;
            if (AirshipRepair.Inside) return !AirshipRepair.Busy && !(tr && tr.Busy);
            return tr && tr.InMiniature && !tr.Busy;
        }

        // ------------------------------------------------------------------
        void Open()
        {
            var cam = Camera.main;
            if (!cam) return;
            if (!panel) Build();
            var f = cam.transform.forward; f.y = 0f;
            if (f.sqrMagnitude < 0.01f) f = cam.transform.up;
            f.Normalize();
            panel.position = cam.transform.position + f * 0.7f + Vector3.down * 0.18f;
            panel.rotation = Quaternion.LookRotation(f, Vector3.up);
            panel.gameObject.SetActive(true);
            openedFrame = Time.frameCount;
            ShopSfx.Play(ShopSfx.Click, 0.7f);
        }

        void Close() { if (panel) panel.gameObject.SetActive(false); }

        public void Exit()
        {
            if (Time.frameCount - openedFrame < 3) return;   // 여는 순간 같이 눌리는 것 방지
            Close();
            if (AirshipRepair.Inside) { if (AirshipRepair.Instance) AirshipRepair.Instance.Exit(); return; }
            var tr = MiniatureTravel.Instance;
            Debug.Log($"[ExitMenu] 나가기 (안에 있음 {tr && tr.InMiniature}, 이동 중 {tr && tr.Busy})");
            if (tr && tr.InMiniature && !tr.Busy) tr.ExitToWorkshop();
        }

        void Build()
        {
            panel = new GameObject("ExitMenu (나가기 창)").transform;
            panel.SetParent(transform, false);
            var bgMat = Mat(new Color(0.12f, 0.09f, 0.07f, 0.92f));
            Box(panel, "Bg", new Vector3(0f, 0f, 0.01f), new Vector3(0.5f, 0.26f, 0.01f), bgMat, false);
            Text(panel, "미니어처 세계 나가기", new Vector3(0f, 0.065f, 0f), 0.0055f, Color.white);
            Button(panel, "나가기", new Vector3(-0.11f, -0.05f, -0.01f), new Color(0.86f, 0.48f, 0.19f), Exit);
            Button(panel, "취소", new Vector3(0.11f, -0.05f, -0.01f), new Color(0.45f, 0.42f, 0.38f), Close);
            panel.gameObject.SetActive(false);
        }

        void Button(Transform parent, string label, Vector3 pos, Color col, System.Action onClick)
        {
            var b = Box(parent, "Btn_" + label, pos, new Vector3(0.17f, 0.07f, 0.02f), Mat(col), true);
            Text(b.transform, label, new Vector3(0f, 0f, -0.6f), 0.03f, Color.white, true);
            var si = b.AddComponent<XRSimpleInteractable>();
            si.selectEntered.AddListener(_ => onClick());
            si.activated.AddListener(_ => onClick());
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material m, bool collider)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            if (!collider) Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        static void Text(Transform parent, string s, Vector3 pos, float size, Color c, bool unscale = false)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            if (unscale)
            {
                var ps = parent.lossyScale;
                go.transform.localScale = new Vector3(1f / ps.x, 1f / ps.y, 1f / ps.z) * 0.18f;
            }
            var t = go.AddComponent<TextMesh>();
            var font = KoreanFont.Get(true);
            t.font = font;
            t.text = s;
            t.fontSize = 64;
            t.characterSize = size;
            t.anchor = TextAnchor.MiddleCenter;
            t.alignment = TextAlignment.Center;
            t.color = c;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(font.material);
            go.AddComponent<VRPark.Text3DFix>();
        }

        static Material Mat(Color c)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(sh ? sh : Shader.Find("Unlit/Color"));
            if (c.a < 1f && sh)
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3000;
            }
            m.SetColor("_BaseColor", c);
            m.color = c;
            return m;
        }
    }
}
