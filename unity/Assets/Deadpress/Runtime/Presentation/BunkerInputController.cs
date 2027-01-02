using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace Deadpress.Presentation
{
    /// <summary>
    /// Programmatic InputActionAsset controller for DEADPRESS.
    /// Uses InputAction callbacks exclusively and defers
    /// EventSystem pointer checks strictly to Update().
    /// </summary>
    [DisallowMultipleComponent]
    public class BunkerInputController : MonoBehaviour
    {
        private InputActionAsset _actionAsset;
        private InputActionMap _gameplayMap;
        private InputActionAsset _uiActionAsset;
        private InputActionMap _uiMap;
        private InputActionReference[] _uiActionRefs;

        private InputAction _pullAction;
        private InputAction[] _clampActions;
        private InputAction _pauseAction;
        private InputAction _toggleCycleLeftAction;
        private InputAction _toggleCycleRightAction;
        private InputAction _pointerPressAction;
        private InputAction _pointerPosAction;

        private bool _pendingPointerClick;
        private Vector2 _pendingPointerPos;

        public event Action PullPressed;
        public event Action<int> ClampKeyPressed;
        public event Action PausePressed;
        public event Action ToggleCycleLeftPressed;
        public event Action ToggleCycleRightPressed;
        public event Action<Vector2> PointerClickedWorld;

        public InputActionAsset ActionAsset
        {
            get { return _actionAsset; }
        }

        private void Awake()
        {
            EnsureActionsBuilt();
            EnsureUiInputModuleConfigured();
        }

        private void OnEnable()
        {
            EnsureActionsBuilt();
            SubscribeCallbacks();
            _gameplayMap.Enable();
        }

        private void OnDisable()
        {
            if (_gameplayMap != null)
            {
                _gameplayMap.Disable();
            }
            UnsubscribeCallbacks();
            _pendingPointerClick = false;
        }

        private void OnDestroy()
        {
            UnsubscribeCallbacks();
            if (_actionAsset != null)
            {
                SafeDestroy(_actionAsset);
                _actionAsset = null;
            }
            if (_uiMap != null)
            {
                _uiMap.Disable();
                _uiMap = null;
            }
            if (_uiActionRefs != null)
            {
                for (int i = 0; i < _uiActionRefs.Length; i++)
                {
                    if (_uiActionRefs[i] != null)
                    {
                        SafeDestroy(_uiActionRefs[i]);
                    }
                }
                _uiActionRefs = null;
            }
            if (_uiActionAsset != null)
            {
                SafeDestroy(_uiActionAsset);
                _uiActionAsset = null;
            }
            _gameplayMap = null;
            _clampActions = null;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }
            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }

        private void EnsureUiInputModuleConfigured()
        {
            if (_uiActionAsset != null)
            {
                return;
            }

            InputSystemUIInputModule uiModule = FindObjectOfType<InputSystemUIInputModule>(true);
            if (uiModule == null && EventSystem.current != null)
            {
                uiModule = EventSystem.current.GetComponent<InputSystemUIInputModule>();
            }
            if (uiModule == null)
            {
                return;
            }

            _uiActionAsset = ScriptableObject.CreateInstance<InputActionAsset>();
            _uiActionAsset.name = "DeadpressBunkerUIActions";
            _uiMap = _uiActionAsset.AddActionMap("BunkerUI");

            InputAction point = _uiMap.AddAction("Point", InputActionType.PassThrough);
            point.expectedControlType = "Vector2";
            point.AddBinding("<Pointer>/position");

            InputAction leftClick = _uiMap.AddAction("LeftClick", InputActionType.PassThrough);
            leftClick.expectedControlType = "Button";
            leftClick.AddBinding("<Pointer>/press");

            InputAction middleClick = _uiMap.AddAction("MiddleClick", InputActionType.PassThrough);
            middleClick.expectedControlType = "Button";
            middleClick.AddBinding("<Mouse>/middleButton");

            InputAction rightClick = _uiMap.AddAction("RightClick", InputActionType.PassThrough);
            rightClick.expectedControlType = "Button";
            rightClick.AddBinding("<Mouse>/rightButton");

            InputAction scrollWheel = _uiMap.AddAction("ScrollWheel", InputActionType.PassThrough);
            scrollWheel.expectedControlType = "Vector2";
            scrollWheel.AddBinding("<Mouse>/scroll");

            InputAction submit = _uiMap.AddAction("Submit", InputActionType.Button);
            submit.AddBinding("<Keyboard>/enter");

            InputAction cancel = _uiMap.AddAction("Cancel", InputActionType.Button);
            cancel.AddBinding("<Keyboard>/escape");

            _uiActionRefs = new InputActionReference[7];
            _uiActionRefs[0] = InputActionReference.Create(point);
            _uiActionRefs[1] = InputActionReference.Create(leftClick);
            _uiActionRefs[2] = InputActionReference.Create(middleClick);
            _uiActionRefs[3] = InputActionReference.Create(rightClick);
            _uiActionRefs[4] = InputActionReference.Create(scrollWheel);
            _uiActionRefs[5] = InputActionReference.Create(submit);
            _uiActionRefs[6] = InputActionReference.Create(cancel);

            uiModule.actionsAsset = _uiActionAsset;
            uiModule.point = _uiActionRefs[0];
            uiModule.leftClick = _uiActionRefs[1];
            uiModule.middleClick = _uiActionRefs[2];
            uiModule.rightClick = _uiActionRefs[3];
            uiModule.scrollWheel = _uiActionRefs[4];
            uiModule.submit = _uiActionRefs[5];
            uiModule.cancel = _uiActionRefs[6];
            uiModule.move = null;
            uiModule.trackedDevicePosition = null;
            uiModule.trackedDeviceOrientation = null;

            _uiMap.Enable();
            uiModule.enabled = true;
        }

        private void Update()
        {
            if (!_pendingPointerClick)
            {
                return;
            }

            _pendingPointerClick = false;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            PointerClickedWorld?.Invoke(_pendingPointerPos);
        }

        private void EnsureActionsBuilt()
        {
            if (_actionAsset != null)
            {
                return;
            }

            _actionAsset = ScriptableObject.CreateInstance<InputActionAsset>();
            _actionAsset.name = "DeadpressBunkerActions";

            _gameplayMap = _actionAsset.AddActionMap("BunkerGameplay");

            _pullAction = _gameplayMap.AddAction("Pull", InputActionType.Button);
            _pullAction.AddBinding("<Keyboard>/space");
            _pullAction.AddBinding("<Keyboard>/enter");

            _clampActions = new InputAction[5];
            _clampActions[0] = CreateKeyAction("Clamp1", "<Keyboard>/1");
            _clampActions[1] = CreateKeyAction("Clamp2", "<Keyboard>/2");
            _clampActions[2] = CreateKeyAction("Clamp3", "<Keyboard>/3");
            _clampActions[3] = CreateKeyAction("Clamp4", "<Keyboard>/4");
            _clampActions[4] = CreateKeyAction("Clamp5", "<Keyboard>/5");

            _pauseAction = CreateKeyAction("Pause", "<Keyboard>/escape");
            _toggleCycleLeftAction = CreateKeyAction("ToggleCycleLeft", "<Keyboard>/a");
            _toggleCycleRightAction = CreateKeyAction("ToggleCycleRight", "<Keyboard>/d");

            _pointerPressAction = _gameplayMap.AddAction("PointerPress", InputActionType.Button);
            _pointerPressAction.AddBinding("<Pointer>/press");

            _pointerPosAction = _gameplayMap.AddAction("PointerPos", InputActionType.Value);
            _pointerPosAction.expectedControlType = "Vector2";
            _pointerPosAction.AddBinding("<Pointer>/position");
        }

        private InputAction CreateKeyAction(string actionName, string bindingPath)
        {
            InputAction action = _gameplayMap.AddAction(actionName, InputActionType.Button);
            action.AddBinding(bindingPath);
            return action;
        }

        private void SubscribeCallbacks()
        {
            if (_pullAction == null)
            {
                return;
            }

            _pullAction.performed += OnPullPerformed;
            _pauseAction.performed += OnPausePerformed;
            _toggleCycleLeftAction.performed += OnToggleCycleLeftPerformed;
            _toggleCycleRightAction.performed += OnToggleCycleRightPerformed;
            _pointerPressAction.performed += OnPointerPressPerformed;
            _pointerPressAction.canceled += OnPointerPressCanceled;

            _clampActions[0].performed += OnClamp1Performed;
            _clampActions[1].performed += OnClamp2Performed;
            _clampActions[2].performed += OnClamp3Performed;
            _clampActions[3].performed += OnClamp4Performed;
            _clampActions[4].performed += OnClamp5Performed;
        }

        private void UnsubscribeCallbacks()
        {
            if (_pullAction == null)
            {
                return;
            }

            _pullAction.performed -= OnPullPerformed;
            _pauseAction.performed -= OnPausePerformed;
            _toggleCycleLeftAction.performed -= OnToggleCycleLeftPerformed;
            _toggleCycleRightAction.performed -= OnToggleCycleRightPerformed;
            _pointerPressAction.performed -= OnPointerPressPerformed;
            _pointerPressAction.canceled -= OnPointerPressCanceled;

            if (_clampActions != null && _clampActions.Length == 5)
            {
                _clampActions[0].performed -= OnClamp1Performed;
                _clampActions[1].performed -= OnClamp2Performed;
                _clampActions[2].performed -= OnClamp3Performed;
                _clampActions[3].performed -= OnClamp4Performed;
                _clampActions[4].performed -= OnClamp5Performed;
            }
        }

        private void OnPullPerformed(InputAction.CallbackContext ctx)
        {
            PullPressed?.Invoke();
        }

        private void OnClamp1Performed(InputAction.CallbackContext ctx)
        {
            ClampKeyPressed?.Invoke(0);
        }

        private void OnClamp2Performed(InputAction.CallbackContext ctx)
        {
            ClampKeyPressed?.Invoke(1);
        }

        private void OnClamp3Performed(InputAction.CallbackContext ctx)
        {
            ClampKeyPressed?.Invoke(2);
        }

        private void OnClamp4Performed(InputAction.CallbackContext ctx)
        {
            ClampKeyPressed?.Invoke(3);
        }

        private void OnClamp5Performed(InputAction.CallbackContext ctx)
        {
            ClampKeyPressed?.Invoke(4);
        }

        private void OnPausePerformed(InputAction.CallbackContext ctx)
        {
            PausePressed?.Invoke();
        }

        private void OnToggleCycleLeftPerformed(InputAction.CallbackContext ctx)
        {
            ToggleCycleLeftPressed?.Invoke();
        }

        private void OnToggleCycleRightPerformed(InputAction.CallbackContext ctx)
        {
            ToggleCycleRightPressed?.Invoke();
        }

        private void OnPointerPressPerformed(InputAction.CallbackContext ctx)
        {
            // Never query EventSystem.IsPointerOverGameObject() inside input callbacks.
            _pendingPointerPos = _pointerPosAction != null ? _pointerPosAction.ReadValue<Vector2>() : Vector2.zero;
            _pendingPointerClick = true;
        }

        private void OnPointerPressCanceled(InputAction.CallbackContext ctx)
        {
            // Reserved for future press-and-hold lever interactions.
        }
    }
}
