using System;
using Unity.Cinemachine;
using UnityEngine;

namespace BoomerangShop
{
    /// <summary>
    /// Directs the Opening City-to-Shop Arrival Cutscene and Finale Parlour Pull-Out Cutscene,
    /// seamlessly blending Cinemachine cameras with letterbox framing, Bokeh DoF, and instant Skip support.
    /// </summary>
    public class CityCutsceneDirector : MonoBehaviour
    {
        private const int ActiveCutscenePriority = 28;
        private const int ActiveFinalePriority = 22;

        [Header("References")]
        [SerializeField] private CinemachineCamera arrivalCam;
        [SerializeField] private CinemachineCamera finaleCam;
        [SerializeField] private CinematicPostController postController;
        [SerializeField] private ChillXMachineController chillX;

        public bool IsArrivalActive => _arrivalActive;
        public bool IsFinaleActive => _finaleActive;

        public event Action<string, string> SubtitleUpdated;
        public event Action ArrivalCompleted;

        private bool _arrivalActive;
        private bool _finaleActive;
        private float _elapsed;

        private Transform _arrivalAimTarget;
        private Transform _finaleAimTarget;

        // Player entry pose matching ExperienceManager.shopSpawnPos
        private static readonly Vector3 PlayerEntryCamPos = new Vector3(-2.30f, 1.62f, -5.20f);
        private static readonly Vector3 PlayerEntryLookPos = new Vector3(-0.35f, 1.38f, 0.25f);

        private void Awake()
        {
            ResolveDependencies();
            EnsureCamerasCreated();
        }

        private void Update()
        {
            if (_arrivalActive)
            {
                UpdateArrivalCutscene(Time.deltaTime);
            }
            else if (_finaleActive)
            {
                UpdateFinaleCutscene(Time.deltaTime);
            }
        }

        public void BeginArrivalCutscene()
        {
            ResolveDependencies();
            EnsureCamerasCreated();

            _finaleActive = false;
            if (finaleCam != null) finaleCam.Priority.Value = 0;

            _arrivalActive = true;
            _elapsed = 0f;

            if (arrivalCam != null)
            {
                arrivalCam.transform.position = new Vector3(5.2f, 2.55f, -11.6f);
                _arrivalAimTarget.position = new Vector3(-0.1f, 2.25f, -3.5f);
                arrivalCam.transform.LookAt(_arrivalAimTarget.position, Vector3.up);
                arrivalCam.Priority.Value = ActiveCutscenePriority;
            }

            SubtitleUpdated?.Invoke("BOOMERANG AVENUE  •  LATE AFTERNOON", "Explore the sunlit district & flagship parlour");
            if (postController != null && chillX != null)
                postController.ClearDepthOfField();
        }

        public void SkipArrivalCutscene()
        {
            if (!_arrivalActive) return;
            FinishArrivalCutscene();
        }

        public void BeginFinaleCutscene()
        {
            ResolveDependencies();
            EnsureCamerasCreated();

            _arrivalActive = false;
            if (arrivalCam != null) arrivalCam.Priority.Value = 0;

            _finaleActive = true;
            _elapsed = 0f;

            if (finaleCam != null)
            {
                finaleCam.transform.position = new Vector3(0.65f, 1.34f, 0.28f);
                Vector3 chillPos = chillX != null ? chillX.transform.position + Vector3.up * 0.18f : new Vector3(1.15f, 1.08f, 1.04f);
                _finaleAimTarget.position = chillPos;
                finaleCam.transform.LookAt(chillPos, Vector3.up);
                finaleCam.Priority.Value = ActiveFinalePriority;
            }
        }

        public void StopAllCutscenes()
        {
            _arrivalActive = false;
            _finaleActive = false;
            if (arrivalCam != null) arrivalCam.Priority.Value = 0;
            if (finaleCam != null) finaleCam.Priority.Value = 0;
        }

        private void UpdateArrivalCutscene(float dt)
        {
            _elapsed += dt;
            const float totalDuration = 6.8f;

            if (_elapsed >= totalDuration)
            {
                FinishArrivalCutscene();
                return;
            }

            Vector3 camPos;
            Vector3 lookPos;

            if (_elapsed < 2.5f)
            {
                // Beat 1: Unobstructed sunlit boulevard glide centered cleanly between avenue trees
                float u = Smooth01(_elapsed / 2.5f);
                camPos = Vector3.Lerp(new Vector3(5.2f, 2.55f, -11.6f), new Vector3(1.1f, 2.15f, -9.6f), u);
                lookPos = Vector3.Lerp(new Vector3(-0.1f, 2.25f, -3.5f), new Vector3(-0.2f, 2.25f, -3.5f), u);
                SubtitleUpdated?.Invoke("BOOMERANG AVENUE  •  LATE AFTERNOON", "A lively sunlit neighborhood anchored by Boomerang Ice Cream");
            }
            else if (_elapsed < 4.8f)
            {
                // Beat 2: Swoop across pastel patio tables under coral awning toward Chill X through glass
                float u = Smooth01((_elapsed - 2.5f) / 2.3f);
                camPos = Vector3.Lerp(new Vector3(1.1f, 2.15f, -9.6f), new Vector3(-2.45f, 1.75f, -6.35f), u);
                Vector3 chillLook = chillX != null ? chillX.transform.position + new Vector3(0f, 0.24f, 0f) : new Vector3(1.15f, 1.14f, 1.04f);
                lookPos = Vector3.Lerp(new Vector3(-0.2f, 2.25f, -3.5f), chillLook, u);
                SubtitleUpdated?.Invoke("ARTISAN GELATO  •  AUTONOMOUS CHILL X", "Self-serve precision weighing, AI vision & instant UPI");
            }
            else
            {
                // Beat 3: Settle smoothly onto player arrival pose right before doorway
                float u = Smooth01((_elapsed - 4.8f) / 2.0f);
                camPos = Vector3.Lerp(new Vector3(-2.45f, 1.75f, -6.35f), PlayerEntryCamPos, u);
                Vector3 chillLook = chillX != null ? chillX.transform.position + new Vector3(0f, 0.24f, 0f) : new Vector3(1.15f, 1.14f, 1.04f);
                lookPos = Vector3.Lerp(chillLook, PlayerEntryLookPos, u);
                SubtitleUpdated?.Invoke("WELCOME INSIDE", "Step up to the counter to build your custom scoop");
            }

            if (arrivalCam != null)
            {
                arrivalCam.transform.position = camPos;
                _arrivalAimTarget.position = lookPos;
                arrivalCam.transform.LookAt(lookPos, Vector3.up);
            }
        }

