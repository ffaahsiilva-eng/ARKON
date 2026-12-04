using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace Survival2D.Core
{
    public class Health : MonoBehaviour
    {
        [Header("Health Settings")]
        [SerializeField] private int maxHealth = 100;
        [SerializeField] private float invulnerabilityDuration = 0.15f;
        [SerializeField] private bool destroyOnDeath = true;

        [Header("Damage Visual Feedback")]
        [SerializeField] private SpriteRenderer targetRenderer;
        [SerializeField] private Color damageFlashColor = Color.red;

        public UnityEvent<int, int> onHealthChanged;
        public UnityEvent onDeath;

        private int currentHealth;
        private bool isInvulnerable;
        private Color originalColor;
        private Coroutine flashCoroutine;
        private Coroutine invulnerabilityCoroutine;

        public int CurrentHealth => currentHealth;
        public int MaxHealth => maxHealth;
        public bool IsDead => currentHealth <= 0;
        public bool IsBlocking { get; set; }

        public void SetMaxHealth(int newMax, bool refill = true)
        {
            maxHealth = Mathf.Max(1, newMax);
            if (refill) currentHealth = maxHealth;
            else currentHealth = Mathf.Min(currentHealth, maxHealth);
            onHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        private void Awake()
        {
            currentHealth = maxHealth;
            if (targetRenderer == null)
            {
                targetRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (targetRenderer != null)
            {
                originalColor = targetRenderer.color;
            }
        }

        private void Start()
        {
            onHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        public void TakeDamage(int damage)
        {
            if (IsDead || isInvulnerable || IsBlocking) return;

            currentHealth = Mathf.Max(0, currentHealth - damage);
            onHealthChanged?.Invoke(currentHealth, maxHealth);

            if (targetRenderer != null && gameObject.activeInHierarchy)
            {
                if (flashCoroutine != null) StopCoroutine(flashCoroutine);
                flashCoroutine = StartCoroutine(FlashRoutine());
            }

            if (currentHealth <= 0)
            {
                Die();
            }
            else if (invulnerabilityDuration > 0f)
            {
                StartInvulnerability(invulnerabilityDuration);
            }
        }

        public void Heal(int amount)
        {
            if (IsDead) return;

            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
            onHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        /// <summary>
        /// Brings the owner back to life at full health, with a short invulnerability
        /// window so it cannot die again instantly (used for the player respawn).
        /// </summary>
        public void Revive(float invulnerabilitySeconds = 2f)
        {
            currentHealth = maxHealth;
            onHealthChanged?.Invoke(currentHealth, maxHealth);
            if (invulnerabilitySeconds > 0f)
            {
                StartInvulnerability(invulnerabilitySeconds);
            }
        }

        private void Die()
        {
            onDeath?.Invoke();
            if (destroyOnDeath)
            {
                Destroy(gameObject);
            }
        }

        public void SetDestroyOnDeath(bool val) => destroyOnDeath = val;

        private IEnumerator FlashRoutine()
        {
            targetRenderer.color = damageFlashColor;
            yield return new WaitForSeconds(0.08f);
            targetRenderer.color = originalColor;
        }

        private IEnumerator InvulnerabilityRoutine(float seconds)
        {
            isInvulnerable = true;
            yield return new WaitForSeconds(seconds);
            isInvulnerable = false;
            invulnerabilityCoroutine = null;
        }

        private void StartInvulnerability(float seconds)
        {
            if (invulnerabilityCoroutine != null) StopCoroutine(invulnerabilityCoroutine);
            invulnerabilityCoroutine = StartCoroutine(InvulnerabilityRoutine(seconds));
        }
    }
}
