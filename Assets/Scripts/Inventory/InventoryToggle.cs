using UnityEngine;

public class InventoryToggle : MonoBehaviour
{
    public GameObject inventoryWindow;

    [Header("Управление камерой и курсором (опционально)")]
    public MouseLook mouseLook;

    private void Start()
    {
        if (mouseLook == null)
        {
            mouseLook = FindAnyObjectByType<MouseLook>();
        }

        CloseInventory();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.E))
        {
            ToggleInventory();
        }
        else if (Input.GetKeyDown(KeyCode.Escape) && inventoryWindow != null && inventoryWindow.activeSelf)
        {
            CloseInventory();
        }
    }

    public void ToggleInventory()
    {
        if (inventoryWindow == null) return;

        if (inventoryWindow.activeSelf)
        {
            CloseInventory();
        }
        else
        {
            OpenInventory();
        }
    }

    public void OpenInventory()
    {
        if (inventoryWindow == null) return;

        inventoryWindow.SetActive(true);
        SetPlayerControlState(inventoryOpen: true);
    }

    public void CloseInventory()
    {
        if (InventoryItemUI.CurrentlyDragged != null)
        {
            InventoryItemUI.CurrentlyDragged.CancelDrag();
        }

        if (inventoryWindow != null)
        {
            inventoryWindow.SetActive(false);
        }

        if (ContainerManager.Instance != null)
        {
            ContainerManager.Instance.CloseAllContainers();
        }

        SetPlayerControlState(inventoryOpen: false);
    }

    private void SetPlayerControlState(bool inventoryOpen)
    {
        if (mouseLook != null)
        {
            mouseLook.isRotation = !inventoryOpen;
            Cursor.visible = inventoryOpen;
            Cursor.lockState = inventoryOpen ? CursorLockMode.None : CursorLockMode.Locked;
        }
        else
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }
    }
}