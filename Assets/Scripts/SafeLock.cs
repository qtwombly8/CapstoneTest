using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Goes on the safe (next to its Box Collider 2D).
// Walk up to it and press F: a combination lock appears.
//   W / S or mouse scroll  - change the selected number
//   A / D                  - move between numbers
//   Enter                  - try the code
//   Esc                    - close the lock
// The arrows above and below each number can also be clicked.
// Enter the right code and the safe opens.
public class SafeLock : MonoBehaviour
{
    [Header("Code")]
    [SerializeField] private string code = "742";

    [Header("Sprites")]
    [SerializeField] private Sprite closedSprite;   // safe_spritesheet_0
    [SerializeField] private Sprite openSprite;     // safe_spritesheet_1
    [SerializeField] private float openDelay = 0.3f; // pause after the right code before the door swings open

    [Header("Reward")]
    [SerializeField] private string rewardItemName = "Key";  // leave empty for no reward
    [SerializeField] private Sprite rewardIcon;              // the key sprite

    [Header("Interaction")]
    [SerializeField] private float interactDistance = 1f;
    [SerializeField] private string prompt = "Press F to use the safe";
    [SerializeField] private int promptFontSize = 28;

    public bool IsOpen { get; private set; }
    public bool HasBeenUsed { get; private set; }  // true once the player has opened the lock at least once

    private SpriteRenderer sr;
    private Bounds safeBounds;
    private Transform player;
    private PlayerMovement movement;
    private PlayerHiding hiding;

    private bool panelOpen;
    private int[] digits;
    private int selected;
    private string feedback;        // "Wrong code" / "Click"
    private float feedbackTimer;
    private float shakeTimer;
    private bool busy;

