using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Survival2D.Core;
using Survival2D.Inventory;
using Survival2D.NPC;
using Survival2D.Player;
using Survival2D.Weapons;

namespace Survival2D.UI
{
    /// <summary>
    /// Connects the Dragon Bottom HUD buttons (Inventory backpack) and quick-action slots:
    /// Slot 1 (Quick Heal), Slot Q (Red HP Potion - 10% HP), Slot E (Blue Resistance Potion - 10% Stamina).
    /// </summary>
    public class DragonBarController : MonoBehaviour
    {
        private Text healCdText;
        private Image healCdOverlay;
        private float healCooldown;
        private const float HealMaxCd = 8f;

        private Text qCdText;
        private Image qCdOverlay;
        private RawImage qPotionIcon;
        private Text qQtyText;
        private float qCooldown;
        private const float QMaxCd = 1.5f;

        private Text eCdText;
        private Image eCdOverlay;
        private RawImage ePotionIcon;
        private Text eQtyText;
        private float eCooldown;
        private const float EMaxCd = 1.5f;

        private InventoryUIController invUi;
        private HeroPreviewStudio previewStudio;
        private SwordAttack swordAttack;
        private Health playerHealth;
        private IsometricPlayerController isoPlayer;

        public void Initialize(Transform barRoot, float barHeight)
        {
            // Backpack button over the 2nd circular icon on the left side of the Dragon Bar
            CreateIconButton(barRoot, "BackpackBtn", new Vector2(0.171f, 0.485f), barHeight * 0.115f, ToggleInventory);

            // Slot 1 (Quick Heal)
            CreateSlotOverlay(barRoot, "Slot1_Heal", new Vector2(0.292f, 0.480f), barHeight * 0.125f, out healCdOverlay, out healCdText, out _, out _, UseQuickHeal);

            // Slot Q (Red HP Potion - 10% Max HP)
            CreateSlotOverlay(barRoot, "SlotQ_HpPotion", new Vector2(0.564f, 0.4545f), barHeight * 0.082f, out qCdOverlay, out qCdText, out qPotionIcon, out qQtyText, UseHpPotionQ);

            // Slot E (Blue Resistance Potion - 10% Max Stamina)
            CreateSlotOverlay(barRoot, "SlotE_ResPotion", new Vector2(0.600f, 0.4545f), barHeight * 0.082f, out eCdOverlay, out eCdText, out ePotionIcon, out eQtyText, UseResistancePotionE);
        }

        private void Update()
        {
            healCooldown = Mathf.Max(0f, healCooldown - Time.deltaTime);
            qCooldown = Mathf.Max(0f, qCooldown - Time.deltaTime);
            eCooldown = Mathf.Max(0f, eCooldown - Time.deltaTime);

            UpdateCooldownVisual(healCooldown, HealMaxCd, healCdOverlay, healCdText);
            UpdateCooldownVisual(qCooldown, QMaxCd, qCdOverlay, qCdText);
            UpdateCooldownVisual(eCooldown, EMaxCd, eCdOverlay, eCdText);
            RefreshPotionSlotVisuals();

            if (Time.timeScale <= 0f || Keyboard.current == null) return;

            if (Keyboard.current.digit1Key.wasPressedThisFrame) UseQuickHeal();
            if (Keyboard.current.qKey.wasPressedThisFrame) UseHpPotionQ();
            if (Keyboard.current.eKey.wasPressedThisFrame && !IsNearAnyNpc()) UseResistancePotionE();
        }

        private void RefreshPotionSlotVisuals()
        {
            if (previewStudio == null)
            {
                InventoryUIController.Instance?.EnsureStudio();
                previewStudio = FindAnyObjectByType<HeroPreviewStudio>();
            }
            var inv = InventoryManager.Instance;
            int hpCount = inv != null ? inv.GetItemCount("potion_health_small") : 0;
            int resCount = inv != null ? inv.GetItemCount("elixir_strength") : 0;

            if (qPotionIcon != null)
            {
                if (previewStudio != null && previewStudio.HealthPotionTexture != null)
                    qPotionIcon.texture = previewStudio.HealthPotionTexture;
                qPotionIcon.enabled = hpCount > 0 && qPotionIcon.texture != null;
                qPotionIcon.color = Color.white;
            }
            if (qQtyText != null)
            {
                qQtyText.enabled = hpCount > 0;
                qQtyText.text = hpCount > 0 ? hpCount.ToString() : "";
                qQtyText.color = Color.white;
            }

            if (ePotionIcon != null)
            {
                if (previewStudio != null && previewStudio.ElixirTexture != null)
                    ePotionIcon.texture = previewStudio.ElixirTexture;
                ePotionIcon.enabled = resCount > 0 && ePotionIcon.texture != null;
                ePotionIcon.color = Color.white;
            }
            if (eQtyText != null)
            {
                eQtyText.enabled = resCount > 0;
                eQtyText.text = resCount > 0 ? resCount.ToString() : "";
                eQtyText.color = Color.white;
            }
        }

        private bool IsNearAnyNpc()
        {
            CachePlayerRefs();
            if (playerHealth == null) return false;
            var npcs = FindObjectsByType<NpcInteractable>();
            for (int i = 0; i < npcs.Length; i++)
            {
                if (npcs[i] != null && Vector3.Distance(npcs[i].transform.position, playerHealth.transform.position) <= 3.3f)
                    return true;
            }
            return false;
        }

        private void CachePlayerRefs()
        {
            if (playerHealth != null && swordAttack != null && isoPlayer != null) return;
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            if (playerHealth == null) playerHealth = p.GetComponent<Health>();
            if (swordAttack == null) swordAttack = p.GetComponent<SwordAttack>();
            if (isoPlayer == null) isoPlayer = p.GetComponent<IsometricPlayerController>();
        }

