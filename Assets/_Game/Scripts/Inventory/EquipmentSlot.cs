using UnityEngine;
using UnityEngine.UI;

namespace Survival2D.Inventory
{
    /// <summary>
    /// Visual representation of one of the 12 MMORPG equipment slots with rarity border,
    /// animated legendary glow, and live 3D weapon icon support.
    /// </summary>
    public class EquipmentSlot : MonoBehaviour
    {
        public EquipSlotType SlotType { get; private set; }
        public RectTransform Rect { get; private set; }

        private Outline borderOutline;
        private Image glowOverlay;
        private RawImage sword3DIcon;
        private Text slotLabel;
        private Text upgradeTag;
        private bool hasItem;
        private ItemRarity currentRarity;
        private bool isSelected;

        public void Build(EquipSlotType type, string shortLabel, RectTransform slotRect, InventoryUIController ctrl)
        {
            SlotType = type;
            Rect = slotRect;

            borderOutline = gameObject.AddComponent<Outline>();
            borderOutline.effectColor = new Color(0.26f, 0.30f, 0.40f, 0.92f);
            borderOutline.effectDistance = new Vector2(1.5f, -1.5f);

            var glowGo = new GameObject("EquipGlow");
            glowGo.transform.SetParent(transform, false);
            glowOverlay = glowGo.AddComponent<Image>();
            glowOverlay.raycastTarget = false;
            Stretch(glowOverlay.rectTransform, 2f);
            glowOverlay.color = Color.clear;

            var swGo = new GameObject("EquippedSword3D");
            swGo.transform.SetParent(transform, false);
            sword3DIcon = swGo.AddComponent<RawImage>();
            sword3DIcon.raycastTarget = false;
            Stretch(sword3DIcon.rectTransform, -8f);
            swGo.SetActive(false);

            slotLabel = CreateLabel("SlotLabel", transform, shortLabel, slotRect.sizeDelta.x < 60f ? 10 : 12, TextAnchor.LowerCenter, new Color(0.62f, 0.67f, 0.78f, 0.85f));
            slotLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            slotLabel.rectTransform.anchorMax = new Vector2(1f, 0f);
            slotLabel.rectTransform.pivot = new Vector2(0.5f, 0f);
            slotLabel.rectTransform.anchoredPosition = new Vector2(0f, 4f);
            slotLabel.rectTransform.sizeDelta = new Vector2(-4f, 16f);

            upgradeTag = CreateLabel("UpgradeTag", transform, "", 12, TextAnchor.UpperRight, new Color(0.98f, 0.86f, 0.36f, 1f));
            Stretch(upgradeTag.rectTransform, 5f);

            var handler = gameObject.AddComponent<DragDropHandler>();
            handler.InitEquipSlot(ctrl, type);
        }

        public void Refresh(InventoryItem item, Texture swordTex, Texture shieldTex, bool selected, bool hideWhileDragging)
        {
            isSelected = selected;
            hasItem = item != null && item.IsValid && !hideWhileDragging;

            if (!hasItem)
            {
                sword3DIcon.gameObject.SetActive(false);
                upgradeTag.text = "";
                glowOverlay.color = selected ? new Color(0.95f, 0.72f, 0.22f, 0.06f) : Color.clear;
                borderOutline.effectColor = selected
                    ? new Color(0.98f, 0.78f, 0.28f, 0.55f)
                    : Color.clear;
                return;
            }

            currentRarity = item.Data.rarity;
            Color rarityCol = ItemData.GetRarityColor(currentRarity);
            borderOutline.effectColor = selected ? Color.white : rarityCol;
            glowOverlay.color = new Color(rarityCol.r, rarityCol.g, rarityCol.b, selected ? 0.28f : 0.14f);

            if (item.Data.usesLiveSword3DIcon && swordTex != null)
            {
                sword3DIcon.texture = swordTex;
                sword3DIcon.gameObject.SetActive(true);
            }
            else if (item.Data.usesLiveShield3DIcon && shieldTex != null)
            {
                sword3DIcon.texture = shieldTex;
                sword3DIcon.gameObject.SetActive(true);
            }
            else
            {
                sword3DIcon.gameObject.SetActive(false);
            }

            upgradeTag.text = item.upgradeLevel > 0 ? $"+{item.upgradeLevel}" : "";
        }

        private void Update()
        {
            if (hasItem && currentRarity == ItemRarity.Lendario && glowOverlay != null)
            {
                float pulse = 0.14f + (Mathf.Sin(Time.unscaledTime * 3.2f) * 0.5f + 0.5f) * 0.16f;
                Color c = ItemData.GetRarityColor(ItemRarity.Lendario);
                glowOverlay.color = new Color(c.r, c.g, c.b, isSelected ? 0.30f : pulse);
            }
        }

        private static Text CreateLabel(string name, Transform parent, string text, int size, TextAnchor align, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            return t;
        }

        private static void Stretch(RectTransform rt, float pad)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
        }
    }
}
