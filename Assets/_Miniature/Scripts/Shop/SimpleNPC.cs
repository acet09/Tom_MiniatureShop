using System.Collections;
using UnityEngine;
using VRPark;

namespace Miniature
{
    /// <summary>
    /// 걷고 말하는 간단한 NPC (손님·촌장·주민). 부위: body/head/armL/armR/legL/legR.
    /// WalkTo(위치) 코루틴 · Say(대사) 말풍선 · Carry(물건) 앞으로 들고 다니기
    /// </summary>
    public class SimpleNPC : MonoBehaviour
    {
        public string displayName = "손님";
        public Transform body, head, armL, armR, legL, legR;
        public float walkSpeed = 1.3f;
        [Tooltip("말풍선 높이 (m)")] public float bubbleHeight = 2.05f;
        [Tooltip("외부 에셋 모델의 Animator (있으면 걷기 Bool 을 켜고 끔, 1201)")] public Animator animator;
        public string walkParam = "Walk 1";

        [Header("외부 모델 세부 동작 (1203): 상자 들기 · 인사 · 기뻐하기")]
        [Tooltip("표정 Animator (비우면 자식에서 Facial 컨트롤러를 찾음)")] public Animator faceAnimator;
        [Tooltip("상자 옆면까지 거리 = 상자 폭의 절반 (m)")] public float carryHalfWidth = 0.17f;
        [Tooltip("가슴 뼈 기준 상자 바닥 위치: 앞으로 / 아래로 (m)")] public float holdForward = 0.3f, holdDown = 0.24f;
        [Tooltip("손이 상자 바닥에서 이만큼 위를 잡음 (m)")] public float gripHeight = 0.07f;

        Transform ikBox, bUpL, bLoL, bHandL, bUpR, bLoR, bHandR, bChest, bSpine, bHead;
        float ikW, ikTarget, lean, leanTarget, nodT = -1f, nodDur;
        bool bones;

        Transform bubble, bubbleBg, carried;
        TextMesh bubbleText;
        Material bubbleBgMat;
        float bubbleT, phase, moving;
        Quaternion aL, aR, lL, lR;
        Vector3 carryOffset;

        void Awake()
        {
            if (armL) aL = armL.localRotation;
            if (armR) aR = armR.localRotation;
            if (legL) lL = legL.localRotation;
            if (legR) lR = legR.localRotation;
            CacheBones();
        }