        private void ToggleInventory()
        {
            if (invUi == null) invUi = FindAnyObjectByType<InventoryUIController>();
            invUi?.Toggle();
        }

        private void UseQuickHeal()
        {
            if (healCooldown > 0f) return;
            CachePlayerRefs();
            if (playerHealth == null || playerHealth.IsDead) return;
            if (playerHealth.CurrentHealth >= playerHealth.MaxHealth) return;

            playerHealth.Heal(25);
            healCooldown = HealMaxCd;
        }

        private void UseHpPotionQ()
        {
            if (qCooldown > 0f) return;
            CachePlayerRefs();
            if (playerHealth == null || playerHealth.IsDead) return;
            if (playerHealth.CurrentHealth >= playerHealth.MaxHealth) return;
            if (InventoryManager.Instance == null || !InventoryManager.Instance.TryConsumeItemById("potion_health_small", 1)) return;

            int healAmount = Mathf.Max(1, Mathf.RoundToInt(playerHealth.MaxHealth * 0.10f));
            playerHealth.Heal(healAmount);
            qCooldown = QMaxCd;
        }

        private void UseResistancePotionE()
        {
            if (eCooldown > 0f) return;
            CachePlayerRefs();
            if (isoPlayer == null || (playerHealth != null && playerHealth.IsDead)) return;
            if (InventoryManager.Instance == null || InventoryManager.Instance.GetItemCount("elixir_strength") <= 0) return;

            if (isoPlayer.RestoreStaminaPercent(0.10f))
            {
                InventoryManager.Instance.TryConsumeItemById("elixir_strength", 1);
                eCooldown = EMaxCd;
            }
        }

        private static void UpdateCooldownVisual(float cd, float maxCd, Image overlay, Text label)
        {
            if (overlay == null || label == null) return;
            bool active = cd > 0.01f;
            overlay.enabled = active;
            label.enabled = active;
            if (active)
            {
                overlay.fillAmount = Mathf.Clamp01(cd / maxCd);
                label.text = Mathf.CeilToInt(cd).ToString();
            }
        }

        private static void CreateIconButton(Transform parent, string name, Vector2 anchorPos, float size, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorPos;
            rt.anchorMax = anchorPos;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);

            var img = go.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0f);
            img.raycastTarget = true;

            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(onClick);
        }

        private static void CreateSlotOverlay(
            Transform parent,
            string name,
            Vector2 anchorPos,
            float size,
            out Image cdOverlay,
            out Text cdText,
            out RawImage potionIcon,
            out Text qtyText,
            UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorPos;
            rt.anchorMax = anchorPos;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);

            var hitImg = go.AddComponent<Image>();
            hitImg.color = new Color(1f, 1f, 1f, 0f);
            hitImg.raycastTarget = true;
            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(onClick);

            var iconGo = new GameObject("PotionIcon");
            iconGo.transform.SetParent(go.transform, false);
            var iconRt = iconGo.AddComponent<RectTransform>();
            iconRt.anchorMin = Vector2.zero;
            iconRt.anchorMax = Vector2.one;
            iconRt.offsetMin = new Vector2(2f, 2f);
            iconRt.offsetMax = new Vector2(-2f, -2f);
            potionIcon = iconGo.AddComponent<RawImage>();
            potionIcon.raycastTarget = false;
            potionIcon.enabled = false;

            var qtyGo = new GameObject("QtyText");
            qtyGo.transform.SetParent(go.transform, false);
            var qtyRt = qtyGo.AddComponent<RectTransform>();
            qtyRt.anchorMin = Vector2.zero;
            qtyRt.anchorMax = Vector2.one;
            qtyRt.offsetMin = new Vector2(2f, 1f);
            qtyRt.offsetMax = new Vector2(-3f, -2f);
            qtyText = qtyGo.AddComponent<Text>();
            qtyText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            qtyText.fontSize = 11;
            qtyText.fontStyle = FontStyle.Bold;
            qtyText.alignment = TextAnchor.LowerRight;
            qtyText.color = Color.white;
            qtyText.raycastTarget = false;
            var qtyOut = qtyGo.AddComponent<Outline>();
            qtyOut.effectColor = Color.black;
            qtyOut.effectDistance = new Vector2(1f, -1f);

            var cdGo = new GameObject("Cooldown");
            cdGo.transform.SetParent(go.transform, false);
            var cdRt = cdGo.AddComponent<RectTransform>();
            cdRt.anchorMin = Vector2.zero;
            cdRt.anchorMax = Vector2.one;
            cdRt.offsetMin = Vector2.zero;
            cdRt.offsetMax = Vector2.zero;

            cdOverlay = cdGo.AddComponent<Image>();
            cdOverlay.color = new Color(0.05f, 0.05f, 0.08f, 0.72f);
            cdOverlay.type = Image.Type.Filled;
            cdOverlay.fillMethod = Image.FillMethod.Vertical;
            cdOverlay.fillOrigin = (int)Image.OriginVertical.Bottom;
            cdOverlay.raycastTarget = false;
            cdOverlay.enabled = false;

            var txtGo = new GameObject("CdText");
            txtGo.transform.SetParent(go.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            cdText = txtGo.AddComponent<Text>();
            cdText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            cdText.fontSize = 14;
            cdText.fontStyle = FontStyle.Bold;
            cdText.alignment = TextAnchor.MiddleCenter;
            cdText.color = new Color(1f, 0.92f, 0.55f, 1f);
            cdText.raycastTarget = false;
            cdText.enabled = false;
        }
    }
}
