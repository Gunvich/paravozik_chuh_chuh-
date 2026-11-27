using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class EquipmentSlotUI : MonoBehaviour, IPointerClickHandler, IDropHandler
{
    [Header("Настройки слота")]
    public EquipmentType slotType;

    [Header("Иконка предмета (дочерний объект)")]
    public Image iconImage;

    [Header("Ссылка на контекстное меню")]
    public ItemContextMenu contextMenu;

    [Header("Стартовый предмет (для теста)")]
    public ItemData startingItem;

    public ItemInstance CurrentItem { get; private set; }
    public bool HasItem => CurrentItem != null && CurrentItem.data != null;

    private bool skipStartingItem;

    private void Start()
    {
        if (!skipStartingItem && startingItem != null && CurrentItem == null)
        {
            EquipItem(new ItemInstance(startingItem));
        }
        else
        {
            RefreshVisual();
        }
    }

    public void ClearSlotWithoutStartingItem()
    {
        skipStartingItem = true;
        if (ContainerManager.Instance != null && CurrentItem != null)
        {
            ContainerManager.Instance.CloseContainer(CurrentItem);
        }
        CurrentItem = null;
        RefreshVisual();
    }

    public bool CanEquip(ItemInstance item)
    {
        if (item == null || item.data == null) return false;
        return item.data.isEquippable && item.data.equipSlotType == slotType;
    }

    public bool EquipItem(ItemInstance item)
    {
        if (!CanEquip(item)) return false;

        skipStartingItem = true;
        CurrentItem = item;
        CurrentItem.isRotated = false;
        RefreshVisual();
        return true;
    }

    public ItemInstance UnequipItem()
    {
        if (!HasItem) return null;

        if (ContainerManager.Instance != null)
        {
            ContainerManager.Instance.CloseContainer(CurrentItem);
        }

        ItemInstance removed = CurrentItem;
        CurrentItem = null;
        RefreshVisual();
        return removed;
    }

    public void RefreshVisual()
    {
        if (iconImage == null) return;

        if (HasItem)
        {
            iconImage.sprite = CurrentItem.data.icon;
            iconImage.color = CurrentItem.data.icon != null ? Color.white : new Color(0.3f, 0.7f, 0.4f, 0.85f);
            iconImage.enabled = true;
        }
        else
        {
            iconImage.sprite = null;
            iconImage.enabled = false;
        }
    }

    public void OnDrop(PointerEventData eventData)
    {
        InventoryItemUI draggedUI = InventoryItemUI.CurrentlyDragged;
        if (draggedUI == null || draggedUI.Instance == null) return;

        if (!HasItem && CanEquip(draggedUI.Instance))
        {
            ItemInstance itemToEquip = draggedUI.Instance;
            draggedUI.ConsumeDraggedItem();
            EquipItem(itemToEquip);
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Right)
        {
            if (!HasItem || contextMenu == null) return;

            contextMenu.ShowForEquipped(eventData.position, this);
        }
    }
}