using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs;

namespace Miniature
{
    /// <summary>
    /// 컨트롤러 대신 보이는 손 모델 (기본 도형으로 만든 장갑 손).
    ///  - 그립(Select Value)  → 중지·약지·새끼 + 엄지가 접힘
    ///  - 트리거(Activate Value) → 검지가 접힘
    /// 컨트롤러 그립 자세 기준: +Z = 손가락 방향, +Y = 엄지 쪽(위), 오른손 손바닥은 -X 를 향함.
    /// 왼손은 X 축을 뒤집어(-1) 거울처럼 만든다.
    /// 에디터 설정 메뉴에서 Build() 로 미리 만들어 두고, 비어 있으면 실행 중에 만든다.
    /// </summary>
    public class ControllerHand : MonoBehaviour
    {
        public bool isLeft;
        public Material skinMaterial;
        public Material cuffMaterial;
        [Tooltip("드라이버 손잡이 / 쇠 부분")] public Material toolHandleMaterial;
        public Material toolMetalMaterial;
        [Tooltip("손에 쥘 드라이버 메쉬 (공구 가방과 같은 디자인, 비우면 기본 도형)")] public Mesh screwdriverMesh;
        public Material screwdriverMaterial;

        [Header("크기·위치")]
        [Tooltip("손 크기 배율")] public float handScale = 0.8f;
        [Tooltip("컨트롤러 기준 손 위치 보정 (m). Y 가 - 면 아래로")] public Vector3 handOffset = new Vector3(0f, -0.05f, -0.02f);

        [Header("접힘 각도 (도)")]
        public Vector3 fingerCurl = new Vector3(70f, 95f, 70f);  // 손가락 마디별 최대
        public Vector3 fingerRelax = new Vector3(8f, 12f, 8f);   // 아무것도 안 누를 때
        public float thumbCurl = 40f;
        public float smooth = 18f;

        [SerializeField, HideInInspector] Transform[] joints;   // 검지·중지·약지·새끼 × 3마디
        [SerializeField, HideInInspector] Transform[] thumb;    // 2마디
        [SerializeField, HideInInspector] Quaternion thumbBase;
        [SerializeField, HideInInspector] int builtVersion;
        const int BuildVersion = 2; // 1129: 부드러운 손 (둥근 손바닥·가늘어지는 손가락·3마디 엄지·스프링 움직임)

        InputAction gripAction, triggerAction;
        float grip, trigger;
        GameObject heldTool;

        /// 드라이버를 들고 있는지
        public bool HoldingTool => heldTool && heldTool.activeSelf;

        // 1204r: 공구 가방에서 집은 공구를 쥐는 주먹 자세 + 쥐는 자리
        bool gripOverride;
        Transform gripAnchor;
        [Header("1204t: 가방 공구 쥘 때")]
        [Tooltip("공구를 쥘 때 손가락 접힘 정도 (1 = 꽉 쥔 주먹, 작을수록 손잡이 굵기만큼 비어 있음)")] public float toolHoldCurl = 0.75f;
        [Tooltip("주먹 구멍 가운데 (손 모델 기준, 손 크기 배율 적용 전)")] public Vector3 toolHoldCenter = new Vector3(0.002f, 0f, -0.014f);
        [Tooltip("공구가 앞으로 기우는 각도 (손가락 줄과 나란할수록 안 뚫림)")] public float toolGripTilt = 12f;
        /// 켜면 버튼과 상관없이 공구를 쥔 주먹 자세 유지
        public void SetGripOverride(bool on) => gripOverride = on;
        /// 주먹 가운데 (forward = 공구 끝이 향하는 방향, 손에 든 드라이버와 같은 자세)
        public Transform GripAnchor
        {
            get
            {
                if (!gripAnchor)
                {
                    gripAnchor = new GameObject("GripAnchor (공구 쥐는 자리)").transform;
                    gripAnchor.SetParent(transform, false);
                }
                var root = transform.Find("Hand");
                if (root)
                {
                    gripAnchor.position = root.TransformPoint(toolHoldCenter);
                    gripAnchor.rotation = transform.rotation * Quaternion.Euler(toolGripTilt, 0f, 0f) * Quaternion.Euler(-90f, 0f, 0f);
                }
                return gripAnchor;
            }
        }

