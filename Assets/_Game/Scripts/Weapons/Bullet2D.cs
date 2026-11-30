using UnityEngine;
using Survival2D.Core;

namespace Survival2D.Weapons
{
    [RequireComponent(typeof(Collider2D))]
    public class Bullet2D : MonoBehaviour
    {
        [Header("Bullet Settings")]
        [SerializeField] private float speed = 14f;
        [SerializeField] private int damage = 25;
        [SerializeField] private float lifeTime = 3f;
        [SerializeField] private string targetTag = "Enemy";

        private void Start()
        {
            Destroy(gameObject, lifeTime);
        }

        private void Update()
        {
            // Moves forward along the local Y axis (up)
            transform.Translate(Vector3.up * (speed * Time.deltaTime), Space.Self);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.isTrigger) return;

            // Damage target if tagged appropriately or if it has health
            if (string.IsNullOrEmpty(targetTag) || other.CompareTag(targetTag))
            {
                if (other.TryGetComponent<Health>(out var health))
                {
                    health.TakeDamage(damage);
                    Destroy(gameObject);
                    return;
                }
            }

            // If it hits an obstacle/wall
            if (other.CompareTag("Obstacle") || other.gameObject.layer == LayerMask.NameToLayer("Default"))
            {
                if (!other.CompareTag("Player") && !other.CompareTag("Bullet"))
                {
                    Destroy(gameObject);
                }
            }
        }
    }
}
