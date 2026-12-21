using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace BattleSystem
{
    public sealed class SlotView : MonoBehaviour, IPointerClickHandler
    {
        public const float Width = 182f;
        public const float Height = 218f;

        [SerializeField] private Text emptyText;
        [SerializeField] private CardView cardView;
        [SerializeField] private GameObject moveCard;
        [SerializeField] private Text recordTitle;
        [SerializeField] private Text recordSymbol;
        [SerializeField] private Text recordHint;
        private BattleUI ui;
        private int slotIndex;
        private bool isMove;

        public static SlotView Create(Transform parent, Font font, CardView template)
        {
            var root = UiFactory.Rect(parent, "SlotView", 0, 0, Width, Height);
            var view = root.gameObject.AddComponent<SlotView>();
            // 배경이 비치는 단순한 사각형. 테두리도 반투명하게 표시합니다.
            var border = new Color32(225, 238, 245, 110);
            const float line = 2f;
            UiFactory.Image(root, "EmptySlot", 0, 0, Width, Height,
                new Color32(8, 12, 18, 65));
            UiFactory.Image(root, "BorderTop", 0, 0, Width, line, border);
            UiFactory.Image(root, "BorderBottom", 0, Height - line, Width, line, border);
            UiFactory.Image(root, "BorderLeft", 0, line, line, Height - line * 2, border);
            UiFactory.Image(root, "BorderRight", Width - line, line, line, Height - line * 2, border);
            view.emptyText = UiFactory.Label(root, "Empty", "", font, 24,
                12, 0, Width - 24, Height, UiFactory.Muted, TextAnchor.MiddleCenter);
            view.cardView = template == null ? CardView.Create(root, font)
                : Object.Instantiate(template, root, false);

            UiFactory.Place(view.cardView.Rect, 7, 7, CardView.Width, CardView.Height);
            view.cardView.gameObject.SetActive(false);
            var move = UiFactory.Image(root, "MoveCard", 7, 7, CardView.Width, CardView.Height,
                new Color32(82, 112, 122, 255), true);
            var inner = UiFactory.Image(move.transform, "Inner", 4, 4, CardView.Width - 8,
                CardView.Height - 8, new Color32(24, 49, 57, 255));
            UiFactory.Label(inner.transform, "ActionType", "행동 1회", font, 19,
                0, 8, CardView.Width - 8, 26, UiFactory.Cyan, TextAnchor.MiddleCenter);
            view.recordSymbol = UiFactory.Label(inner.transform, "Arrow", "↔", font, 64,
                0, 43, CardView.Width - 8, 81, new Color32(162, 227, 226, 255), TextAnchor.MiddleCenter);
            var title = view.recordTitle = UiFactory.Label(inner.transform, "Move", "이동", font, 26,
                0, 126, CardView.Width - 8, 39, UiFactory.Ink, TextAnchor.MiddleCenter);
            title.fontStyle = FontStyle.Bold;
            view.recordHint = UiFactory.Label(inner.transform, "Done", "클릭: 취소", font, 16,
                0, 168, CardView.Width - 8, 20, UiFactory.Muted, TextAnchor.MiddleCenter);
            view.moveCard = move.gameObject;
            view.moveCard.SetActive(false);
            return view;
        }

        public void Bind(BattleUI owner, int index, QueuedAction action)
        {
            emptyText.text = "";
            emptyText.gameObject.SetActive(action == null);
            ui = owner;
            slotIndex = index;
            isMove = action != null && action.IsMove;
            bool record = action != null && action.IsRecord;
            if (moveCard != null)
            {
                moveCard.SetActive(record);
                if (record)
                {
                    if (recordTitle != null) recordTitle.text = isMove ? "이동" : action.IsUltimate ? "궁극기" : "대기";
                    if (recordSymbol != null) recordSymbol.text = isMove ? "↔" : action.IsUltimate ? "★" : "-";
                    if (recordHint != null) recordHint.text = isMove ? "클릭: 취소" :
                        action.IsUltimate ? "발동 완료" : "자동 대기";
                    var frame = moveCard.GetComponent<Image>();
                    if (frame != null) frame.color = isMove ? new Color32(82, 112, 122, 255) :
                        action.IsUltimate ? new Color32(177, 130, 54, 255) :
                        new Color32(77, 86, 96, 255);
                }
            }
            if (action == null || record)
                cardView.gameObject.SetActive(false);
            else
                cardView.BindQueue(owner, action, index);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (isMove && eventData.button == PointerEventData.InputButton.Left)
                ui?.OnSlotClicked(slotIndex);
        }
    }
}