    private GUIStyle promptStyle, digitStyle, arrowStyle, textStyle;
    private Texture2D pixel;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        safeBounds = GetComponent<Collider2D>().bounds;
        digits = new int[code.Length];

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
            hiding = movement.GetComponent<PlayerHiding>();
        }
        if (closedSprite != null) sr.sprite = closedSprite;
    }

    bool PlayerIsClose()
    {
        if (player == null || IsOpen) return false;
        if (hiding != null && hiding.IsHidden) return false;
        Vector3 nearest = safeBounds.ClosestPoint(player.position);
        return Vector2.Distance(nearest, player.position) <= interactDistance;
    }

    void Update()
    {
        if (feedbackTimer > 0f) feedbackTimer -= Time.deltaTime;
        if (shakeTimer > 0f) shakeTimer -= Time.deltaTime;

        var kb = Keyboard.current;
        if (kb == null || busy) return;

        if (!panelOpen)
        {
            if (kb.fKey.wasPressedThisFrame && PlayerIsClose()) OpenPanel();
            return;
        }

        // --- combination lock controls ---
        if (kb.escapeKey.wasPressedThisFrame) { ClosePanel(); return; }

        if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
            selected = (selected - 1 + digits.Length) % digits.Length;
        if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
            selected = (selected + 1) % digits.Length;

        if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Change(selected, +1);
        if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Change(selected, -1);

        var mouse = Mouse.current;
        if (mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll > 0.01f) Change(selected, +1);
            else if (scroll < -0.01f) Change(selected, -1);
        }

        if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) TryCode();
    }

    void Change(int index, int amount)
    {
        digits[index] = (digits[index] + amount + 10) % 10;  // wraps 9 -> 0 and 0 -> 9
    }

    void OpenPanel()
    {
        panelOpen = true;
        HasBeenUsed = true;
        selected = 0;
        feedback = null;
        if (movement != null) movement.enabled = false;  // WASD controls the lock, not the player
    }

    void ClosePanel()
    {
        panelOpen = false;
        if (movement != null) movement.enabled = true;
    }

    void TryCode()
    {
        string entered = string.Concat(System.Array.ConvertAll(digits, d => d.ToString()));
        if (entered == code)
        {
            StartCoroutine(Unlock());
        }
        else
        {
            feedback = "Wrong code";
            feedbackTimer = 1.5f;
            shakeTimer = 0.3f;
        }
    }

    IEnumerator Unlock()
    {
        busy = true;
        feedback = "Click";
        feedbackTimer = openDelay + 0.2f;
        yield return new WaitForSeconds(openDelay);

        ClosePanel();
        IsOpen = true;
        if (openSprite != null) sr.sprite = openSprite;  // the door swings open

        // take what's inside and put it in the inventory
        if (!string.IsNullOrEmpty(rewardItemName) && movement != null)
        {
            var inventory = movement.GetComponent<PlayerInventory>();
            if (inventory != null) inventory.AddItem(rewardItemName, rewardIcon);
        }
        busy = false;
    }

    // ---------- on-screen UI ----------
    void OnGUI()
    {
        MakeStyles();

        if (panelOpen) DrawLock();
        else if (PlayerIsClose() && Camera.main != null) DrawPrompt();
    }

    void DrawPrompt()
    {
        Vector3 top = new Vector3(safeBounds.center.x, safeBounds.max.y + 0.3f, 0f);
        Vector3 screen = Camera.main.WorldToScreenPoint(top);
        if (screen.z < 0) return;
        Vector2 size = promptStyle.CalcSize(new GUIContent(prompt));
        GUI.Box(new Rect(screen.x - size.x / 2f, Screen.height - screen.y - size.y, size.x, size.y), prompt, promptStyle);
    }

    void DrawLock()
    {
        float wheelW = 90f, wheelH = 120f, gap = 20f;
        float panelW = digits.Length * wheelW + (digits.Length - 1) * gap + 80f;
        float panelH = 360f;
        float shake = shakeTimer > 0f ? Mathf.Sin(Time.time * 80f) * 8f : 0f;
        Rect panel = new Rect((Screen.width - panelW) / 2f + shake, (Screen.height - panelH) / 2f, panelW, panelH);

        // dim the game behind the lock
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), pixel);
        // panel
        GUI.color = new Color(0.16f, 0.19f, 0.18f, 1f);
        GUI.DrawTexture(panel, pixel);
        GUI.color = new Color(0.45f, 0.5f, 0.47f, 1f);
        DrawBorder(panel, 3f);
        GUI.color = Color.white;

        GUI.Label(new Rect(panel.x, panel.y + 16f, panel.width, 30f), "Enter the combination", textStyle);

        float startX = panel.x + 40f;
        float wheelY = panel.y + 110f;
        for (int i = 0; i < digits.Length; i++)
        {
            float x = startX + i * (wheelW + gap);

            // up arrow
            if (GUI.Button(new Rect(x, wheelY - 50f, wheelW, 40f), "+", arrowStyle)) { selected = i; Change(i, +1); }

            // number wheel
            Rect wheel = new Rect(x, wheelY, wheelW, wheelH);
            GUI.color = new Color(0.07f, 0.07f, 0.08f, 1f);
            GUI.DrawTexture(wheel, pixel);
            GUI.color = i == selected ? new Color(1f, 0.85f, 0.3f, 1f) : new Color(1f, 1f, 1f, 0.25f);
            DrawBorder(wheel, i == selected ? 3f : 2f);
            GUI.color = Color.white;

            // faded numbers above and below, like a rolling wheel
            var faded = new GUIStyle(digitStyle) { fontSize = 26 };
            faded.normal.textColor = new Color(1f, 1f, 1f, 0.25f);
            GUI.Label(new Rect(x, wheelY + 2f, wheelW, 30f), ((digits[i] + 1) % 10).ToString(), faded);
            GUI.Label(new Rect(x, wheel.yMax - 32f, wheelW, 30f), ((digits[i] + 9) % 10).ToString(), faded);
            GUI.Label(wheel, digits[i].ToString(), digitStyle);

            // click the wheel to select it
            Event e = Event.current;
            if (e.type == EventType.MouseDown && wheel.Contains(e.mousePosition)) { selected = i; e.Use(); }

            // down arrow
            if (GUI.Button(new Rect(x, wheel.yMax + 10f, wheelW, 40f), "-", arrowStyle)) { selected = i; Change(i, -1); }
        }

        // feedback or instructions along the bottom
        string bottom = feedbackTimer > 0f && feedback != null
            ? feedback
            : "W/S or scroll: change   A/D: move   Enter: try   Esc: close";
        var bottomStyle = new GUIStyle(textStyle) { fontSize = feedbackTimer > 0f ? 24 : 16 };
        bottomStyle.normal.textColor = feedback == "Wrong code" && feedbackTimer > 0f
            ? new Color(0.9f, 0.25f, 0.2f)
            : new Color(1f, 1f, 1f, 0.7f);
        GUI.Label(new Rect(panel.x, panel.yMax - 50f, panel.width, 30f), bottom, bottomStyle);
    }

    void MakeStyles()
    {
        if (promptStyle != null) return;

        promptStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = promptFontSize,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(16, 16, 8, 8)
        };
        promptStyle.normal.textColor = Color.white;

        digitStyle = new GUIStyle(GUI.skin.label) { fontSize = 56, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        digitStyle.normal.textColor = Color.white;

        arrowStyle = new GUIStyle(GUI.skin.button) { fontSize = 28, fontStyle = FontStyle.Bold };

        textStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
        textStyle.normal.textColor = Color.white;
    }

    void DrawBorder(Rect r, float t)
    {
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, t), pixel);
        GUI.DrawTexture(new Rect(r.x, r.yMax - t, r.width, t), pixel);
        GUI.DrawTexture(new Rect(r.x, r.y, t, r.height), pixel);
        GUI.DrawTexture(new Rect(r.xMax - t, r.y, t, r.height), pixel);
    }
}
