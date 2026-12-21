using System.Collections.Generic;
using UnityEngine;

namespace BattleSystem
{
    public sealed class HandManager
    {
        private readonly List<CardInstance> cards = new List<CardInstance>();
        private readonly List<CharacterUnit> drawBag = new List<CharacterUnit>();
        private readonly List<CardMergeEvent> pendingMerges = new List<CardMergeEvent>();
        // 같은 두 카드가 다시 합쳐지면 동일한 객체를 반환합니다.
        // 취소 후 독립적인 후속 행동을 재생할 때 카드 신원을 잃지 않습니다.
        private readonly Dictionary<(CardInstance, CardInstance), CardInstance> mergeCache =
            new Dictionary<(CardInstance, CardInstance), CardInstance>();
        private bool replaying;

        public CardInstance[] Snapshot() => cards.ToArray();

        // 취소되어 합성이 풀린 카드의 원래 손패 위치를 찾는 데 사용합니다.
        public bool IsRelated(CardInstance a, CardInstance b)
        {
            return a != null && b != null && (ContainsPart(a, b) || ContainsPart(b, a));
        }

        private bool ContainsPart(CardInstance whole, CardInstance part)
        {
            if (whole == part) return true;
            foreach (var pair in mergeCache)
                if (pair.Value == whole)
                    return ContainsPart(pair.Key.Item1, part) || ContainsPart(pair.Key.Item2, part);
            return false;
        }

        public void BeginPlanning()
        {
            mergeCache.Clear();
            replaying = false;
        }

        public void BeginReplay(CardInstance[] snapshot)
        {
            replaying = true;
            pendingMerges.Clear();
            cards.Clear();
            foreach (var card in snapshot)
                if (card != null && card.Owner.IsAlive && !cards.Contains(card)) cards.Add(card);
            MergeCards();
        }

        public void FinishReplay()
        {
            replaying = false;
            pendingMerges.Clear();
        }

        private CardInstance MergeResult(CardInstance left, CardInstance right)
        {
            if (mergeCache.TryGetValue((left, right), out var merged) ||
                mergeCache.TryGetValue((right, left), out merged)) return merged;
            merged = new CardInstance(left.Owner, left.Rank + 1);
            mergeCache[(left, right)] = merged;
            return merged;
        }

        public List<CardMergeEvent> ConsumeMergeEvents()
        {
            var result = new List<CardMergeEvent>(pendingMerges);
            pendingMerges.Clear();
            return result;
        }

        private void MergeCards()
        {
            CardMerger.MergeAll(cards, merge => { if (!replaying) pendingMerges.Add(merge); }, MergeResult);
        }

        public IReadOnlyList<CardInstance> Cards => cards.AsReadOnly();
        public int Count => cards.Count;
        public bool HasSpace => cards.Count < BattleSettings.MaxHandSize;

        public void Clear()
        {
            cards.Clear();
            drawBag.Clear();
            pendingMerges.Clear();
            mergeCache.Clear();
            replaying = false;
        }

        public bool Contains(CardInstance card)
        {
            return cards.Contains(card);
        }

        public void Draw(IReadOnlyList<CharacterUnit> allies, int requested)
        {
            // 카드가 들어오기 전 남은 공간만큼만 지급합니다.
            int drawCount = Mathf.Clamp(
                requested, 0, BattleSettings.MaxHandSize - cards.Count);

            for (int i = 0; i < drawCount; i++)
            {
                drawBag.RemoveAll(unit => !unit.IsAlive || unit.Data.skill1 == null);

                if (drawBag.Count == 0)
                    RefillBag(allies);

                if (drawBag.Count == 0 || !HasSpace)
                    break;

                int last = drawBag.Count - 1;
                CharacterUnit owner = drawBag[last];
                drawBag.RemoveAt(last);
                cards.Add(new CardInstance(owner, 1));
                MergeCards();
            }
        }

        private void RefillBag(IReadOnlyList<CharacterUnit> allies)
        {
            foreach (var ally in allies)
                if (ally.IsAlive && ally.Data.skill1 != null)
                    drawBag.Add(ally);

            // 피셔-예이츠 셔플: 순서를 무작위로 섞습니다.
            for (int i = drawBag.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                CharacterUnit temp = drawBag[i];
                drawBag[i] = drawBag[j];
                drawBag[j] = temp;
            }
        }

        public bool CanMove(CardInstance card, int finalIndex)
        {
            int index = cards.IndexOf(card);
            return index >= 0
                && finalIndex >= 0 && finalIndex < cards.Count
                && index != finalIndex;
        }

        public bool Move(CardInstance card, int finalIndex)
        {
            if (!CanMove(card, finalIndex))
                return false;

            cards.Remove(card);
            cards.Insert(finalIndex, card);
            MergeCards();
            return true;
        }

        public bool Take(CardInstance card)
        {
            if (!cards.Remove(card))
                return false;

            MergeCards();
            return true;
        }

        public bool Return(CardInstance card)
        {
            if (card == null || !card.Owner.IsAlive || !HasSpace || cards.Contains(card))
                return false;

            cards.Add(card);
            MergeCards();
            return true;
        }

        public void RemoveDeadOwners()
        {
            cards.RemoveAll(card => !card.Owner.IsAlive);
            drawBag.RemoveAll(unit => !unit.IsAlive);
            MergeCards();
        }
    }
}
