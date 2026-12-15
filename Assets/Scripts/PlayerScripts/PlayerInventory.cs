using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Goes on the Player. Holds the items the player has picked up and draws
// one box per item along the bottom of the screen. The row grows with each pickup.
// Press a number key (1-6) or click a box to equip that item; do it again to unequip.
public class PlayerInventory : MonoBehaviour
{
    [System.Serializable]
    public class Item
    {
        public string name;
        public Sprite icon;
    }

    [SerializeField] private int slotCount = 6;          // max items the player can carry
    [SerializeField] private float slotSize = 64f;
    [SerializeField] private float messageTime = 2f;     // how long "Picked up ___" stays on screen

    [SerializeField] private List<Item> items = new List<Item>();  // visible in the Inspector for testing

    private int equippedIndex = -1;  // -1 means nothing equipped
    private string message;
    private float messageTimer;
    private const float popTime = 0.15f;  // length of the pop-in when a new box appears
    private float popTimer;
    private Texture2D pixel;
    private GUIStyle numberStyle;

    // remembered between scenes, so items carry over when going through a door
    private static List<Item> carriedItems;
    private static int carriedEquipped = -1;

    // what the player had when this room started, used when restarting after a game over
    private static List<Item> roomStartItems;
    private static int roomStartEquipped = -1;
    private static bool restarting;

    void Awake()
    {
        pixel = new Texture2D(1, 1);
        pixel.SetPixel(0, 0, Color.white);
        pixel.Apply();

        if (carriedItems != null)
        {
            items = new List<Item>(carriedItems);
            equippedIndex = carriedEquipped;
        }

        roomStartItems = new List<Item>(items);
        roomStartEquipped = equippedIndex;
        restarting = false;
    }

    // start each play session with an empty inventory
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCarried()
    {
        carriedItems = null;
        carriedEquipped = -1;
        roomStartItems = null;
        roomStartEquipped = -1;
        restarting = false;
    }

    // Called before reloading the room after a game over:
    // the player gets back only what they had when they entered the room.
    public static void PrepareRestart()
    {
        carriedItems = roomStartItems != null ? new List<Item>(roomStartItems) : null;
        carriedEquipped = roomStartEquipped;
        restarting = true;
    }

    void OnDestroy()
    {
        if (restarting) return;  // keep the room-start items set by PrepareRestart
        // the scene is unloading: remember what the player was carrying
        carriedItems = new List<Item>(items);
        carriedEquipped = equippedIndex;
    }

    // Returns false if the inventory is full.
    public bool AddItem(string itemName, Sprite icon)
    {
        if (items.Count >= slotCount) return false;

        items.Add(new Item { name = itemName, icon = icon });
        message = "Picked up " + itemName;
        messageTimer = messageTime;
        popTimer = popTime;
        return true;
    }

    // Other scripts use this to check for an item, e.g. HasItem("Flashlight")
    public bool HasItem(string itemName)
    {
        return items.Exists(i => i.name == itemName);
    }

    // Name of the equipped item, or null if nothing is equipped
    public string EquippedItem =>
        equippedIndex >= 0 && equippedIndex < items.Count ? items[equippedIndex].name : null;

    // e.g. IsEquipped("Flashlight")
    public bool IsEquipped(string itemName) => EquippedItem == itemName;

    public bool IsFull => items.Count >= slotCount;

    void ToggleEquip(int index)
    {
        if (index < 0 || index >= items.Count) return;
        equippedIndex = (equippedIndex == index) ? -1 : index;
    }

    void Update()
    {
        if (messageTimer > 0f) messageTimer -= Time.deltaTime;
        if (popTimer > 0f) popTimer -= Time.deltaTime;

        // number keys 1-6 equip the item in that slot
        var kb = Keyboard.current;
        if (kb != null)
        {
            for (int i = 0; i < Mathf.Min(slotCount, 9); i++)
            {
                if (kb[Key.Digit1 + i].wasPressedThisFrame) ToggleEquip(i);
            }
        }
    }

    void OnGUI()
    {
        // one box per item, centered along the bottom; the row grows as items are added
        float bottomMargin = 20f, gap = 8f;
        int count = items.Count;
        float rowWidth = count * slotSize + Mathf.Max(0, count - 1) * gap;
        float startX = (Screen.width - rowWidth) / 2f;
        float y = Screen.height - bottomMargin - slotSize;

        if (numberStyle == null)
        {
            numberStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.UpperLeft };
            numberStyle.normal.textColor = new Color(1f, 1f, 1f, 0.6f);
        }

        for (int i = 0; i < count; i++)
        {
            Rect slot = new Rect(startX + i * (slotSize + gap), y, slotSize, slotSize);

            // clicking a box equips / unequips it
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && slot.Contains(e.mousePosition))
            {
                ToggleEquip(i);
                e.Use();
            }

            // the newest box pops in
            Rect drawSlot = slot;
            if (i == count - 1 && popTimer > 0f)
            {
                float t = 1f - popTimer / popTime;          // 0 -> 1
                float s = Mathf.Lerp(0.5f, 1f, t);
                drawSlot = new Rect(slot.center.x - slotSize * s / 2f, slot.center.y - slotSize * s / 2f, slotSize * s, slotSize * s);
            }

            bool equipped = i == equippedIndex;
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(drawSlot, pixel);
            GUI.color = equipped ? new Color(1f, 0.85f, 0.3f, 1f) : new Color(1f, 1f, 1f, 0.3f);
            DrawBorder(drawSlot, equipped ? 3f : 2f);
            GUI.color = Color.white;

            if (items[i].icon != null)
            {
                float pad = drawSlot.width * 0.1f;
                DrawSprite(new Rect(drawSlot.x + pad, drawSlot.y + pad, drawSlot.width - pad * 2, drawSlot.height - pad * 2), items[i].icon);
            }

            // slot number in the corner
            GUI.Label(new Rect(drawSlot.x + 4, drawSlot.y + 2, 20, 20), (i + 1).ToString(), numberStyle);
        }

        // "Picked up ___" message, just above the inventory row
        if (messageTimer > 0f && !string.IsNullOrEmpty(message))
        {
            var style = new GUIStyle(GUI.skin.box)
            {
                fontSize = 26,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(16, 16, 8, 8)
            };
            style.normal.textColor = Color.white;
            Vector2 size = style.CalcSize(new GUIContent(message));
            float aboveRow = count > 0 ? slotSize + 36f : 20f;
            GUI.Box(new Rect((Screen.width - size.x) / 2f, Screen.height - aboveRow - size.y, size.x, size.y), message, style);
        }
    }

    void DrawSprite(Rect area, Sprite sprite)
    {
        Texture2D tex = sprite.texture;
        Rect r = sprite.textureRect;
        Rect uv = new Rect(r.x / tex.width, r.y / tex.height, r.width / tex.width, r.height / tex.height);

        // keep the sprite's shape inside the slot
        float scale = Mathf.Min(area.width / r.width, area.height / r.height);
        float w = r.width * scale, h = r.height * scale;
        Rect fit = new Rect(area.x + (area.width - w) / 2f, area.y + (area.height - h) / 2f, w, h);

        GUI.DrawTextureWithTexCoords(fit, tex, uv);
    }

    void DrawBorder(Rect r, float t)
    {
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, t), pixel);
        GUI.DrawTexture(new Rect(r.x, r.yMax - t, r.width, t), pixel);
        GUI.DrawTexture(new Rect(r.x, r.y, t, r.height), pixel);
        GUI.DrawTexture(new Rect(r.xMax - t, r.y, t, r.height), pixel);
    }
}
