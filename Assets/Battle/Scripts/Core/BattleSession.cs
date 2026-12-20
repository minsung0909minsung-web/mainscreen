using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BattleSystem
{
    // 이 클래스 한 곳에서만 프로젝트 전체에 필요한 전역 데이터를 관리합니다.
    public static class BattleSession
    {
        private static readonly List<PartyMemberState> party = new List<PartyMemberState>();
        private static event Action<BattleResult> battleEnded;

        internal sealed class LaunchContext
        {
            public BattleRequest Request;
            public Scene OriginScene;
            public string ReturnSceneName;
            public float PreviousTimeScale;
        }

        internal static LaunchContext ActiveLaunch { get; private set; }

        public static IReadOnlyList<PartyMemberState> Party => party.AsReadOnly();
        public static bool IsBattleInProgress => ActiveLaunch != null;

        // 도메인 리로드가 꺼진 에디터에서도 새 플레이 때 이전 데이터가 남지 않습니다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            party.Clear();
            ActiveLaunch = null;
            battleEnded = null;
        }

        // 맵에서 최초 출전 파티를 지정하거나, 새 게임을 시작할 때 호출합니다.
        public static bool ResetParty(CharacterData[] characters)
        {
            if (IsBattleInProgress)
            {
                Debug.LogWarning("[Battle] 전투 중에는 맵에서 파티를 초기화할 수 없습니다.");
                return false;
            }

            return InitializeParty(characters);
        }

        internal static bool InitializeParty(CharacterData[] characters)
        {
            if (characters == null || characters.Length != BattleSettings.PartySize)
            {
                Debug.LogError("[Battle] 출전 아군은 정확히 3명이어야 합니다.");
                return false;
            }

            foreach (var data in characters)
            {
                if (data == null || data.skill1 == null || data.skill2 == null
                    || data.skill3 == null || data.ultimateSkill == null)
                {
                    Debug.LogError("[Battle] 아군 데이터와 스킬 4개를 모두 연결해 주세요.");
                    return false;
                }
            }

            party.Clear();
            foreach (var data in characters)
                party.Add(new PartyMemberState(data, Mathf.Max(1, data.maxHealth)));

            return true;
        }

        internal static bool EnsureParty(CharacterData[] defaultParty)
        {
            return party.Count == BattleSettings.PartySize || InitializeParty(defaultParty);
        }

        // 맵(Project Error 배치도)에서 휴게실 회복 등으로 바뀐 체력을 다음 전투에 넣어 줍니다.
        public static void SetPartyHealth(int index, int health)
        {
            if (index < 0 || index >= party.Count) return;
            party[index].CurrentHealth = Mathf.Clamp(health, 0, Mathf.Max(1, party[index].Data.maxHealth));
        }

        internal static void HealPartyFully()
        {
            foreach (var member in party)
                member.CurrentHealth = Mathf.Max(1, member.Data.maxHealth);
        }

        internal static void SaveHealth(IReadOnlyList<CharacterUnit> allies)
        {
            if (allies.Count != party.Count)
                return;

            for (int i = 0; i < party.Count; i++)
                if (party[i].Data == allies[i].Data)
                    party[i].CurrentHealth = allies[i].CurrentHealth;
        }

        internal static bool BeginLaunch(BattleRequest request, Scene origin)
        {
            if (ActiveLaunch != null)
                return false;

            string returnName = string.IsNullOrWhiteSpace(request.ReturnSceneName)
                ? (string.IsNullOrEmpty(origin.path) ? origin.name : origin.path)
                : request.ReturnSceneName;

            ActiveLaunch = new LaunchContext
            {
                Request = request,
                OriginScene = origin,
                ReturnSceneName = returnName,
                PreviousTimeScale = Time.timeScale
            };

            return true;
        }

        internal static void ClearLaunch()
        {
            ActiveLaunch = null;
        }

        internal static void Subscribe(Action<BattleResult> listener)
        {
            battleEnded += listener;
        }

        internal static void Unsubscribe(Action<BattleResult> listener)
        {
            battleEnded -= listener;
        }

        internal static void Publish(BattleResult result)
        {
            if (battleEnded == null)
                return;

            foreach (Delegate listener in battleEnded.GetInvocationList())
            {
                // 이미 파괴된 MonoBehaviour에 직접 연결된 이벤트는 제거합니다.
                if (listener.Target is UnityEngine.Object target && target == null)
                {
                    battleEnded -= (Action<BattleResult>)listener;
                    continue;
                }

                try
                {
                    ((Action<BattleResult>)listener).Invoke(result);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }
    }
}
