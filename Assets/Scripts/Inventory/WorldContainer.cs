using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class WorldContainer : MonoBehaviour, IInteractable
{
    [Header("Настройки взаимодействия")]
    public KeyCode interactKey = KeyCode.F;
    public string promptText = "Обыскать";

    [Header("Настройки контейнера в мире")]
    public string containerName = "Ящик";
    public List<Vector2Int> gridSizes = new List<Vector2Int> { new Vector2Int(6, 8) };

    [Header("Стартовый лут (для теста)")]
    public List<ItemData> startingItems = new List<ItemData>();

    public List<StoredItem> Contents { get; private set; } = new List<StoredItem>();

    private bool isInitialized;

    private void Start()
    {
        InitializeLoot();
    }

    private void OnMouseDown()
    {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        Open();
    }

    public void InitializeLoot()
    {
        if (isInitialized) return;
        isInitialized = true;

        foreach (var itemData in startingItems)
        {
            if (itemData == null) continue;
            TryAddItem(new ItemInstance(itemData));
        }
    }

    public void Interact()
    {
        Open();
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
        return $"[{interactKey}] {promptText}: {containerName}";
    }

    public void Open()
    {
        InitializeLoot();

        InventoryToggle toggle = FindAnyObjectByType<InventoryToggle>(FindObjectsInactive.Include);
        if (toggle != null)
        {
            toggle.OpenInventory();
        }

        if (ContainerManager.Instance != null)
        {
            ContainerManager.Instance.OpenContainer(this, containerName, gridSizes, ContainerSide.Left, Contents);
        }
    }

    public bool TryAddItem(ItemInstance item)
    {
        if (item == null || gridSizes == null) return false;

        for (int g = 0; g < gridSizes.Count; g++)
        {
            int cols = gridSizes[g].x;
            int rows = gridSizes[g].y;
            bool[,] occupied = BuildOccupancyMap(g, cols, rows);

            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < cols; x++)
                {
                    if (CanFit(occupied, cols, rows, x, y, item.CurrentSize))
                    {
                        Contents.Add(new StoredItem
                        {
                            item = item,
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

    private bool[,] BuildOccupancyMap(int groupIndex, int cols, int rows)
    {
        bool[,] map = new bool[cols, rows];
        foreach (var stored in Contents)
        {
            if (stored.groupIndex != groupIndex || stored.item == null) continue;
            Vector2Int size = stored.item.CurrentSize;
            for (int x = stored.gridPosition.x; x < stored.gridPosition.x + size.x; x++)
            {
                for (int y = stored.gridPosition.y; y < stored.gridPosition.y + size.y; y++)
                {
                    if (x >= 0 && x < cols && y >= 0 && y < rows)
                        map[x, y] = true;
                }
            }
        }
        return map;
    }

    private bool CanFit(bool[,] map, int cols, int rows, int startX, int startY, Vector2Int size)
    {
        if (startX < 0 || startY < 0 || startX + size.x > cols || startY + size.y > rows)
            return false;

        for (int x = startX; x < startX + size.x; x++)
        {
            for (int y = startY; y < startY + size.y; y++)
            {
                if (map[x, y]) return false;
            }
        }
        return true;
    }
}