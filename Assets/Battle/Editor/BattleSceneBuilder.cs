using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BattleSystem.EditorTools
{
    // Tools > Build Battle Scene 한 번으로 필요한 모든 에셋과 장면을 생성합니다.
    internal static class BattleSceneBuilder
    {
        private const string Root = "Assets/Battle/";
        private const string ScenePath = BattleLauncher.ScenePath;

        [MenuItem("Tools/Build Battle Scene", false, 100)]
        private static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null
                && !EditorUtility.DisplayDialog("전투 장면 다시 생성",
                    "기존 전투 씬과 기본 프리팹을 다시 만듭니다.\n"
                    + "캐릭터, 스킬, 그림 데이터는 유지되지만 씬에서 직접 바꾼 설정"
                    + "(사운드 연결 등)은 초기화됩니다. 계속할까요?",
                    "다시 생성", "취소"))
                return;

            Font tempFont = null;

            try
            {
                EditorUtility.DisplayProgressBar("전투 시스템", "전투 규칙 검사 중", 0.05f);
                EnsureFolders();
                BattleLogicChecks.RunOrThrow();

                // 사용자가 넣어 둔 한국어 폰트가 있으면 그 폰트를 우선 사용합니다.
                Font customFont = FindCustomFont();
                Font editorFont = customFont != null ? customFont : BattleFontUtility.BuiltIn();

                if (customFont == null)
                    tempFont = BattleFontUtility.CreateKoreanFont();

                EditorUtility.DisplayProgressBar("전투 시스템", "캐릭터, 스킬, 그림 생성 중", 0.2f);
                BattleSettings settings = BattleSampleData.CreateOrRepair(
                    customFont != null ? customFont : tempFont);
                BattleFieldArt.ReplaceOldPlaceholders();
                BattleRealArt.Configure(settings);
                Sprite fieldBackground = BattleRealArt.Background();
                Sprite shadowSprite = BattleFieldArt.Shadow();

                EditorUtility.DisplayProgressBar("전투 시스템", "프리팹 생성 중", 0.55f);
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                CardView cardPrefab = SavePrefab(CardView.Create(null, editorFont),
                    Root + "Prefabs/CardView.prefab");
                CharacterView unitPrefab = SavePrefab(CharacterView.Create(null, editorFont, shadowSprite),
                    Root + "Prefabs/CharacterView.prefab");
                SlotView slotPrefab = SavePrefab(SlotView.Create(null, editorFont, cardPrefab),
                    Root + "Prefabs/SlotView.prefab");

                EditorUtility.DisplayProgressBar("전투 시스템", "전투 씬 구성 중", 0.75f);
                var root = new GameObject("BattleRoot");
                var manager = root.AddComponent<BattleManager>();
                manager.settings = settings;
                manager.autoStart = true;
                manager.returnToMapOnEnd = false;
                manager.victoryClip = null;
                manager.defeatClip = null;

                manager.audioSource = root.AddComponent<AudioSource>();
                manager.audioSource.playOnAwake = false;
                manager.audioSource.spatialBlend = 0f;

                var environment = root.AddComponent<BattleSceneEnvironment>();

                var cameraObj = new GameObject("Battle Camera");
                cameraObj.transform.SetParent(root.transform, false);
                cameraObj.transform.localPosition = new Vector3(0f, 0f, -10f);
                var camera = cameraObj.AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 5f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = UiFactory.Background;

                environment.battleCamera = camera;
                var listener = cameraObj.AddComponent<AudioListener>();
                listener.enabled = false;
                environment.battleListener = listener;

                var esObject = new GameObject("Battle EventSystem");
                esObject.transform.SetParent(root.transform, false);
                // 실행할 때 환경에 맞는 모듈을 연결하고, 기존 EventSystem이 있으면 그대로 둡니다.
                esObject.SetActive(false);
                environment.battleEventSystem = esObject.AddComponent<EventSystem>();
                environment.battleEventSystem.sendNavigationEvents = false;

                CreateCanvas(root.transform, manager, customFont, editorFont,
                    cardPrefab, unitPrefab, slotPrefab, fieldBackground);

                EditorSceneManager.MarkSceneDirty(scene);
                AssetDatabase.SaveAssets();

                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new InvalidOperationException("BattleScene 저장에 실패했습니다.");

                AddToBuildProfiles();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Selection.activeGameObject = root;
                Debug.Log("[Battle] 전투 씬 생성 완료: " + ScenePath);
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("전투 씬 생성 완료",
                    "전투 씬, 프리팹, 캐릭터 6종, 스킬, 임시 그림을 생성했습니다.\n\n"
                    + "Game 탭에서 16:9 비율을 고르고 Play(▶)를 누르세요.", "확인");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("전투 씬 생성 실패",
                    exception.Message + "\n\nConsole의 첫 번째 빨간 오류를 확인해 주세요.", "확인");
            }
            finally
            {
                if (tempFont != null) UnityEngine.Object.DestroyImmediate(tempFont);
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("Tools/Build Battle Scene", true)]
        private static bool CanBuild()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;
        }

        // 이미 만든 씬은 그대로 두고, Canvas와 화면용 프리팹만 교체합니다.
        [MenuItem("Tools/Update Battle Layout", false, 101)]
        private static void UpdateLayout()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                // 아직 장면이 없는 프로젝트라면 전체 생성으로 진행합니다.
                Build();
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            try
            {
                EditorUtility.DisplayProgressBar("전투 화면 업데이트", "기존 씬 확인 중", 0.1f);
                EnsureFolders();
                Scene scene = SceneManager.GetActiveScene();

                if (scene.path != ScenePath)
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                BattleManager manager = null;
                foreach (GameObject obj in scene.GetRootGameObjects())
                {
                    manager = obj.GetComponentInChildren<BattleManager>(true);
                    if (manager != null) break;
                }

                if (manager == null)
                    throw new InvalidOperationException("BattleRoot 또는 BattleManager가 없습니다. Tools > Build Battle Scene을 사용해 주세요.");

                BattleUI oldUI = manager.GetComponentInChildren<BattleUI>(true);
                Font customFont = FindCustomFont();
                if (customFont == null && oldUI != null) customFont = oldUI.koreanFont;
                Font editorFont = customFont != null ? customFont : BattleFontUtility.BuiltIn();

                EditorUtility.DisplayProgressBar("전투 화면 업데이트", "도트 그림 및 프리팹 준비 중", 0.35f);
                BattleFieldArt.ReplaceOldPlaceholders();
                if (manager.settings == null)
                    manager.settings = BattleSampleData.CreateOrRepair(editorFont);
                BattleRealArt.Configure(manager.settings);
                EditorUtility.SetDirty(manager);
                Sprite background = BattleRealArt.Background(oldUI != null ? oldUI.battlefieldBackground : null);
                Sprite shadow = BattleFieldArt.Shadow();

                CardView cardPrefab = SavePrefab(CardView.Create(null, editorFont),
                    Root + "Prefabs/CardView.prefab");
                CharacterView unitPrefab = SavePrefab(CharacterView.Create(null, editorFont, shadow),
                    Root + "Prefabs/CharacterView.prefab");
                SlotView slotPrefab = SavePrefab(SlotView.Create(null, editorFont, cardPrefab),
                    Root + "Prefabs/SlotView.prefab");

                EditorUtility.DisplayProgressBar("전투 화면 업데이트", "연구소 전투 화면 배치 중", 0.75f);

                // 새 UI 생성이 성공한 뒤에만 기존 Canvas를 제거합니다.
                CreateCanvas(manager.transform, manager, customFont, editorFont,
                    cardPrefab, unitPrefab, slotPrefab, background);

                if (oldUI != null)
                    UnityEngine.Object.DestroyImmediate(oldUI.gameObject);

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new InvalidOperationException("업데이트한 BattleScene 저장에 실패했습니다.");

                AddToBuildProfiles();
                AssetDatabase.SaveAssets();
                Selection.activeGameObject = manager.gameObject;
                EditorUtility.ClearProgressBar();
                Debug.Log("[Battle] 연구소 전투 화면 업데이트 완료");
                EditorUtility.DisplayDialog("전투 화면 업데이트 완료",
                    "아군은 왼쪽, 적은 오른쪽, 사용 카드 칸은 상단 중앙에 배치했습니다.\n"
                    + "캐릭터/스킬 수치와 BattleManager 설정은 유지했습니다.\n\n"
                    + "Game 탭에서 Play(▶)를 눌러 확인하세요.", "확인");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("화면 업데이트 실패",
                    exception.Message + "\nConsole의 첫 번째 빨간 오류를 확인해 주세요.", "확인");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("Tools/Update Battle Layout", true)]
        private static bool CanUpdate()
        {
            return CanBuild();
        }

        private static void CreateCanvas(Transform parent, BattleManager manager,
            Font customFont, Font editorFont, CardView cardPrefab,
            CharacterView unitPrefab, SlotView slotPrefab, Sprite background)
        {
            var canvasObj = new GameObject("Battle Canvas",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObj.transform.SetParent(parent, false);

            try
            {
                Canvas canvas = canvasObj.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100;

                CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;

                var ui = canvasObj.AddComponent<BattleUI>();
                ui.manager = manager;
                ui.koreanFont = customFont;
                ui.BuildLayout(editorFont, cardPrefab, unitPrefab, slotPrefab, background);
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(canvasObj);
                throw;
            }
        }

        private static void EnsureFolders()
        {
            string[] folders = {
                "Scripts", "Scripts/Data", "Scripts/Effects", "Scripts/Core", "Scripts/UI",
                "Prefabs", "Data", "Data/Characters", "Data/Skills",
                "Art", "Art/Placeholder", "Art/Characters", "Art/Cards", "Art/Background",
                "Art/Audio", "Art/Fonts", "Scenes", "Editor"
            };

            foreach (var folder in folders) Directory.CreateDirectory(Root + folder);
            AssetDatabase.Refresh();
        }

        private static Font FindCustomFont()
        {
            Font pixel = AssetDatabase.LoadAssetAtPath<Font>(Root + "Art/Fonts/DungGeunMo.ttf");
            if (pixel != null) return pixel;
            foreach (string guid in AssetDatabase.FindAssets("t:Font", new[] { Root + "Art/Fonts" }))
            {
                Font font = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(guid));
                if (font != null && font.HasCharacter('한') && font.HasCharacter('글'))
                    return font;
            }

            return null;
        }

        private static T SavePrefab<T>(T component, string path) where T : Component
        {
            GameObject instance = component.gameObject;

            try
            {
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, path);

                if (saved == null)
                    throw new InvalidOperationException("프리팹 생성 실패: " + path);

                T result = saved.GetComponent<T>();
                if (result == null)
                    throw new InvalidOperationException("프리팹 스크립트 연결 실패: " + path);
                return result;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static void AddToBuildProfiles()
        {
            var list = new List<EditorBuildSettingsScene>();
            bool added = false;

            foreach (var entry in EditorBuildSettings.scenes)
            {
                if (string.Equals(entry.path, ScenePath, StringComparison.OrdinalIgnoreCase))
                {
                    if (!added)
                    {
                        list.Add(new EditorBuildSettingsScene(ScenePath, true));
                        added = true;
                    }
                }
                else
                {
                    list.Add(entry);
                }
            }

            if (!added)
                list.Add(new EditorBuildSettingsScene(ScenePath, true));

            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
