using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace Miniature
{
    /// <summary>
    /// 수리가 끝날 때까지 세계 안의 텔레포트 바닥을 잠가 둔다 (예: 다리를 고쳐야 강 건너로 갈 수 있음).
    /// 경로는 세계 루트(MissionSet 의 부모) 기준. 프리팹 안에서 씬 오브젝트를 직접 참조하지 않기 위한 방식.
    /// </summary>
    public class PathUnlock : MonoBehaviour
    {
        public RepairTask task;
        [Tooltip("세계 루트 기준 경로 (예: Ground/Land_West)")] public string[] teleportPaths;

        readonly List<Behaviour> locked = new List<Behaviour>();

        void Awake()
        {
            if (!task) task = GetComponent<RepairTask>();
            var set = GetComponentInParent<MissionSet>();
            var world = set ? set.World : transform.root;
            if (world != null && teleportPaths != null)
                foreach (var p in teleportPaths)
                {
                    var t = world.Find(p);
                    var b = t ? t.GetComponent<BaseTeleportationInteractable>() : null;
                    if (b) { b.enabled = false; locked.Add(b); }
                    else Debug.LogWarning($"[PathUnlock] 경로를 찾지 못함: {p}");
                }
            if (task) task.onCompleted.AddListener(Unlock);
        }

        public void Unlock()
        {
            foreach (var b in locked) if (b) b.enabled = true;
        }
    }
}
