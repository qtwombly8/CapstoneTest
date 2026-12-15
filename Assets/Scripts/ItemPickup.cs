using UnityEngine;
using UnityEngine.InputSystem;

// Goes on any item the player can pick up (the flashlight, keys, notes...).
// Walk up to it, a prompt appears, press F to put it in the inventory.
// Needs the PlayerInventory script on the Player.
public class ItemPickup : MonoBehaviour
{
    [SerializeField] private string itemName = "Flashlight";
    [SerializeField] private Sprite inventoryIcon;          // leave empty to use this object's own sprite
    [SerializeField] private float pickupDistance = 1f;     // how close the player must be
    [SerializeField] private int promptFontSize = 28;

    private PlayerInventory inventory;
    private PlayerHiding hiding;
    private GUIStyle promptStyle;

    void Start()
    {
        inventory = FindFirstObjectByType<PlayerInventory>();
        if (inventory != null) hiding = inventory.GetComponent<PlayerHiding>();

        if (inventoryIcon == null)
        {
            var sr = GetComponent<SpriteRenderer>();
            if (sr != null) inventoryIcon = sr.sprite;
        }
    }

    bool PlayerIsClose()
    {
        if (inventory == null) return false;
        if (hiding != null && hiding.IsHidden) return false;  // can't grab things from inside a closet
        return Vector2.Distance(inventory.transform.position, transform.position) <= pickupDistance;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || !kb.fKey.wasPressedThisFrame) return;
        if (!PlayerIsClose()) return;

        if (inventory.AddItem(itemName, inventoryIcon))
            Destroy(gameObject);  // remove it from the world
    }

    void OnGUI()
    {
        if (!PlayerIsClose() || Camera.main == null) return;

        string text = inventory.IsFull ? "Inventory full" : "Press F to pick up " + itemName;

        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = promptFontSize,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(16, 16, 8, 8)
            };
            promptStyle.normal.textColor = Color.white;
        }

        // just above the item
        Vector3 screen = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 0.6f);
        if (screen.z < 0) return;

        Vector2 size = promptStyle.CalcSize(new GUIContent(text));
        GUI.Box(new Rect(screen.x - size.x / 2f, Screen.height - screen.y - size.y, size.x, size.y), text, promptStyle);
    }
}