        // 손가락: 손등 쪽 높이(y), 마디 길이 3개, 굵기
        static readonly (string name, float y, Vector3 len, float w)[] Fingers =
        {
            ("Index",  0.028f, new Vector3(0.040f, 0.026f, 0.021f), 0.019f),
            ("Middle", 0.008f, new Vector3(0.045f, 0.029f, 0.023f), 0.019f),
            ("Ring",  -0.012f, new Vector3(0.042f, 0.027f, 0.021f), 0.018f),
            ("Pinky", -0.030f, new Vector3(0.032f, 0.021f, 0.018f), 0.016f),
        };
        const float PalmX = 0.03f;

        void Awake() => EnsureBuilt();

#if UNITY_EDITOR
        // 에디터에서 씬을 열거나 스크립트가 다시 컴파일될 때도 손이 보이게 (코드로 만든 메쉬는 씬에 저장되지 않음)
        [UnityEditor.InitializeOnLoadMethod]
        static void EditorHook()
        {
            UnityEditor.EditorApplication.delayCall += RebuildAllInEditor;
            UnityEditor.SceneManagement.EditorSceneManager.sceneOpened += (_, __) => UnityEditor.EditorApplication.delayCall += RebuildAllInEditor;
        }

        static void RebuildAllInEditor()
        {
            if (Application.isPlaying) return;
            foreach (var h in FindObjectsByType<ControllerHand>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (h.MeshesMissing()) h.Build(); // 메쉬만 다시 만듦 (씬 변경 표시 안 함)
        }
#endif

        void EnsureBuilt()
        {
            if (builtVersion != BuildVersion || joints == null || joints.Length != 12 || joints[0] == null || MeshesMissing()) Build();
            ApplyRootTransform();
        }

        /// 코드로 만든 메쉬는 씬 저장 때 같이 저장되지 않음 → 다시 열면 비어 있으므로 다시 만듦 (1129)
        bool MeshesMissing()
        {
            var hand = transform.Find("Hand");
            if (!hand) return true;
            foreach (var mf in hand.GetComponentsInChildren<MeshFilter>(true))
                if (!mf.sharedMesh) return true;
            return false;
        }

        void OnValidate()
        {
            ApplyRootTransform();
        }

        /// 손 전체 크기·위치 (왼손은 X 를 뒤집어 거울)
        void ApplyRootTransform()
        {
            var root = transform.Find("Hand");
            if (!root) return;
            root.localScale = new Vector3(isLeft ? -handScale : handScale, handScale, handScale);
            root.localPosition = new Vector3(isLeft ? -handOffset.x : handOffset.x, handOffset.y, handOffset.z);
        }

        void Start()
        {
            var xr = GetComponentInParent<XROrigin>();
            var mgr = xr ? xr.GetComponent<InputActionManager>() : null;
            string side = isLeft ? "Left" : "Right";
            if (mgr != null && mgr.actionAssets != null)
            {
                foreach (var a in mgr.actionAssets)
                {
                    if (!a) continue;
                    gripAction ??= a.FindAction($"XRI {side} Interaction/Select Value");
                    triggerAction ??= a.FindAction($"XRI {side} Interaction/Activate Value");
                }
            }
            if (gripAction == null || triggerAction == null)
                Debug.LogWarning($"[ControllerHand] {side} 입력 액션을 찾지 못했습니다 (손가락이 움직이지 않음)");
        }

        // 손가락별 스프링 상태 (검지·중지·약지·새끼, 엄지)
        readonly float[] curl = new float[5], curlVel = new float[5];
        [Header("부드러움")]
        [Tooltip("손가락이 따라오는 시간 (초). 검지·중지·약지·새끼 — 새끼부터 먼저 접힘")]
        public Vector4 fingerLag = new Vector4(0.055f, 0.075f, 0.065f, 0.05f);
        [Tooltip("펴 있을 때 손가락 사이 벌어짐 (도): 검지·중지·약지·새끼")]
        public Vector4 splay = new Vector4(-7f, -1.5f, 3.5f, 9f);
        [Tooltip("가만히 있을 때 미세한 움직임 (도)")] public float idleSway = 1.6f;

        void Update()
        {
            float g = gripAction != null ? gripAction.ReadValue<float>() : 0f;
            float t = triggerAction != null ? triggerAction.ReadValue<float>() : 0f;
            if (HoldingTool) { g = 1f; t = 1f; } // 공구를 쥔 주먹
            else if (gripOverride) { g = toolHoldCurl; t = toolHoldCurl; } // 1204t: 손잡이 굵기만큼 덜 접음 (손가락이 공구를 뚫지 않게)
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            for (int f = 0; f < 4; f++)
            {
                float target = f == 0 ? Mathf.Max(t, g * 0.35f) : g; // 그립만 해도 검지가 살짝 따라 접힘
                curl[f] = Mathf.SmoothDamp(curl[f], target, ref curlVel[f], fingerLag[f], Mathf.Infinity, dt);
            }
            curl[4] = Mathf.SmoothDamp(curl[4], Mathf.Max(g, t * 0.3f), ref curlVel[4], 0.07f, Mathf.Infinity, dt);
            grip = curl[2]; trigger = curl[0];
            PoseSoft();
        }

        void Pose(float indexAmt, float gripAmt)
        {
            for (int f = 0; f < 5; f++) curl[f] = f == 0 ? indexAmt : gripAmt;
            PoseSoft();
        }

        void PoseSoft()
        {
            if (joints == null || joints.Length != 12) return;
            float time = Application.isPlaying ? Time.time : 0f;
            for (int f = 0; f < 4; f++)
            {
                float a = Mathf.Clamp01(curl[f]);
                float relaxMul = 1f + 0.22f * f;               // 새끼 쪽일수록 자연스럽게 더 굽어 있음
                float sway = idleSway * (1f - a) * Mathf.Sin(time * 1.1f + f * 0.7f);
                for (int j = 0; j < 3; j++)
                {
                    var jt = joints[f * 3 + j];
                    if (!jt) continue;
                    float ang = Mathf.Lerp(fingerRelax[j] * relaxMul, fingerCurl[j], a) + (j == 0 ? sway : sway * 0.5f);
                    var bend = Quaternion.AngleAxis(-ang, Vector3.up); // 손바닥 쪽(-X)으로 접힘
                    jt.localRotation = j == 0 ? Quaternion.AngleAxis(splay[f] * (1f - 0.85f * a), Vector3.right) * bend : bend;
                }
            }
            if (thumb != null && thumb.Length >= 2 && thumb[0])
            {
                float g = Mathf.Clamp01(curl[4]);
                // 엄지: 손바닥 쪽으로 마주 보며(맞섬) 접힘
                thumb[0].localRotation = thumbBase * Quaternion.Euler(thumbCurl * 0.7f * g, -thumbCurl * 0.6f * g, 6f * g);
                thumb[1].localRotation = Quaternion.Euler(6f + thumbCurl * 0.9f * g, -6f, 0f);
                if (thumb.Length >= 3 && thumb[2]) thumb[2].localRotation = Quaternion.Euler(8f + thumbCurl * 1.1f * g, 0f, 0f);
            }
        }

        // ------------------------------------------------------------------
        // 외부 자세: 손이 컨트롤러를 잠시 떠나 드라이버 끝을 특정 지점(볼트)에 대고 돌림
        //  blend 0 = 컨트롤러 위치, 1 = 드라이버 끝이 tipWorld 에 닿고 아래를 향함
        // ------------------------------------------------------------------
        public void ToolPose(Vector3 tipWorld, float twistDeg, float blend, float baseYaw)
        {
            var root = transform.Find("Hand");
            if (!root || !heldTool) return;
            ApplyRootTransform();
            root.localRotation = Quaternion.identity;
            Vector3 defPos = root.position;
            Quaternion defRot = root.rotation;
            if (blend <= 0f) return;

            var held = heldTool.transform;
            Vector3 tipLocal;
            var mf = held.GetComponent<MeshFilter>();
            if (mf && mf.sharedMesh) { var b = mf.sharedMesh.bounds; tipLocal = new Vector3(b.center.x, b.max.y, b.center.z); }
            else { var tip = held.Find("Tip"); tipLocal = tip ? tip.localPosition : Vector3.up * 0.16f; }
            Vector3 tipRoot = held.localPosition + held.localRotation * Vector3.Scale(held.localScale, tipLocal);
            Vector3 dirRoot = held.localRotation * Vector3.up;

            Quaternion tRot = Quaternion.AngleAxis(baseYaw + twistDeg, Vector3.up) * Quaternion.FromToRotation(dirRoot, Vector3.down);
            Vector3 tPos = tipWorld - tRot * Vector3.Scale(root.lossyScale, tipRoot);
            root.position = Vector3.Lerp(defPos, tPos, blend);
            root.rotation = Quaternion.Slerp(defRot, tRot, blend);
        }

        public void EndToolPose()
        {
            var root = transform.Find("Hand");
            if (!root) return;
            ApplyRootTransform();
            root.localRotation = Quaternion.identity;
        }

        // ------------------------------------------------------------------
        // 드라이버 쥐기: 주먹 속(손가락이 감싸는 축 = Y)에 손잡이, 엄지 쪽 위로 쇠막대가 앞으로 기울어 나옴
        // ------------------------------------------------------------------
        public void HoldScrewdriver(bool hold)
        {
            if (hold && !heldTool) heldTool = BuildScrewdriver();
            if (heldTool) heldTool.SetActive(hold);
        }

        GameObject BuildScrewdriver()
        {
            var hand = transform.Find("Hand");
            if (!hand) return null;
            var handle = toolHandleMaterial ? toolHandleMaterial : RuntimeMat(new Color(0.9f, 0.25f, 0.15f));
            var metal = toolMetalMaterial ? toolMetalMaterial : RuntimeMat(new Color(0.75f, 0.77f, 0.8f));
            var root = new GameObject("Held_Screwdriver").transform;
            root.SetParent(hand, false);
            root.localPosition = new Vector3(0.006f, -0.01f, -0.004f); // 주먹 가운데
            root.localRotation = Quaternion.Euler(35f, 0f, 0f);         // 앞으로 기울임
            if (screwdriverMesh)
            {
                root.gameObject.AddComponent<MeshFilter>().sharedMesh = screwdriverMesh;
                var mr = root.gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = screwdriverMaterial ? screwdriverMaterial : RuntimeMat(Color.white);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return root.gameObject;
            }
            Part(PrimitiveType.Cylinder, "Handle", root, new Vector3(0f, 0f, 0f), Quaternion.identity, new Vector3(0.028f, 0.05f, 0.028f), handle);
            Part(PrimitiveType.Cylinder, "Grip_Ring", root, new Vector3(0f, 0.048f, 0f), Quaternion.identity, new Vector3(0.022f, 0.006f, 0.022f), metal);
            Part(PrimitiveType.Cylinder, "Shaft", root, new Vector3(0f, 0.105f, 0f), Quaternion.identity, new Vector3(0.007f, 0.055f, 0.007f), metal);
            Part(PrimitiveType.Cube, "Tip", root, new Vector3(0f, 0.163f, 0f), Quaternion.identity, new Vector3(0.011f, 0.012f, 0.0025f), metal);
            return root.gameObject;
        }

        // ------------------------------------------------------------------
        // 손 만들기
        // ------------------------------------------------------------------
        public void Build()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i).gameObject;
                // 1130: Destroy 는 프레임 끝에 지워지므로, 먼저 떼어 내야 새 "Hand" 대신 옛 손을 찾는 일이 없음 (왼손 반전 안 되던 원인)
                c.transform.SetParent(null, false);
                if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            }
            var skin = skinMaterial ? skinMaterial : RuntimeMat(new Color(0.96f, 0.78f, 0.66f), 0.38f);
            var cuff = cuffMaterial ? cuffMaterial : RuntimeMat(new Color(0.22f, 0.36f, 0.62f), 0.15f);

