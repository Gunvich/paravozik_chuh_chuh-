using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(CanvasGroup))]
public class InventoryItemUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    [Header("Визуал предмета")]
    public Image backgroundImage;
    public Image iconImage;

    public ItemInstance Instance { get; private set; }
    public SlotGroupUI CurrentGroup { get; private set; }
    public Vector2Int CurrentGridPos { get; private set; }

    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;
    private Canvas rootCanvas;

    private SlotGroupUI originGroup;
    private Vector2Int originGridPos;
    private bool originRotated;
    private SlotGroupUI hoveredGroup;
    private Vector2 grabOffset;
    private bool wasConsumed;

    public static InventoryItemUI CurrentlyDragged { get; private set; }

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();
    }

    public void Initialize(ItemInstance itemInstance, SlotGroupUI targetGroup, Vector2Int gridPos, bool registerInContents = true)
    {
        Instance = itemInstance;

        if (iconImage != null)
        {
            if (itemInstance.data != null && itemInstance.data.icon != null)
            {
                iconImage.sprite = itemInstance.data.icon;
                iconImage.color = Color.white;
            }
            else
            {
                iconImage.sprite = null;
                iconImage.color = new Color(0.25f, 0.55f, 0.85f, 0.85f);
            }
        }

        PlaceInGroup(targetGroup, gridPos, registerInContents);

        rootCanvas = GetComponentInParent<Canvas>();
        if (rootCanvas != null)
            rootCanvas = rootCanvas.rootCanvas;
    }

    public void PlaceInGroup(SlotGroupUI group, Vector2Int gridPos, bool registerInContents = true)
    {
        CurrentGroup = group;
        CurrentGridPos = gridPos;

        transform.SetParent(group.itemsLayer != null ? group.itemsLayer : group.transform, false);
        rectTransform.anchorMin = new Vector2(0f, 1f);
        rectTransform.anchorMax = new Vector2(0f, 1f);
        rectTransform.pivot = new Vector2(0f, 1f);
        rectTransform.localScale = Vector3.one;

        UpdateVisualDimensions(group.CellSize, group.Spacing);
        rectTransform.anchoredPosition = group.GetItemLocalPosition(gridPos.x, gridPos.y);

        group.PlaceItemInGrid(Instance, gridPos.x, gridPos.y);

        if (registerInContents && group.ParentWindow != null)
        {
            group.ParentWindow.RegisterStoredItem(Instance, group.GroupIndex, gridPos);
        }
    }

    public void RemoveFromCurrentSlotAndDestroy()
    {
        if (CurrentGroup != null)
        {
            CurrentGroup.RemoveItemFromGrid(Instance);
            if (CurrentGroup.ParentWindow != null)
                CurrentGroup.ParentWindow.UnregisterStoredItem(Instance);
        }
        Destroy(gameObject);
    }

    public void ConsumeDraggedItem()
    {
        wasConsumed = true;
        CurrentlyDragged = null;
        if (hoveredGroup != null)
        {
            hoveredGroup.ClearHighlights();
            hoveredGroup = null;
        }
        Destroy(gameObject);
    }

    public void UpdateVisualDimensions(float cellSize, float spacing)
    {
        Vector2Int size = Instance.CurrentSize;
        float width = size.x * cellSize + Mathf.Max(0, size.x - 1) * spacing;
        float height = size.y * cellSize + Mathf.Max(0, size.y - 1) * spacing;
        rectTransform.sizeDelta = new Vector2(width, height);

        if (iconImage != null)
        {
            RectTransform iconRt = iconImage.GetComponent<RectTransform>();
            iconRt.localEulerAngles = Instance.isRotated ? new Vector3(0f, 0f, -90f) : Vector3.zero;
            iconRt.sizeDelta = Instance.isRotated ? new Vector2(height, width) : new Vector2(width, height);
        }
    }

    private void Update()
    {
        if (CurrentlyDragged != this) return;

        bool rotatePressed = false;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            rotatePressed = true;
#else
        if (Input.GetKeyDown(KeyCode.R))
            rotatePressed = true;
#endif

        if (rotatePressed)
        {
            Instance.isRotated = !Instance.isRotated;
            float cell = originGroup != null ? originGroup.CellSize : 50f;
            float space = originGroup != null ? originGroup.Spacing : 2f;
            UpdateVisualDimensions(cell, space);

            float scale = rootCanvas != null ? rootCanvas.scaleFactor : 1f;
            float halfCell = (cell * scale) * 0.5f;
            grabOffset = new Vector2(-halfCell, halfCell);

            Vector2 mousePos = GetMousePosition();
            rectTransform.position = mousePos + grabOffset;
            UpdateHoverHighlight(mousePos);
        }
    }

    private void OnDisable()
    {
        if (CurrentlyDragged == this)
        {
            CancelDrag();
        }
    }

    public void CancelDrag()
    {
        CurrentlyDragged = null;
        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = true;
            canvasGroup.alpha = 1f;
        }

        if (hoveredGroup != null)
        {
            hoveredGroup.ClearHighlights();
            hoveredGroup = null;
        }

        Instance.isRotated = originRotated;
        if (originGroup != null)
        {
            PlaceInGroup(originGroup, originGridPos, registerInContents: true);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private Vector2 GetMousePosition()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
        return Input.mousePosition;
#endif
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;

        if (rootCanvas == null)
        {
            Canvas c = GetComponentInParent<Canvas>();
            if (c != null) rootCanvas = c.rootCanvas;
        }
        if (rootCanvas == null) return;

        wasConsumed = false;
        CurrentlyDragged = this;
        originGroup = CurrentGroup;
        originGridPos = CurrentGridPos;
        originRotated = Instance.isRotated;

        grabOffset = (Vector2)rectTransform.position - eventData.position;

        if (originGroup != null)
        {
            originGroup.RemoveItemFromGrid(Instance);
            originGroup.ClearHighlights();
            if (originGroup.ParentWindow != null)
                originGroup.ParentWindow.UnregisterStoredItem(Instance);
        }

        transform.SetParent(rootCanvas.transform, true);
        transform.SetAsLastSibling();

        canvasGroup.blocksRaycasts = false;
        canvasGroup.alpha = 0.85f;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (CurrentlyDragged != this || rootCanvas == null) return;

        rectTransform.position = eventData.position + grabOffset;
        UpdateHoverHighlight(eventData.position);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (wasConsumed || CurrentlyDragged != this) return;

        CurrentlyDragged = null;
        canvasGroup.blocksRaycasts = true;
        canvasGroup.alpha = 1f;

        if (hoveredGroup != null)
        {
            hoveredGroup.ClearHighlights();
            Vector2Int targetCoord = GetTargetGridCoord(hoveredGroup, eventData.position);

            if (hoveredGroup.CanPlaceItem(Instance, targetCoord.x, targetCoord.y))
            {
                PlaceInGroup(hoveredGroup, targetCoord, registerInContents: true);
                hoveredGroup = null;
                return;
            }
        }
        else if (!IsPointerOverAnyUI(eventData.position))
        {
            // Бросили предмет за пределы всех окон инвентаря — выбрасываем в 3D-мир
            if (ContainerManager.Instance != null)
            {
                ContainerManager.Instance.DropItemToWorld(Instance);
                Destroy(gameObject);
                return;
            }
        }

        Instance.isRotated = originRotated;
        if (originGroup != null)
        {
            PlaceInGroup(originGroup, originGridPos, registerInContents: true);
        }
        hoveredGroup = null;
    }

    private bool IsPointerOverAnyUI(Vector2 screenPos)
    {
        PointerEventData pointerData = new PointerEventData(EventSystem.current) { position = screenPos };
        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointerData, results);
        return results.Count > 0;
    }

    private void UpdateHoverHighlight(Vector2 screenPos)
    {
        SlotGroupUI groupUnderMouse = FindSlotGroupUnderPointer(screenPos);

        if (hoveredGroup != null && hoveredGroup != groupUnderMouse)
        {
            hoveredGroup.ClearHighlights();
        }

        hoveredGroup = groupUnderMouse;

        if (hoveredGroup != null)
        {
            Vector2Int coord = GetTargetGridCoord(hoveredGroup, screenPos);
            bool valid = hoveredGroup.CanPlaceItem(Instance, coord.x, coord.y);
            hoveredGroup.HighlightArea(coord.x, coord.y, Instance.CurrentSize, valid);
        }
    }

    private Vector2Int GetTargetGridCoord(SlotGroupUI group, Vector2 screenPos)
    {
        Camera cam = (rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay) ? rootCanvas.worldCamera : null;
        float scale = rootCanvas != null ? rootCanvas.scaleFactor : 1f;
        float halfCell = (group.CellSize * scale) * 0.5f;

        Vector2 topLeftCellCenter = screenPos + grabOffset + new Vector2(halfCell, -halfCell);
        return group.GetGridCoordinateFromScreenPosition(topLeftCellCenter, cam);
    }

    private SlotGroupUI FindSlotGroupUnderPointer(Vector2 screenPos)
    {
        PointerEventData pointerData = new PointerEventData(EventSystem.current) { position = screenPos };
        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointerData, results);

        foreach (var res in results)
        {
            SlotGroupUI group = res.gameObject.GetComponentInParent<SlotGroupUI>();
            if (group != null)
                return group;
        }
        return null;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Right)
        {
            ItemContextMenu menu = FindFirstObjectByType<ItemContextMenu>(FindObjectsInactive.Include);
            if (menu != null)
            {
                menu.ShowForGridItem(eventData.position, this);
            }
        }
    }
}