using System.Collections.Generic;

namespace BattleSystem
{
    // 손패 계획만 되돌립니다. 이미 발동한 궁극기, 체력, 적의 상태는 되돌리지 않습니다.
    public sealed class TurnPlan
    {
        private sealed class Entry
        {
            public QueuedAction Action;
            public CardInstance[] Before;
        }

        private readonly HandManager hand;
        private readonly TurnManager turns;
        private readonly List<Entry> journal = new List<Entry>();

        public TurnPlan(HandManager hand, TurnManager turns)
        {
            this.hand = hand;
            this.turns = turns;
        }

        public void BeginTurn()
        {
            journal.Clear();
            hand.BeginPlanning();
        }

        public bool Queue(CardInstance card, CharacterUnit target)
        {
            if (card == null || !card.Owner.IsAlive || !hand.Contains(card)) return false;
            var entry = new Entry { Action = new QueuedAction(card, target), Before = hand.Snapshot() };
            if (!turns.TryQueue(entry.Action)) return false;
            if (!hand.Take(card))
            {
                turns.CancelRecordedAction(entry.Action);
                return false;
            }
            journal.Add(entry);
            return true;
        }

        public bool Move(CardInstance card, int finalIndex)
        {
            if (!hand.CanMove(card, finalIndex)) return false;
            var entry = new Entry { Action = QueuedAction.MoveRecord(), Before = hand.Snapshot() };
            if (!turns.TryQueue(entry.Action)) return false;
            if (!hand.Move(card, finalIndex))
            {
                turns.CancelRecordedAction(entry.Action);
                return false;
            }
            journal.Add(entry);
            return true;
        }

        public bool Undo(int slot, out int canceled)
        {
            canceled = 0;
            QueuedAction selected = turns.GetSlot(slot);
            int index = journal.FindIndex(entry => entry.Action == selected);
            if (selected == null || index < 0) return false;

            // 선택한 행동 직전으로 복구하여 선택한 행동 및 그 뒤에 계획한 행동을 취소합니다.
            // 앞선 행동은 그대로 남기며 이미 발동한 궁극기는 취소하거나 환불하지 않습니다.
            var restore = journal[index].Before;
            var suffix = journal.GetRange(index, journal.Count - index);
            journal.RemoveRange(index, journal.Count - index);
            hand.BeginReplay(restore);
            try
            {
                foreach (var entry in suffix)
                    if (turns.CancelRecordedAction(entry.Action)) canceled++;
            }
            finally { hand.FinishReplay(); }
            return true;
        }
    }
}