            var root = new GameObject("Hand").transform;
            root.SetParent(transform, false);

            // 손바닥: 둥근 상자(손목 쪽이 좁고, 손등이 살짝 볼록)
            MeshPart("Palm", root, new Vector3(PalmX, -0.002f, -0.046f), Quaternion.identity, PalmMesh(), skin);
            // 엄지 밑 도톰한 살
            MeshPart("ThenarPad", root, new Vector3(PalmX - 0.005f, 0.024f, -0.066f), Quaternion.Euler(0f, 0f, -12f), Ellipsoid(new Vector3(0.012f, 0.017f, 0.024f)), skin);
            // 손목(살) → 소매
            MeshPart("Wrist", root, new Vector3(PalmX + 0.001f, -0.003f, -0.088f), Quaternion.Euler(180f, 0f, 0f), Capsule(0.03f, 0.021f, 0.019f), skin);
            MeshPart("Cuff", root, new Vector3(PalmX - 0.002f, -0.003f, -0.108f), Quaternion.Euler(180f, 0f, 0f), Tube(0.038f, 0.026f, 0.029f), cuff);

            joints = new Transform[12];
            for (int f = 0; f < Fingers.Length; f++)
            {
                var (name, y, len, w) = Fingers[f];
                Transform parent = root;
                Vector3 pos = new Vector3(PalmX - 0.001f, y, -0.006f); // 손바닥 안쪽에서 시작 → 관절 이음매가 안 보임
                float r = w * 0.5f;
                for (int j = 0; j < 3; j++)
                {
                    var pivot = new GameObject($"{name}_{j + 1}").transform;
                    pivot.SetParent(parent, false);
                    pivot.localPosition = pos;
                    float l = len[j];
                    float r1 = r * (j == 2 ? 0.8f : 0.9f);
                    MeshPart("Seg", pivot, Vector3.zero, Quaternion.identity, Capsule(l, r, r1), skin);
                    joints[f * 3 + j] = pivot;
                    parent = pivot;
                    pos = new Vector3(0f, 0f, l);
                    r = r1;
                }
            }

