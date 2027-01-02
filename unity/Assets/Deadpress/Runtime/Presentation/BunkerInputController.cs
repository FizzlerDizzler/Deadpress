using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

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
                if (Application.isPlaying)
                {
                    Destroy(_actionAsset);
                }
                else
                {
                    DestroyImmediate(_actionAsset);
                }
                _actionAsset = null;
            }
            _gameplayMap = null;
            _clampActions = null;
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
