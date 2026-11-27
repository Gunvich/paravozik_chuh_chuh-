using System.Collections.Generic;
using UnityEngine;

public enum ContainerSide
{
    Left,
    Right
}

public class ContainerManager : MonoBehaviour
{
    public static ContainerManager Instance { get; private set; }

    [Header("Префаб окна контейнера")]
    public GameObject containerWindowPrefab;

    [Header("Префаб предмета в UI")]
    public GameObject inventoryItemPrefab;

    [Header("Зоны для спавна окон")]
    public Transform leftContainersParent;
    public Transform rightContainersParent;

    [Header("Слоты экипировки игрока")]
    public List<EquipmentSlotUI> equipmentSlots = new List<EquipmentSlotUI>();

    [Header("Выброс предметов в 3D-мир")]
    public Transform dropOrigin;
    public float dropForwardDistance = 1.5f;
    public GameObject fallbackWorldItemPrefab;

    private Dictionary<object, ContainerWindowUI> openWindows = new Dictionary<object, ContainerWindowUI>();
    private ContainerWindowUI currentLeftWindow;

    private void Awake()
    {
        Instance = this;
    }

    public ContainerWindowUI OpenItemContainer(ItemInstance containerItem, ContainerSide side = ContainerSide.Right)
    {
        if (containerItem == null || containerItem.data == null || !containerItem.data.isContainer)
            return null;

        return OpenContainer(
            containerItem,
            containerItem.data.itemName,
            containerItem.data.containerGroups,
            side,
            containerItem.contents
        );
    }

    public ContainerWindowUI OpenContainer(object sourceKey, string title, List<Vector2Int> groupSizes, ContainerSide side, List<StoredItem> contents = null)
    {
        if (sourceKey == null || containerWindowPrefab == null) return null;

        Transform targetParent = (side == ContainerSide.Right) ? rightContainersParent : leftContainersParent;
        if (targetParent == null) return null;

        if (openWindows.TryGetValue(sourceKey, out ContainerWindowUI existingWindow))
        {
            if (existingWindow != null)
            {
                if (side == ContainerSide.Right)
                    existingWindow.transform.SetAsLastSibling();
                return existingWindow;
            }
            openWindows.Remove(sourceKey);
        }

        if (side == ContainerSide.Left && currentLeftWindow != null)
        {
            currentLeftWindow.CloseWindow();
            currentLeftWindow = null;
        }

        GameObject windowObj = Instantiate(containerWindowPrefab, targetParent);
        ContainerWindowUI windowUI = windowObj.GetComponent<ContainerWindowUI>();
        RectTransform rt = windowObj.GetComponent<RectTransform>();

        if (side == ContainerSide.Left)
        {
            currentLeftWindow = windowUI;
            windowUI.Setup(string.Empty, groupSizes, sourceKey, OnWindowClosed, draggable: false, showHeader: false, contents: contents);

            RectTransform parentRect = targetParent.GetComponent<RectTransform>();
            float availableWidth = parentRect.rect.width - 20f;
            windowUI.FitToWidth(availableWidth);

            UnityEngine.UI.ScrollRect scrollRect = targetParent.GetComponentInParent<UnityEngine.UI.ScrollRect>();
            if (scrollRect != null)
                scrollRect.verticalNormalizedPosition = 1f;
        }
        else
        {
            int sideCount = 0;
            foreach (var win in openWindows.Values)
            {
                if (win != null && win.transform.parent == targetParent)
                    sideCount++;
            }

            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(20f + sideCount * 30f, -20f - sideCount * 30f);

            windowUI.Setup(title, groupSizes, sourceKey, OnWindowClosed, draggable: true, showHeader: true, contents: contents);
        }

        openWindows.Add(sourceKey, windowUI);

        if (contents != null && inventoryItemPrefab != null)
        {
            foreach (var stored in contents)
            {
                if (stored.item == null) continue;
                SlotGroupUI group = windowUI.GetGroup(stored.groupIndex);
                if (group != null)
                {
                    GameObject itemObj = Instantiate(inventoryItemPrefab);
                    InventoryItemUI itemUI = itemObj.GetComponent<InventoryItemUI>();
                    itemUI.Initialize(stored.item, group, stored.gridPosition, registerInContents: false);
                }
            }
        }

        return windowUI;
    }

    public bool TryPlaceItemInAnyOpenContainer(ItemInstance item)
    {
        if (item == null) return false;

        foreach (var win in openWindows.Values)
        {
            if (win == null) continue;
            if (win.IsItemSelfOrChild(item)) continue;

            if (TrySpawnItemInWindow(win, item))
                return true;
        }
        return false;
    }

    public bool TryStorePickedUpItem(ItemInstance item)
    {
        if (item == null || item.data == null) return false;

        // 1. Если это экипировка и слот свободен — надеваем сразу
        if (item.data.isEquippable)
        {
            EquipmentSlotUI slot = GetEquipmentSlot(item.data.equipSlotType);
            if (slot != null && !slot.HasItem && slot.EquipItem(item))
                return true;
        }

        // 2. Если есть открытые окна контейнеров — кладём туда
        if (TryPlaceItemInAnyOpenContainer(item))
            return true;

        // 3. Иначе проверяем все надетые контейнеры (рюкзак, куртка, штаны), даже если их окна закрыты
        foreach (var slot in equipmentSlots)
        {
            if (slot == null || !slot.HasItem) continue;
            ItemInstance equippedContainer = slot.CurrentItem;
            if (!equippedContainer.data.isContainer) continue;

            if (TryAddItemToHiddenContainer(equippedContainer, item))
                return true;
        }

        return false;
    }