            // 엄지 3마디: 손바닥 엄지 쪽(+Y)·손목 가까이에서 앞·안쪽으로
            thumb = new Transform[3];
            thumbBase = Quaternion.Euler(-30f, -26f, 0f);
            float[] tl = { 0.03f, 0.027f, 0.022f };
            float[] tr = { 0.0125f, 0.011f, 0.0098f };
            Transform tp = root;
            Vector3 tpos = new Vector3(PalmX - 0.006f, 0.03f, -0.078f);
            for (int j = 0; j < 3; j++)
            {
                var piv = new GameObject($"Thumb_{j + 1}").transform;
                piv.SetParent(tp, false);
                piv.localPosition = tpos;
                if (j == 0) piv.localRotation = thumbBase;
                MeshPart("Seg", piv, Vector3.zero, Quaternion.identity, Capsule(tl[j], tr[j], j == 2 ? tr[j] * 0.85f : tr[j] * 0.95f), skin);
                thumb[j] = piv;
                tp = piv;
                tpos = new Vector3(0f, 0f, tl[j]);
            }

            builtVersion = BuildVersion;
            ApplyRootTransform();
            Pose(0f, 0f);
        }

        // ---------------- 부드러운 메쉬 (공유 캐시) ----------------
        static readonly System.Collections.Generic.Dictionary<string, Mesh> meshCache = new System.Collections.Generic.Dictionary<string, Mesh>();

        static void MeshPart(string name, Transform parent, Vector3 pos, Quaternion rot, Mesh mesh, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Mesh Cached(string key, System.Func<Mesh> make)
        {
            if (meshCache.TryGetValue(key, out var m) && m) return m;
            m = make(); m.name = "Hand_" + key; m.hideFlags = HideFlags.DontSave;
            meshCache[key] = m; return m;
        }

        static float SPow(float v, float p) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), p);

        /// 위도·경도 구 → 변형 함수로 모양을 만든 매끈한 메쉬
        static Mesh SphereMesh(int lat, int lon, System.Func<float, float, Vector3> point)
        {
            var v = new System.Collections.Generic.List<Vector3>();
            var tri = new System.Collections.Generic.List<int>();
            for (int i = 0; i <= lat; i++)
                for (int k = 0; k <= lon; k++)
                    v.Add(point(Mathf.PI * i / lat - Mathf.PI * 0.5f, 2f * Mathf.PI * k / lon));
            int w = lon + 1;
            for (int i = 0; i < lat; i++)
                for (int k = 0; k < lon; k++)
                {
                    int a = i * w + k, b = a + 1, c = a + w, d = c + 1;
                    tri.Add(a); tri.Add(c); tri.Add(b);
                    tri.Add(b); tri.Add(c); tri.Add(d);
                }
            var m = new Mesh();
            m.SetVertices(v); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// 손바닥: 둥근 상자 + 손목 쪽 좁아짐 + 손등 볼록
        static Mesh PalmMesh() => Cached("Palm", () => SphereMesh(12, 20, (phi, th) =>
        {
            const float e = 0.45f; // 작을수록 각진 상자에 가까움
            float cx = SPow(Mathf.Cos(phi), e), sy = SPow(Mathf.Sin(phi), e);
            var n = new Vector3(SPow(Mathf.Cos(th), e) * cx, sy, SPow(Mathf.Sin(th), e) * cx);
            var p = new Vector3(n.x * 0.0135f, n.z * 0.042f, n.y * 0.048f); // x 두께, y 너비, z 길이
            float zt = Mathf.InverseLerp(-0.048f, 0.048f, p.z);
            p.y *= Mathf.Lerp(0.84f, 1.0f, zt);                       // 손목 쪽 좁게
            if (p.x > 0f) p.x *= 1f + 0.35f * (1f - Mathf.Abs(n.z));  // 손등 볼록
            return p;
        }));

        static Mesh Ellipsoid(Vector3 r) => Cached("Ell" + r, () => SphereMesh(8, 12, (phi, th) =>
            new Vector3(Mathf.Cos(phi) * Mathf.Cos(th) * r.x, Mathf.Cos(phi) * Mathf.Sin(th) * r.y, Mathf.Sin(phi) * r.z)));

        /// +Z 방향 캡슐 (0 → len), 시작 반지름 r0 → 끝 r1 (가늘어짐), 양 끝은 둥근 반구
        static Mesh Capsule(float len, float r0, float r1) => Cached($"Cap{len:F4}_{r0:F4}_{r1:F4}", () =>
        {
            const int seg = 12, cap = 4;
            var ring = new System.Collections.Generic.List<(float z, float r)>();
            for (int i = 0; i <= cap; i++) { float a = Mathf.PI * 0.5f * i / cap; ring.Add((-r0 * Mathf.Cos(a) * 0.6f, r0 * Mathf.Sin(a))); }
            for (int i = 1; i < 4; i++) { float t = i / 4f; ring.Add((len * t, Mathf.Lerp(r0, r1, t))); }
            for (int i = 0; i <= cap; i++) { float a = Mathf.PI * 0.5f * i / cap; ring.Add((len + r1 * Mathf.Sin(a) * 0.85f, r1 * Mathf.Cos(a))); }
            return Lathe(ring, seg, 1.08f);
        });

        /// 소매: 양 끝이 살짝 둥근 짧은 원통
        static Mesh Tube(float len, float r0, float r1) => Cached($"Tube{len:F4}_{r0:F4}_{r1:F4}", () =>
        {
            var ring = new System.Collections.Generic.List<(float z, float r)>
            {
                (-0.004f, 0f), (-0.004f, r0 * 0.85f), (0f, r0), (len * 0.5f, Mathf.Lerp(r0, r1, 0.5f) * 1.03f), (len, r1), (len + 0.004f, r1 * 0.85f), (len + 0.004f, 0f)
            };
            return Lathe(ring, 14, 1.12f);
        });

        /// 단면 프로파일(z, 반지름)을 Z축으로 회전. squashY: 손가락처럼 살짝 납작한 타원
        static Mesh Lathe(System.Collections.Generic.List<(float z, float r)> prof, int seg, float squashY)
        {
            var v = new System.Collections.Generic.List<Vector3>();
            var tri = new System.Collections.Generic.List<int>();
            int w = seg + 1;
            foreach (var (z, r) in prof)
                for (int k = 0; k <= seg; k++)
                {
                    float a = 2f * Mathf.PI * k / seg;
                    v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * squashY, z));
                }
            for (int i = 0; i < prof.Count - 1; i++)
                for (int k = 0; k < seg; k++)
                {
                    int a = i * w + k, b = a + 1, c = a + w, d = c + 1;
                    tri.Add(a); tri.Add(b); tri.Add(c);
                    tri.Add(b); tri.Add(d); tri.Add(c);
                }
            var m = new Mesh();
            m.SetVertices(v); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static void Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(col); else DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Material RuntimeMat(Color c) => RuntimeMat(c, 0.25f);

        static Material RuntimeMat(Color c, float smooth)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(sh ? sh : Shader.Find("Standard"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            return m;
        }
    }
}
