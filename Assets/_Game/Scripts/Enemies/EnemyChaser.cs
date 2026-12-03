using UnityEngine;
using Survival2D.Core;

namespace Survival2D.Enemies
{
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class EnemyChaser : MonoBehaviour
    {
        [Header("Movement Settings")]
        [SerializeField] private float moveSpeed = 3.2f;

        [Header("Attack Settings")]
        [SerializeField] private int contactDamage = 2;
        [SerializeField] private float attackCooldown = 1.15f;

        [Header("Score on Death")]
        [SerializeField] private int scoreValue = 100;

        private Rigidbody2D rb;
        private Transform playerTarget;
        private float nextAttackTime;
        private Health health;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            health = GetComponent<Health>();
        }

        private void Start()
        {
            FindPlayer();
            if (health != null)
            {
                health.onDeath.AddListener(OnDeath);
            }
        }

        private void FindPlayer()
        {
            var playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                playerTarget = playerObj.transform;
            }
        }

        private void FixedUpdate()
        {
            if (playerTarget == null)
            {
                FindPlayer();
                return;
            }

            Vector2 direction = (playerTarget.position - transform.position);
            if (direction.sqrMagnitude > 0.05f)
            {
                direction.Normalize();
                rb.linearVelocity = direction * moveSpeed;

                // Rotate towards player
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
            else
            {
                rb.linearVelocity = Vector2.zero;
            }
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            TryDamageTarget(collision.gameObject);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryDamageTarget(other.gameObject);
        }

        private void TryDamageTarget(GameObject target)
        {
            if (Time.time < nextAttackTime) return;

            if (target.CompareTag("Player") && target.TryGetComponent<Health>(out var playerHealth))
            {
                playerHealth.TakeDamage(contactDamage);
                nextAttackTime = Time.time + attackCooldown;
            }
        }

        private void OnDeath()
        {
            GameManager.Instance?.AddScore(scoreValue);
            Survival2D.World.LootDropPickup.SpawnZen(transform.position, Random.Range(12, 26));
        }
    }
}
