using UnityEngine;
using UnityEngine.UI;

namespace Survival2D.Inventory
{
    /// <summary>
    /// Visual representation of a single 8x4 bag grid cell with rarity border, legendary glow,
    /// 3D sword icon or badge, upgrade (+9) tag, stack quantity, and selection highlight.
    /// </summary>
    public class InventorySlot : MonoBehaviour
    {
        public int SlotIndex { get; private set; }
        public RectTransform Rect { get; private set; }

        private Image bgImage;
        private Outline borderOutline;
        private RawImage sword3DIcon;
        private Image fallbackBadge;
        private Text fallbackCode;
        private Text topRightTag;
        private Text bottomRightQty;
        private Image glowOverlay;
        private ItemRarity currentRarity;
        private bool hasItem;
        private bool isSelected;

        public void Build(int index, RectTransform cellRect, InventoryUIController ctrl)
        {
            SlotIndex = index;
            Rect = cellRect;

            bgImage = gameObject.GetComponent<Image>();
            borderOutline = gameObject.AddComponent<Outline>();
            borderOutline.effectColor = new Color(0.24f, 0.27f, 0.36f, 0.90f);
            borderOutline.effectDistance = new Vector2(1.5f, -1.5f);

            // Subtle inner glow for Rare/Epic/Legendary/Selected
            var glowGo = new GameObject("RarityGlow");
            glowGo.transform.SetParent(transform, false);
            glowOverlay = glowGo.AddComponent<Image>();
            glowOverlay.raycastTarget = false;
            Stretch(glowOverlay.rectTransform, 2f);
            glowOverlay.color = Color.clear;

            // Live 3D sword icon
            var swGo = new GameObject("Sword3DIcon");
            swGo.transform.SetParent(transform, false);
            sword3DIcon = swGo.AddComponent<RawImage>();
            sword3DIcon.raycastTarget = false;
            Stretch(sword3DIcon.rectTransform, -4f);
            swGo.SetActive(false);

            // Fallback styled icon for non-sword items
            var badgeGo = new GameObject("ItemBadge");
            badgeGo.transform.SetParent(transform, false);
            fallbackBadge = badgeGo.AddComponent<Image>();
            fallbackBadge.raycastTarget = false;
            Stretch(fallbackBadge.rectTransform, 8f);
            fallbackCode = CreateLabel("Code", badgeGo.transform, "", 12, TextAnchor.MiddleCenter, Color.white);
            Stretch(fallbackCode.rectTransform, 0f);
            badgeGo.SetActive(false);

            topRightTag = CreateLabel("UpgradeTag", transform, "", 11, TextAnchor.UpperRight, new Color(0.98f, 0.86f, 0.36f, 1f));
            Stretch(topRightTag.rectTransform, 4f);

            bottomRightQty = CreateLabel("QtyTag", transform, "", 12, TextAnchor.LowerRight, Color.white);
            Stretch(bottomRightQty.rectTransform, 4f);

            var handler = gameObject.AddComponent<DragDropHandler>();
            handler.InitBagSlot(ctrl, index);
        }

        private bool isHovered;

        public void Refresh(InventoryItem item, Texture swordTex, Texture shieldTex, bool selected, bool dimmedByFilter, bool hideWhileDragging, Texture elixirTex = null, Texture healthPotTex = null, bool hovered = false, Texture wingsTex = null)
        {
            isHovered = hovered;
            isSelected = selected;
            hasItem = item != null && item.IsValid && !hideWhileDragging;

            if (!hasItem)
            {
                sword3DIcon.gameObject.SetActive(false);
                fallbackBadge.gameObject.SetActive(false);
                topRightTag.text = "";
                bottomRightQty.text = "";
                glowOverlay.color = Color.clear;
                borderOutline.effectColor = selected
                    ? new Color(0.98f, 0.78f, 0.28f, 0.55f)
                    : Color.clear;
                return;
            }

            currentRarity = item.Data.rarity;
            Color rarityCol = ItemData.GetRarityColor(currentRarity);
            borderOutline.effectColor = selected ? Color.white : rarityCol;
            glowOverlay.color = Color.clear;

            if (item.Data.usesLiveSword3DIcon && swordTex != null)
            {
                sword3DIcon.texture = swordTex;
                sword3DIcon.color = dimmedByFilter ? new Color(1f, 1f, 1f, 0.28f) : Color.white;
                sword3DIcon.gameObject.SetActive(true);
                fallbackBadge.gameObject.SetActive(false);
            }
            else if (item.Data.usesLiveShield3DIcon && shieldTex != null)
            {
                sword3DIcon.texture = shieldTex;
                sword3DIcon.color = dimmedByFilter ? new Color(1f, 0.99f, 1f, 0.28f) : Color.white;
                sword3DIcon.gameObject.SetActive(true);
                fallbackBadge.gameObject.SetActive(false);
            }
            else if (item.Data.usesLiveWings3DIcon && wingsTex != null)
            {
                sword3DIcon.texture = wingsTex;
                sword3DIcon.color = dimmedByFilter ? new Color(1f, 1f, 1f, 0.28f) : Color.white;
                sword3DIcon.gameObject.SetActive(true);
                fallbackBadge.gameObject.SetActive(false);
            }
            else if (item.Data.usesLiveElixir3DIcon && elixirTex != null)
            {
                sword3DIcon.texture = elixirTex;
                sword3DIcon.color = dimmedByFilter ? new Color(0.55f, 0.85f, 1f, 0.35f) : new Color(0.82f, 0.95f, 1f, 1f);
                sword3DIcon.gameObject.SetActive(true);
                fallbackBadge.gameObject.SetActive(false);
            }
            else if (item.Data.usesLiveHealthPotion3DIcon && healthPotTex != null)
            {
                sword3DIcon.texture = healthPotTex;
                sword3DIcon.color = dimmedByFilter ? new Color(1f, 0.45f, 0.45f, 0.35f) : Color.white;
                sword3DIcon.gameObject.SetActive(true);
                fallbackBadge.gameObject.SetActive(false);
            }
            else
            {
                sword3DIcon.gameObject.SetActive(false);
                fallbackBadge.color = new Color(rarityCol.r, rarityCol.g, rarityCol.b, dimmedByFilter ? 0.25f : 0.88f);
                fallbackCode.text = item.Data.shortCode;
                fallbackBadge.gameObject.SetActive(true);
            }

            if (!isHovered && fallbackBadge != null)
            {
                fallbackBadge.rectTransform.localRotation = Quaternion.identity;
            }

            topRightTag.text = item.upgradeLevel > 0 ? $"+{item.upgradeLevel}" : "";
            bottomRightQty.text = item.quantity > 1 ? item.quantity.ToString() : "";
        }

        private void Update()
        {
            if (glowOverlay != null && glowOverlay.color.a > 0f)
            {
                glowOverlay.color = Color.clear;
            }
            if (isHovered && hasItem && fallbackBadge != null && fallbackBadge.gameObject.activeSelf)
            {
                fallbackBadge.rectTransform.Rotate(0f, Time.unscaledDeltaTime * 95f, 0f, Space.Self);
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
