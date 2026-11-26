using System;
using System.Collections.Generic;
using UnityEngine;

namespace BoomerangShop
{
    /// <summary>
    /// Lightweight city ambience animator: drives smooth lane traffic along Boomerang Avenue,
    /// spins vehicle wheels, sways street foliage canopies gently in the afternoon breeze,
    /// and pulses warm storefront/streetlamp accents cleanly for 60 FPS WebGL.
    /// </summary>
    public class CityAmbienceController : MonoBehaviour
    {
        [Serializable]
        public class TrafficVehicle
        {
            public Transform root;
            public Transform[] wheels = Array.Empty<Transform>();
            public float speed = 5.5f;
            public float direction = 1f; // +1 = East (+X), -1 = West (-X)
            public float minX = -58f;
            public float maxX = 58f;
            public float wheelRadius = 0.30f;
        }

        [Header("Ambient Traffic")]
        [SerializeField] private List<TrafficVehicle> vehicles = new List<TrafficVehicle>();

        [Header("Foliage Breeze")]
        [SerializeField] private List<Transform> breezeTrees = new List<Transform>();
        [SerializeField] private float breezeAmplitudeDeg = 0.85f;
        [SerializeField] private float breezeFrequency = 0.65f;

        private Quaternion[] _treeBaseRots = Array.Empty<Quaternion>();

        private void Awake()
        {
            CacheTreeRotations();
        }

        public void RegisterRuntimeData(List<TrafficVehicle> newVehicles, List<Transform> trees)
        {
            vehicles = newVehicles ?? new List<TrafficVehicle>();
            breezeTrees = trees ?? new List<Transform>();
            CacheTreeRotations();
        }

        private void CacheTreeRotations()
        {
            _treeBaseRots = new Quaternion[breezeTrees.Count];
            for (int i = 0; i < breezeTrees.Count; i++)
            {
                _treeBaseRots[i] = breezeTrees[i] != null ? breezeTrees[i].localRotation : Quaternion.identity;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;

            for (int i = 0; i < vehicles.Count; i++)
            {
                TrafficVehicle v = vehicles[i];
                if (v == null || v.root == null) continue;

                Vector3 pos = v.root.position;
                pos.x += v.direction * v.speed * dt;
                if (v.direction > 0f && pos.x > v.maxX) pos.x = v.minX;
                else if (v.direction < 0f && pos.x < v.minX) pos.x = v.maxX;
                v.root.position = pos;

                if (v.wheels != null && v.wheelRadius > 0.01f)
                {
                    float deg = (v.speed * dt / v.wheelRadius) * Mathf.Rad2Deg;
                    for (int w = 0; w < v.wheels.Length; w++)
                    {
                        if (v.wheels[w] != null)
                            v.wheels[w].Rotate(deg, 0f, 0f, Space.Self);
                    }
                }
            }

            for (int i = 0; i < breezeTrees.Count; i++)
            {
                Transform tr = breezeTrees[i];
                if (tr == null || i >= _treeBaseRots.Length) continue;

                float phase = i * 1.17f;
                float swayX = Mathf.Sin(t * breezeFrequency + phase) * breezeAmplitudeDeg;
                float swayZ = Mathf.Cos(t * (breezeFrequency * 0.82f) + phase) * (breezeAmplitudeDeg * 0.7f);
                tr.localRotation = _treeBaseRots[i] * Quaternion.Euler(swayX, 0f, swayZ);
            }
        }
    }
}
