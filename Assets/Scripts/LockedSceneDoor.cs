using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Goes on a sliding door that leads to another scene and needs a key.
// Without the key: press F and "Door is locked" appears.
// With the key:    press F to unlock - the door slides open, the screen fades,
//                  and the next scene loads at the matching SpawnPoint.
public class LockedSceneDoor : MonoBehaviour
{
    [Header("Lock")]
    [SerializeField] private string requiredItem = "Key";      // must match the item name exactly

    [Header("Animation")]
    [Tooltip("Door frames in order from closed to open")]
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float frameTime = 0.1f;

    [Header("Destination")]
    [SerializeField] private string sceneToLoad = "Hallway";
    [SerializeField] private string spawnPointName = "FromDiningRoom";
    [SerializeField] private float fadeTime = 0.6f;

    [Header("Text")]
    [SerializeField] private float interactDistance = 1f;
    [SerializeField] private string lockedPrompt = "Press F to open";
    [SerializeField] private string unlockPrompt = "Press F to unlock";
    [SerializeField] private string lockedMessage = "Door is locked";
    [SerializeField] private float messageTime = 2f;
    [SerializeField] private int fontSize = 28;

    private SpriteRenderer sr;
    private Bounds doorBounds;
    private Transform player;
    private PlayerMovement movement;
    private PlayerInventory inventory;
    private PlayerHiding hiding;
    private bool busy;
    private float messageTimer;
    private float fade;
    private GUIStyle boxStyle;
    private Texture2D pixel;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        var col = GetComponent<Collider2D>();
        doorBounds = col != null ? col.bounds : sr.bounds;

        pixel = new Texture2D(1, 1);
        pixel.SetPixel(0, 0, Color.white);
        pixel.Apply();
    }

    void Start()
    {
        movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null)
        {
            player = movement.transform;
            inventory = movement.GetComponent<PlayerInventory>();
            hiding = movement.GetComponent<PlayerHiding>();
        }
        if (frames != null && frames.Length > 0 && frames[0] != null) sr.sprite = frames[0];
    }

    bool HasKey() => inventory != null && inventory.HasItem(requiredItem);

    bool PlayerIsClose()
    {
        if (player == null || busy) return false;
        if (hiding != null && hiding.IsHidden) return false;
        Vector3 nearest = doorBounds.ClosestPoint(player.position);
        return Vector2.Distance(nearest, player.position) <= interactDistance;
    }

    void Update()
    {
        if (messageTimer > 0f) messageTimer -= Time.deltaTime;

        var kb = Keyboard.current;
        if (kb == null || !kb.fKey.wasPressedThisFrame || !PlayerIsClose()) return;

        if (HasKey())
        {
            StartCoroutine(UnlockAndLeave());
        }
        else
        {
            messageTimer = messageTime;  // "Door is locked"
        }
    }

    IEnumerator UnlockAndLeave()
    {
        busy = true;
        messageTimer = 0f;
        if (movement != null) movement.enabled = false;

        // slide open
        if (frames != null)
        {
            for (int i = 1; i < frames.Length; i++)
            {
                if (frames[i] != null) sr.sprite = frames[i];
                yield return new WaitForSeconds(frameTime);
            }
        }

        // fade to black
        for (float t = 0f; t < fadeTime; t += Time.deltaTime)
        {
            fade = t / fadeTime;
            yield return null;
        }
        fade = 1f;

        SceneDoor.NextSpawn = spawnPointName;  // SpawnPoint in the next scene reads this
        SceneManager.LoadScene(sceneToLoad);
    }

    void OnGUI()
    {
        if (fade > 0f)
        {
            GUI.color = new Color(0f, 0f, 0f, fade);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), pixel);
            GUI.color = Color.white;
            return;
        }
        if (Camera.main == null) return;

        string text = null;
        if (messageTimer > 0f) text = lockedMessage;
        else if (PlayerIsClose()) text = HasKey() ? unlockPrompt : lockedPrompt;
        if (text == null) return;

        if (boxStyle == null)
        {
            boxStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = fontSize,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(16, 16, 8, 8)
            };
        }
        boxStyle.normal.textColor = messageTimer > 0f ? new Color(0.95f, 0.35f, 0.3f) : Color.white;

        Vector3 top = new Vector3(doorBounds.center.x, doorBounds.max.y + 0.3f, 0f);
        Vector3 screen = Camera.main.WorldToScreenPoint(top);
        if (screen.z < 0) return;
        Vector2 size = boxStyle.CalcSize(new GUIContent(text));
        GUI.Box(new Rect(screen.x - size.x / 2f, Screen.height - screen.y - size.y, size.x, size.y), text, boxStyle);
    }
}
