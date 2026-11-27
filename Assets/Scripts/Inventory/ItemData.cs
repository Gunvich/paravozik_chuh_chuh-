using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewItem", menuName = "Inventory/Item Data")]
public class ItemData : ScriptableObject
{
    [Header("Основное")]
    public string itemName = "Предмет";
    public Sprite icon;
    [TextArea] public string description;

    [Header("3D-модель в мире (опционально)")]
    public GameObject worldPrefab;

    [Header("Размер в сетке (Ширина x Высота)")]
    public Vector2Int size = new Vector2Int(1, 1);

    [Header("Экипировка")]
    public bool isEquippable;
    public EquipmentType equipSlotType;

    [Header("Контейнер (если вещь можно открыть)")]
    public bool isContainer;
    [Tooltip("Размеры групп слотов. Например: Куртка -> (1,3), (1,3), (1,2)")]
    public List<Vector2Int> containerGroups = new List<Vector2Int>();
}