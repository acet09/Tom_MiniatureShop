using UnityEngine;

namespace Miniature
{
    /// <summary>제자리에서 도는 것 (프로펠러·엔진 바퀴)</summary>
    public class Spinner : MonoBehaviour
    {
        public Vector3 axis = Vector3.forward;
        public float speed = 360f;
        void Update() => transform.Rotate(axis, speed * Time.deltaTime, Space.Self);
    }
}
