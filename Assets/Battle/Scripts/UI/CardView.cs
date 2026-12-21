using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BattleSystem
{
    public enum CardViewMode { Hand, Queue, Preview, Ghost }

    public sealed class CardView : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerClickHandler,
        IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public const float Width = 168f;
        public const float Height = 204f;
        public const float HoldSeconds = 0.5f;

        [SerializeField] private Image frame;
        [SerializeField] private Image inner;
        [SerializeField] private Image art;
        [SerializeField] private Text rankLabel;
        [SerializeField] private Text nameLabel;
        [SerializeField] private Text ownerLabel;
        [SerializeField] private Text targetLabel;
        [SerializeField] private Text targetNameLabel;

        private BattleUI ui;
        private SkillData skill;
        private int slotIndex;
        private Coroutine hold;
        private bool pressed;
        private bool suppressClick;
        private bool dragging;

        public CardInstance Card { get; private set; }
        public CardViewMode Mode { get; private set; }
        public RectTransform Rect => (RectTransform)transform;
        public SkillData Skill => skill;
        public CharacterData Character { get; private set; }

        // 원래 카드의 위치와 입력 이벤트는 유지하고 그림만 흐리거나 숨깁니다.
        public void SetVisualAlpha(float alpha)
        {
            var group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = Mathf.Clamp01(alpha);
        }

        public static CardView Create(Transform parent, Font font)
        {
            var root = UiFactory.Rect(parent, "CardView", 0, 0, Width, Height);
            var view = root.gameObject.AddComponent<CardView>();

            view.frame = root.gameObject.AddComponent<Image>();
            view.frame.color = UiFactory.Edge;
            view.frame.raycastTarget = true;

            view.inner = UiFactory.Image(root, "Inner", 4, 4, Width - 8, Height - 8,
                new Color32(36, 51, 72, 255));
            view.rankLabel = UiFactory.Label(root, "Rank", "★", font, 23,
                8, 3, Width - 16, 29, UiFactory.Amber, TextAnchor.MiddleCenter);
            view.rankLabel.fontStyle = FontStyle.Bold;

            var artBack = UiFactory.Image(root, "ArtBackground", 10, 33, Width-20, 72,
                new Color32(19, 28, 41, 255));
            view.art = UiFactory.Image(artBack.transform, "Art", 0, 0, Width-20, 72,
                Color.white);
            view.art.preserveAspect = true;

            view.nameLabel = UiFactory.Label(root, "SkillName", "스킬", font, 21,
                7, 106, Width-14, 29, UiFactory.Ink, TextAnchor.MiddleCenter, true);
            view.nameLabel.fontStyle = FontStyle.Bold;
            view.ownerLabel = UiFactory.Label(root, "Owner", "캐릭터", font, 16,
                7, 135, Width-14, 22, UiFactory.Muted, TextAnchor.MiddleCenter, true);
            view.targetLabel = UiFactory.Label(root, "Target", "대상", font, 16,
                7, 157, Width-14, 23, UiFactory.Cyan, TextAnchor.MiddleCenter, true);
            view.targetNameLabel = UiFactory.Label(root, "QueuedTarget", "", font, 13,
                7, 180, Width-14, 21, UiFactory.Amber, TextAnchor.MiddleCenter, true);
            return view;
        }

        public void BindHand(BattleUI owner, CardInstance card, bool selected)
        {
            if (Card != card || Mode != CardViewMode.Hand) ResetPointer();
            ui = owner;
            Card = card;
            Mode = CardViewMode.Hand;
            slotIndex = -1;
            Show(card?.Skill, card?.Owner.Data, card == null ? 1 : card.Rank, selected, "");
        }

        public void BindQueue(BattleUI owner, QueuedAction action, int index)
        {
            CardInstance card = action?.Card;
            if (Card != card || Mode != CardViewMode.Queue)
                ResetPointer();
            ui = owner;
            Mode = CardViewMode.Queue;
            Card = card;
            slotIndex = index;
            Show(card?.Skill, card?.Owner.Data, card == null ? 1 : card.Rank, false,
                action?.Target == null ? "" : "→ " + action.Target.DisplayName);
        }

        public void BindPreview(BattleUI owner, CharacterData character, SkillData data, int rank)
        {
            ResetPointer();
            ui = owner;
            Card = null;
            Mode = CardViewMode.Preview;
            slotIndex = -1;
            Show(data, character, rank, false, "");
        }

        public void BindGhost(CardInstance card)
        {
            Card = card;
            Mode = CardViewMode.Ghost;
            ui = null;
            Show(card?.Skill, card?.Owner.Data, card == null ? 1 : card.Rank, true, "");
            frame.raycastTarget = false;
            var group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            group.alpha = 1f;
        }

        private void Show(SkillData data, CharacterData character, int rank, bool selected, string queuedTarget)
        {
            skill = data;
            Character = character;
            if (data == null || character == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            frame.raycastTarget = Mode != CardViewMode.Ghost;
            frame.color = selected ? UiFactory.Amber : UiFactory.Edge;
            inner.color = rank == 4 ? new Color32(91, 65, 30, 255)
                : rank == 3 ? new Color32(76, 62, 113, 255)
                : rank == 2 ? new Color32(51, 66, 104, 255)
                : new Color32(35, 53, 79, 255);

            rankLabel.text = rank == 4 ? "궁극기" : new string('★', Mathf.Clamp(rank, 1, 3));
            art.sprite = data.cardSprite;
            art.color = data.cardSprite == null ? (Color)UiFactory.Edge : Color.white;
            nameLabel.text = data.displayName;
            ownerLabel.text = character.displayName;
            targetLabel.text = data.GetTargetDescription();
            targetNameLabel.text = queuedTarget;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || ui == null
                || skill == null || Mode == CardViewMode.Ghost) return;

            StopHold();
            pressed = true;
            suppressClick = false;
            dragging = false;
            hold = StartCoroutine(HoldToInspect());
        }

        private IEnumerator HoldToInspect()
        {
            yield return new WaitForSecondsRealtime(HoldSeconds);
            hold = null;
            if (pressed && !dragging && ui != null && ui.CanInspect)
            {
                suppressClick = true;
                ui.ShowTooltip(this);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            pressed = false;
            StopHold();
            ui?.HideTooltip(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!dragging)
            {
                pressed = false;
                StopHold();
                ui?.HideTooltip(this);
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left
                || suppressClick || dragging || ui == null) return;

            if (Mode == CardViewMode.Hand)
                ui.OnHandClicked(Card);
            else if (Mode == CardViewMode.Queue)
                ui.OnSlotClicked(slotIndex);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            StopHold();
            pressed = false;
            suppressClick = true;
            ui?.HideTooltip(this);

            if (Mode == CardViewMode.Hand && ui != null)
                dragging = ui.BeginCardDrag(this, eventData.position);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (dragging) ui?.UpdateCardDrag(eventData.position);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!dragging) return;
            dragging = false;
            suppressClick = true;
            ui?.EndCardDrag(this, eventData.position);
        }

        private void StopHold()
        {
            if (hold != null)
            {
                StopCoroutine(hold);
                hold = null;
            }
        }

        private void ResetPointer()
        {
            StopHold();
            pressed = false;
            suppressClick = false;
            ui?.HideTooltip(this);
            if (dragging) ui?.CancelCardDrag(this);
            dragging = false;
        }

        private void OnDisable()
        {
            ResetPointer();
        }
    }
}
