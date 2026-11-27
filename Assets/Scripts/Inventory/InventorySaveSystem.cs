using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class InventorySaveSystem : MonoBehaviour
{
    public static InventorySaveSystem Instance { get; private set; }

    [Header("База всех предметов для загрузки по имени")]
    [Tooltip("Перетащи сюда все ScriptableObject (ItemData) из проекта")]
    public List<ItemData> allItemsDatabase = new List<ItemData>();

    [Header("Настройки автосохранения")]
    public bool autoLoadOnSceneStart = true;
    public bool autoSaveOnSceneExit = true;

    // Буфер в оперативной памяти для мгновенного переноса между сценами
    private static string sessionInventoryJson;
    private string SaveFilePath => Path.Combine(Application.persistentDataPath, "inventory_save.json");

    private Dictionary<string, ItemData> itemLookup;

    #region DTO-модели для сериализации в JSON

    [System.Serializable]
    private class InventorySaveData
    {
        public List<SavedEquipSlot> equippedSlots = new List<SavedEquipSlot>();
    }

    [System.Serializable]
    private class SavedEquipSlot
    {
        public EquipmentType slotType;
        public SavedItem item;
    }

    [System.Serializable]
    private class SavedItem
    {
        public string itemDataName;
        public bool isRotated;
        public List<SavedStoredItem> contents = new List<SavedStoredItem>();
    }

    [System.Serializable]
    private class SavedStoredItem
    {
        public int groupIndex;
        public Vector2Int gridPosition;
        public SavedItem item;
    }

    #endregion

    private void Awake()
    {
        Instance = this;
        BuildDatabaseLookup();
    }

    private void Start()
    {
        if (autoLoadOnSceneStart && !string.IsNullOrEmpty(sessionInventoryJson))
        {
            // Загружаем с небольшой задержкой в 1 кадр, чтобы слоты успели инициализироваться
            StartCoroutine(LoadNextFrame());
        }
    }

    private System.Collections.IEnumerator LoadNextFrame()
    {
        yield return null;
        LoadFromJson(sessionInventoryJson);
    }

    private void OnDestroy()
    {
        if (autoSaveOnSceneExit && ContainerManager.Instance != null)
        {
            SaveToSession();
        }
    }

    private void BuildDatabaseLookup()
    {
        itemLookup = new Dictionary<string, ItemData>();

        foreach (var data in allItemsDatabase)
        {
            if (data != null && !itemLookup.ContainsKey(data.name))
            {
                itemLookup.Add(data.name, data);
            }
        }

        // Дополнительно подхватываем все ItemData из папки Resources (если они там лежат)
        ItemData[] resourceItems = Resources.LoadAll<ItemData>("");
        foreach (var data in resourceItems)
        {
            if (data != null && !itemLookup.ContainsKey(data.name))
            {
                itemLookup.Add(data.name, data);
            }
        }
    }

    public void SaveToSession()
    {
        sessionInventoryJson = SerializeCurrentInventory();
    }

    public void SaveToDisk()
    {
        string json = SerializeCurrentInventory();
        sessionInventoryJson = json;
        File.WriteAllText(SaveFilePath, json);
        Debug.Log($"Инвентарь сохранён в файл: {SaveFilePath}");
    }

    public void LoadFromDisk()
    {
        if (!File.Exists(SaveFilePath))
        {
            Debug.LogWarning("Файл сохранения инвентаря не найден.");
            return;
        }

        string json = File.ReadAllText(SaveFilePath);
        sessionInventoryJson = json;
        LoadFromJson(json);
    }

    public string SerializeCurrentInventory()
    {
        if (ContainerManager.Instance == null) return string.Empty;

        InventorySaveData saveData = new InventorySaveData();

        foreach (var slot in ContainerManager.Instance.equipmentSlots)
        {
            if (slot == null || !slot.HasItem) continue;

            saveData.equippedSlots.Add(new SavedEquipSlot
            {
                slotType = slot.slotType,
                item = SerializeItem(slot.CurrentItem)
            });
        }

        return JsonUtility.ToJson(saveData, true);
    }

    private SavedItem SerializeItem(ItemInstance instance)
    {
        if (instance == null || instance.data == null) return null;

        SavedItem saved = new SavedItem
        {
            itemDataName = instance.data.name,
            isRotated = instance.isRotated
        };

        if (instance.contents != null)
        {
            foreach (var stored in instance.contents)
            {
                if (stored.item == null || stored.item.data == null) continue;

                saved.contents.Add(new SavedStoredItem
                {
                    groupIndex = stored.groupIndex,
                    gridPosition = stored.gridPosition,
                    item = SerializeItem(stored.item)
                });
            }
        }

        return saved;
    }

    public void LoadFromJson(string json)
    {
        if (string.IsNullOrEmpty(json) || ContainerManager.Instance == null) return;

        if (itemLookup == null) BuildDatabaseLookup();

        InventorySaveData saveData = JsonUtility.FromJson<InventorySaveData>(json);
        if (saveData == null) return;

        ContainerManager.Instance.CloseAllContainers();

        // Очищаем текущие слоты экипировки
        foreach (var slot in ContainerManager.Instance.equipmentSlots)
        {
            if (slot != null)
            {
                slot.ClearSlotWithoutStartingItem();
            }
        }

        // Восстанавливаем надетые вещи и всё их внутреннее содержимое
        foreach (var savedSlot in saveData.equippedSlots)
        {
            EquipmentSlotUI targetSlot = ContainerManager.Instance.GetEquipmentSlot(savedSlot.slotType);
            if (targetSlot == null || savedSlot.item == null) continue;

            ItemInstance restoredItem = DeserializeItem(savedSlot.item);
            if (restoredItem != null)
            {
                targetSlot.EquipItem(restoredItem);
            }
        }
    }

    private ItemInstance DeserializeItem(SavedItem saved)
    {
        if (saved == null || string.IsNullOrEmpty(saved.itemDataName)) return null;

        if (!itemLookup.TryGetValue(saved.itemDataName, out ItemData data))
        {
            Debug.LogWarning($"Не найден ItemData '{saved.itemDataName}' в базе InventorySaveSystem!");
            return null;
        }

        ItemInstance instance = new ItemInstance(data)
        {
            isRotated = saved.isRotated
        };

        if (saved.contents != null)
        {
            foreach (var savedStored in saved.contents)
            {
                ItemInstance childInstance = DeserializeItem(savedStored.item);
                if (childInstance != null)
                {
                    instance.contents.Add(new StoredItem
                    {
                        item = childInstance,
                        groupIndex = savedStored.groupIndex,
                        gridPosition = savedStored.gridPosition
                    });
                }
            }
        }

        return instance;
    }
}