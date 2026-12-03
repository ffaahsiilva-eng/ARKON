using UnityEngine;

namespace Survival2D.UI
{
    /// <summary>
    /// Compatibility bridge preserving ArkonInventoryWindow.IsSwordEquipped for SwordAttack
    /// while delegating the full MMORPG inventory UI to Survival2D.Inventory.InventoryUIController.
    /// </summary>
    public class ArkonInventoryWindow : MonoBehaviour
    {
        public static bool IsSwordEquipped { get; private set; } = true;
        public static bool IsShieldEquipped { get; private set; } = true;

        public static void SetSwordEquippedState(bool equipped)
        {
            IsSwordEquipped = equipped;
        }

        public static void SetShieldEquippedState(bool equipped)
        {
            IsShieldEquipped = equipped;
        }
    }
}
