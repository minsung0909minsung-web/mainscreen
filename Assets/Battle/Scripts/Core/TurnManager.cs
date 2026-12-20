using System;
using UnityEngine;

namespace BattleSystem
{
    public sealed class TurnManager
    {
        private readonly QueuedAction[] slots =
            new QueuedAction[BattleSettings.QueueSlotCount];

        public int ActionLimit { get; }
        public int ActionsRemaining { get; private set; }
        public bool CanEndTurn => !HasFreeSlot || ActionsRemaining == 0;
        public int TurnNumber { get; private set; }

        public bool HasFreeSlot => Array.IndexOf<QueuedAction>(slots, null) >= 0;

        public TurnManager(int actionLimit)
        {
            ActionLimit = Mathf.Max(1, actionLimit);
        }

        public void BeginPlayerTurn()
        {
            TurnNumber++;
            ActionsRemaining = ActionLimit;
            Array.Clear(slots, 0, slots.Length);
        }

        public bool TrySpendAction()
        {
            if (ActionsRemaining <= 0)
                return false;

            ActionsRemaining--;
            return true;
        }

        public void RefundAction()
        {
            ActionsRemaining = Mathf.Min(ActionLimit, ActionsRemaining + 1);
        }

        public bool TryQueue(QueuedAction action)
        {
            int index = Array.IndexOf<QueuedAction>(slots, null);
            if (action == null || index < 0) return false;
            // 환원씨: 각성한 대원의 카드는 코스트(행동 횟수) 제한 없이
            bool free = action.Card != null && BattleLoadout.Current != null && BattleLoadout.Current.IsAwakened(action.Card.Owner);
            if (!free && !TrySpendAction())
                return false;
            action.Free = free;

            slots[index] = action;
            return true;
        }

        public bool TryRecordMove(out int index)
        {
            index = Array.IndexOf<QueuedAction>(slots, null);
            return index >= 0 && TryQueue(QueuedAction.MoveRecord());
        }

        public void RollbackMove(int index)
        {
            var action = GetSlot(index);
            if (action == null || !action.IsMove) return;
            slots[index] = null;
            RefundAction();
        }

        public bool TryRecordUltimate(CharacterUnit caster) => TryQueue(QueuedAction.UltimateRecord(caster));

        public void ClearPassRecords()
        {
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null && slots[i].IsPass)
                {
                    slots[i] = null;
                    RefundAction();
                }
        }

        public void FillPassRecords()
        {
            while (HasFreeSlot && ActionsRemaining > 0)
                if (!TryQueue(QueuedAction.PassRecord())) break;
        }

        public int FindSlot(QueuedAction action)
        {
            return action == null ? -1 : Array.IndexOf(slots, action);
        }

        public bool CancelRecordedAction(QueuedAction action)
        {
            int index = FindSlot(action);
            if (index < 0 || action.IsUltimate || action.IsPass) return false;
            slots[index] = null;
            if (!action.Free) RefundAction();
            return true;
        }

        public QueuedAction GetSlot(int index)
        {
            return index >= 0 && index < slots.Length ? slots[index] : null;
        }

        public bool TryCancelSlot(int index, out QueuedAction action)
        {
            action = GetSlot(index);

            if (action == null || action.IsRecord)
                return false;

            slots[index] = null;
            RefundAction();
            return true;
        }

        public void ClearSlot(int index)
        {
            if (index >= 0 && index < slots.Length)
                slots[index] = null;
        }

        public void RemoveDeadOwners()
        {
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null && !slots[i].IsRecord && !slots[i].Card.Owner.IsAlive)
                    slots[i] = null;
        }
    }
}
