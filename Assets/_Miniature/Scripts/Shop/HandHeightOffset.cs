using UnityEngine;
using Unity.XR.CoreUtils;

namespace Miniature
{
    /// <summary>
    /// 1204: 시작 눈높이(1.70m)와 손(컨트롤러) 높이를 맞춤. 손은 몸에 비해 조금 낮춤.
    /// 눈높이를 1.75m 로 고정(기기 기준)하면서 손도 같이 올라가 보여서, 컨트롤러·레이·손 모델을 offsetY 만큼 내림.
    /// Play 할 때 XR Origin 에 스스로 붙음 (씬 수정 없음). 값을 바꾸려면 Play 중 XR Origin 의 이 컴포넌트에서 조절하거나,
    /// XR Origin 에 이 컴포넌트를 직접 붙이고 값을 정해 두면 그 값을 씀.
    /// </summary>
    public class HandHeightOffset : MonoBehaviour
    {
        [Tooltip("손 높이 조정 (m). 음수 = 아래로")] public float offsetY = -0.1f;
        [Tooltip("시작 눈높이 (m, 기기 기준). 0 이면 씬의 XR Origin 값(Camera Y Offset)을 그대로 씀")] public float cameraHeight = 1.67f;
        [Tooltip("1204m: 손 벌리기 (m). 머리 기준 좌우로 각 손을 이만큼 바깥으로")] public float handSpread = 0.05f;

        static readonly string[] Targets =
        {
            "Left Controller", "Right Controller",
            "Left Controller Teleport Stabilized Origin", "Right Controller Teleport Stabilized Origin",
        };

        Transform holder, leftHolder, rightHolder, head;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var o = FindAnyObjectByType<XROrigin>();
            if (o && !o.GetComponent<HandHeightOffset>()) o.gameObject.AddComponent<HandHeightOffset>();
        }

        void Start()
        {
            var origin = GetComponent<XROrigin>();
            if (!origin || !origin.CameraFloorOffsetObject) { enabled = false; return; }
            if (cameraHeight > 0f) origin.CameraYOffset = cameraHeight;
            var off = origin.CameraFloorOffsetObject.transform;
            holder = new GameObject("HandHeightOffset (손 높이)").transform;
            holder.SetParent(off, false);
            Apply();
            // 왼손·오른손을 따로 담아 좌우로 벌릴 수 있게
            leftHolder = new GameObject("Left (손 벌리기)").transform; leftHolder.SetParent(holder, false);
            rightHolder = new GameObject("Right (손 벌리기)").transform; rightHolder.SetParent(holder, false);
            head = origin.Camera ? origin.Camera.transform : null;
            foreach (var n in Targets)
            {
                var t = off.Find(n);
                if (t) t.SetParent(n.StartsWith("Left") ? leftHolder : rightHolder, false);   // 추적 위치(localPosition)는 그대로, 부모만 옮김
            }
            Apply();
        }

        float lastHeight;
        void Update()
        {
            Apply();
            // 1205: 바닥 기준 추적(Floor)이 아닐 때(기기 기준·에디터 시뮬레이터)는 XR Origin 이 오프셋을 안 바꿔
            //       씬에 저장된 1.75m 가 남아 있었음 → 눈높이를 직접 cameraHeight 로 맞춤 (180cm 성인 남성 눈높이)
            if (cameraHeight > 0f)
            {
                var o = GetComponent<XROrigin>();
                if (o && o.CameraFloorOffsetObject && o.CurrentTrackingOriginMode != UnityEngine.XR.TrackingOriginModeFlags.Floor)
                {
                    var t = o.CameraFloorOffsetObject.transform; var lp = t.localPosition;
                    if (!Mathf.Approximately(lp.y, cameraHeight)) t.localPosition = new Vector3(lp.x, cameraHeight, lp.z);
                }
            }
            if (cameraHeight > 0f && !Mathf.Approximately(cameraHeight, lastHeight))
            {
                var origin = GetComponent<XROrigin>();
                if (origin) origin.CameraYOffset = cameraHeight;
                lastHeight = cameraHeight;
            }
        }

        void Apply()
        {
            if (holder) holder.localPosition = new Vector3(0f, offsetY, 0f);
            if (leftHolder && rightHolder)
            {
                // 머리가 보는 방향의 오른쪽(수평) 기준으로 양손을 바깥쪽으로
                Vector3 right = Vector3.right;
                if (head && holder.parent)
                {
                    var r = holder.parent.InverseTransformDirection(head.right); r.y = 0f;
                    if (r.sqrMagnitude > 1e-4f) right = r.normalized;
                }
                leftHolder.localPosition = -right * handSpread;
                rightHolder.localPosition = right * handSpread;
            }
        }
    }
}
