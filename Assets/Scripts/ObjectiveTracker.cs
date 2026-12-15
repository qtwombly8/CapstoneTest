using System.Collections.Generic;
using UnityEngine;

// Put this on an empty GameObject in the scene (e.g. "Objectives").
// Shows the current objective in the top-right corner and moves to the next one
// automatically when its condition is met. Edit the list in the Inspector.
public class ObjectiveTracker : MonoBehaviour
{
    public enum CompleteWhen
    {
        Never,          // stays until you leave the scene (good for the last objective)
        HasItem,        // the player has an item, e.g. "Flashlight"
        SafeUsed,       // the player has opened the safe's combination lock at least once
        SafeOpened      // the right code has been entered
    }

    [System.Serializable]
    public class Objective
    {
        public string text;
        public CompleteWhen completeWhen;
        public string itemName;  // only used for HasItem
    }

    [SerializeField] private List<Objective> objectives = new List<Objective>
    {
        new Objective { text = "Find the flashlight", completeWhen = CompleteWhen.HasItem, itemName = "Flashlight" },
        new Objective { text = "Find the safe",       completeWhen = CompleteWhen.SafeUsed },
        new Objective { text = "Find the code",       completeWhen = CompleteWhen.SafeOpened },
        new Objective { text = "Go outside",          completeWhen = CompleteWhen.Never },
    };

    [Header("Look")]
    [SerializeField] private string header = "OBJECTIVE";
    [SerializeField] private int headerSize = 22;   // size of the "OBJECTIVE" label
    [SerializeField] private int textSize = 28;     // size of the objective itself
    [SerializeField] private float highlightTime = 2f;  // how long a new objective glows

    public int CurrentIndex { get; private set; }
    public string CurrentText => CurrentIndex < objectives.Count ? objectives[CurrentIndex].text : "";

    private PlayerInventory inventory;
    private SafeLock[] safes;
    private float highlightTimer;
    private Texture2D pixel;
    private GUIStyle headerStyle, textStyle;

    void Awake()
    {
        pixel = new Texture2D(1, 1);
        pixel.SetPixel(0, 0, Color.white);
        pixel.Apply();
    }

    void Start()
    {
        inventory = FindFirstObjectByType<PlayerInventory>();
        safes = FindObjectsByType<SafeLock>(FindObjectsSortMode.None);
        SkipFinished();      // e.g. already carrying the flashlight when the room loads
        highlightTimer = highlightTime;
    }

    void Update()
    {
        if (highlightTimer > 0f) highlightTimer -= Time.deltaTime;

        if (CurrentIndex < objectives.Count && IsComplete(objectives[CurrentIndex]))
        {
            CurrentIndex++;
            SkipFinished();
            highlightTimer = highlightTime;  // make the new objective glow
        }
    }

    // move past any objectives that are already done
    void SkipFinished()
    {
        while (CurrentIndex < objectives.Count && IsComplete(objectives[CurrentIndex]))
            CurrentIndex++;
    }

    bool IsComplete(Objective o)
    {
        switch (o.completeWhen)
        {
            case CompleteWhen.HasItem:
                return inventory != null && inventory.HasItem(o.itemName);
            case CompleteWhen.SafeUsed:
                foreach (var s in safes) if (s != null && (s.HasBeenUsed || s.IsOpen)) return true;
                return false;
            case CompleteWhen.SafeOpened:
                foreach (var s in safes) if (s != null && s.IsOpen) return true;
                return false;
            default:
                return false;
        }
    }

    void OnGUI()
    {
        if (CurrentIndex >= objectives.Count) return;

        if (headerStyle == null)
        {
            headerStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
            textStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight, wordWrap = true };
        }
        // set every frame so size changes in the Inspector show up right away
        headerStyle.fontSize = headerSize;
        textStyle.fontSize = textSize;

        string text = CurrentText;
        float margin = 20f, padX = 16f, padY = 10f;
        float maxW = textSize * 16f;  // wraps long objectives onto a second line
        float headerW = headerStyle.CalcSize(new GUIContent(header)).x;
        float headerH = headerStyle.CalcSize(new GUIContent(header)).y;
        float textW = Mathf.Min(textStyle.CalcSize(new GUIContent(text)).x, maxW);
        float textH = textStyle.CalcHeight(new GUIContent(text), textW);
        float w = Mathf.Max(textW, headerW) + padX * 2f;
        float h = headerH + textH + padY * 2f;
        Rect box = new Rect(Screen.width - margin - w, margin, w, h);

        // glow brighter right after the objective changes
        float glow = Mathf.Clamp01(highlightTimer / Mathf.Max(0.01f, highlightTime));

        GUI.color = new Color(0f, 0f, 0f, 0.65f);
        GUI.DrawTexture(box, pixel);
        GUI.color = Color.Lerp(new Color(1f, 1f, 1f, 0.25f), new Color(1f, 0.85f, 0.3f, 1f), glow);
        GUI.DrawTexture(new Rect(box.xMax - 3f, box.y, 3f, box.height), pixel);  // accent strip on the right
        GUI.color = Color.white;

        headerStyle.normal.textColor = Color.Lerp(new Color(1f, 1f, 1f, 0.55f), new Color(1f, 0.85f, 0.3f), glow);
        textStyle.normal.textColor = Color.white;

        GUI.Label(new Rect(box.x + padX, box.y + padY, w - padX * 2f, headerH), header, headerStyle);
        GUI.Label(new Rect(box.x + padX, box.y + padY + headerH, w - padX * 2f, textH), text, textStyle);
    }
}