        void CacheBones()
        {
            if (!animator || !animator.isHuman) return;
            bUpL = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm); bLoL = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm); bHandL = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            bUpR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm); bLoR = animator.GetBoneTransform(HumanBodyBones.RightLowerArm); bHandR = animator.GetBoneTransform(HumanBodyBones.RightHand);
            bChest = animator.GetBoneTransform(HumanBodyBones.Chest); if (!bChest) bChest = animator.GetBoneTransform(HumanBodyBones.Spine);
            bSpine = animator.GetBoneTransform(HumanBodyBones.Spine);
            bHead = animator.GetBoneTransform(HumanBodyBones.Head);
            bones = bUpL && bLoL && bHandL && bUpR && bLoR && bHandR;
            // 화면 밖에서도 Animator 가 매 프레임 자세를 다시 써야 함 (안 그러면 숙이기·고개 인사가 누적됨)
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (!faceAnimator)
                foreach (var a in animator.transform.root == transform.root ? GetComponentsInChildren<Animator>(true) : animator.GetComponentsInChildren<Animator>(true))
                    if (a != animator && a.runtimeAnimatorController && a.runtimeAnimatorController.name.Contains("Facial")) faceAnimator = a;
        }

        // ---- 세부 동작 ----------------------------------------------------
        static bool Has(Animator a, string p)
        {
            if (!a || !a.isActiveAndEnabled) return false;
            foreach (var x in a.parameters) if (x.name == p) return true;
            return false;
        }
        void Body(string p, bool on) { if (Has(animator, p)) animator.SetBool(p, on); }
        void Face(string p, bool on) { if (Has(faceAnimator, p)) faceAnimator.SetBool(p, on); }

        /// 손 흔들어 인사 + 웃는 표정 (손이 비어 있을 때)
        public IEnumerator Greet(float seconds = 1.8f)
        {
            Face("Smile 01", true);
            Body("Greet", true);
            yield return new WaitForSeconds(seconds);
            Body("Greet", false);
            yield return new WaitForSeconds(0.35f);
            Face("Smile 01", false);
        }

        /// 고개 숙여 인사 (상자를 들고 있어도 됨)
        public IEnumerator Nod(int times = 1)
        {
            Face("Smile 01", true);
            nodDur = 0.7f * Mathf.Max(1, times); nodT = 0f;
            yield return new WaitForSeconds(nodDur + 0.2f);
            Face("Smile 01", false);
        }

        /// 기뻐하기: 활짝 웃으며 두 번 폴짝 → 손 흔들기
        public IEnumerator Rejoice()
        {
            Face("Smile 02", true);
            for (int i = 0; i < 2; i++)
            {
                if (Has(animator, "Jump")) animator.SetTrigger("Jump");
                ShopSfx.Play(ShopSfx.Success, 0.35f);
                yield return new WaitForSeconds(0.95f);
            }
            Body("Greet", true);
            yield return new WaitForSeconds(1.4f);
            Body("Greet", false);
            yield return new WaitForSeconds(0.3f);
            Face("Smile 02", false);
        }

        /// 상자를 내려놓기 시작: 몸이 상자를 끌고 다니는 건 멈추고, 손은 계속 상자를 잡은 채 몸을 숙임
        public void HandOff() { carried = null; leanTarget = 1f; }
        /// 상자에서 손을 뗌
        public void LetGo() { ikTarget = 0f; leanTarget = 0f; }

        /// 확인용: 팔 뼈를 찾았는지 / 손이 상자를 잡는 정도
        public bool BonesReady => bones;
        public float GripWeight => ikW;

        Vector3 HoldPoint()
        {
            if (bones && bChest) return bChest.position + transform.forward * holdForward - Vector3.up * holdDown;
            return transform.TransformPoint(carryOffset);
        }

        static void TwoBone(Transform a, Transform b, Transform c, Vector3 t, Vector3 fallbackAxis, float w)
        {
            var la0 = a.localRotation; var lb0 = b.localRotation;
            var aG = a.rotation; var bG = b.rotation;
            Vector3 pa = a.position, pb = b.position, pc = c.position;
            float lab = (pb - pa).magnitude, lcb = (pb - pc).magnitude;
            float lat = Mathf.Clamp((t - pa).magnitude, 0.01f, lab + lcb - 0.004f);
            float acab0 = Vector3.Angle(pc - pa, pb - pa), babc0 = Vector3.Angle(pa - pb, pc - pb);
            float acab1 = Mathf.Acos(Mathf.Clamp((lcb * lcb - lab * lab - lat * lat) / (-2f * lab * lat), -1f, 1f)) * Mathf.Rad2Deg;
            float babc1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lcb * lcb) / (-2f * lab * lcb), -1f, 1f)) * Mathf.Rad2Deg;
            var axis0 = Vector3.Cross(pc - pa, pb - pa);
            if (axis0.sqrMagnitude < 1e-6f) axis0 = fallbackAxis;
            axis0.Normalize();
            a.localRotation = a.localRotation * Quaternion.AngleAxis(acab1 - acab0, Quaternion.Inverse(aG) * axis0);
            b.localRotation = b.localRotation * Quaternion.AngleAxis(babc1 - babc0, Quaternion.Inverse(bG) * axis0);
            a.rotation = Quaternion.FromToRotation(c.position - a.position, t - a.position) * a.rotation; // 손끝을 목표로
            if (w < 0.999f) { a.localRotation = Quaternion.Slerp(la0, a.localRotation, w); b.localRotation = Quaternion.Slerp(lb0, b.localRotation, w); }
        }

        // ------------------------------------------------------------------
        public IEnumerator WalkTo(Vector3 target, float? endYaw = null)
        {
            return WalkPath(new[] { target }, endYaw);
        }

        [Tooltip("1204b: 꺾이는 곳을 이 반지름(m)으로 둥글게 돌아감")] public float cornerRadius = 0.9f;
        [Tooltip("1204b: 걸으면서 도는 속도 (도/초)")] public float turnSpeed = 220f;

        /// 1204b: 여러 지점을 멈추지 않고 부드럽게 이어 걷기 (꺾이는 곳은 둥글게, 몸은 걸으면서 천천히 돌아감)
        public IEnumerator WalkPath(System.Collections.Generic.IList<Vector3> points, float? endYaw = null)
        {
            var raw = new System.Collections.Generic.List<Vector3> { Flat(transform.position) };
            foreach (var q in points) { var f = Flat(q); if ((f - raw[raw.Count - 1]).magnitude > 0.05f) raw.Add(f); }
            float baseY = transform.position.y;
            if (raw.Count >= 2)
            {
                // 꺾이는 곳 둥글게 (2차 베지어)
                var path = new System.Collections.Generic.List<Vector3> { raw[0] };
                for (int i = 1; i < raw.Count - 1; i++)
                {
                    Vector3 p0 = raw[i - 1], p1 = raw[i], p2 = raw[i + 1];
                    float r = Mathf.Min(cornerRadius, (p1 - p0).magnitude * 0.5f, (p2 - p1).magnitude * 0.5f);
                    Vector3 a = p1 + (p0 - p1).normalized * r, c = p1 + (p2 - p1).normalized * r;
                    for (int k = 0; k <= 8; k++) { float u = k / 8f; path.Add((1 - u) * (1 - u) * a + 2 * (1 - u) * u * p1 + u * u * c); }
                }
                path.Add(raw[raw.Count - 1]);
                float total = 0f;
                for (int i = 1; i < path.Count; i++) total += (path[i] - path[i - 1]).magnitude;

                // 처음 방향이 많이 다르면 제자리에서 부드럽게 먼저 돌기 (확 틀지 않게)
                var dir0 = (path[1] - path[0]); dir0.y = 0f;
                if (dir0.sqrMagnitude > 1e-6f)
                {
                    var face = Quaternion.LookRotation(dir0);
                    float ang = Quaternion.Angle(transform.rotation, face);
                    if (ang > 70f) yield return TurnTo(face, ang / 240f + 0.15f);
                }

                float sDist = 0f; int seg = 1; float segStart = 0f;
                float t0 = Time.time;
                while (sDist < total)
                {
                    float ramp = Mathf.Clamp01((Time.time - t0) / 0.35f);                 // 천천히 출발
                    float brake = Mathf.Clamp01((total - sDist) / 0.45f);                 // 천천히 멈춤
                    float v = walkSpeed * Mathf.Lerp(0.35f, 1f, Mathf.Min(ramp, brake));
                    sDist = Mathf.Min(total, sDist + v * Time.deltaTime);
                    while (seg < path.Count - 1 && sDist > segStart + (path[seg] - path[seg - 1]).magnitude) { segStart += (path[seg] - path[seg - 1]).magnitude; seg++; }
                    float len = (path[seg] - path[seg - 1]).magnitude;
                    var pos = Vector3.Lerp(path[seg - 1], path[seg], len > 1e-5f ? (sDist - segStart) / len : 1f);
                    pos.y = Floor(pos, baseY);
                    transform.position = pos;
                    // 앞을 조금 내다본 방향으로 서서히 돌기
                    var look = PointAt(path, Mathf.Min(total, sDist + 0.35f)) - Flat(pos);
                    look.y = 0f;
                    if (look.sqrMagnitude > 1e-4f)
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), turnSpeed * Time.deltaTime);
                    moving = 1f;
                    yield return null;
                }
            }
            moving = 0f;
            if (endYaw.HasValue)
            {
                var r = Quaternion.Euler(0f, endYaw.Value, 0f);
                yield return TurnTo(r, Quaternion.Angle(transform.rotation, r) / 200f + 0.1f);
            }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static Vector3 PointAt(System.Collections.Generic.List<Vector3> path, float d)
        {
            for (int i = 1; i < path.Count; i++)
            {
                float l = (path[i] - path[i - 1]).magnitude;
                if (d <= l) return Vector3.Lerp(path[i - 1], path[i], l > 1e-5f ? d / l : 1f);
                d -= l;
            }
            return path[path.Count - 1];
        }

        IEnumerator TurnTo(Quaternion target, float dur)
        {
            var from = transform.rotation;
            for (float t = 0f; t < dur; t += Time.deltaTime) { transform.rotation = Quaternion.Slerp(from, target, Mathf.SmoothStep(0f, 1f, t / dur)); yield return null; }
            transform.rotation = target;
        }

        public IEnumerator FacePoint(Vector3 p)
        {
            var d = p - transform.position; d.y = 0f;
            if (d.sqrMagnitude < 1e-4f) yield break;
            var r = Quaternion.LookRotation(d);
            yield return TurnTo(r, Quaternion.Angle(transform.rotation, r) / 200f + 0.1f);
        }

        float Floor(Vector3 p, float fallback)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 1.5f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform) || (carried && h.collider.transform.IsChildOf(carried))) continue;
                if (h.point.y > p.y + 0.5f) continue;
                if (h.point.y > best) best = h.point.y;
            }
            return float.IsNegativeInfinity(best) ? fallback : best;
        }

        /// 말풍선 (seconds 동안). 수리점 안내창에도 같이 표시
        public void Say(string text, float seconds = 4f)
        {
            if (GuideMessage.HideAll) return; // 1130: 대화창 끔
            if (!bubble) BuildBubble();
            bubbleText.text = text;
            var lines = text.Split('\n');
            int max = 0;
            foreach (var l in lines) max = Mathf.Max(max, l.Length);
            bubbleBg.localScale = new Vector3(0.075f * max + 0.2f, 0.16f * lines.Length + 0.12f, 1f);
            bubbleT = seconds;
            bubble.gameObject.SetActive(true);
            GuideMessage.Show($"{displayName}: \"{text.Replace("\n", " ")}\"", seconds, true);
        }

        public void Carry(Transform obj, Vector3 localOffset)
        {
            carried = obj;
            carryOffset = localOffset;
            ikBox = obj; ikTarget = 1f; ikW = 1f;
        }

        public void Drop() { carried = null; ikTarget = 0f; leanTarget = 0f; }

        void LateUpdate()
        {
            if (animator && animator.isActiveAndEnabled) animator.SetBool(walkParam, moving > 0.5f);
            // 걷기 흔들기
            phase += Time.deltaTime * 7f * moving;
            float sw = Mathf.Sin(phase) * moving;
            if (legL) legL.localRotation = lL * Quaternion.Euler(sw * 28f, 0f, 0f);
            if (legR) legR.localRotation = lR * Quaternion.Euler(-sw * 28f, 0f, 0f);
            if (carried)
            {
                if (armL) armL.localRotation = aL * Quaternion.Euler(-70f, 0f, 0f);
                if (armR) armR.localRotation = aR * Quaternion.Euler(-70f, 0f, 0f);
                carried.position = HoldPoint();
                carried.rotation = transform.rotation;
            }
            else
            {
                if (armL) armL.localRotation = aL * Quaternion.Euler(-sw * 22f, 0f, 0f);
                if (armR) armR.localRotation = aR * Quaternion.Euler(sw * 22f, 0f, 0f);
            }
            // 외부 모델: 숙이기 · 고개 인사 · 두 손으로 상자 잡기 (Animator 가 자세를 만든 뒤에 덧씌움)
            if (!bones && animator && animator.isActiveAndEnabled) CacheBones(); // Awake 때 Animator 가 아직 준비 안 됐을 수 있음
            ikW = Mathf.MoveTowards(ikW, ikTarget, Time.deltaTime * 4f);
            lean = Mathf.MoveTowards(lean, leanTarget, Time.deltaTime * 3f);
            if (bones)
            {
                if (lean > 0.001f && bSpine) bSpine.rotation = Quaternion.AngleAxis(lean * 24f, transform.right) * bSpine.rotation;
                if (nodT >= 0f)
                {
                    nodT += Time.deltaTime;
                    float k = Mathf.Sin(Mathf.Clamp01(nodT / nodDur) * Mathf.PI * Mathf.Round(nodDur / 0.7f));
                    if (bSpine) bSpine.rotation = Quaternion.AngleAxis(Mathf.Abs(k) * 14f, transform.right) * bSpine.rotation;
                    if (bHead) bHead.rotation = Quaternion.AngleAxis(Mathf.Abs(k) * 16f, transform.right) * bHead.rotation;
                    if (nodT >= nodDur) nodT = -1f;
                }
                if (ikW > 0.001f && ikBox)
                {
                    var c = ikBox.position + ikBox.up * gripHeight; var r = ikBox.right * carryHalfWidth;
                    TwoBone(bUpL, bLoL, bHandL, c - r, transform.forward, ikW);
                    TwoBone(bUpR, bLoR, bHandR, c + r, -transform.forward, ikW);
                }
                else if (ikW <= 0.001f) ikBox = null;
            }
            // 말풍선
            if (bubble && bubble.gameObject.activeSelf)
            {
                bubbleT -= Time.deltaTime;
                if (bubbleT <= 0f) bubble.gameObject.SetActive(false);
                var cam = Camera.main;
                if (cam)
                {
                    var d = bubble.position - cam.transform.position; d.y = 0f;
                    if (d.sqrMagnitude > 1e-4f) bubble.rotation = Quaternion.LookRotation(d);
                }
            }
        }

        void BuildBubble()
        {
            bubble = new GameObject("SpeechBubble").transform;
            bubble.SetParent(transform, false);
            bubble.localPosition = Vector3.up * bubbleHeight;
            bubble.localScale = Vector3.one * 0.5f;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            bubbleBg = q.transform;
            bubbleBg.SetParent(bubble, false);
            bubbleBg.localPosition = new Vector3(0f, 0f, 0.01f);
            bubbleBgMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            bubbleBgMat.SetColor("_BaseColor", new Color(0.98f, 0.95f, 0.88f));
            q.GetComponent<MeshRenderer>().sharedMaterial = bubbleBgMat;
            var go = new GameObject("Text");
            go.transform.SetParent(bubble, false);
            bubbleText = go.AddComponent<TextMesh>();
            var font = KoreanFont.Get();
            bubbleText.font = font;
            bubbleText.fontSize = 64;
            bubbleText.characterSize = 0.012f;
            bubbleText.anchor = TextAnchor.MiddleCenter;
            bubbleText.alignment = TextAlignment.Center;
            bubbleText.color = new Color(0.2f, 0.13f, 0.07f);
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            go.AddComponent<Text3DFix>();
        }
    }
}
