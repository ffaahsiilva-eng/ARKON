using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival2D.Core
{
    /// <summary>
    /// Lightweight central manager driving living cartoon city details in a single Update loop:
    /// swaying tree canopies, cycling intersection traffic lights, pulsing neon/hazard lights,
    /// fountain ripples, and cruising cartoon patrol/taxi vehicles that brake for characters.
    /// </summary>
    public class CartoonCityAmbientLife : MonoBehaviour
    {
        [Serializable]
        public struct TreeSwayEntry
        {
            public Transform canopy;
            public float phase;
            public float amplitudeDeg;
            public Quaternion baseRotation;
        }

        [Serializable]
        public struct TrafficLightEntry
        {
            public Renderer redBulb;
            public Renderer yellowBulb;
            public Renderer greenBulb;
            public bool eastWestPhase;
        }

        [Serializable]
        public struct BlinkingLightEntry
        {
            public Renderer targetRenderer;
            public Color baseColor;
            public Color emissionColor;
            public float speed;
            public float phase;
        }

        [Serializable]
        public class TrafficCarEntry
        {
            public Transform carRoot;
            public Transform visualBody;
            public Transform[] wheels;
            public Vector3[] waypoints;
            public float maxSpeed = 4.6f;
            public float turnSpeed = 6.5f;
            [HideInInspector] public int waypointIndex;
            [HideInInspector] public float currentSpeed;
            [HideInInspector] public float wheelAngle;
        }

        [Header("City Living Elements")]
        [SerializeField] private List<TreeSwayEntry> treeCanopies = new List<TreeSwayEntry>();
        [SerializeField] private List<Transform> fountainWaters = new List<Transform>();
        [SerializeField] private List<TrafficLightEntry> trafficLights = new List<TrafficLightEntry>();
        [SerializeField] private List<BlinkingLightEntry> blinkingAccents = new List<BlinkingLightEntry>();
        [SerializeField] private List<TrafficCarEntry> trafficCars = new List<TrafficCarEntry>();

        [Header("Traffic Cycle Timings")]
        [SerializeField] private float cycleDuration = 10f;

        private MaterialPropertyBlock mpb;
        private int lastTrafficBucket = -1;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private static readonly Color DimBulb = new Color(0.14f, 0.14f, 0.16f, 1f);
        private static readonly Color RedOn = new Color(1.0f, 0.2f, 0.18f, 1f);
        private static readonly Color RedEmit = new Color(2.4f, 0.35f, 0.25f, 1f);
        private static readonly Color YellowOn = new Color(1.0f, 0.82f, 0.15f, 1f);
        private static readonly Color YellowEmit = new Color(2.2f, 1.55f, 0.2f, 1f);
        private static readonly Color GreenOn = new Color(0.22f, 1.0f, 0.45f, 1f);
        private static readonly Color GreenEmit = new Color(0.35f, 2.3f, 0.7f, 1f);

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
            UpdateTrafficLights(true);
        }

        private void Update()
        {
            float t = Time.time;

            UpdateTreeSway(t);
            UpdateFountains(t);
            UpdateTrafficLights(false);
            UpdateBlinkingAccents(t);
            UpdateTrafficCars(t, Time.deltaTime);
        }

        private void UpdateTreeSway(float t)
        {
            for (int i = 0; i < treeCanopies.Count; i++)
            {
                TreeSwayEntry entry = treeCanopies[i];
                if (entry.canopy == null) continue;

                float angleX = Mathf.Sin(t * 1.35f + entry.phase) * entry.amplitudeDeg;
                float angleZ = Mathf.Cos(t * 1.05f + entry.phase * 1.3f) * (entry.amplitudeDeg * 0.75f);
                entry.canopy.localRotation = entry.baseRotation * Quaternion.Euler(angleX, 0f, angleZ);
            }
        }

        private void UpdateFountains(float t)
        {
            for (int i = 0; i < fountainWaters.Count; i++)
            {
                Transform w = fountainWaters[i];
                if (w == null) continue;

                w.Rotate(0f, 28f * Time.deltaTime, 0f, Space.Self);
                float pulse = 1f + Mathf.Sin(t * 3.2f + i) * 0.035f;
                Vector3 s = w.localScale;
                w.localScale = new Vector3(s.x, Mathf.Lerp(s.y, 0.14f * pulse, 0.2f), s.z);
            }
        }

        private void UpdateTrafficLights(bool force)
        {
            if (trafficLights.Count == 0) return;

            float norm = Mathf.Repeat(Time.time, cycleDuration) / Mathf.Max(0.1f, cycleDuration);
            // 0..0.40: NS Green / EW Red
            // 0.40..0.50: NS Yellow / EW Red
            // 0.50..0.90: NS Red / EW Green
            // 0.90..1.00: NS Red / EW Yellow
            int bucket = norm < 0.40f ? 0 : (norm < 0.50f ? 1 : (norm < 0.90f ? 2 : 3));
            if (!force && bucket == lastTrafficBucket) return;
            lastTrafficBucket = bucket;

            for (int i = 0; i < trafficLights.Count; i++)
            {
                TrafficLightEntry tl = trafficLights[i];
                int state; // 0 = Green, 1 = Yellow, 2 = Red
                if (!tl.eastWestPhase)
                {
                    state = bucket == 0 ? 0 : (bucket == 1 ? 1 : 2);
                }
                else
                {
                    state = bucket == 2 ? 0 : (bucket == 3 ? 1 : 2);
                }

                ApplyBulb(tl.greenBulb, state == 0 ? GreenOn : DimBulb, state == 0 ? GreenEmit : Color.black);
                ApplyBulb(tl.yellowBulb, state == 1 ? YellowOn : DimBulb, state == 1 ? YellowEmit : Color.black);
                ApplyBulb(tl.redBulb, state == 2 ? RedOn : DimBulb, state == 2 ? RedEmit : Color.black);
            }
        }

        private void ApplyBulb(Renderer r, Color baseCol, Color emitCol)
        {
            if (r == null) return;
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, baseCol);
            mpb.SetColor(EmissionColorId, emitCol);
            r.SetPropertyBlock(mpb);
        }

        private void UpdateBlinkingAccents(float t)
        {
            for (int i = 0; i < blinkingAccents.Count; i++)
            {
                BlinkingLightEntry b = blinkingAccents[i];
                if (b.targetRenderer == null) continue;

                float wave = 0.5f + 0.5f * Mathf.Sin(t * b.speed + b.phase);
                float mult = Mathf.Lerp(0.35f, 1.35f, wave);

                b.targetRenderer.GetPropertyBlock(mpb);
                mpb.SetColor(BaseColorId, b.baseColor);
                mpb.SetColor(EmissionColorId, b.emissionColor * mult);
                b.targetRenderer.SetPropertyBlock(mpb);
            }
        }

        private void UpdateTrafficCars(float t, float dt)
        {
            bool paused = GameManager.Instance != null && GameManager.Instance.IsGameOver;

            for (int i = 0; i < trafficCars.Count; i++)
            {
                TrafficCarEntry car = trafficCars[i];
                if (car == null || car.carRoot == null || car.waypoints == null || car.waypoints.Length < 2)
                    continue;

                bool blocked = paused || IsPathBlockedAhead(car.carRoot);
                float targetSpeed = blocked ? 0f : car.maxSpeed;
                car.currentSpeed = Mathf.MoveTowards(car.currentSpeed, targetSpeed, (blocked ? 14f : 5.5f) * dt);

                Vector3 targetWp = car.waypoints[car.waypointIndex];
                Vector3 toWp = targetWp - car.carRoot.position;
                toWp.y = 0f;

                if (toWp.sqrMagnitude < 1.2f)
                {
                    car.waypointIndex = (car.waypointIndex + 1) % car.waypoints.Length;
                    targetWp = car.waypoints[car.waypointIndex];
                    toWp = targetWp - car.carRoot.position;
                    toWp.y = 0f;
                }

                if (car.currentSpeed > 0.05f && toWp.sqrMagnitude > 0.001f)
                {
                    Vector3 dir = toWp.normalized;
                    Quaternion desiredRot = Quaternion.LookRotation(dir, Vector3.up);
                    car.carRoot.rotation = Quaternion.Slerp(car.carRoot.rotation, desiredRot, car.turnSpeed * dt);
                    car.carRoot.position += car.carRoot.forward * (car.currentSpeed * dt);
                }

                if (car.visualBody != null)
                {
                    float engineFreq = car.currentSpeed > 0.2f ? 18f : 9f;
                    float engineAmp = car.currentSpeed > 0.2f ? 0.022f : 0.009f;
                    Vector3 lp = car.visualBody.localPosition;
                    car.visualBody.localPosition = new Vector3(lp.x, Mathf.Sin(t * engineFreq + i * 2f) * engineAmp, lp.z);
                }

                if (car.wheels != null && car.currentSpeed > 0.02f)
                {
                    car.wheelAngle += (car.currentSpeed * dt / 0.34f) * Mathf.Rad2Deg;
                    Quaternion wRot = Quaternion.Euler(car.wheelAngle, 0f, 0f);
                    for (int w = 0; w < car.wheels.Length; w++)
                    {
                        if (car.wheels[w] != null) car.wheels[w].localRotation = wRot;
                    }
                }
            }
        }

        private static bool IsPathBlockedAhead(Transform car)
        {
            Vector3 origin = car.position + Vector3.up * 0.85f + car.forward * 1.45f;
            if (Physics.SphereCast(origin, 0.95f, car.forward, out RaycastHit hit, 3.2f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(car)) return false;
                return hit.collider.CompareTag("Player") || hit.collider.CompareTag("Enemy") || hit.collider.CompareTag("Obstacle");
            }
            return false;
        }

        public void ClearRegistrations()
        {
            treeCanopies.Clear();
            fountainWaters.Clear();
            trafficLights.Clear();
            blinkingAccents.Clear();
            trafficCars.Clear();
        }

        public void RegisterTreeCanopy(Transform canopy, float phase, float amplitudeDeg = 2.0f)
        {
            if (canopy == null) return;
            treeCanopies.Add(new TreeSwayEntry
            {
                canopy = canopy,
                phase = phase,
                amplitudeDeg = amplitudeDeg,
                baseRotation = canopy.localRotation
            });
        }

        public void RegisterFountainWater(Transform water)
        {
            if (water != null) fountainWaters.Add(water);
        }

        public void RegisterTrafficLight(Renderer red, Renderer yellow, Renderer green, bool eastWestPhase)
        {
            trafficLights.Add(new TrafficLightEntry
            {
                redBulb = red,
                yellowBulb = yellow,
                greenBulb = green,
                eastWestPhase = eastWestPhase
            });
        }

        public void RegisterBlinkingAccent(Renderer targetRenderer, Color baseColor, Color emissionColor, float speed, float phase)
        {
            if (targetRenderer == null) return;
            blinkingAccents.Add(new BlinkingLightEntry
            {
                targetRenderer = targetRenderer,
                baseColor = baseColor,
                emissionColor = emissionColor,
                speed = speed,
                phase = phase
            });
        }

        public void RegisterTrafficCar(Transform carRoot, Transform visualBody, Transform[] wheels, Vector3[] waypoints, float speed)
        {
            if (carRoot == null || waypoints == null || waypoints.Length < 2) return;
            trafficCars.Add(new TrafficCarEntry
            {
                carRoot = carRoot,
                visualBody = visualBody,
                wheels = wheels,
                waypoints = waypoints,
                maxSpeed = speed,
                waypointIndex = 0,
                currentSpeed = 0f
            });
        }
    }
}
