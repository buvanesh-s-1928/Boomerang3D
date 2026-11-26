using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BoomerangShop
{
    /// <summary>
    /// Configures URP Global Volume post-processing (ACES Tonemapping, balanced Bloom, Vignette)
    /// and drives dynamic Bokeh Depth of Field focus pulls during close-ups and hardware inspection.
    /// </summary>
    public class CinematicPostController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Volume globalVolume;

        [Header("Bloom & Vignette")]
        [SerializeField] private float bloomThreshold = 0.95f;
        [SerializeField] private float bloomIntensity = 0.45f;
        [SerializeField] private float vignetteIntensity = 0.18f;

        [Header("Bokeh Depth of Field")]
        [SerializeField] private float focalLengthMm = 46f;
        [SerializeField] private float defaultAperture = 4.2f;
        [SerializeField] private float focusLerpSpeed = 6.5f;

        private Tonemapping _tonemapping;
        private Bloom _bloom;
        private Vignette _vignette;
        private DepthOfField _dof;

        private Transform _focusTarget;
        private Vector3 _focusWorldOffset;
        private bool _dofDesired;
        private float _targetFocusDist = 2.0f;
        private float _targetAperture = 4.2f;
        private float _currentFocusDist = 2.0f;
        private float _currentAperture = 16f;

        private void Awake()
        {
            EnsureVolumeConfigured();
        }

        private void Update()
        {
            if (_dof == null)
                return;

            if (_dofDesired && _focusTarget != null && Camera.main != null)
            {
                Vector3 focusPoint = _focusTarget.position + _focusWorldOffset;
                _targetFocusDist = Mathf.Clamp(Vector3.Distance(Camera.main.transform.position, focusPoint), 0.22f, 15f);
            }

            float dt = Time.deltaTime;
            _currentFocusDist = Mathf.Lerp(_currentFocusDist, _targetFocusDist, 1f - Mathf.Exp(-focusLerpSpeed * dt));
            float desiredAp = _dofDesired ? _targetAperture : 24f;
            _currentAperture = Mathf.Lerp(_currentAperture, desiredAp, 1f - Mathf.Exp(-focusLerpSpeed * dt));

            _dof.focusDistance.value = _currentFocusDist;
            _dof.aperture.value = _currentAperture;
            _dof.active = _dofDesired || _currentAperture < 22f;
        }

        /// <summary>
        /// Configures Global Volume ACES Tonemapping, subtle Bloom (0.95 / 0.45), Vignette (0.18), and Bokeh DoF.
        /// Safe to call from Editor setup or runtime initialization.
        /// </summary>
        public void EnsureVolumeConfigured(bool modifySharedProfileInEditor = false)
        {
            if (globalVolume == null)
                globalVolume = FindAnyObjectByType<Volume>();
            if (globalVolume == null)
                return;

            VolumeProfile prof = modifySharedProfileInEditor ? globalVolume.sharedProfile : globalVolume.profile;
            if (prof == null)
                return;

            // Purge any missing sub-asset slots left by prior non-persistent adds
            prof.components.RemoveAll(c => c == null);

            _tonemapping = GetOrAddOverride<Tonemapping>(prof, modifySharedProfileInEditor);
            _tonemapping.active = true;
            _tonemapping.mode.Override(TonemappingMode.ACES);

            _bloom = GetOrAddOverride<Bloom>(prof, modifySharedProfileInEditor);
            _bloom.active = true;
            _bloom.threshold.Override(bloomThreshold);
            _bloom.intensity.Override(bloomIntensity);
            _bloom.scatter.Override(0.62f);

            _vignette = GetOrAddOverride<Vignette>(prof, modifySharedProfileInEditor);
            _vignette.active = true;
            _vignette.intensity.Override(vignetteIntensity);
            _vignette.smoothness.Override(0.38f);

            _dof = GetOrAddOverride<DepthOfField>(prof, modifySharedProfileInEditor);
            _dof.mode.Override(DepthOfFieldMode.Bokeh);
            _dof.focalLength.Override(focalLengthMm);
            _dof.focusDistance.Override(2.0f);
            _dof.aperture.Override(defaultAperture);
            _dof.bladeCount.Override(6);
            _dof.active = false;
        }

        private static T GetOrAddOverride<T>(VolumeProfile prof, bool persistSubAssetInEditor) where T : VolumeComponent
        {
            if (prof.TryGet(out T comp) && comp != null)
                return comp;

            comp = prof.Add<T>(true);
#if UNITY_EDITOR
            if (persistSubAssetInEditor && UnityEditor.EditorUtility.IsPersistent(prof) && !UnityEditor.AssetDatabase.Contains(comp))
                UnityEditor.AssetDatabase.AddObjectToAsset(comp, prof);
#endif
            return comp;
        }

        /// <summary>
        /// Smoothly enables Bokeh Depth of Field and tracks focus distance to the target Transform.
        /// </summary>
        public void SetFocusTarget(Transform target, float aperture = 4.2f, Vector3? worldOffset = null)
        {
            EnsureVolumeConfigured();
            _focusTarget = target;
            _focusWorldOffset = worldOffset ?? Vector3.zero;
            _targetAperture = Mathf.Clamp(aperture, 1.4f, 16f);
            _dofDesired = target != null;

            if (_dof != null && _dofDesired)
                _dof.active = true;
        }

        /// <summary>
        /// Smoothly disables Depth of Field for sharp wide-angle shop walkthroughs.
        /// </summary>
        public void ClearDepthOfField()
        {
            _dofDesired = false;
            _focusTarget = null;
        }
    }
}
