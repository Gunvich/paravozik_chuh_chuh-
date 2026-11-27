using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class GridSlotGenerator : MonoBehaviour
{
    [Header("Настройки визуала")]
    [Tooltip("Цвет внутреннего пространства ячейки")]
    public Color backgroundColor = new Color(0.12f, 0.12f, 0.12f, 1f); // #1E1E1E
    
    [Tooltip("Цвет рамки")]
    public Color borderColor = new Color(0.3f, 0.3f, 0.3f, 1f); // #4D4D4D

    [Header("Цвета подсветки при перетаскивании")]
    public Color validHighlightColor = new Color(0.4f, 1f, 0.45f, 1f);
    public Color invalidHighlightColor = new Color(1f, 0.35f, 0.35f, 1f);

    public int X { get; private set; }
    public int Y { get; private set; }
    public SlotGroupUI ParentGroup { get; private set; }

    private Image slotImage;

    private void Awake()
    {
        slotImage = GetComponent<Image>();
        GenerateSlotTexture();
    }

    public void Init(SlotGroupUI group, int x, int y)
    {
        ParentGroup = group;
        X = x;
        Y = y;
        ResetHighlight();
    }

    public void SetHighlight(bool isValid)
    {
        if (slotImage != null)
            slotImage.color = isValid ? validHighlightColor : invalidHighlightColor;
    }

    public void ResetHighlight()
    {
        if (slotImage != null)
            slotImage.color = Color.white;
    }

    private void GenerateSlotTexture()
    {
        int size = 50;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (x == 0 || x == size - 1 || y == 0 || y == size - 1)
                    texture.SetPixel(x, y, borderColor);
                else
                    texture.SetPixel(x, y, backgroundColor);
            }
        }

        texture.Apply();

        Sprite generatedSprite = Sprite.Create(
            texture, 
            new Rect(0, 0, size, size), 
            new Vector2(0.5f, 0.5f), 
            100f
        );

        if (slotImage != null)
        {
            slotImage.sprite = generatedSprite;
            slotImage.color = Color.white; 
        }
    }
}