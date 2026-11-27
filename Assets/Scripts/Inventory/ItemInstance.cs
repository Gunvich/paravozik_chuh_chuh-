using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class StoredItem
{
    public ItemInstance item;
    public int groupIndex;
    public Vector2Int gridPosition;
}

[Serializable]
public class ItemInstance
{
    public ItemData data;
    public bool isRotated;
    public List<StoredItem> contents = new List<StoredItem>();

    public ItemInstance(ItemData itemData)
    {
        data = itemData;
        isRotated = false;
    }

    public Vector2Int CurrentSize
    {
        get
        {
            if (data == null) return Vector2Int.one;
            return isRotated ? new Vector2Int(data.size.y, data.size.x) : data.size;
        }
    }
}