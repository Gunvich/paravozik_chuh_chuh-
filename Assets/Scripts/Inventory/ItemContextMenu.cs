using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ItemContextMenu : MonoBehaviour
{
    [Header("Кнопки меню")]
    public Button equipUnequipButton;
    public TextMeshProUGUI equipUnequipText;

    public Button openInventoryButton;
    public Button dropButton;
    public Button infoButton;

    private bool isCurrentlyEquipped;
    private EquipmentSlotUI sourceEquipSlot;
    private InventoryItemUI sourceGridItemUI;
    private ItemInstance targetItem;

    private RectTransform rectTransform;
    private int openedFrame = -1;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();

        if (equipUnequipButton != null)
            equipUnequipButton.onClick.AddListener(OnEquipUnequipClicked);

        if (openInventoryButton != null)
            openInventoryButton.onClick.AddListener(OnOpenInventoryClicked);

        if (dropButton != null)
            dropButton.onClick.AddListener(OnDropClicked);

        if (infoButton != null)
            infoButton.onClick.AddListener(OnInfoClicked);

        Hide();
    }

    private void Update()
    {
        if (Time.frameCount == openedFrame) return;

        if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(rectTransform, Input.mousePosition))
            {
                Hide();
            }
        }
    }

    private void OnDisable()
    {
        sourceEquipSlot = null;
        sourceGridItemUI = null;
        targetItem = null;
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    public void ShowForEquipped(Vector2 mousePosition, EquipmentSlotUI equipSlot)
    {
        if (equipSlot == null || !equipSlot.HasItem) return;

        isCurrentlyEquipped = true;
        sourceEquipSlot = equipSlot;
        sourceGridItemUI = null;
        targetItem = equipSlot.CurrentItem;

        OpenMenuInternal(mousePosition);
    }

    public void ShowForGridItem(Vector2 mousePosition, InventoryItemUI gridItemUI)
    {
        if (gridItemUI == null || gridItemUI.Instance == null || gridItemUI.Instance.data == null) return;

        isCurrentlyEquipped = false;
        sourceEquipSlot = null;
        sourceGridItemUI = gridItemUI;
        targetItem = gridItemUI.Instance;

        OpenMenuInternal(mousePosition);
    }

    private void OpenMenuInternal(Vector2 mousePosition)
    {
        openedFrame = Time.frameCount;

        bool canEquip = targetItem != null && targetItem.data != null && targetItem.data.isEquippable;
        bool hasContainer = targetItem != null && targetItem.data != null && targetItem.data.isContainer;

        if (equipUnequipButton != null)
        {
            equipUnequipButton.gameObject.SetActive(canEquip);
            if (canEquip && equipUnequipText != null)
            {
                equipUnequipText.text = isCurrentlyEquipped ? "Снять" : "Одеть";
            }
        }

        if (openInventoryButton != null)
        {
            openInventoryButton.gameObject.SetActive(hasContainer);
        }

        if (dropButton != null)
        {
            dropButton.gameObject.SetActive(true);
        }

        if (infoButton != null)
        {
            infoButton.gameObject.SetActive(true);
        }

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        transform.position = mousePosition;

        LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
    }

    public void Hide()
    {
        gameObject.SetActive(false);
        sourceEquipSlot = null;
        sourceGridItemUI = null;
        targetItem = null;
    }

    private void OnEquipUnequipClicked()
    {
        if (ContainerManager.Instance == null || targetItem == null || targetItem.data == null)
        {
            Hide();
            return;
        }

        if (isCurrentlyEquipped && sourceEquipSlot != null)
        {
            ItemInstance item = sourceEquipSlot.CurrentItem;
            if (ContainerManager.Instance.TryPlaceItemInAnyOpenContainer(item))
            {
                sourceEquipSlot.UnequipItem();
            }
            else
            {
                Debug.Log("Нет свободного места в открытых контейнерах, чтобы снять предмет!");
            }
        }
        else if (!isCurrentlyEquipped && sourceGridItemUI != null)
        {
            EquipmentSlotUI targetSlot = ContainerManager.Instance.GetEquipmentSlot(targetItem.data.equipSlotType);
            if (targetSlot != null && !targetSlot.HasItem)
            {
                ItemInstance itemToEquip = sourceGridItemUI.Instance;
                sourceGridItemUI.RemoveFromCurrentSlotAndDestroy();
                targetSlot.EquipItem(itemToEquip);
            }
            else
            {
                Debug.Log("Слот экипировки уже занят или не найден!");
            }
        }

        Hide();
    }

    private void OnOpenInventoryClicked()
    {
        if (ContainerManager.Instance != null && targetItem != null)
        {
            ContainerManager.Instance.OpenItemContainer(targetItem, ContainerSide.Right);
        }
        Hide();
    }

    private void OnDropClicked()
    {
        if (ContainerManager.Instance != null && targetItem != null)
        {
            ItemInstance itemToDrop = targetItem;

            if (isCurrentlyEquipped && sourceEquipSlot != null)
            {
                sourceEquipSlot.UnequipItem();
            }
            else if (!isCurrentlyEquipped && sourceGridItemUI != null)
            {
                sourceGridItemUI.RemoveFromCurrentSlotAndDestroy();
            }

            ContainerManager.Instance.DropItemToWorld(itemToDrop);
        }
        Hide();
    }

    private void OnInfoClicked()
    {
        if (targetItem != null && targetItem.data != null)
        {
            Debug.Log($"Инфо: {targetItem.data.itemName} | Размер: {targetItem.data.size.x}x{targetItem.data.size.y} | {targetItem.data.description}");
        }
        Hide();
    }
}