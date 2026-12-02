using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Survival2D.Inventory
{
    /// <summary>
    /// Professional MMORPG hover tooltip with rarity coloring, stat comparison (green/red deltas),
    /// and smooth fade-in animation.
    /// </summary>
    public class ItemTooltip : MonoBehaviour
    {
        private RectTransform panelRect;
        private CanvasGroup canvasGroup;
        private Image borderImg;
        private Text contentText;
        private Canvas rootCanvas;
        private RectTransform canvasRect;
        private bool visible;

        public static ItemTooltip Create(Transform parent, Canvas canvas)
        {
            var go = new GameObject("ItemTooltip");
            go.transform.SetParent(parent, false);
            var tip = go.AddComponent<ItemTooltip>();
            tip.Build(canvas);
            return tip;
        }

        private void Build(Canvas canvas)
        {
            rootCanvas = canvas;
            canvasRect = canvas.GetComponent<RectTransform>();

            panelRect = gameObject.AddComponent<RectTransform>();
            panelRect.pivot = new Vector2(0f, 1f);
            panelRect.sizeDelta = new Vector2(310f, 240f);

            canvasGroup = gameObject.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;

            borderImg = gameObject.AddComponent<Image>();
            borderImg.color = new Color(0.85f, 0.65f, 0.22f, 0.96f);
            borderImg.raycastTarget = false;

            var bgGo = new GameObject("InnerBg");
            bgGo.transform.SetParent(transform, false);
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0.04f, 0.05f, 0.09f, 0.97f);
            bgImg.raycastTarget = false;
            var bgRect = bgImg.rectTransform;
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = new Vector2(2f, 2f);
            bgRect.offsetMax = new Vector2(-2f, -2f);

            var txtGo = new GameObject("TooltipText");
            txtGo.transform.SetParent(bgGo.transform, false);
            contentText = txtGo.AddComponent<Text>();
            contentText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            contentText.fontSize = 14;
            contentText.supportRichText = true;
            contentText.alignment = TextAnchor.UpperLeft;
            contentText.color = new Color(0.88f, 0.90f, 0.95f, 1f);
            contentText.raycastTarget = false;

            var txtRect = contentText.rectTransform;
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(12f, 10f);
            txtRect.offsetMax = new Vector2(-12f, -10f);

            var fitter = gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var vlg = gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 12, 12);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            // ContentSizeFitter works cleanly on contentText inside inner bg: disable vlg on outer so bg stays stretched
            DestroyImmediate(vlg);
            DestroyImmediate(fitter);

            gameObject.SetActive(false);
        }

        public void Show(InventoryItem item, InventoryItem compareWithEquipped = null)
        {
            if (item == null || !item.IsValid)
            {
                Hide();
                return;
            }

            ItemData data = item.Data;
            string hex = ItemData.GetRarityHex(data.rarity);
            borderImg.color = ItemData.GetRarityColor(data.rarity);

            var sb = new StringBuilder();
            sb.AppendLine($"<color={hex}><b>{item.GetDisplayTitle().ToUpper()}</b></color>");
            sb.AppendLine($"<color={hex}>Raridade: {ItemData.GetRarityName(data.rarity)}</color>");
            sb.AppendLine($"<color=#A8B2C2>Tipo: {data.typeLabel}</color>");
            sb.AppendLine($"<color=#A8B2C2>Nível necessário: {data.requiredLevel}</color>");
            sb.AppendLine();

            AppendStat(sb, "Ataque", item.GetAttack(), compareWithEquipped?.GetAttack() ?? 0, compareWithEquipped != null && compareWithEquipped != item);
            AppendStat(sb, "Defesa", item.GetDefense(), compareWithEquipped?.GetDefense() ?? 0, compareWithEquipped != null && compareWithEquipped != item);
            AppendStat(sb, "Força", item.GetStrength(), compareWithEquipped?.GetStrength() ?? 0, compareWithEquipped != null && compareWithEquipped != item);
            AppendStat(sb, "Agilidade", item.GetAgility(), compareWithEquipped?.GetAgility() ?? 0, compareWithEquipped != null && compareWithEquipped != item);
            AppendStat(sb, "HP Máximo", item.GetHpBonus(), compareWithEquipped?.GetHpBonus() ?? 0, compareWithEquipped != null && compareWithEquipped != item);
            AppendStat(sb, "Mana Máxima", item.GetManaBonus(), compareWithEquipped?.GetManaBonus() ?? 0, compareWithEquipped != null && compareWithEquipped != item);
            if (item.GetCritBonus() > 0f)
            {
                sb.AppendLine($"<color=#F6D365>Chance crítica: +{item.GetCritBonus():0.#}%</color>");
            }

            if (!string.IsNullOrEmpty(data.description))
            {
                sb.AppendLine();
                sb.AppendLine($"<color=#9CA6B8><i>{data.description}</i></color>");
            }

            if (!data.isTradeable)
            {
                sb.AppendLine("<color=#E06C75>Não negociável</color>");
            }

            contentText.text = sb.ToString().TrimEnd();
            float prefH = Mathf.Clamp(contentText.preferredHeight + 26f, 120f, 360f);
            panelRect.sizeDelta = new Vector2(315f, prefH);

            visible = true;
            gameObject.SetActive(true);
            canvasGroup.alpha = 0f;
            UpdatePosition();
        }

        private static void AppendStat(StringBuilder sb, string label, int value, int equippedVal, bool showDiff)
        {
            if (value == 0 && (!showDiff || equippedVal == 0)) return;
            string line = $"<color=#E5ECF6>{label}: +{value}</color>";
            if (showDiff)
            {
                int diff = value - equippedVal;
                if (diff > 0) line += $"  <color=#38D96C>(+{diff})</color>";
                else if (diff < 0) line += $"  <color=#F25C5C>({diff})</color>";
            }
            sb.AppendLine(line);
        }

        public void Hide()
        {
            visible = false;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!visible) return;
            canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, 1f, Time.unscaledDeltaTime * 9f);
            UpdatePosition();
        }

        private void UpdatePosition()
        {
            if (Mouse.current == null || canvasRect == null) return;
            Vector2 screenPos = Mouse.current.position.ReadValue();
            Camera uiCam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPos, uiCam, out Vector2 local))
            {
                Vector2 half = canvasRect.rect.size * 0.5f;
                Vector2 sz = panelRect.sizeDelta;
                float x = Mathf.Clamp(local.x + 18f, -half.x + 8f, half.x - sz.x - 8f);
                float y = Mathf.Clamp(local.y - 14f, -half.y + sz.y + 8f, half.y - 8f);
                panelRect.anchoredPosition = new Vector2(x, y);
            }
        }
    }
}
