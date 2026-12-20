using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BattleSystem
{
    // 친구의 맵에서 사용하는 전투 입구와 출구입니다.
    public static class BattleLauncher
    {
        public const string SceneName = "BattleScene";
        public const string ScenePath = "Assets/Battle/Scenes/BattleScene.unity";

        public static event Action<BattleResult> OnBattleEnded
        {
            add { BattleSession.Subscribe(value); }
            remove { BattleSession.Unsubscribe(value); }
        }

        public static bool StartBattle(BattleRequest request = null)
        {
            if (BattleSession.IsBattleInProgress || IsBattleSceneLoaded())
            {
                Debug.LogWarning("[Battle] 이미 전투 씬이 열려 있습니다.");
                return false;
            }

            request = request ?? new BattleRequest();

            if (!BattleSettings.IsValidFloor(request.Floor))
            {
                Debug.LogError("[Battle] Floor는 1, 2, 3 중 하나여야 합니다.");
                return false;
            }
            if (!ValidateEnemies(request.Enemies))
                return false;

            int battleIndex = SceneUtility.GetBuildIndexByScenePath(ScenePath);

            if (battleIndex < 0 || !Application.CanStreamedLevelBeLoaded(battleIndex))
            {
                Debug.LogError("[Battle] BattleScene을 Build Profiles 씬 목록에 추가해 주세요.");
                return false;
            }

            Scene origin = SceneManager.GetActiveScene();

            if (request.LoadMode == LoadSceneMode.Single)
            {
                string destination = string.IsNullOrWhiteSpace(request.ReturnSceneName)
                    ? (string.IsNullOrEmpty(origin.path) ? origin.name : origin.path)
                    : request.ReturnSceneName;

                if (!IsValidMapDestination(destination))
                {
                    Debug.LogError("[Battle] 돌아갈 맵 씬을 Build Profiles에 추가해 주세요.");
                    return false;
                }
            }
            else if (request.LoadMode != LoadSceneMode.Additive)
            {
                Debug.LogError("[Battle] 지원하지 않는 씬 로드 방식입니다.");
                return false;
            }

            // 요청 이후 맵 코드에서 배열을 수정해도 진행 중인 전투는 바뀌지 않습니다.
            var copy = new BattleRequest
            {
                Floor = request.Floor,
                Enemies = request.Enemies == null
                    ? null : (CharacterData[])request.Enemies.Clone(),
                LoadMode = request.LoadMode,
                ReturnSceneName = request.ReturnSceneName
            };

            if (!BattleSession.BeginLaunch(copy, origin))
                return false;

            try
            {
                AsyncOperation operation = SceneManager.LoadSceneAsync(battleIndex, copy.LoadMode);
                if (operation == null)
                    throw new InvalidOperationException("씬 로드 작업을 시작하지 못했습니다.");

                return true;
            }
            catch (Exception exception)
            {
                BattleSession.ClearLaunch();
                Debug.LogException(exception);
                return false;
            }
        }

        internal static bool ValidateEnemies(CharacterData[] enemies)
        {
            if (enemies == null || enemies.Length == 0)
                return true;

            if (enemies.Length > 3)
            {
                Debug.LogError("[Battle] 지정 적 목록은 최대 3명입니다.");
                return false;
            }

            foreach (var data in enemies)
            {
                if (data == null || (!data.enemyActionsDisabled && data.skill1 == null))
                {
                    Debug.LogError("[Battle] 적 데이터와 기본 공격 스킬을 모두 연결해 주세요.");
                    return false;
                }
            }

            return true;
        }

        internal static bool CanReturnToMap(Scene battleScene)
        {
            var launch = BattleSession.ActiveLaunch;
            if (launch == null)
                return false;

            if (launch.Request.LoadMode == LoadSceneMode.Additive
                && launch.OriginScene.IsValid()
                && launch.OriginScene.isLoaded
                && launch.OriginScene.handle != battleScene.handle)
                return true;

            return IsValidMapDestination(launch.ReturnSceneName);
        }

        internal static bool ReturnToMap(Scene battleScene, BattleResult result)
        {
            var launch = BattleSession.ActiveLaunch;

            if (launch == null || !CanReturnToMap(battleScene))
                return false;

            try
            {
                AsyncOperation operation;

                if (launch.Request.LoadMode == LoadSceneMode.Additive
                    && launch.OriginScene.IsValid() && launch.OriginScene.isLoaded
                    && launch.OriginScene.handle != battleScene.handle)
                {
                    SceneManager.SetActiveScene(launch.OriginScene);
                    operation = SceneManager.UnloadSceneAsync(battleScene);
                }
                else
                {
                    operation = SceneManager.LoadSceneAsync(
                        launch.ReturnSceneName, LoadSceneMode.Single);
                }

                if (operation == null)
                    return false;

                // 맵이 돌아온 뒤 결과를 전송합니다.
                // 일반 씬 전환이라도 맵의 OnEnable에서 구독할 수 있습니다.
                operation.completed += _ =>
                {
                    Time.timeScale = launch.PreviousTimeScale;
                    BattleSession.ClearLaunch();
                    BattleSession.Publish(result);
                };

                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return false;
            }
        }

        internal static void PublishResult(BattleResult result)
        {
            BattleSession.Publish(result);
        }

        private static bool IsBattleSceneLoaded()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && (scene.path == ScenePath
                    || scene.name == SceneName))
                    return true;
            }
            return false;
        }

        private static bool IsValidMapDestination(string name)
        {
            return !string.IsNullOrWhiteSpace(name)
                && !string.Equals(name, SceneName, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(name, ScenePath, StringComparison.OrdinalIgnoreCase)
                && (SceneUtility.GetBuildIndexByScenePath(name) >= 0
                    || Application.CanStreamedLevelBeLoaded(name));
        }
    }
}
