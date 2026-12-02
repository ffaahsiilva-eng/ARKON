using UnityEngine;
using UnityEngine.EventSystems;

namespace Survival2D.Inventory
{
    /// <summary>
    /// Reusable drag-and-drop + hover + right-click handler attached to both InventorySlot and EquipmentSlot.
    /// </summary>
    public class DragDropHandler : MonoBehaviour,
        IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private InventoryUIController controller;
        private bool isEquipSlot;
        private int bagIndex;
        private EquipSlotType equipType;
        private bool isDragging;

        public void InitBagSlot(InventoryUIController ctrl, int index)
        {
            controller = ctrl;
            isEquipSlot = false;
            bagIndex = index;
        }

        public void InitEquipSlot(InventoryUIController ctrl, EquipSlotType slotType)
        {
            controller = ctrl;
            isEquipSlot = true;
            equipType = slotType;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (controller == null) return;
            if (isEquipSlot) controller.OnHoverEquipSlot(equipType);
            else controller.OnHoverBagSlot(bagIndex);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            controller?.OnHoverExit();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (controller == null || isDragging) return;
            if (eventData.button == PointerEventData.InputButton.Right)
            {
                if (isEquipSlot) controller.OnRightClickEquipSlot(equipType, eventData.position);
                else controller.OnRightClickBagSlot(bagIndex, eventData.position);
            }
            else if (eventData.button == PointerEventData.InputButton.Left)
            {
                if (isEquipSlot) controller.OnSelectEquipSlot(equipType);
                else controller.OnSelectBagSlot(bagIndex);
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (controller == null || eventData.button != PointerEventData.InputButton.Left) return;
            if (controller.TryBeginDrag(isEquipSlot, bagIndex, equipType, eventData.position))
            {
                isDragging = true;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!isDragging || controller == null) return;
            controller.UpdateDrag(eventData.position);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!isDragging || controller == null) return;
            isDragging = false;
            controller.EndDrag(eventData.position);
        }
    }
}
