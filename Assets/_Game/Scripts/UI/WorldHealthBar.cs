using UnityEngine;
using Survival2D.Core;

namespace Survival2D.UI
{
    /// <summary>
    /// World-space health bar rendered directly above enemies (matches the thin red bars in the video).
    /// </summary>
    public class WorldHealthBar : MonoBehaviour
    {
        [SerializeField] private float width = 1.0f;
        [SerializeField] private float height = 0.14f;
        [SerializeField] private Vector3 offset = new Vector3(0f, 1.9f, 0f);

        private Transform fillTransform;
        private Transform barRoot;
        private Health targetHealth;
        private Camera mainCamera;

        private void Awake()
        {
            mainCamera = Camera.main;
            BuildBarVisuals();
        }

        private void Start()
        {
            targetHealth = GetComponentInParent<Health>();
            if (targetHealth != null)
            {
                targetHealth.onHealthChanged.AddListener(UpdateBar);
                UpdateBar(targetHealth.CurrentHealth, targetHealth.MaxHealth);
            }
        }

        private void LateUpdate()
        {
            if (barRoot == null) return;
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera != null)
            {
                barRoot.position = transform.parent != null ? transform.parent.position + offset : transform.position + offset;
                barRoot.rotation = mainCamera.transform.rotation;
            }
        }

        private void UpdateBar(int current, int max)
        {
            if (fillTransform == null || max <= 0) return;
            float ratio = Mathf.Clamp01((float)current / max);
            fillTransform.localScale = new Vector3(width * ratio, height, 1f);
            fillTransform.localPosition = new Vector3(-width * 0.5f * (1f - ratio), 0f, -0.01f);
        }

        private void BuildBarVisuals()
        {
            barRoot = new GameObject("HPBar_Root").transform;
            barRoot.SetParent(transform, false);

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");

            // Background / ink border
            GameObject bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bg.name = "BG";
            bg.transform.SetParent(barRoot, false);
            bg.transform.localScale = new Vector3(width + 0.08f, height + 0.08f, 1f);
            var colBg = bg.GetComponent<Collider>();
            if (colBg != null) { if (Application.isPlaying) Destroy(colBg); else DestroyImmediate(colBg); }
            var bgMat = new Material(unlitShader);
            bgMat.SetColor("_BaseColor", new Color(0.06f, 0.06f, 0.08f, 0.95f));
            bgMat.color = new Color(0.06f, 0.06f, 0.08f, 0.95f);
            bg.GetComponent<Renderer>().sharedMaterial = bgMat;

            // Red health fill
            GameObject fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fill.name = "Fill";
            fill.transform.SetParent(barRoot, false);
            fill.transform.localScale = new Vector3(width, height, 1f);
            fill.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            var colFill = fill.GetComponent<Collider>();
            if (colFill != null) { if (Application.isPlaying) Destroy(colFill); else DestroyImmediate(colFill); }
            var fillMat = new Material(unlitShader);
            Color redCol = new Color(0.9f, 0.2f, 0.22f, 1f);
            fillMat.SetColor("_BaseColor", redCol);
            fillMat.color = redCol;
            fill.GetComponent<Renderer>().sharedMaterial = fillMat;

            fillTransform = fill.transform;
        }
    }
}
