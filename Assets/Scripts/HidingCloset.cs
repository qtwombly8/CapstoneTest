using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Goes on each closet (next to its Box Collider 2D).
// Walk up to the closet, a prompt appears, press F to hide. Press F again to get out.
// Needs the PlayerHiding script on the Player.
public class HidingCloset : MonoBehaviour
{
    [Header("Sprites")]
    [SerializeField] private Sprite closedSprite;    // hiding_closet_spritesheet_0
    [SerializeField] private Sprite openSprite;      // hiding_closet_spritesheet_1
    [SerializeField] private Sprite occupiedSprite;  // hiding_closet_spritesheet_2

    [Header("Settings")]
    [SerializeField] private float interactDistance = 0.75f; // how close the player must be
    [SerializeField] private float doorOpenTime = 0.35f;     // how long the doors stay open
    [SerializeField] private float doorCloseTime = 0.15f;    // pause on the closed frame before the eyes appear
    [SerializeField] private Vector2 exitOffset = new Vector2(0f, -1.5f); // preferred exit, in front of the closet
    [SerializeField] private float playerRadius = 0.35f; // roughly half the player's width, for the free-space check
    [SerializeField] private float exitGap = 0.1f;       // space between the closet and the player on side exits

    [Header("Prompt")]
    [SerializeField] private string hidePrompt = "Press F to hide";
    [SerializeField] private string leavePrompt = "Press F to leave";
    [SerializeField] private int promptFontSize = 28;

    private SpriteRenderer sr;
    private Collider2D closetCollider;
    private PlayerHiding player;
    private bool playerInside;
    private bool busy;  // true while the door animation plays
    private GUIStyle promptStyle;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        closetCollider = GetComponent<Collider2D>();
    }

    void Start()
    {
        player = FindFirstObjectByType<PlayerHiding>();
        if (closedSprite != null) sr.sprite = closedSprite;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || player == null || busy) return;
        if (!kb.fKey.wasPressedThisFrame) return;

        if (playerInside)
            StartCoroutine(GetOut());
        else if (PlayerIsClose())
            StartCoroutine(GetIn());
    }

    bool PlayerIsClose()
    {
        // distance from the player to the nearest edge of the closet
        Vector2 nearest = closetCollider.ClosestPoint(player.transform.position);
        return Vector2.Distance(nearest, player.transform.position) <= interactDistance;
    }

    IEnumerator GetIn()
    {
        busy = true;

        // doors swing open
        sr.sprite = openSprite;
        yield return new WaitForSeconds(doorOpenTime);

        // player steps inside and vanishes
        player.Hide(transform.position);
        playerInside = true;

        // doors shut, then the eyes show through the slats
        sr.sprite = closedSprite;
        yield return new WaitForSeconds(doorCloseTime);
        sr.sprite = occupiedSprite;

        busy = false;
    }

    IEnumerator GetOut()
    {
        busy = true;

        // doors swing open
        sr.sprite = openSprite;
        yield return new WaitForSeconds(doorOpenTime);

        // player reappears on whichever side of the closet is free
        player.Unhide(FindExitPosition());
        playerInside = false;

        // doors shut
        sr.sprite = closedSprite;
        busy = false;
    }

    // Tries in front (below), then left, right and behind (above) the closet,
    // and returns the first spot that isn't inside a wall or other solid object.
    Vector3 FindExitPosition()
    {
        Bounds b = closetCollider.bounds;
        float gap = exitGap + playerRadius;
        float lowY = b.min.y + playerRadius;  // near the closet's base for the side exits

        Vector3 scale = transform.lossyScale;
        Vector3 front = transform.position + new Vector3(exitOffset.x * scale.x, exitOffset.y * scale.y, 0f);

        Vector3[] candidates =
        {
            front,                                          // in front (below)
            new Vector3(b.min.x - gap, lowY, 0f),           // left
            new Vector3(b.max.x + gap, lowY, 0f),           // right
            new Vector3(b.center.x, b.max.y + gap, 0f),     // behind (above)
        };

        var filter = new ContactFilter2D();
        filter.useTriggers = false;              // ignore trigger zones, only solid things block
        var hits = new Collider2D[4];

        foreach (var pos in candidates)
        {
            int count = Physics2D.OverlapCircle(pos, playerRadius, filter, hits);
            bool blocked = false;
            for (int i = 0; i < count; i++)
                if (hits[i] != closetCollider) blocked = true;
            if (!blocked) return pos;
        }

        return front;  // nowhere free: fall back to the front
    }

    // Draws the on-screen prompt above the closet. No Canvas setup needed.
    void OnGUI()
    {
        if (player == null || busy || Camera.main == null) return;

        string text = null;
        if (playerInside) text = leavePrompt;
        else if (PlayerIsClose()) text = hidePrompt;
        if (text == null) return;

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

        // position just above the top of the closet
        Vector3 top = new Vector3(transform.position.x, closetCollider.bounds.max.y + 0.3f, 0f);
        Vector3 screen = Camera.main.WorldToScreenPoint(top);
        if (screen.z < 0) return;

        Vector2 size = promptStyle.CalcSize(new GUIContent(text));
        float x = screen.x - size.x / 2f;
        float y = Screen.height - screen.y - size.y;  // GUI's y axis is flipped
        GUI.Box(new Rect(x, y, size.x, size.y), text, promptStyle);
    }
}