    private bool TryAddItemToHiddenContainer(ItemInstance containerItem, ItemInstance itemToAdd)
    {
        var groups = containerItem.data.containerGroups;
        if (groups == null) return false;

        for (int g = 0; g < groups.Count; g++)
        {
            int cols = groups[g].x;
            int rows = groups[g].y;
            bool[,] occupied = new bool[cols, rows];

            foreach (var stored in containerItem.contents)
            {
                if (stored.groupIndex != g || stored.item == null) continue;
                Vector2Int s = stored.item.CurrentSize;
                for (int x = stored.gridPosition.x; x < stored.gridPosition.x + s.x; x++)
                {
                    for (int y = stored.gridPosition.y; y < stored.gridPosition.y + s.y; y++)
                    {
                        if (x >= 0 && x < cols && y >= 0 && y < rows)
                            occupied[x, y] = true;
                    }
                }
            }

            Vector2Int itemSize = itemToAdd.CurrentSize;
            for (int y = 0; y <= rows - itemSize.y; y++)
            {
                for (int x = 0; x <= cols - itemSize.x; x++)
                {
                    bool free = true;
                    for (int ix = x; ix < x + itemSize.x && free; ix++)
                    {
                        for (int iy = y; iy < y + itemSize.y; iy++)
                        {
                            if (occupied[ix, iy])
                            {
                                free = false;
                                break;
                            }
                        }
                    }

                    if (free)
                    {
                        containerItem.contents.Add(new StoredItem
                        {
                            item = itemToAdd,
                            groupIndex = g,
                            gridPosition = new Vector2Int(x, y)
                        });
                        return true;
                    }
                }
            }
        }
        return false;
    }

    public void DropItemToWorld(ItemInstance item)
    {
        if (item == null || item.data == null) return;

        // Если выбросили контейнер, окно которого было открыто — закрываем его
        CloseContainer(item);

        Transform origin = dropOrigin != null ? dropOrigin : (Camera.main != null ? Camera.main.transform : null);
        Vector3 spawnPos = origin != null
            ? origin.position + origin.forward * dropForwardDistance
            : Vector3.zero;
        Quaternion spawnRot = origin != null ? Quaternion.Euler(0f, origin.eulerAngles.y, 0f) : Quaternion.identity;

        GameObject spawnedObj = null;
        if (item.data.worldPrefab != null)
        {
            spawnedObj = Instantiate(item.data.worldPrefab, spawnPos, spawnRot);
        }
        else if (fallbackWorldItemPrefab != null)
        {
            spawnedObj = Instantiate(fallbackWorldItemPrefab, spawnPos, spawnRot);
        }
        else
        {
            // Автоматический 3D-куб-заглушка, если ни у предмета, ни у менеджера ещё нет 3D-модели
            spawnedObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spawnedObj.transform.SetPositionAndRotation(spawnPos, spawnRot);
            spawnedObj.transform.localScale = new Vector3(
                0.25f * Mathf.Max(1, item.data.size.x),
                0.2f,
                0.25f * Mathf.Max(1, item.data.size.y)
            );
            Rigidbody rb = spawnedObj.AddComponent<Rigidbody>();
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        }

        WorldItem worldItem = spawnedObj.GetComponent<WorldItem>();
        if (worldItem == null)
        {
            worldItem = spawnedObj.AddComponent<WorldItem>();
        }
        worldItem.Initialize(item);
    }

    public bool TrySpawnItemInWindow(ContainerWindowUI window, ItemInstance item)
    {
        if (window == null || inventoryItemPrefab == null || item == null) return false;

        SlotGroupUI[] groups = window.GetComponentsInChildren<SlotGroupUI>();
        foreach (var group in groups)
        {
            for (int y = 0; y < group.Rows; y++)
            {
                for (int x = 0; x < group.Columns; x++)
                {
                    if (group.CanPlaceItem(item, x, y))
                    {
                        GameObject itemObj = Instantiate(inventoryItemPrefab);
                        InventoryItemUI itemUI = itemObj.GetComponent<InventoryItemUI>();
                        itemUI.Initialize(item, group, new Vector2Int(x, y), registerInContents: true);
                        return true;
                    }
                }
            }
        }
        return false;
    }

    public EquipmentSlotUI GetEquipmentSlot(EquipmentType type)
    {
        foreach (var slot in equipmentSlots)
        {
            if (slot != null && slot.slotType == type)
                return slot;
        }
        return null;
    }

    public void CloseContainer(object sourceKey)
    {
        if (sourceKey != null && openWindows.TryGetValue(sourceKey, out ContainerWindowUI window))
        {
            if (window != null)
                window.CloseWindow();
            else
                openWindows.Remove(sourceKey);
        }
    }

    public void CloseLeftContainer()
    {
        if (currentLeftWindow != null)
        {
            currentLeftWindow.CloseWindow();
            currentLeftWindow = null;
        }
    }

    public void CloseAllContainers()
    {
        List<ContainerWindowUI> windowsToClose = new List<ContainerWindowUI>(openWindows.Values);
        openWindows.Clear();
        currentLeftWindow = null;

        foreach (var win in windowsToClose)
        {
            if (win != null)
                win.CloseWindow();
        }
    }

    private void OnWindowClosed(object sourceKey)
    {
        if (sourceKey != null && openWindows.TryGetValue(sourceKey, out ContainerWindowUI win))
        {
            if (win == currentLeftWindow)
                currentLeftWindow = null;

            openWindows.Remove(sourceKey);
        }
    }
}