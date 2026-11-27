using UnityEngine;
using UnityEngine.EventSystems;

public class WorldItem : MonoBehaviour, IInteractable
{
    [Header("Настройки взаимодействия")]
    public KeyCode interactKey = KeyCode.F;
    public string promptText = "Подобрать";

    [Header("Данные предмета (для спавна на сцене вручную)")]
    public ItemData itemData;

    public ItemInstance Instance { get; private set; }

    private void Start()
    {
        if (Instance == null && itemData != null)
        {
            Instance = new ItemInstance(itemData);
        }
    }

    public void Initialize(ItemInstance itemInstance)
    {
        Instance = itemInstance;
        itemData = itemInstance != null ? itemInstance.data : null;
        if (itemData != null)
        {
            gameObject.name = $"WorldItem_{itemData.itemName}";
        }
    }

    private void OnMouseDown()
    {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        TryPickUp();
    }

    public void Interact()
    {
        TryPickUp();
    }

    public void StopInteract()
    {
    }

    public KeyCode GetKey()
    {
        return interactKey;
    }

    public string GetInteractPrompt()
    {
        string nameToDisplay = (Instance != null && Instance.data != null)
            ? Instance.data.itemName
            : (itemData != null ? itemData.itemName : "Предмет");

        return $"[{interactKey}] {promptText}: {nameToDisplay}";
    }

    public void TryPickUp()
    {
        if (Instance == null && itemData != null)
        {
            Instance = new ItemInstance(itemData);
        }

        if (Instance == null || ContainerManager.Instance == null) return;

        if (ContainerManager.Instance.TryStorePickedUpItem(Instance))
        {
            Destroy(gameObject);
        }
        else
        {
            Debug.Log($"Нет свободного места в инвентаре для: {Instance.data?.itemName}");
        }
    }
}