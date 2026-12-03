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
        [SerializeField] private float height = 0.065f;
        [SerializeField] private Vector3 offset = new Vector3(0f, 1.9f, 0f);
        [SerializeField] private string monsterName = "Tetel";
        [SerializeField] private int monsterLevel = 1;

        private Transform fillTransform;
        private Transform barRoot;
        private Health targetHealth;
        private Camera mainCamera;

        private void Awake()
        {
            height = Mathf.Min(height, 0.065f);
            if (string.IsNullOrWhiteSpace(monsterName)) monsterName = "Tetel";
            if (monsterLevel < 1) monsterLevel = 1;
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
            bg.transform.localScale = new Vector3(width + 0.04f, height + 0.035f, 1f);
            var colBg = bg.GetComponent<Collider>();
            if (colBg != null) { if (Application.isPlaying) Destroy(colBg); else DestroyImmediate(colBg); }
            var bgMat = new Material(unlitShader);
            bgMat.SetColor("_BaseColor", new Color(0.06f, 0.06f, 0.08f, 0.95f));
            bgMat.color = new Color(0.06f, 0.06f, 0.08f, 0.95f);
            var bgRend = bg.GetComponent<Renderer>();
            bgRend.sharedMaterial = bgMat;
            bgRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bgRend.receiveShadows = false;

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
            var fillRend = fill.GetComponent<Renderer>();
            fillRend.sharedMaterial = fillMat;
            fillRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fillRend.receiveShadows = false;

            fillTransform = fill.transform;

            // Monster name and level label above the health bar
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            string labelText = $"Nv. {monsterLevel}  {monsterName}";
            float labelY = height * 0.5f + 0.14f;

            GameObject shadowObj = new GameObject("LabelShadow");
            shadowObj.transform.SetParent(barRoot, false);
            shadowObj.transform.localPosition = new Vector3(0.015f, labelY - 0.015f, 0.01f);
            var shadowTm = shadowObj.AddComponent<TextMesh>();
            shadowTm.text = labelText;
            shadowTm.font = font;
            shadowTm.fontSize = 32;
            shadowTm.characterSize = 0.045f;
            shadowTm.anchor = TextAnchor.LowerCenter;
            shadowTm.alignment = TextAlignment.Center;
            shadowTm.fontStyle = FontStyle.Bold;
            shadowTm.color = new Color(0.04f, 0.04f, 0.06f, 0.95f);

            GameObject labelObj = new GameObject("Label");
            labelObj.transform.SetParent(barRoot, false);
            labelObj.transform.localPosition = new Vector3(0f, labelY, -0.01f);
            var labelTm = labelObj.AddComponent<TextMesh>();
            labelTm.text = labelText;
            labelTm.font = font;
            labelTm.fontSize = 32;
            labelTm.characterSize = 0.045f;
            labelTm.anchor = TextAnchor.LowerCenter;
            labelTm.alignment = TextAlignment.Center;
            labelTm.fontStyle = FontStyle.Bold;
            labelTm.color = new Color(1f, 0.94f, 0.78f, 1f);
        }
    }
}
