using UnityEngine;
using UnityEngine.InputSystem;

namespace Survival2D.Core
{
    /// <summary>
    /// Isometric camera controller matching the exact orthographic dimetric perspective in the reference video.
    /// Supports smooth mouse scroll wheel zoom (+/-) and centered player tracking.
    /// </summary>
    public class IsometricCameraController : MonoBehaviour
    {
        public static IsometricCameraController Instance { get; private set; }

        [Header("Target")]
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 targetOffset = new Vector3(0f, 0.8f, 0f);
        [SerializeField] private float smoothSpeed = 10f;

        [Header("Isometric Angle & Distance")]
        [SerializeField] private Vector3 isometricRotation = new Vector3(35.264f, 45f, 0f);
        [SerializeField] private float cameraDistance = 32f;

        [Header("Projection & Zoom")]
        [SerializeField] private bool useOrthographic = true;
        [SerializeField] private float initialZoom = 8.5f;
        [SerializeField] private float minZoom = 4.0f;
        [SerializeField] private float maxZoom = 8.5f;
        [SerializeField] private float zoomStep = 0.85f;
        [SerializeField] private float zoomSmoothSpeed = 10f;
        [SerializeField] private float fieldOfView = 35f;

        private Camera cam;
        private float currentZoom;
        private float targetZoom;
        private float shakeTimer;
        private float shakeIntensity;

        private void Awake()
        {
            Instance = this;
            cam = GetComponent<Camera>();
            initialZoom = 8.5f;
            maxZoom = 8.5f;
            currentZoom = Mathf.Clamp(initialZoom, minZoom, maxZoom);
            targetZoom = currentZoom;
            ApplyCameraSettings();
            if (GetComponent<CameraViewCullerAndFog>() == null)
            {
                gameObject.AddComponent<CameraViewCullerAndFog>();
            }
        }

        private void Start()
        {
            FindTargetIfNeeded();
            if (target != null)
            {
                transform.position = GetDesiredCameraPosition();
            }
            transform.rotation = Quaternion.Euler(isometricRotation);
        }

        private void Update()
        {
            HandleZoomInput();
        }

        private void LateUpdate()
        {
            FindTargetIfNeeded();

            currentZoom = Mathf.Lerp(currentZoom, targetZoom, zoomSmoothSpeed * Time.deltaTime);
            ApplyCameraSettings();

            if (target == null) return;

            Quaternion rot = Quaternion.Euler(isometricRotation);
            transform.rotation = rot;

            Vector3 desiredPosition = GetDesiredCameraPosition();
            Vector3 smoothed = Vector3.Lerp(transform.position, desiredPosition, smoothSpeed * Time.deltaTime);

            if (shakeTimer > 0f)
            {
                shakeTimer -= Time.deltaTime;
                smoothed += Random.insideUnitSphere * shakeIntensity;
            }

            transform.position = smoothed;
        }

        private void HandleZoomInput()
        {
            float zoomDelta = 0f;

            if (Mouse.current != null)
            {
                float scrollY = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    // Scroll up (> 0) zooms in (-), scroll down (< 0) zooms out (+)
                    zoomDelta -= Mathf.Sign(scrollY) * zoomStep;
                }
            }

            if (Keyboard.current != null)
            {
                if (Keyboard.current.numpadPlusKey.wasPressedThisFrame || Keyboard.current.equalsKey.wasPressedThisFrame)
                {
                    zoomDelta -= zoomStep;
                }
                if (Keyboard.current.numpadMinusKey.wasPressedThisFrame || Keyboard.current.minusKey.wasPressedThisFrame)
                {
                    zoomDelta += zoomStep;
                }
            }

            if (Mathf.Abs(zoomDelta) > 0.001f)
            {
                targetZoom = Mathf.Clamp(targetZoom + zoomDelta, minZoom, maxZoom);
            }
        }

        private Vector3 GetDesiredCameraPosition()
        {
            Quaternion rot = Quaternion.Euler(isometricRotation);
            Vector3 forward = rot * Vector3.forward;
            Vector3 focusPoint = target.position + targetOffset;
            float dist = useOrthographic ? cameraDistance : currentZoom * 3.5f;
            return focusPoint - forward * dist;
        }

        private void FindTargetIfNeeded()
        {
            if (target != null) return;
            var playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) target = playerObj.transform;
        }

        private void ApplyCameraSettings()
        {
            if (cam == null) return;
            cam.orthographic = useOrthographic;
            cam.orthographicSize = currentZoom;
            cam.fieldOfView = fieldOfView;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 90f;
        }

        public void SetTarget(Transform t)
        {
            target = t;
            if (target != null)
            {
                transform.rotation = Quaternion.Euler(isometricRotation);
                transform.position = GetDesiredCameraPosition();
            }
        }

        public void Shake(float intensity = 0.12f, float duration = 0.12f)
        {
            shakeIntensity = intensity;
            shakeTimer = duration;
        }
    }
}
