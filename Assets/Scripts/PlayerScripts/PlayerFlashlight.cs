using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

// Goes on the Player (next to PlayerInventory and the Animator).
// When the flashlight is equipped:
//   - the player is drawn holding it (swaps in the flashlight sprite sheets)
//   - Q turns the light on / off
//   - Right-click turns strobe mode on / off (the light flashes rapidly)
public class PlayerFlashlight : MonoBehaviour
{
    [SerializeField] private string itemName = "Flashlight";

    [Header("Sprites (drag in all 24 of each; order doesn't matter)")]
    [SerializeField] private Sprite[] normalSprites;  // player_spritesheet_0 .. _23
    [SerializeField] private Sprite[] offSprites;     // player_flashlight_off_0 .. _23
    [SerializeField] private Sprite[] onSprites;      // player_flashlight_on_0 .. _23

    [Header("Light")]
    [SerializeField] private Light2D beam;              // a Spot Light 2D, child of the Player
    [SerializeField] private float beamOffset = 0.3f;   // how far in front of the player the beam starts

    [Header("Strobe")]
    [SerializeField] private float strobeInterval = 0.05f;  // seconds between each on/off flip
    [SerializeField] private float strobeDuration = 3f;     // longest the strobe can run before shutting off (0 = no limit)
    [SerializeField] private float strobeCooldown = 8f;     // wait after the strobe ends before it can be used again
    [SerializeField] private bool showStrobeBar = true;

    public bool IsEquipped { get; private set; }
    public bool IsOn { get; private set; }
    public bool IsStrobing { get; private set; }
    public Light2D Beam => beam;   // the demon checks this to see if it's caught in the strobe
    public bool LightVisible { get; private set; }  // true at any moment the light is actually shining
    public bool StrobeReady => cooldownTimer <= 0f;

    private SpriteRenderer sr;
    private PlayerInventory inventory;
    private PlayerHiding hiding;
    private readonly Dictionary<Sprite, int> frameNumber = new Dictionary<Sprite, int>();
    private readonly Dictionary<int, Sprite> normalByNumber = new Dictionary<int, Sprite>();
    private readonly Dictionary<int, Sprite> offByNumber = new Dictionary<int, Sprite>();
    private readonly Dictionary<int, Sprite> onByNumber = new Dictionary<int, Sprite>();
    private float strobeTimer;
    private bool strobeLit;
    private float strobeElapsed;   // how long the current strobe has been running
    private float cooldownTimer;   // > 0 while recharging
    private float deniedFlash;     // brief bar flash when right-clicking during cooldown
    private Texture2D pixel;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        inventory = GetComponent<PlayerInventory>();
        hiding = GetComponent<PlayerHiding>();

        // match frames by the number at the end of their names (_0 .. _23)
        Register(normalSprites, normalByNumber);
        Register(offSprites, offByNumber);
        Register(onSprites, onByNumber);

        if (beam != null) beam.enabled = false;

        pixel = new Texture2D(1, 1);
        pixel.SetPixel(0, 0, Color.white);
        pixel.Apply();

