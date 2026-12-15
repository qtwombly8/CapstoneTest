using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Goes on a sliding door (next to its Box Collider 2D).
// Walk up to it, a prompt appears, press F to open. Press F again to close.
// The collider turns off while the door is open so the player can walk through.
public class SlidingDoor : MonoBehaviour
{
    [Header("Animation")]
    [Tooltip("Door frames in order from closed to open (sliding_door_horizontal_0 to _3)")]
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float frameTime = 0.08f;  // seconds per frame

    [Header("Interaction")]
    [SerializeField] private float interactDistance = 1f;   // how close the player must be
    [SerializeField] private bool startOpen = false;

    [Header("Prompt")]
    [SerializeField] private string openPrompt = "Press F to open";
    [SerializeField] private string closePrompt = "Press F to close";
    [SerializeField] private int promptFontSize = 28;

    private SpriteRenderer sr;
    private Collider2D doorCollider;
    private Bounds doorBounds;       // remembered, since the collider gets switched off
    private Transform player;
    private Collider2D playerCollider;
    private PlayerHiding hiding;
    private bool isOpen;
    private bool busy;
    private GUIStyle promptStyle;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        doorCollider = GetComponent<Collider2D>();
        doorBounds = doorCollider.bounds;
    }

    void Start()
    {
        var movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null)
        {
            player = movement.transform;
            playerCollider = movement.GetComponent<Collider2D>();
            hiding = movement.GetComponent<PlayerHiding>();
        }

        isOpen = startOpen;
        SetFrame(isOpen ? frames.Length - 1 : 0);
        doorCollider.enabled = !isOpen;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || busy || !kb.fKey.wasPressedThisFrame) return;
        if (!CanInteract()) return;

        if (isOpen) StartCoroutine(Close());
        else StartCoroutine(Open());
    }

    bool PlayerIsClose()
    {
        if (player == null) return false;
        if (hiding != null && hiding.IsHidden) return false;
        Vector3 nearest = doorBounds.ClosestPoint(player.position);
        return Vector2.Distance(nearest, player.position) <= interactDistance;
    }

    // true if any part of the player is inside the doorway
    bool PlayerInDoorway()
    {
        if (playerCollider == null) return false;
        return doorBounds.Intersects(playerCollider.bounds);
    }

    bool CanInteract()
    {
        if (!PlayerIsClose()) return false;
        if (isOpen && PlayerInDoorway()) return false;  // don't close the door on the player
        return true;
    }

    IEnumerator Open()
    {
        busy = true;
        for (int i = 1; i < frames.Length; i++)
        {
            SetFrame(i);
            yield return new WaitForSeconds(frameTime);
        }
        doorCollider.enabled = false;  // now the player can walk through
        isOpen = true;
        busy = false;
    }

    IEnumerator Close()
    {
        busy = true;
        doorCollider.enabled = true;   // block the doorway as soon as it starts closing
        for (int i = frames.Length - 2; i >= 0; i--)
        {
            SetFrame(i);
            yield return new WaitForSeconds(frameTime);
        }
        isOpen = false;
        busy = false;
    }

    void SetFrame(int i)
    {
        if (frames != null && i >= 0 && i < frames.Length && frames[i] != null)
            sr.sprite = frames[i];
    }

    // On-screen prompt just above the door. No Canvas setup needed.
    void OnGUI()
    {
        if (busy || Camera.main == null || !CanInteract()) return;

        string text = isOpen ? closePrompt : openPrompt;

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

        Vector3 top = new Vector3(doorBounds.center.x, doorBounds.max.y + 0.3f, 0f);
        Vector3 screen = Camera.main.WorldToScreenPoint(top);
        if (screen.z < 0) return;

        Vector2 size = promptStyle.CalcSize(new GUIContent(text));
        GUI.Box(new Rect(screen.x - size.x / 2f, Screen.height - screen.y - size.y, size.x, size.y), text, promptStyle);
    }
}
