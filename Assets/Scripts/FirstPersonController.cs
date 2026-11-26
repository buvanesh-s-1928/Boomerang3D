using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BoomerangShop
{
    /// <summary>
    /// Smooth first-person walkthrough controller powered by the Unity Input System.
    /// Uses CharacterController so the player collides cleanly with shop BoxColliders.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform cameraPivot;

        [Header("Input Actions (UnityEngine.InputSystem)")]
        [SerializeField] private InputActionReference moveActionRef;
        [SerializeField] private InputActionReference lookActionRef;
        [SerializeField] private InputActionReference sprintActionRef;

        [Header("Movement")]
        [SerializeField] private float walkSpeed = 3.6f;
        [SerializeField] private float sprintMultiplier = 1.45f;
        [SerializeField] private float moveSmoothTime = 0.08f;
        [SerializeField] private float gravity = -18f;

        [Header("Mouse Look")]
        [SerializeField] private float lookSensitivity = 0.14f;
        [SerializeField] private float lookSmoothTime = 0.03f;
        [SerializeField] private float minPitch = -80f;
        [SerializeField] private float maxPitch = 80f;

        private CharacterController _controller;
        private InputAction _fallbackMove;
        private InputAction _fallbackLook;
        private InputAction _fallbackSprint;

        private Vector2 _currentMoveInput;
        private Vector2 _moveVelocitySmooth;
        private Vector2 _currentLookDelta;
        private Vector2 _lookVelocitySmooth;
        private float _verticalVelocity;
        private float _yaw;
        private float _pitch;
        private bool _walkthroughEnabled = true;

        public Transform CameraPivot => cameraPivot;
        public bool WalkthroughEnabled => _walkthroughEnabled;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (cameraPivot == null)
            {
                var pivot = transform.Find("PlayerCameraPivot");
                if (pivot != null) cameraPivot = pivot;
            }

            _yaw = transform.eulerAngles.y;
            if (cameraPivot != null)
            {
                float rawPitch = cameraPivot.localEulerAngles.x;
                _pitch = rawPitch > 180f ? rawPitch - 360f : rawPitch;
            }

            SetupFallbackActions();
        }

        private void OnEnable()
        {
            ResolveMoveAction()?.Enable();
            ResolveLookAction()?.Enable();
            ResolveSprintAction()?.Enable();
        }

        private void OnDisable()
        {
            _fallbackMove?.Disable();
            _fallbackLook?.Disable();
            _fallbackSprint?.Disable();
        }

        private void OnDestroy()
        {
            _fallbackMove?.Dispose();
            _fallbackLook?.Dispose();
            _fallbackSprint?.Dispose();
        }

        private void Update()
        {
            if (!_walkthroughEnabled)
                return;

            HandleCursorLockInput();
            UpdateLook();
            UpdateMovement();
        }

        /// <summary>
        /// Enables or disables walkthrough movement, mouse look, and cursor locking.
        /// </summary>
        public void SetWalkthroughEnabled(bool enabled)
        {
            _walkthroughEnabled = enabled;
            _currentMoveInput = Vector2.zero;
            _moveVelocitySmooth = Vector2.zero;
            _currentLookDelta = Vector2.zero;
            _lookVelocitySmooth = Vector2.zero;

            if (enabled)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        /// <summary>
        /// Teleports the player cleanly back to a given world position, yaw, and pitch.
        /// </summary>
        public void ResetPose(Vector3 worldPosition, float worldYaw, float pivotPitch = 0f)
        {
            _currentMoveInput = Vector2.zero;
            _moveVelocitySmooth = Vector2.zero;
            _currentLookDelta = Vector2.zero;
            _lookVelocitySmooth = Vector2.zero;
            _verticalVelocity = 0f;

            if (_controller != null)
                _controller.enabled = false;

            transform.position = worldPosition;
            _yaw = worldYaw;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

            _pitch = Mathf.Clamp(pivotPitch, minPitch, maxPitch);
            if (cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);

            if (_controller != null)
                _controller.enabled = true;
        }

        private void HandleCursorLockInput()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }

            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                    return;

                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void UpdateLook()
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool dragLook = mouse != null && (mouse.rightButton.isPressed || (mouse.leftButton.isPressed && !pointerOverUi));
            bool allowLook = Cursor.lockState == CursorLockMode.Locked || dragLook;

            if (allowLook)
            {
                InputAction look = ResolveLookAction();
                Vector2 rawDelta = look != null ? look.ReadValue<Vector2>() : Vector2.zero;
                _currentLookDelta = Vector2.SmoothDamp(_currentLookDelta, rawDelta, ref _lookVelocitySmooth, lookSmoothTime);

                _yaw += _currentLookDelta.x * lookSensitivity;
                _pitch = Mathf.Clamp(_pitch - _currentLookDelta.y * lookSensitivity, minPitch, maxPitch);
            }

            // Keyboard arrow-key look fallback (handy on laptops / WebGL without pointer lock)
            if (kb != null)
            {
                float keyYaw = (kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.leftArrowKey.isPressed ? 1f : 0f);
                float keyPitch = (kb.upArrowKey.isPressed ? 1f : 0f) - (kb.downArrowKey.isPressed ? 1f : 0f);
                _yaw += keyYaw * 78f * Time.deltaTime;
                _pitch = Mathf.Clamp(_pitch - keyPitch * 52f * Time.deltaTime, minPitch, maxPitch);
            }

            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null)
            {
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void UpdateMovement()
        {
            InputAction move = ResolveMoveAction();
            Vector2 targetMove = move != null ? move.ReadValue<Vector2>() : Vector2.zero;
            if (targetMove.sqrMagnitude > 1f)
                targetMove.Normalize();

            _currentMoveInput = Vector2.SmoothDamp(_currentMoveInput, targetMove, ref _moveVelocitySmooth, moveSmoothTime);

            InputAction sprint = ResolveSprintAction();
            bool isSprinting = sprint != null && sprint.IsPressed();
            float speed = walkSpeed * (isSprinting ? sprintMultiplier : 1f);

            Vector3 horizontal = (transform.right * _currentMoveInput.x + transform.forward * _currentMoveInput.y) * speed;

            if (_controller.isGrounded && _verticalVelocity < 0f)
                _verticalVelocity = -2f;
            else
                _verticalVelocity += gravity * Time.deltaTime;

            Vector3 motion = horizontal + Vector3.up * _verticalVelocity;
            _controller.Move(motion * Time.deltaTime);
        }

        private void SetupFallbackActions()
        {
            if (moveActionRef == null)
            {
                _fallbackMove = new InputAction("FallbackMove", InputActionType.Value);
                _fallbackMove.AddCompositeBinding("2DVector")
                    .With("Up", "<Keyboard>/w")
                    .With("Down", "<Keyboard>/s")
                    .With("Left", "<Keyboard>/a")
                    .With("Right", "<Keyboard>/d");
            }

            if (lookActionRef == null)
            {
                _fallbackLook = new InputAction("FallbackLook", InputActionType.Value, "<Pointer>/delta");
            }

            if (sprintActionRef == null)
            {
                _fallbackSprint = new InputAction("FallbackSprint", InputActionType.Button, "<Keyboard>/leftShift");
            }
        }

        private InputAction ResolveMoveAction() => moveActionRef != null ? moveActionRef.action : _fallbackMove;
        private InputAction ResolveLookAction() => lookActionRef != null ? lookActionRef.action : _fallbackLook;
        private InputAction ResolveSprintAction() => sprintActionRef != null ? sprintActionRef.action : _fallbackSprint;
    }
}