        // warn in the Console about any frames missing from the lists
        CheckList("Normal Sprites", normalByNumber);
        CheckList("Off Sprites", offByNumber);
        CheckList("On Sprites", onByNumber);
    }

    void CheckList(string listName, Dictionary<int, Sprite> byNumber)
    {
        var missing = new List<int>();
        for (int i = 0; i < 24; i++)
            if (!byNumber.ContainsKey(i)) missing.Add(i);
        if (missing.Count > 0)
            Debug.LogWarning($"PlayerFlashlight: {listName} is missing frame(s) {string.Join(", ", missing)}", this);
    }

    void Register(Sprite[] sprites, Dictionary<int, Sprite> byNumber)
    {
        if (sprites == null) return;
        foreach (var s in sprites)
        {
            if (s == null) continue;
            int n = NumberAtEnd(s.name);
            if (n < 0) continue;
            frameNumber[s] = n;
            if (byNumber != null) byNumber[n] = s;
        }
    }

    static int NumberAtEnd(string name)
    {
        int underscore = name.LastIndexOf('_');
        if (underscore < 0) return -1;
        return int.TryParse(name.Substring(underscore + 1), out int n) ? n : -1;
    }

    void Update()
    {
        IsEquipped = inventory != null && inventory.IsEquipped(itemName);
        bool hidden = hiding != null && hiding.IsHidden;

        if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;
        if (deniedFlash > 0f) deniedFlash -= Time.deltaTime;

        if (!IsEquipped)
        {
            IsOn = false;
            if (IsStrobing) StopStrobe();
        }
        else if (hidden)
        {
            if (IsStrobing) StopStrobe();
        }
        else
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            // Q: on / off (also ends strobe mode)
            if (kb != null && kb.qKey.wasPressedThisFrame)
            {
                if (IsStrobing) { StopStrobe(); IsOn = false; }
                else IsOn = !IsOn;
            }

            // Right-click: strobe on / off (only when it has recharged)
            if (mouse != null && mouse.rightButton.wasPressedThisFrame)
            {
                if (IsStrobing) StopStrobe();
                else if (StrobeReady) StartStrobe();
                else deniedFlash = 0.3f;
            }
        }

        // flip the strobe on and off, and shut it off when its time runs out
        if (IsStrobing)
        {
            strobeElapsed += Time.deltaTime;
            if (strobeDuration > 0f && strobeElapsed >= strobeDuration)
            {
                StopStrobe();
            }
            else
            {
                strobeTimer -= Time.deltaTime;
                if (strobeTimer <= 0f)
                {
                    strobeLit = !strobeLit;
                    strobeTimer = strobeInterval;
                }
            }
        }

        LightVisible = IsEquipped && !hidden && (IsStrobing ? strobeLit : IsOn);
        if (beam != null) beam.enabled = LightVisible;
    }

    void StartStrobe()
    {
        IsStrobing = true;
        strobeLit = true;
        strobeTimer = strobeInterval;
        strobeElapsed = 0f;
    }

    void StopStrobe()
    {
        IsStrobing = false;
        cooldownTimer = strobeCooldown;  // recharge before it can be used again
    }

    // Small bar above the stamina bar: drains while strobing, refills while recharging
    void OnGUI()
    {
        if (!showStrobeBar || !IsEquipped) return;

        float fill;
        Color color;
        if (IsStrobing && strobeDuration > 0f)
        {
            fill = 1f - strobeElapsed / strobeDuration;
            color = new Color(1f, 0.85f, 0.35f);              // yellow: strobe running out
        }
        else if (cooldownTimer > 0f)
        {
            fill = 1f - cooldownTimer / Mathf.Max(0.01f, strobeCooldown);
            color = deniedFlash > 0f ? new Color(0.9f, 0.2f, 0.2f) : new Color(0.45f, 0.55f, 0.75f); // blue: recharging
        }
        else return;  // ready: hide the bar

        float w = 160f, h = 10f, margin = 24f;
        float y = Screen.height - margin - 18f - 10f - h;  // just above the stamina bar
        Rect back = new Rect(margin, y, w, h);
        Rect bar = new Rect(back.x + 2, back.y + 2, (w - 4) * Mathf.Clamp01(fill), h - 4);

        GUI.color = new Color(0f, 0f, 0f, 0.7f);
        GUI.DrawTexture(back, pixel);
        GUI.color = color;
        GUI.DrawTexture(bar, pixel);
        GUI.color = Color.white;
    }

    // Runs after the Animator has set this frame's sprite, so we can swap it
    void LateUpdate()
    {
        if (!frameNumber.TryGetValue(sr.sprite, out int n)) return;

        // pick the right version of this frame
        Sprite target = null;
        if (IsEquipped)
            (LightVisible ? onByNumber : offByNumber).TryGetValue(n, out target);
        else
            normalByNumber.TryGetValue(n, out target);
        if (target != null) sr.sprite = target;

        // point the beam the way the player faces (rows: 0 down, 1 left, 2 right, 3 up)
        if (beam != null)
        {
            int row = n / 6;
            Vector2 dir = row == 0 ? Vector2.down : row == 1 ? Vector2.left : row == 2 ? Vector2.right : Vector2.up;
            float angle = row == 0 ? 180f : row == 1 ? 90f : row == 2 ? -90f : 0f;  // spot lights point along their local up
            beam.transform.localPosition = dir * beamOffset;
            beam.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
