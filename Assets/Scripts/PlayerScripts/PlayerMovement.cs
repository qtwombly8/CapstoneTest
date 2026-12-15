using UnityEngine;
using UnityEngine.InputSystem;

// Top-down 4-direction movement with walk animations and a stamina-based sprint.
// Needs Animator states named exactly: Walk_Down, Walk_Left, Walk_Right, Walk_Up
[RequireComponent(typeof(Rigidbody2D), typeof(Animator))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float sprintSpeed = 5.5f;
    [SerializeField] private float sprintAnimSpeed = 1.6f; // walk animation plays faster while sprinting

    [Header("Stamina")]
    [SerializeField] private float maxStamina = 100f;
    [SerializeField] private float drainPerSecond = 25f;   // 4 seconds of sprinting from full
    [SerializeField] private float regenPerSecond = 15f;
    [SerializeField] private float regenDelay = 1f;        // pause after sprinting before stamina refills
    [SerializeField] private float recoverThreshold = 30f; // after running out, need this much to sprint again

    [Header("Stamina Bar")]
    [SerializeField] private bool showStaminaBar = true;

    public float Stamina { get; private set; }
    public bool IsSprinting { get; private set; }

    private Rigidbody2D rb;
    private Animator anim;
    private Vector2 input;
    private string currentState = "Walk_Down";
    private float regenTimer;
    private bool exhausted;  // ran out of stamina and still recovering
    private Texture2D pixel;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        Stamina = maxStamina;

        pixel = new Texture2D(1, 1);
        pixel.SetPixel(0, 0, Color.white);
        pixel.Apply();
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        // WASD movement
        float x = 0f, y = 0f;
        if (kb.aKey.isPressed) x -= 1f;
        if (kb.dKey.isPressed) x += 1f;
        if (kb.sKey.isPressed) y -= 1f;
        if (kb.wKey.isPressed) y += 1f;
        input = new Vector2(x, y).normalized;  // diagonals aren't faster

        bool moving = input != Vector2.zero;
        UpdateStamina(moving && kb.leftShiftKey.isPressed);
        UpdateAnimation(moving);
    }

    void UpdateStamina(bool wantsToSprint)
    {
        IsSprinting = wantsToSprint && !exhausted && Stamina > 0f;

        if (IsSprinting)
        {
            Stamina -= drainPerSecond * Time.deltaTime;
            regenTimer = regenDelay;
            if (Stamina <= 0f)
            {
                Stamina = 0f;
                exhausted = true;  // out of breath: can't sprint until partly recovered
            }
        }
        else
        {
            if (regenTimer > 0f) regenTimer -= Time.deltaTime;
            else Stamina = Mathf.Min(maxStamina, Stamina + regenPerSecond * Time.deltaTime);

            if (exhausted && Stamina >= recoverThreshold) exhausted = false;
        }
    }

    void UpdateAnimation(bool moving)
    {
        if (moving)
        {
            // pick the animation for whichever direction is strongest
            string state;
            if (Mathf.Abs(input.x) > Mathf.Abs(input.y))
                state = input.x > 0 ? "Walk_Right" : "Walk_Left";
            else
                state = input.y > 0 ? "Walk_Up" : "Walk_Down";

            if (state != currentState)
            {
                currentState = state;
                anim.Play(currentState, 0, 0f);
            }
            anim.speed = IsSprinting ? sprintAnimSpeed : 1f;
        }
        else
        {
            // standing still: freeze on the first frame of the last direction
            anim.Play(currentState, 0, 0f);
            anim.speed = 0f;
        }
    }

    void FixedUpdate()
    {
        float speed = IsSprinting ? sprintSpeed : moveSpeed;
        rb.linearVelocity = input * speed;
    }

    void OnDisable()
    {
        // stop sliding when movement is turned off (e.g. hiding in a closet)
        input = Vector2.zero;
        IsSprinting = false;
        if (rb != null) rb.linearVelocity = Vector2.zero;
    }

    // Stamina bar in the bottom-left corner. Hidden when stamina is full.
    void OnGUI()
    {
        if (!showStaminaBar || Stamina >= maxStamina) return;

        float w = 240f, h = 18f, margin = 24f;
        Rect back = new Rect(margin, Screen.height - margin - h, w, h);
        Rect fill = new Rect(back.x + 2, back.y + 2, (w - 4) * (Stamina / maxStamina), h - 4);

        GUI.color = new Color(0f, 0f, 0f, 0.7f);
        GUI.DrawTexture(back, pixel);
        // pale when fine, red while exhausted
        GUI.color = exhausted ? new Color(0.7f, 0.1f, 0.1f) : new Color(0.85f, 0.85f, 0.8f);
        GUI.DrawTexture(fill, pixel);
        GUI.color = Color.white;
    }
}
