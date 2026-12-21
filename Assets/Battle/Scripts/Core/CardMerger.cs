using System;
using System.Collections.Generic;

namespace BattleSystem
{
    // 합성의 실제 규칙과 별도로 화면 연출에 필요한 정보를 기록합니다.
    public sealed class CardMergeEvent
    {
        public CardInstance Left { get; }
        public CardInstance Right { get; }
        public CardInstance Result { get; }
        public int LeftIndex { get; }
        public int CountBefore { get; }

        public CardMergeEvent(CardInstance left, CardInstance right, CardInstance result,
            int leftIndex, int countBefore)
        {
            Left = left;
            Right = right;
            Result = result;
            LeftIndex = leftIndex;
            CountBefore = countBefore;
        }
    }

    public static class CardMerger
    {
        public static void MergeAll(List<CardInstance> cards, Action<CardMergeEvent> onMerge = null,
            Func<CardInstance, CardInstance, CardInstance> resultFactory = null)
        {
            int index = 0;

            while (index < cards.Count - 1)
            {
                CardInstance left = cards[index];
                CardInstance right = cards[index + 1];

                bool canMerge = left.Owner == right.Owner
                    && left.Rank == right.Rank
                    && left.Rank < 3
                    && left.Owner.Data.GetSkill(left.Rank + 1) != null;

                if (canMerge)
                {
                    int countBefore = cards.Count;
                    var result = resultFactory != null ? resultFactory(left, right)
                        : new CardInstance(left.Owner, left.Rank + 1);
                    cards[index] = result;
                    cards.RemoveAt(index + 1);
                    onMerge?.Invoke(new CardMergeEvent(left, right, result, index, countBefore));

                    // 왼쪽에도 합성할 수 있는 새 쌍이 생겼는지 검사합니다.
                    if (index > 0)
                        index--;
                }
                else
                {
                    index++;
                }
            }
        }
    }
}
