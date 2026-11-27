using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public class ContainerWindowUI : MonoBehaviour, IDragHandler, IBeginDragHandler, IPointerDownHandler
{
    [Header("Элементы окна")]
    public GameObject headerObject;
    public TextMeshProUGUI titleText;
    public Button closeButton;
    public Transform groupsContainer;
    public GameObject slotGroupPrefab;

    public object OwnerKey { get; private set; }
    public List<StoredItem> BoundContents { get; private set; }

    private RectTransform rectTransform;
    private Canvas parentCanvas;
    private System.Action<object> onCloseCallback;
    private bool isDraggable = true;
    private List<SlotGroupUI> spawnedGroups = new List<SlotGroupUI>();

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        parentCanvas = GetComponentInParent<Canvas>();

        if (closeButton != null)
            closeButton.onClick.AddListener(CloseWindow);
    }

    public void Setup(string containerName, List<Vector2Int> groupSizes, object sourceKey, System.Action<object> onClosed, bool draggable = true, bool showHeader = true, List<StoredItem> contents = null)
    {
        OwnerKey = sourceKey;
        onCloseCallback = onClosed;
        isDraggable = draggable;
        BoundContents = contents;

        if (headerObject != null)
            headerObject.SetActive(showHeader);

        if (titleText != null)
            titleText.text = containerName;

        for (int i = groupsContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(groupsContainer.GetChild(i).gameObject);
        }

        spawnedGroups.Clear();

        for (int i = 0; i < groupSizes.Count; i++)
        {
            GameObject groupObj = Instantiate(slotGroupPrefab, groupsContainer);
            SlotGroupUI groupUI = groupObj.GetComponent<SlotGroupUI>();
            groupUI.BuildGroup(groupSizes[i].x, groupSizes[i].y, i, this);
            spawnedGroups.Add(groupUI);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
    }

    public SlotGroupUI GetGroup(int groupIndex)
    {
        if (groupIndex >= 0 && groupIndex < spawnedGroups.Count)
            return spawnedGroups[groupIndex];
        return null;
    }

    public bool IsItemSelfOrChild(ItemInstance candidate)
    {
        if (candidate == null) return false;
        if (OwnerKey is ItemInstance ownerItem)
        {
            return ContainsRecursive(ownerItem, candidate);
        }
        return false;
    }

    private bool ContainsRecursive(ItemInstance root, ItemInstance target)
    {
        if (root == target) return true;
        if (root.contents == null) return false;

        foreach (var stored in root.contents)
        {
            if (stored.item != null && ContainsRecursive(stored.item, target))
                return true;
        }
        return false;
    }

    public void RegisterStoredItem(ItemInstance item, int groupIndex, Vector2Int gridPos)
    {
        if (BoundContents == null || item == null) return;

        UnregisterStoredItem(item);
        BoundContents.Add(new StoredItem
        {
            item = item,
            groupIndex = groupIndex,
            gridPosition = gridPos
        });
    }

    public void UnregisterStoredItem(ItemInstance item)
    {
        if (BoundContents == null || item == null) return;

        for (int i = BoundContents.Count - 1; i >= 0; i--)
        {
            if (BoundContents[i].item == item)
                BoundContents.RemoveAt(i);
        }
    }

    public void CloseWindow()
    {
        onCloseCallback?.Invoke(OwnerKey);
        Destroy(gameObject);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (isDraggable)
            transform.SetAsLastSibling();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!isDraggable) return;
        transform.SetAsLastSibling();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!isDraggable || parentCanvas == null) return;
        rectTransform.anchoredPosition += eventData.delta / parentCanvas.scaleFactor;
    }

    public void FitToWidth(float maxAvailableWidth)
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);

        float currentWidth = rectTransform.rect.width;
        if (currentWidth > maxAvailableWidth && maxAvailableWidth > 0f)
        {
            float scale = maxAvailableWidth / currentWidth;
            rectTransform.localScale = new Vector3(scale, scale, 1f);
        }
        else
        {
            rectTransform.localScale = Vector3.one;
        }
    }
}