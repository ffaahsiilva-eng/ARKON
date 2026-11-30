using UnityEngine;
using UnityEngine.InputSystem;

namespace Survival2D.Player
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController2D : MonoBehaviour
    {
        [Header("Movement Settings")]
        [SerializeField] private float moveSpeed = 5.5f;
        [SerializeField] private bool rotateTowardsMouse = true;

        private Rigidbody2D rb;
        private Camera mainCamera;
        private Vector2 moveInput;
        private Vector2 mouseScreenPosition;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            mainCamera = Camera.main;
        }

        private void Update()
        {
            ReadInput();
        }

        private void FixedUpdate()
        {
            Move();
            if (rotateTowardsMouse)
            {
                RotateTowardsMouse();
            }
        }

        private void ReadInput()
        {
            Vector2 input = Vector2.zero;

            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) input.y += 1f;
                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) input.y -= 1f;
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) input.x -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) input.x += 1f;
            }

            if (Gamepad.current != null && input == Vector2.zero)
            {
                input = Gamepad.current.leftStick.ReadValue();
            }

            moveInput = input.normalized;

            if (Mouse.current != null)
            {
                mouseScreenPosition = Mouse.current.position.ReadValue();
            }
        }

        private void Move()
        {
            // Unity 6 linearVelocity API
            rb.linearVelocity = moveInput * moveSpeed;
        }

        private void RotateTowardsMouse()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
                if (mainCamera == null) return;
            }

            Vector3 mouseWorldPos = mainCamera.ScreenToWorldPoint(new Vector3(mouseScreenPosition.x, mouseScreenPosition.y, -mainCamera.transform.position.z));
            Vector2 direction = (mouseWorldPos - transform.position);

            if (direction.sqrMagnitude > 0.01f)
            {
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        public Vector2 MoveInput => moveInput;
    }
}
