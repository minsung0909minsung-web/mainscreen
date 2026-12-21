using UnityEngine;

namespace BattleSystem
{
    public enum EnemyRoomType
    {
        MutantRat,
        Kkwari,
        EnhancedMutantRat
    }

    [CreateAssetMenu(
        fileName = "BattleSettings",
        menuName = "Battle/Battle Settings")]
    public class BattleSettings : ScriptableObject
    {
        public const int PartySize = 3;
        public const int MaxHandSize = 7;
        public const int QueueSlotCount = 3;
        [HideInInspector] public int contentRevision;

        [Header("턴 설정")]
        [Min(1)]
        public int actionPointsPerTurn = 3;

        [Range(0, MaxHandSize)]
        public int cardsPerTurn = 5;

        [Header("궁극기 설정")]
        [Min(1f)]
        public float ultimateGaugeMax = 100f;

        [Min(0f)]
        [Tooltip("아군이 적의 체력 또는 방어막에 실제 피해 1을 가할 때 충전할 양")]
        public float ultimateGainPerDamage = 0.5f;

        [Header("적 등장 가중치 (기본 20 : 50 : 30)")]
        [Range(0, 100)]
        public int oneEnemyWeight = 20;

        [Range(0, 100)]
        public int twoEnemyWeight = 50;

        [Range(0, 100)]
        public int threeEnemyWeight = 30;

        [Header("기본 출전 아군 (3명)")]
        public CharacterData[] defaultParty =
            new CharacterData[PartySize];

        [Header("선택 가능한 아군 (단독 실행 시 3명 선택)")]
        public CharacterData[] availableParty = new CharacterData[0];

        [Header("랜덤으로 등장할 적 후보")]
        public CharacterData[] enemyPool =
            new CharacterData[0];

        [Header("층별 몬스터 방 (자동 생성으로 연결)")]
        public CharacterData mutantRat;
        public CharacterData enhancedMutantRat;
        public CharacterData kkwari;
        [Header("층 보스 (맵의 마지막 전투방에서 등장)")]
        public CharacterData floor2Boss; // 거대 꽈리
        public CharacterData floor3Boss; // 용

        [Header("층별 적 능력치")]
        [Min(0f)]
        [Tooltip("한 층 올라갈 때 기본 공격력과 최대 체력에 더하는 비율 (0.2 = 20%). 보스에도 적용합니다.")]
        public float enemyStatsPerFloor = .2f;

        public float EnemyStatMultiplier(int floor) => 1f + Mathf.Max(0, floor - 1) * enemyStatsPerFloor;

        [Min(0f)]
        [Tooltip("일반 몬스터: 맵에서 한 층 올라갈 때마다 공격력과 최대 체력에 더하는 비율 (0.3 = 30%).")]
        public float normalEnemyStatsPerMapFloor = .3f;
        public float NormalEnemyMultiplier(int mapFloor) => 1f + Mathf.Max(0, mapFloor - 1) * normalEnemyStatsPerMapFloor;

        [Min(1f)]
        [Tooltip("보스의 공격력에 한 번 더 곱하는 배율")]
        public float bossDamageMultiplier = 1.4f;

        [Range(0, 100)]
        [Tooltip("쥐 방이 결정된 뒤 강화 쥐 방으로 바뀔 확률입니다. 예: 30이면 쥐 방 중 30%.")]
        public int enhancedRatRoomPercent = 30;

        [Header("강화 돌연변이 쥐 방 개체 수 가중치 (최대 2마리)")]
        [Range(0, 100)] public int enhancedOneEnemyWeight = 50;
        [Range(0, 100)] public int enhancedTwoEnemyWeight = 50;

        public static bool IsValidFloor(int floor) => floor >= 1 && floor <= 3;

        // 3층만 방의 종족을 50:50으로 선택합니다.
        // 그 다음 쥐 방인지 강화 쥐 방인지 결정하므로 다른 종족이 섞이지 않습니다.
        public EnemyRoomType ChooseRoomType(int floor, int familyRoll, int ratRoll)
        {
            if (!IsValidFloor(floor)) throw new System.ArgumentOutOfRangeException(nameof(floor));
            if (floor == 2 || (floor == 3 && familyRoll < 50))
                return EnemyRoomType.Kkwari;
            return ratRoll < Mathf.Clamp(enhancedRatRoomPercent, 0, 100)
                ? EnemyRoomType.EnhancedMutantRat : EnemyRoomType.MutantRat;
        }

        public int RollEnemyCount(EnemyRoomType room)
        {
            if (room != EnemyRoomType.EnhancedMutantRat)
                return RollEnemyCount();
            int one = Mathf.Clamp(enhancedOneEnemyWeight, 0, 100);
            int two = Mathf.Clamp(enhancedTwoEnemyWeight, 0, 100);
            int total = one + two;
            if (total <= 0) return 1;
            return Random.Range(0, total) < one ? 1 : 2;
        }

        // 맵에서 층 번호만 전달하면 동일 종족으로 이루어진 적 목록을 돌려줍니다.
        public bool TryRollEncounter(int floor, out CharacterData[] encounter, out EnemyRoomType room)
        {
            encounter = null;
            room = EnemyRoomType.MutantRat;
            if (!IsValidFloor(floor)) return false;
            room = ChooseRoomType(floor, Random.Range(0, 100), Random.Range(0, 100));
            CharacterData data = room == EnemyRoomType.Kkwari ? kkwari
                : room == EnemyRoomType.EnhancedMutantRat ? enhancedMutantRat : mutantRat;
            if (data == null || (!data.enemyActionsDisabled && data.skill1 == null)) return false;
            encounter = new CharacterData[RollEnemyCount(room)];
            for (int i = 0; i < encounter.Length; i++) encounter[i] = data;
            // 3층: 쥐와 꽈리가 한 방에 섞여 나온다
            if (floor == 3 && kkwari != null && mutantRat != null)
                for (int i = 0; i < encounter.Length; i++)
                    encounter[i] = Random.value < .5f ? kkwari : (enhancedMutantRat != null && Random.value < .3f ? enhancedMutantRat : mutantRat);
            return true;
        }

        public int RollEnemyCount()
        {
            int one = Mathf.Clamp(oneEnemyWeight, 0, 100);
            int two = Mathf.Clamp(twoEnemyWeight, 0, 100);
            int three = Mathf.Clamp(threeEnemyWeight, 0, 100);
            int total = one + two + three;

            if (total == 0)
                return 2;

            int roll = Random.Range(0, total);

            if (roll < one)
                return 1;

            if (roll < one + two)
                return 2;

            return 3;
        }
    }
}
