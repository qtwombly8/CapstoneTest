using UnityEngine;

// Goes on the Player. Handles what happens to the player while hidden.
// Enemies check IsHidden to decide whether they can see/attack the player.
public class PlayerHiding : MonoBehaviour
{
    public bool IsHidden { get; private set; }

    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private PlayerMovement movement;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        movement = GetComponent<PlayerMovement>();
    }

    public void Hide(Vector3 hidePosition)
    {
        IsHidden = true;

        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;      // no physics or collisions while inside
        movement.enabled = false;  // WASD does nothing while hidden
        sr.enabled = false;        // player is invisible

        transform.position = hidePosition;  // camera follows, since it's a child
    }

    public void Unhide(Vector3 exitPosition)
    {
        transform.position = exitPosition;

        sr.enabled = true;
        rb.simulated = true;
        movement.enabled = true;

        IsHidden = false;
    }
}
