using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SlotGroupUI : MonoBehaviour
{
    public GridLayoutGroup gridLayout;
    public Transform itemsLayer;
    public GameObject gridSlotPrefab;

    public int Columns { get; private set; }
    public int Rows { get; private set; }
    public int GroupIndex { get; private set; }
    public ContainerWindowUI ParentWindow { get; private set; }

    private GridSlotGenerator[,] slotViews;
    private ItemInstance[,] occupiedGrid;
    private List<GridSlotGenerator> highlightedSlots = new List<GridSlotGenerator>();

    public float CellSize => gridLayout != null ? gridLayout.cellSize.x : 50f;
    public float Spacing => gridLayout != null ? gridLayout.spacing.x : 2f;

    public void BuildGroup(int columns, int rows, int groupIndex = 0, ContainerWindowUI parentWindow = null)
    {
        Columns = columns;
        Rows = rows;
        GroupIndex = groupIndex;
        ParentWindow = parentWindow;

        slotViews = new GridSlotGenerator[columns, rows];
        occupiedGrid = new ItemInstance[columns, rows];

        gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        gridLayout.constraintCount = Mathf.Max(1, columns);

        for (int i = gridLayout.transform.childCount - 1; i >= 0; i--)
        {
            Transform child = gridLayout.transform.GetChild(i);
            if (child != itemsLayer)
            {
                Destroy(child.gameObject);
            }
        }

        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < columns; x++)
            {
                GameObject slotObj = Instantiate(gridSlotPrefab, gridLayout.transform);
                GridSlotGenerator slot = slotObj.GetComponent<GridSlotGenerator>();
                if (slot != null)
                {
                    slot.Init(this, x, y);
                    slotViews[x, y] = slot;
                }
            }
        }

        if (itemsLayer != null)
        {
            itemsLayer.SetAsLastSibling();
        }
    }

    public bool CanPlaceItem(ItemInstance item, int startX, int startY, ItemInstance ignoredItem = null)
    {
        if (item == null) return false;

        // Запрещаем класть контейнер внутрь самого себя (или вложенного в него контейнера)
        if (ParentWindow != null && ParentWindow.IsItemSelfOrChild(item))
            return false;

        Vector2Int size = item.CurrentSize;

        if (startX < 0 || startY < 0 || startX + size.x > Columns || startY + size.y > Rows)
            return false;

        for (int x = startX; x < startX + size.x; x++)
        {
            for (int y = startY; y < startY + size.y; y++)
            {
                ItemInstance occupant = occupiedGrid[x, y];
                if (occupant != null && occupant != ignoredItem)
                    return false;
            }
        }

        return true;
    }

    public void PlaceItemInGrid(ItemInstance item, int startX, int startY)
    {
        Vector2Int size = item.CurrentSize;
        for (int x = startX; x < startX + size.x; x++)
        {
            for (int y = startY; y < startY + size.y; y++)
            {
                occupiedGrid[x, y] = item;
            }
        }
    }

    public void RemoveItemFromGrid(ItemInstance item)
    {
        if (item == null) return;
        for (int x = 0; x < Columns; x++)
        {
            for (int y = 0; y < Rows; y++)
            {
                if (occupiedGrid[x, y] == item)
                    occupiedGrid[x, y] = null;
            }
        }
    }

    public void HighlightArea(int startX, int startY, Vector2Int size, bool isValid)
    {
        ClearHighlights();

        for (int x = startX; x < startX + size.x; x++)
        {
            for (int y = startY; y < startY + size.y; y++)
            {
                if (x >= 0 && x < Columns && y >= 0 && y < Rows && slotViews[x, y] != null)
                {
                    slotViews[x, y].SetHighlight(isValid);
                    highlightedSlots.Add(slotViews[x, y]);
                }
            }
        }
    }

    public void ClearHighlights()
    {
        foreach (var slot in highlightedSlots)
        {
            if (slot != null)
                slot.ResetHighlight();
        }
        highlightedSlots.Clear();
    }

    public Vector2 GetItemLocalPosition(int startX, int startY)
    {
        float padLeft = gridLayout != null ? gridLayout.padding.left : 0f;
        float padTop = gridLayout != null ? gridLayout.padding.top : 0f;
        float step = CellSize + Spacing;

        return new Vector2(padLeft + startX * step, -(padTop + startY * step));
    }

    public Vector2Int GetGridCoordinateFromScreenPosition(Vector2 screenPosition, Camera uiCamera = null)
    {
        RectTransform rt = gridLayout.GetComponent<RectTransform>();
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPosition, uiCamera, out Vector2 localPoint);

        float padLeft = gridLayout != null ? gridLayout.padding.left : 0f;
        float padTop = gridLayout != null ? gridLayout.padding.top : 0f;
        float step = CellSize + Spacing;

        float fromLeft = (localPoint.x - rt.rect.xMin) - padLeft;
        float fromTop = (rt.rect.yMax - localPoint.y) - padTop;

        int x = Mathf.FloorToInt(fromLeft / step);
        int y = Mathf.FloorToInt(fromTop / step);

        return new Vector2Int(x, y);
    }
}