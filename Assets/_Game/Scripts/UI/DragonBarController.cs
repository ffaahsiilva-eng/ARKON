using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Survival2D.Core;
using Survival2D.Inventory;
using Survival2D.Weapons;

namespace Survival2D.UI
{
    /// <summary>
    /// Connects the Dragon Bottom HUD buttons (Inventory backpack) and quick-action slots (1, Q, E)
    /// with cooldown overlays and keybind triggers without modifying existing character controllers.
    /// </summary>
    public class DragonBarController : MonoBehaviour
    {
        private Text healCdText;
        private Image healCdOverlay;
        private float healCooldown;
        private const float HealMaxCd = 8f;

        private Text qCdText;
        private Image qCdOverlay;
        private float qCooldown;
        private const float QMaxCd = 3.5f;

        private Text eCdText;
        private Image eCdOverlay;
        private float eCooldown;
        private const float EMaxCd = 5.0f;

        private InventoryUIController invUi;
        private SwordAttack swordAttack;
        private Health playerHealth;

        public void Initialize(Transform barRoot, float barHeight)
        {
            // Backpack button over the 2nd circular icon on the left side of the Dragon Bar
            CreateIconButton(barRoot, "BackpackBtn", new Vector2(0.171f, 0.485f), barHeight * 0.115f, ToggleInventory);

            // Slot 1 (Quick Heal Potion)
            CreateSlotOverlay(barRoot, "Slot1_Heal", new Vector2(0.292f, 0.480f), barHeight * 0.125f, out healCdOverlay, out healCdText, UseQuickHeal);

            // Slot Q (Piercing Thrust Skill)
            CreateSlotOverlay(barRoot, "SlotQ_Thrust", new Vector2(0.578f, 0.480f), barHeight * 0.125f, out qCdOverlay, out qCdText, UseThrustSkill);

            // Slot E (Whirlwind Cleave Skill)
            CreateSlotOverlay(barRoot, "SlotE_Cleave", new Vector2(0.621f, 0.480f), barHeight * 0.125f, out eCdOverlay, out eCdText, UseCleaveSkill);
        }

        private void Update()
        {
            healCooldown = Mathf.Max(0f, healCooldown - Time.deltaTime);
            qCooldown = Mathf.Max(0f, qCooldown - Time.deltaTime);
            eCooldown = Mathf.Max(0f, eCooldown - Time.deltaTime);

            UpdateCooldownVisual(healCooldown, HealMaxCd, healCdOverlay, healCdText);
            UpdateCooldownVisual(qCooldown, QMaxCd, qCdOverlay, qCdText);
            UpdateCooldownVisual(eCooldown, EMaxCd, eCdOverlay, eCdText);

            if (Time.timeScale <= 0f || Keyboard.current == null) return;

            if (Keyboard.current.digit1Key.wasPressedThisFrame) UseQuickHeal();
            if (Keyboard.current.qKey.wasPressedThisFrame) UseThrustSkill();
            if (Keyboard.current.eKey.wasPressedThisFrame) UseCleaveSkill();
        }

        private void CachePlayerRefs()
        {
            if (playerHealth != null && swordAttack != null) return;
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            if (playerHealth == null) playerHealth = p.GetComponent<Health>();
            if (swordAttack == null) swordAttack = p.GetComponent<SwordAttack>();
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

        private void UseThrustSkill()
        {
            if (qCooldown > 0f) return;
            CachePlayerRefs();
            if (swordAttack == null || (playerHealth != null && playerHealth.IsDead)) return;
            if (SafeZone.IsInsideSafePlaza(swordAttack.transform.position, -0.15f)) return;

            if (swordAttack.TriggerSkillThrust())
            {
                qCooldown = QMaxCd;
            }
        }

        private void UseCleaveSkill()
        {
            if (eCooldown > 0f) return;
            CachePlayerRefs();
            if (swordAttack == null || (playerHealth != null && playerHealth.IsDead)) return;
            if (SafeZone.IsInsideSafePlaza(swordAttack.transform.position, -0.15f)) return;

            if (swordAttack.TriggerSkillWhirlwind())
            {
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
