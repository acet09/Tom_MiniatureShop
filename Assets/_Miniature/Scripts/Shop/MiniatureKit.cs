using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 미니어처 규격 (1204). 미니어처 프리팹 맨 위에 붙이면 용성 영역 흐름(PlanTutorial)이 이 정보만 보고 진행한다.
    /// 자식 이름 규칙을 지키면 [AutoBind] 가 알아서 채움:
    ///   Slot_*        RepairSocket  = 빈자리 (자식에 MarkerGlow 를 두면 표시로 씀)
    ///   Piece_*       RepairPart    = 끼울 조각 (XRGrabInteractable)
    ///   OnFixed_* / OffFixed_*      = 손 수리(주황)가 끝나면 켜질 것 / 꺼질 것
    ///   ShrinkTarget  노란 표시가 붙는 곳 (손이 닿으면 "너무 작다")
    ///   Interior      안으로 들어갔을 때의 실제 크기 공간. 그 아래:
    ///       Entry       도착 지점 (바라보는 방향 = +z)
    ///       ExitPortal  PortalGate = 귀환 포탈
    ///       Slot_* / Piece_*          = 내부 수리
    ///       OnInside_* / OffInside_*  = 내부 수리가 끝나면 켜질 것 / 꺼질 것 (Interior 밖에 둬도 됨)
    /// </summary>
    public class MiniatureKit : MonoBehaviour
    {
        public string kitId = "miniature";

        [Header("주황 = 손으로 고치는 곳")]
        public RepairSocket[] handSockets = new RepairSocket[0];
        public RepairPart[] handPieces = new RepairPart[0];
        public GameObject[] handMarkers = new GameObject[0];
        public GameObject[] showWhenHandFixed = new GameObject[0], hideWhenHandFixed = new GameObject[0];

        [Header("노랑 = 작아져서 고치는 곳")]
        public Transform shrinkTarget;
        public GameObject shrinkMarker;
        public Transform interiorRoot, interiorEntry;
        public PortalGate exitPortal;
        public RepairSocket[] insideSockets = new RepairSocket[0];
        public RepairPart[] insidePieces = new RepairPart[0];
        public GameObject[] insideMarkers = new GameObject[0];
        public GameObject[] showWhenInsideFixed = new GameObject[0], hideWhenInsideFixed = new GameObject[0];

        public bool HasHand => handSockets.Length > 0;
        public bool HasInside => interiorRoot;
        public bool HandDone => AllFilled(handSockets);
        public bool InsideDone => AllFilled(insideSockets);

        static bool AllFilled(RepairSocket[] s) { foreach (var x in s) if (x && !x.Filled) return false; return true; }
        static void Set(GameObject[] gs, bool on) { foreach (var g in gs) if (g) g.SetActive(on); }
        static void Grab(RepairPart[] ps, bool on) { foreach (var p in ps) { if (!p) continue; var g = p.GetComponent<XRGrabInteractable>(); if (g) g.enabled = on; } }

        /// 시작 상태: 표시·조각 잡기 끔, 완료 연출 되돌림, 내부 공간 끔
        public void ResetState()
        {
            Set(handMarkers, false); Set(insideMarkers, false);
            if (shrinkMarker) shrinkMarker.SetActive(false);
            Grab(handPieces, false); Grab(insidePieces, false);
            Set(showWhenHandFixed, false); Set(hideWhenHandFixed, true);
            Set(showWhenInsideFixed, false); Set(hideWhenInsideFixed, true);
            if (exitPortal) exitPortal.gameObject.SetActive(false);
            if (interiorRoot) interiorRoot.gameObject.SetActive(false);
        }

        public void BeginHand() { Grab(handPieces, true); RefreshMarkers(); }
        public void BeginInside() { Grab(insidePieces, true); RefreshMarkers(true); }

        /// 채워진 빈자리의 표시는 끄고, 남은 곳만 켬
        public void RefreshMarkers(bool inside = false)
        {
            var s = inside ? insideSockets : handSockets; var m = inside ? insideMarkers : handMarkers;
            for (int i = 0; i < s.Length && i < m.Length; i++) if (m[i]) m[i].SetActive(s[i] && !s[i].Filled);
        }

        public void MarkHandFixed() { Set(handMarkers, false); Set(showWhenHandFixed, true); Set(hideWhenHandFixed, false); }
        public void MarkInsideFixed() { Set(insideMarkers, false); if (shrinkMarker) shrinkMarker.SetActive(false); Set(showWhenInsideFixed, true); Set(hideWhenInsideFixed, false); }

        [ContextMenu("AutoBind (자식 이름 규칙으로 채우기)")]
        public void AutoBind()
        {
            var all = new List<Transform>(GetComponentsInChildren<Transform>(true));
            if (!interiorRoot) interiorRoot = all.Find(t => t.name == "Interior");
            if (interiorRoot && !interiorRoot.IsChildOf(transform)) all.AddRange(interiorRoot.GetComponentsInChildren<Transform>(true));
            System.Func<Transform, bool> inInterior = t => interiorRoot && (t == interiorRoot || t.IsChildOf(interiorRoot));

            var hs = new List<RepairSocket>(); var isk = new List<RepairSocket>(); var hp = new List<RepairPart>(); var ip = new List<RepairPart>();
            var onH = new List<GameObject>(); var offH = new List<GameObject>(); var onI = new List<GameObject>(); var offI = new List<GameObject>();
            shrinkTarget = null; interiorEntry = null;
            foreach (var t in all)
            {
                if (t == transform) continue;
                var s = t.GetComponent<RepairSocket>(); if (s) (inInterior(t) ? isk : hs).Add(s);
                var p = t.GetComponent<RepairPart>(); if (p) (inInterior(t) ? ip : hp).Add(p);
                if (t.name.StartsWith("OnFixed_")) onH.Add(t.gameObject);
                else if (t.name.StartsWith("OffFixed_")) offH.Add(t.gameObject);
                else if (t.name.StartsWith("OnInside_")) onI.Add(t.gameObject);
                else if (t.name.StartsWith("OffInside_")) offI.Add(t.gameObject);
                else if (t.name == "ShrinkTarget") shrinkTarget = t;
                else if (t.name == "Entry" && inInterior(t)) interiorEntry = t;
            }
            handSockets = hs.ToArray(); insideSockets = isk.ToArray(); handPieces = hp.ToArray(); insidePieces = ip.ToArray();
            handMarkers = Markers(handSockets); insideMarkers = Markers(insideSockets);
            showWhenHandFixed = onH.ToArray(); hideWhenHandFixed = offH.ToArray(); showWhenInsideFixed = onI.ToArray(); hideWhenInsideFixed = offI.ToArray();
            shrinkMarker = null;
            if (shrinkTarget) { var mg = shrinkTarget.GetComponentInChildren<MarkerGlow>(true); if (mg) shrinkMarker = mg.gameObject; }
            exitPortal = interiorRoot ? interiorRoot.GetComponentInChildren<PortalGate>(true) : null;
        }

        static GameObject[] Markers(RepairSocket[] s)
        {
            var r = new GameObject[s.Length];
            for (int i = 0; i < s.Length; i++) { var mg = s[i].GetComponentInChildren<MarkerGlow>(true); r[i] = mg ? mg.gameObject : null; }
            return r;
        }
    }
}
