using UnityEngine;
using UnityEngine.InputSystem;

namespace Survival2D.Weapons
{
    public class Shooter : MonoBehaviour
    {
        [Header("Weapon Config")]
        [SerializeField] private GameObject bulletPrefab;
        [SerializeField] private Transform firePoint;
        [SerializeField] private float fireRate = 0.2f;
        [SerializeField] private bool isAutomatic = true;

        private float nextFireTime;

        private void Update()
        {
            HandleShooting();
        }

        private void HandleShooting()
        {
            if (bulletPrefab == null) return;

            bool isShooting = false;

            if (Mouse.current != null)
            {
                isShooting = isAutomatic ? Mouse.current.leftButton.isPressed : Mouse.current.leftButton.wasPressedThisFrame;
            }

            if (!isShooting && Keyboard.current != null)
            {
                isShooting = isAutomatic ? Keyboard.current.spaceKey.isPressed : Keyboard.current.spaceKey.wasPressedThisFrame;
            }

            if (!isShooting && Gamepad.current != null)
            {
                isShooting = isAutomatic ? Gamepad.current.rightTrigger.isPressed : Gamepad.current.rightTrigger.wasPressedThisFrame;
            }

            if (isShooting && Time.time >= nextFireTime)
            {
                Shoot();
                nextFireTime = Time.time + fireRate;
            }
        }

        private void Shoot()
        {
            Transform spawnPoint = firePoint != null ? firePoint : transform;
            Instantiate(bulletPrefab, spawnPoint.position, transform.rotation);
        }

        public void SetBulletPrefab(GameObject prefab)
        {
            bulletPrefab = prefab;
        }

        public void SetFirePoint(Transform point)
        {
            firePoint = point;
        }
    }
}
