using UnityEngine;
using UnityEngine.InputSystem;

// Goes on any note or page the player can read.
// Walk up to it and press F: the page opens on screen. Press F (or Esc) to put it down.
// Edit the Title and Text in the Inspector to change what each note says.
public class ReadableNote : MonoBehaviour
{
    [Header("Contents")]
    [SerializeField] private string title = "#1";
    [TextArea(3, 10)]
    [SerializeField] private string text = "7";

    [Header("Look")]
    [SerializeField] private Font font;               // optional: drag in a handwriting font
    [SerializeField] private int titleSize = 48;
    [SerializeField] private int textSize = 96;
    [SerializeField] private Color paperColor = new Color(0.93f, 0.92f, 0.89f);
    [SerializeField] private Color inkColor = new Color(0.15f, 0.13f, 0.18f);

    [Header("Interaction")]
    [SerializeField] private float interactDistance = 1f;
    [SerializeField] private string prompt = "Press F to read";
    [SerializeField] private int promptFontSize = 28;

    public bool IsReading { get; private set; }

    private Transform player;
    private PlayerMovement movement;
    private PlayerHiding hiding;
    private Texture2D pixel;
    private GUIStyle promptStyle, titleStyle, textStyle, hintStyle;

    void Awake()
    {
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
    }

    bool PlayerIsClose()
    {
        if (player == null) return false;
        if (hiding != null && hiding.IsHidden) return false;
        return Vector2.Distance(player.position, transform.position) <= interactDistance;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (IsReading)
        {
            if (kb.fKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) Close();
        }
        else if (kb.fKey.wasPressedThisFrame && PlayerIsClose())
        {
            Open();
        }
    }

    void Open()
    {
        IsReading = true;
        if (movement != null) movement.enabled = false;  // stand still while reading
    }

    void Close()
    {
        IsReading = false;
        if (movement != null) movement.enabled = true;
    }

    void OnGUI()
    {
        MakeStyles();

        if (IsReading) DrawPage();
        else if (PlayerIsClose() && Camera.main != null) DrawPrompt();
    }

    void DrawPrompt()
    {
        Vector3 screen = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 0.6f);
        if (screen.z < 0) return;
        Vector2 size = promptStyle.CalcSize(new GUIContent(prompt));
        GUI.Box(new Rect(screen.x - size.x / 2f, Screen.height - screen.y - size.y, size.x, size.y), prompt, promptStyle);
    }

    void DrawPage()
    {
        // dim the game behind the page
        GUI.color = new Color(0f, 0f, 0f, 0.7f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), pixel);

        // the page, tilted slightly like it's being held
        float h = Screen.height * 0.75f;
        float w = h * 0.72f;
        Rect page = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);

        Matrix4x4 before = GUI.matrix;
        GUIUtility.RotateAroundPivot(-2f, page.center);

        GUI.color = new Color(0f, 0f, 0f, 0.4f);                       // shadow
        GUI.DrawTexture(new Rect(page.x + 10, page.y + 12, page.width, page.height), pixel);
        GUI.color = paperColor;                                         // paper
        GUI.DrawTexture(page, pixel);
        GUI.color = new Color(paperColor.r * 0.85f, paperColor.g * 0.85f, paperColor.b * 0.85f);
        GUI.DrawTexture(new Rect(page.x + page.width * 0.1f, page.y + page.height * 0.42f, page.width * 0.8f, 2f), pixel); // fold crease
        GUI.color = Color.white;

        float pad = w * 0.12f;
        Rect inner = new Rect(page.x + pad, page.y + pad, page.width - pad * 2, page.height - pad * 2);

        if (!string.IsNullOrEmpty(title))
            GUI.Label(new Rect(inner.x, inner.y, inner.width, titleSize * 1.6f), title, titleStyle);

        float textTop = inner.y + (string.IsNullOrEmpty(title) ? 0f : titleSize * 1.8f);
        GUI.Label(new Rect(inner.x, textTop, inner.width, inner.yMax - textTop), text, textStyle);

        GUI.matrix = before;

        GUI.Label(new Rect(0, page.yMax + 12f, Screen.width, 30f), "Press F to put it down", hintStyle);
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

        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = titleSize, alignment = TextAnchor.UpperLeft, fontStyle = FontStyle.Bold };
        titleStyle.normal.textColor = inkColor;

        textStyle = new GUIStyle(GUI.skin.label) { fontSize = textSize, alignment = TextAnchor.UpperCenter, wordWrap = true };
        textStyle.normal.textColor = inkColor;

        if (font != null) { titleStyle.font = font; textStyle.font = font; }

        hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
        hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.7f);
    }
}
