using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BoomerangShop
{
    /// <summary>
    /// Enables smooth click-drag orbiting and scroll-wheel zooming on a CinemachineOrbitalFollow
    /// camera during the ExplodedExplain inspection state using the Unity Input System.
    /// </summary>
    [RequireComponent(typeof(CinemachineOrbitalFollow))]
    public class ExplodedOrbitController : MonoBehaviour
    {
        [Header("Orbit Settings")]
        [SerializeField] private float orbitSensitivity = 0.22f;
        [SerializeField] private float zoomSensitivity = 0.08f;
        [SerializeField] private float minZoomScale = 0.65f;
        [SerializeField] private float maxZoomScale = 1.75f;
        [SerializeField] private float defaultHorizontal = 35f;
        [SerializeField] private float defaultVertical = 22f;
        [SerializeField] private float defaultRadialScale = 1f;

        private CinemachineOrbitalFollow _orbitalFollow;
        private bool _orbitEnabled;
        private bool _isDraggingOrbit;

        public bool OrbitEnabled => _orbitEnabled;

        private void Awake()
        {
            _orbitalFollow = GetComponent<CinemachineOrbitalFollow>();
        }

        private void Update()
        {
            if (!_orbitEnabled || _orbitalFollow == null)
                return;

            var mouse = Mouse.current;
            if (mouse == null)
                return;

            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                _isDraggingOrbit = !overUi;
            else if (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed)
                _isDraggingOrbit = false;

            if (_isDraggingOrbit && (mouse.leftButton.isPressed || mouse.rightButton.isPressed))
            {
                Vector2 delta = mouse.delta.ReadValue();
                _orbitalFollow.HorizontalAxis.Value += delta.x * orbitSensitivity;
                _orbitalFollow.VerticalAxis.Value = Mathf.Clamp(
                    _orbitalFollow.VerticalAxis.Value - delta.y * orbitSensitivity,
                    _orbitalFollow.VerticalAxis.Range.x,
                    _orbitalFollow.VerticalAxis.Range.y);
            }

            if (!overUi)
            {
                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    float currentScale = _orbitalFollow.RadialAxis.Value;
                    _orbitalFollow.RadialAxis.Value = Mathf.Clamp(
                        currentScale - Mathf.Sign(scrollY) * zoomSensitivity,
                        minZoomScale,
                        maxZoomScale);
                }
            }
        }

        /// <summary>
        /// Toggles orbital user input and optionally resets to the default inspection angle.
        /// </summary>
        public void SetOrbitEnabled(bool enabled, bool resetAngle = false)
        {
            _orbitEnabled = enabled;
            _isDraggingOrbit = false;
            if (resetAngle && _orbitalFollow != null)
            {
                _orbitalFollow.HorizontalAxis.Value = defaultHorizontal;
                _orbitalFollow.VerticalAxis.Value = defaultVertical;
                _orbitalFollow.RadialAxis.Value = defaultRadialScale;
            }
        }
    }
}
