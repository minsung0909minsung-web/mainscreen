using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BattleSystem
{
    // 독립 실행과 Additive 로드에서 카메라와 EventSystem의 중복을 방지합니다.
    [DefaultExecutionOrder(-1000)]
    public sealed class BattleSceneEnvironment : MonoBehaviour
    {
        public Camera battleCamera;
        public AudioListener battleListener;
        public EventSystem battleEventSystem;

        private float nextCheck;
        private bool moduleWarningShown;

        private void Awake()
        {
            Reconcile();
        }

        private void Update()
        {
            // 맵 쪽 오브젝트가 전투 중 꺼지거나 켜지는 경우에도 대응합니다.
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 0.5f;
                Reconcile();
            }
        }

        private void Reconcile()
        {
            bool externalCamera = false;
            bool externalListener = false;
            bool externalEventSystem = false;

            foreach (var camera in FindActive<Camera>())
            {
                if (camera != battleCamera && camera.isActiveAndEnabled)
                    externalCamera = true;
            }

            foreach (var listener in FindActive<AudioListener>())
            {
                if (listener != battleListener && listener.isActiveAndEnabled)
                    externalListener = true;
            }

            foreach (var eventSystem in FindActive<EventSystem>())
            {
                if (eventSystem != battleEventSystem && eventSystem.isActiveAndEnabled)
                    externalEventSystem = true;
            }

            if (battleCamera != null) battleCamera.enabled = !externalCamera;
            if (battleListener != null) battleListener.enabled = !externalListener;

            if (battleEventSystem == null) return;

            if (externalEventSystem)
            {
                if (battleEventSystem.gameObject.activeSelf)
                    battleEventSystem.gameObject.SetActive(false);
                return;
            }

            if (!battleEventSystem.gameObject.activeSelf)
            {
                // 씬 파일에 새 Input System 패키지 컴포넌트를 직접 저장하지 않습니다.
                // 친구 프로젝트에서도 해당 프로젝트의 입력 설정을 따라갑니다.
                EnsureInputModule();
                battleEventSystem.gameObject.SetActive(true);
                EnsureInputModule();
            }
            else
            {
                EnsureInputModule();
            }

            battleEventSystem.sendNavigationEvents = false;
        }

        private static T[] FindActive<T>() where T : UnityEngine.Object
        {
#if UNITY_6000_4_OR_NEWER
            return UnityEngine.Object.FindObjectsByType<T>();
#else
            return UnityEngine.Object.FindObjectsByType<T>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
#endif
        }

        private void EnsureInputModule()
        {
            GameObject target = battleEventSystem.gameObject;
            Type desired = null;

#if ENABLE_INPUT_SYSTEM
            // 직접 참조하지 않아서 Input System 패키지가 없는 프로젝트에서도 컴파일됩니다.
            desired = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (desired == null) desired = typeof(StandaloneInputModule);
#endif

            if (desired == null)
            {
                if (!moduleWarningShown)
                {
                    moduleWarningShown = true;
                    Debug.LogError("[Battle] 사용 가능한 UI 입력 모듈이 없습니다. 프로젝트의 Active Input Handling을 확인하세요.");
                }
                return;
            }

            BaseInputModule selected = null;
            foreach (var module in target.GetComponents<BaseInputModule>())
            {
                if (module.GetType() == desired && selected == null)
                    selected = module;
                else
                    module.enabled = false;
            }

            if (selected == null)
                selected = target.AddComponent(desired) as BaseInputModule;

            if (selected != null)
            {
                selected.enabled = true;

                // 일부 패키지 버전은 비활성 오브젝트에 모듈을 추가한 뒤
                // 켜면 액션을 늦게 만들 수 있습니다. 비어 있을 때만 보완합니다.
                if (target.activeInHierarchy && desired.FullName ==
                    "UnityEngine.InputSystem.UI.InputSystemUIInputModule")
                {
                    var property = desired.GetProperty("actionsAsset");
                    if (property != null && property.GetValue(selected) == null)
                    {
                        try { desired.GetMethod("AssignDefaultActions", Type.EmptyTypes)?.Invoke(selected, null); }
                        catch (Exception exception)
                        {
                            if (!moduleWarningShown)
                            {
                                moduleWarningShown = true;
                                Debug.LogWarning("[Battle] 기본 UI 입력 액션 확인: " + exception.Message);
                            }
                        }
                    }
                }
            }
        }
    }
}