        private void UpdateFinaleCutscene(float dt)
        {
            _elapsed += dt;
            const float pullDuration = 4.2f;
            float u = Smooth01(Mathf.Clamp01(_elapsed / pullDuration));

            Vector3 chillLook = chillX != null ? chillX.transform.position + Vector3.up * 0.20f : new Vector3(1.15f, 1.10f, 1.04f);
            Vector3 startPos = new Vector3(0.65f, 1.34f, 0.28f);
            Vector3 endPos = new Vector3(0.25f, 1.65f, -5.85f);

            if (finaleCam != null)
            {
                finaleCam.transform.position = Vector3.Lerp(startPos, endPos, u);
                _finaleAimTarget.position = Vector3.Lerp(chillLook, new Vector3(0.35f, 1.75f, 0.20f), u);
                finaleCam.transform.LookAt(_finaleAimTarget.position, Vector3.up);
            }
        }

        private void FinishArrivalCutscene()
        {
            _arrivalActive = false;
            if (arrivalCam != null) arrivalCam.Priority.Value = 0;
            if (postController != null) postController.ClearDepthOfField();
            ArrivalCompleted?.Invoke();
        }

        private void ResolveDependencies()
        {
            if (postController == null) postController = FindAnyObjectByType<CinematicPostController>();
            if (chillX == null) chillX = FindAnyObjectByType<ChillXMachineController>();
        }

        private void EnsureCamerasCreated()
        {
            GameObject camRoot = GameObject.Find("--- CAMERAS ---");

            if (_arrivalAimTarget == null)
            {
                GameObject t = GameObject.Find("CityCutscene_AimTarget");
                if (t == null) t = new GameObject("CityCutscene_AimTarget");
                _arrivalAimTarget = t.transform;
                if (camRoot != null && _arrivalAimTarget.parent == null) _arrivalAimTarget.SetParent(camRoot.transform, false);
            }

            if (arrivalCam == null)
            {
                GameObject go = GameObject.Find("VCam_CityCutscene");
                if (go == null)
                {
                    go = new GameObject("VCam_CityCutscene");
                    if (camRoot != null) go.transform.SetParent(camRoot.transform, false);
                }
                arrivalCam = go.GetComponent<CinemachineCamera>();
                if (arrivalCam == null) arrivalCam = go.AddComponent<CinemachineCamera>();
                var rot = go.GetComponent<CinemachineRotationComposer>();
                if (rot == null) rot = go.AddComponent<CinemachineRotationComposer>();
                rot.Damping = new Vector2(0.15f, 0.15f);
                arrivalCam.Target.TrackingTarget = _arrivalAimTarget;
                arrivalCam.Lens.FieldOfView = 48f;
                arrivalCam.Priority.Value = 0;
            }

            if (_finaleAimTarget == null)
            {
                GameObject t = GameObject.Find("FinaleCutscene_AimTarget");
                if (t == null) t = new GameObject("FinaleCutscene_AimTarget");
                _finaleAimTarget = t.transform;
                if (camRoot != null && _finaleAimTarget.parent == null) _finaleAimTarget.SetParent(camRoot.transform, false);
            }

            if (finaleCam == null)
            {
                GameObject go = GameObject.Find("VCam_FinaleHero");
                if (go == null)
                {
                    go = new GameObject("VCam_FinaleHero");
                    if (camRoot != null) go.transform.SetParent(camRoot.transform, false);
                }
                finaleCam = go.GetComponent<CinemachineCamera>();
                if (finaleCam == null) finaleCam = go.AddComponent<CinemachineCamera>();
                var rot = go.GetComponent<CinemachineRotationComposer>();
                if (rot == null) rot = go.AddComponent<CinemachineRotationComposer>();
                rot.Damping = new Vector2(0.22f, 0.22f);
                finaleCam.Target.TrackingTarget = _finaleAimTarget;
                finaleCam.Lens.FieldOfView = 46f;
                finaleCam.Priority.Value = 0;
            }
        }

        private static float Smooth01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }
    }
}
