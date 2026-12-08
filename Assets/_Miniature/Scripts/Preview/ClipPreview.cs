using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Miniature
{
    /// <summary>
    /// 동작 미리보기 (1201): 애니메이터 흐름도를 거치지 않고 지정한 동작 하나를 계속 반복 재생.
    /// 한 번만 재생되는 동작(점프·인사 등)은 끝나면 gap 초 쉬고 처음부터 다시.
    /// faceClip 을 넣으면 얼굴 쪽 애니메이터(자식)에 표정 동작도 함께 재생.
    /// </summary>
    public class ClipPreview : MonoBehaviour
    {
        public AnimationClip clip;
        [Tooltip("표정 동작 (Casual Character Collection 3 얼굴 애니메이터용)")] public AnimationClip faceClip;
        [Tooltip("한 번 재생 동작이 끝난 뒤 쉬는 시간 (초)")] public float gap = 0.6f;
        [Range(0.1f, 2f)] public float speed = 1f;

        PlayableGraph body, face;
        AnimationClipPlayable bodyP, faceP;
        float t, ft;

        void Start()
        {
            Animator bodyAnim = null, faceAnim = null;
            foreach (var a in GetComponentsInChildren<Animator>())
            {
                bool isFace = a.runtimeAnimatorController && a.runtimeAnimatorController.name.ToLower().Contains("facial");
                if (isFace) faceAnim = a; else if (!bodyAnim) bodyAnim = a;
            }
            if (bodyAnim && clip)
            {
                bodyAnim.applyRootMotion = false;
                bodyP = AnimationPlayableUtilities.PlayClip(bodyAnim, clip, out body);
            }
            if (faceAnim && faceClip) faceP = AnimationPlayableUtilities.PlayClip(faceAnim, faceClip, out face);
        }

        void Update()
        {
            float dt = Time.deltaTime * speed;
            if (body.IsValid())
            {
                t += dt;
                float len = clip.length + (clip.isLooping ? 0f : gap);
                if (t >= len) t -= len;
                bodyP.SetTime(Mathf.Min(t, clip.length));
                bodyP.SetSpeed(0);
            }
            if (face.IsValid())
            {
                ft += dt;
                float len = faceClip.length + (faceClip.isLooping ? 0f : gap);
                if (ft >= len) ft -= len;
                faceP.SetTime(Mathf.Min(ft, faceClip.length));
                faceP.SetSpeed(0);
            }
        }

        void OnDestroy()
        {
            if (body.IsValid()) body.Destroy();
            if (face.IsValid()) face.Destroy();
        }
    }
}
