using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Miniature
{
    /// <summary>
    /// 1205: 수리할 때 특정 공구가 필요하게 (공구 가방 연계).
    ///  - Require(부품, "핀셋", 이름들…): 그 공구를 손에 들고 있지 않으면 부품을 집는 순간 놓아 버리고 안내
    ///    (태신 수리 스크립트는 고치지 않고, 부품의 잡기 이벤트에만 붙음)
    ///  - 공구는 공구 가방(왼손 Y)에서 집으면 손에 장착됨
    /// </summary>
    public class ToolGate : MonoBehaviour
    {
        static ToolGate inst;
        static ToolGate Inst
        {
            get
            {
                if (!inst) { inst = new GameObject("ToolGate (공구 필요 확인)").AddComponent<ToolGate>(); }
                return inst;
            }
        }

        float lastMsg;

        public static void Require(XRGrabInteractable piece, string label, params string[] toolKeys)
        {
            if (!piece) return;
            var tag = piece.GetComponent<ToolGateTag>();
            if (tag) { tag.label = label; tag.keys = toolKeys; return; }
            tag = piece.gameObject.AddComponent<ToolGateTag>();
            tag.label = label; tag.keys = toolKeys;
            piece.selectEntered.AddListener(a =>
            {
                if (!tag || ToolBag.Holding(tag.keys)) return;
                Inst.StartCoroutine(Inst.Reject(piece, tag.label));
            });
        }

        IEnumerator Reject(XRGrabInteractable piece, string label)
        {
            yield return null;   // 잡기 처리가 끝난 다음 프레임에 놓게 함
            if (piece && piece.isSelected && piece.interactionManager)
                piece.interactionManager.CancelInteractableSelection((IXRSelectInteractable)piece);
            Hint(label);
        }

        /// "○○ 필요" 안내 (너무 자주 안 뜨게)
        public static void Hint(string label)
        {
            if (Time.time - Inst.lastMsg < 2.5f) return;
            Inst.lastMsg = Time.time;
            ShopSfx.Play(ShopSfx.Click, 0.6f);
            XRFeedback.PulseBoth(0.3f, 0.08f);
            if (label == "핀셋") return;   // 1208d: 성당 장미창 '핀셋 필요' 문구 삭제 (딸깍 소리·진동만)
            if (RepairCue.Minimal) HintToast.Show(RepairCue.NeedTool(label), 2.5f);   // 1208c: 짧게 한 줄
            else HintToast.Show(label + " 필요!\n공구 가방(왼손 Y)에서 " + label + "부터 꺼내 드세요", 3.5f);   // 1208: GuideMessage 가 숨겨져 있어도 보이게
        }
    }

    /// 이 부품에 필요한 공구 표시 (ToolGate 가 붙임)
    public class ToolGateTag : MonoBehaviour
    {
        public string label;
        public string[] keys;
    }
}
