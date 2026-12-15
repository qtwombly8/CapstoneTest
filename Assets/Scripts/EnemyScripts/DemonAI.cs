using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Goes on the Demon (with its Rigidbody 2D, Collider 2D and Animator).
//
// - Wanders the house, pathfinding around walls and furniture. Cannot open doors.
// - Hears footsteps (sprinting is louder). Sound is blocked by walls and closed doors.
// - Always detects the player inside its sight range.
// - Cannot sense or attack a player hiding in a closet: it searches, then gives up.
// - Freezes while the player is reading a note or using the safe.
// - Stunned while caught in the flashlight's strobe.
// - Touching the player = game over.
[RequireComponent(typeof(Rigidbody2D), typeof(Animator))]
public class DemonAI : MonoBehaviour
{
    [Header("Speed")]
    [SerializeField] private float wanderSpeed = 1.5f;
    [SerializeField] private float investigateSpeed = 2.5f;
    [SerializeField] private float chaseSpeed = 4f;       // player walks at 3, sprints at 5.5

    [Header("Senses")]
    [SerializeField] private float sightRange = 3f;       // always detects the player inside this
    [SerializeField] private float walkNoiseRange = 5f;   // hears walking from this far
    [SerializeField] private float sprintNoiseRange = 10f;// hears sprinting from this far

    [Header("Wandering & Searching")]
    [SerializeField] private float wanderRadius = 8f;     // how far from its start point it roams
    [SerializeField] private float wanderPause = 1.5f;    // rest between wander trips
    [SerializeField] private float searchTime = 3f;       // looks around this long before giving up

    [Header("Strobe Stun")]
    [SerializeField] private float stunLinger = 1f;       // stays stunned this long after the strobe stops hitting it
    [SerializeField] private Color stunTint = new Color(0.7f, 0.8f, 1f);

    [Header("Pathfinding")]
    [SerializeField] private float cellSize = 0.5f;       // grid resolution
    [SerializeField] private float bodyPadding = 0.08f;   // extra space kept around its body when planning paths
    [SerializeField] private int maxSearchCells = 5000;

    [Header("Animation")]
    [SerializeField] private string animPrefix = "Demon_Walk_";  // Demon_Walk_Down / _Left / _Right / _Up

    [Header("Game Over")]
    [SerializeField] private string gameOverText = "You Died";
    [SerializeField] private string restartText = "Press R to restart";

    public static bool IsGameOver { get; private set; }

    private enum State { Wander, Investigate, Chase, Search }
    private State state = State.Wander;

    // components
    private Rigidbody2D rb;
    private Animator anim;
    private SpriteRenderer sr;
    private Collider2D[] ownColliders;
    private Color normalColor;

    // player
    private Transform player;
    private Rigidbody2D playerRb;
    private PlayerMovement movement;
    private PlayerHiding hiding;
    private PlayerFlashlight flashlight;
    private Collider2D[] playerColliders;

    // movement
    private Vector2 home;
    private Vector2 target;
    private Vector2 lastKnown;
    private bool hasTarget;
    private List<Vector2> path = new List<Vector2>();
    private int pathIndex;
    private float nextRepath;
    private Vector2 pathGoal;
    private Vector2 desiredVelocity;
    private float stateTimer;
    private float stuckTimer;
    private float stunTimer;
    private string currentAnim;

    private Texture2D pixel;
    private readonly Collider2D[] overlapBuffer = new Collider2D[8];
    private ContactFilter2D solidFilter;
    private Vector2 bodySize = new Vector2(0.56f, 0.9f);  // measured from its collider in Awake
    private Vector2 bodyOffset;                            // collider center relative to the demon's position
    private float unstickTimer;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();
        ownColliders = GetComponents<Collider2D>();

        // measure its body so paths leave room for the whole collider, not just a small circle
        // and give it zero friction so it slides along walls instead of sticking to corners
        var slippery = new PhysicsMaterial2D("DemonNoFriction") { friction = 0f, bounciness = 0f };
        rb.sharedMaterial = slippery;
        foreach (var col in ownColliders)
        {
            col.sharedMaterial = slippery;
            if (!col.isTrigger && col.bounds.size.x > 0.01f)
            {
                bodySize = col.bounds.size;
                bodyOffset = (Vector2)(col.bounds.center - transform.position);
            }
        }
        normalColor = sr != null ? sr.color : Color.white;
        home = transform.position;
        currentAnim = animPrefix + "Down";

        solidFilter = new ContactFilter2D();
        solidFilter.useTriggers = false;

        pixel = new Texture2D(1, 1);
        pixel.SetPixel(0, 0, Color.white);
        pixel.Apply();

        IsGameOver = false;
    }

    void Start()
    {
        movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null)
        {
            player = movement.transform;
            playerRb = movement.GetComponent<Rigidbody2D>();
            hiding = movement.GetComponent<PlayerHiding>();
            flashlight = movement.GetComponent<PlayerFlashlight>();
            playerColliders = movement.GetComponents<Collider2D>();
        }
    }

    // ------------------------------------------------------------------ main loop

    void Update()
    {
        if (IsGameOver)
        {
            desiredVelocity = Vector2.zero;
            var kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame) Restart();
            return;
        }
        if (player == null) return;

        bool hidden = hiding != null && hiding.IsHidden;

        // freeze while the player is reading / using the safe (movement off, but not hiding)
        if (movement != null && !movement.enabled && !hidden)
        {
            Stop();
            return;
        }

        // strobe stun
        if (InStrobe(hidden)) stunTimer = stunLinger;
        if (stunTimer > 0f)
        {
            stunTimer -= Time.deltaTime;
            if (sr != null) sr.color = stunTint;
            Stop();
            return;
        }
        if (sr != null) sr.color = normalColor;

        Sense(hidden);
        Think(hidden);
        FollowPath();
        Animate();
    }

    void FixedUpdate()
    {
        rb.linearVelocity = desiredVelocity;
    }

    void Stop()
    {
        desiredVelocity = Vector2.zero;
        anim.speed = 0f;
    }

    // ------------------------------------------------------------------ senses

    void Sense(bool hidden)
    {
        if (hidden) return;  // can't sense a player in a closet

        Vector2 me = transform.position;
        Vector2 p = player.position;
        float dist = Vector2.Distance(me, p);

        // sight: always detected inside sight range
        if (dist <= sightRange)
        {
            state = State.Chase;
            lastKnown = p;
            SetTarget(p);
            return;
        }

        // hearing: footsteps, louder when sprinting, blocked by walls and closed doors
        bool moving = playerRb != null && playerRb.linearVelocity.sqrMagnitude > 0.05f;
        if (!moving) return;

        bool sprinting = movement != null && movement.IsSprinting;
        float noise = sprinting ? sprintNoiseRange : walkNoiseRange;
        if (dist <= noise && !SoundBlocked(me, p))
        {
            lastKnown = p;
            if (state == State.Chase) SetTarget(p);  // keeps up the chase while it can hear you
            else
            {
                state = State.Investigate;
                SetTarget(p);
            }
        }
    }

    // walls (tilemaps) and closed doors block sound and the strobe; furniture doesn't
    bool SoundBlocked(Vector2 from, Vector2 to)
    {
        var hits = Physics2D.LinecastAll(from, to);
        foreach (var h in hits)
        {
            if (h.collider == null || h.collider.isTrigger) continue;
            if (IsWallOrDoor(h.collider)) return true;
        }
        return false;
    }

    static bool IsWallOrDoor(Collider2D c)
    {
        if (c is TilemapCollider2D || c is CompositeCollider2D) return true;
        return c.GetComponent<SlidingDoor>() != null
            || c.GetComponent<LockedSceneDoor>() != null
            || c.GetComponent<SceneDoor>() != null;
    }

    bool InStrobe(bool hidden)
    {
        if (hidden || flashlight == null || !flashlight.IsStrobing || flashlight.Beam == null) return false;

        var beam = flashlight.Beam;
        Vector2 origin = beam.transform.position;
        Vector2 toMe = (Vector2)transform.position - origin;

        if (toMe.magnitude > beam.pointLightOuterRadius + 0.3f) return false;
        if (Vector2.Angle(beam.transform.up, toMe) > beam.pointLightOuterAngle * 0.5f + 5f) return false;
        return !SoundBlocked(origin, transform.position);
    }

    // ------------------------------------------------------------------ decisions

    void Think(bool hidden)
    {
        switch (state)
        {
            case State.Chase:
                // lost the player (hid, or out of sight and silent): go check the last spot
                bool canSense = !hidden && Vector2.Distance(transform.position, player.position) <= sightRange;
                if (!canSense)
                {
                    state = State.Investigate;
                    SetTarget(lastKnown);
                }
                break;

            case State.Investigate:
                if (Arrived() || !hasTarget)
                {
                    state = State.Search;
                    stateTimer = searchTime;
                    ClearTarget();
                }
                break;

            case State.Search:
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f)
                {
                    state = State.Wander;
                    stateTimer = wanderPause;
                }
                break;

            case State.Wander:
                if (!hasTarget || Arrived())
                {
                    ClearTarget();
                    stateTimer -= Time.deltaTime;
                    if (stateTimer <= 0f)
                    {
                        PickWanderPoint();
                        stateTimer = wanderPause;
                    }
                }
                break;
        }
    }

    float CurrentSpeed()
    {
        switch (state)
        {
            case State.Chase: return chaseSpeed;
            case State.Investigate: return investigateSpeed;
            case State.Wander: return wanderSpeed;
            default: return 0f;
        }
    }

    void SetTarget(Vector2 t)
    {
        if (!hasTarget || Vector2.Distance(t, target) > 0.5f) nextRepath = 0f;  // repath right away if it moved
        target = t;
        hasTarget = true;
    }

    void ClearTarget()
    {
        hasTarget = false;
        path.Clear();
    }

    bool Arrived() => hasTarget && Vector2.Distance(transform.position, target) < cellSize;

    void PickWanderPoint()
    {
        for (int i = 0; i < 12; i++)
        {
            Vector2 p = home + Random.insideUnitCircle * wanderRadius;
            if (!Walkable(p, null)) continue;
            var found = FindPath(transform.position, p);
            if (found != null && found.Count > 0)
            {
                target = p;
                hasTarget = true;
                path = found;
                pathIndex = 0;
                pathGoal = p;
                nextRepath = Time.time + 2f;
                return;
            }
        }
    }

    // ------------------------------------------------------------------ moving

    void FollowPath()
    {
        float speed = CurrentSpeed();
        if (!hasTarget || speed <= 0f)
        {
            desiredVelocity = Vector2.zero;
            return;
        }

        // recompute the path now and then (more often while chasing)
        if (Time.time >= nextRepath || Vector2.Distance(pathGoal, target) > 0.75f)
        {
            var found = FindPath(transform.position, target);
            nextRepath = Time.time + (state == State.Chase ? 0.3f : 0.7f);
            pathGoal = target;
            if (found == null)
            {
                // no way there (e.g. behind a closed door): give up on this target
                path.Clear();
                if (state == State.Wander) ClearTarget();
                else if (state == State.Investigate) { ClearTarget(); }
                desiredVelocity = Vector2.zero;
                return;
            }
            path = found;
            pathIndex = 0;
        }

        if (pathIndex >= path.Count)
        {
            desiredVelocity = Vector2.zero;
            return;
        }

        Vector2 me = transform.position;
        Vector2 next = path[pathIndex];
        if (Vector2.Distance(me, next) < 0.2f)
        {
            pathIndex++;
            if (pathIndex >= path.Count) { desiredVelocity = Vector2.zero; return; }
            next = path[pathIndex];
        }
        Vector2 toNext = next - me;
        desiredVelocity = toNext.normalized * speed;

        // caught on a corner: slide straight along one axis to get around it
        if (unstickTimer > 0f)
        {
            unstickTimer -= Time.deltaTime;
            bool horizontal = Mathf.Abs(toNext.x) > Mathf.Abs(toNext.y);
            // move along the smaller direction first, which steps away from the corner
            desiredVelocity = horizontal
                ? new Vector2(0f, Mathf.Sign(toNext.y == 0f ? 1f : toNext.y)) * speed
                : new Vector2(Mathf.Sign(toNext.x == 0f ? 1f : toNext.x), 0f) * speed;
        }

        // not moving even though it's trying to
        if (rb.linearVelocity.magnitude < speed * 0.25f)
        {
            stuckTimer += Time.deltaTime;
            if (stuckTimer > 0.25f && unstickTimer <= 0f) unstickTimer = 0.2f;  // quick sidestep
            if (stuckTimer > 1f)
            {
                // still stuck: plan a fresh path (or pick a new wander spot)
                stuckTimer = 0f;
                nextRepath = 0f;
                if (state == State.Wander) ClearTarget();
            }
        }
        else stuckTimer = 0f;
    }

    void Animate()
    {
        if (desiredVelocity.sqrMagnitude < 0.01f)
        {
            anim.Play(currentAnim, 0, 0f);
            anim.speed = 0f;
            return;
        }

        string dir;
        if (Mathf.Abs(desiredVelocity.x) > Mathf.Abs(desiredVelocity.y))
            dir = desiredVelocity.x > 0 ? "Right" : "Left";
        else
            dir = desiredVelocity.y > 0 ? "Up" : "Down";

        string next = animPrefix + dir;
        if (next != currentAnim)
        {
            currentAnim = next;
            anim.Play(currentAnim, 0, 0f);
        }
        anim.speed = state == State.Chase ? 1.4f : 1f;
    }

    // ------------------------------------------------------------------ catching the player

    void OnCollisionEnter2D(Collision2D c) => TryCatch(c.collider);
    void OnCollisionStay2D(Collision2D c) => TryCatch(c.collider);

    void TryCatch(Collider2D other)
    {
        if (IsGameOver || stunTimer > 0f || player == null) return;
        if (other.GetComponent<PlayerMovement>() == null) return;
        if (hiding != null && hiding.IsHidden) return;
        if (movement != null && !movement.enabled) return;  // reading / using the safe

        IsGameOver = true;
        Time.timeScale = 0f;
        if (movement != null) movement.enabled = false;
    }

    void Restart()
    {
        Time.timeScale = 1f;
        IsGameOver = false;
        PlayerInventory.PrepareRestart();        // back to what you had when you entered the room
        SceneDoor.NextSpawn = SpawnPoint.LastUsed; // back at the door you came in through
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    void OnGUI()
    {
        if (!IsGameOver) return;

        GUI.color = new Color(0.25f, 0f, 0f, 0.85f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), pixel);
        GUI.color = Color.white;

        var big = new GUIStyle(GUI.skin.label) { fontSize = 96, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        big.normal.textColor = new Color(0.85f, 0.1f, 0.1f);
        GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, 140), gameOverText, big);

        var small = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
        small.normal.textColor = new Color(1f, 1f, 1f, 0.8f);
        GUI.Label(new Rect(0, Screen.height * 0.3f + 160, Screen.width, 40), restartText, small);
    }

    void OnDestroy()
    {
        if (IsGameOver) Time.timeScale = 1f;
    }

    // ------------------------------------------------------------------ pathfinding (A* on a grid)

    Vector2Int ToCell(Vector2 p) => new Vector2Int(Mathf.RoundToInt(p.x / cellSize), Mathf.RoundToInt(p.y / cellSize));
    Vector2 ToWorld(Vector2Int c) => new Vector2(c.x * cellSize, c.y * cellSize);

    bool Walkable(Vector2 p, Dictionary<Vector2Int, bool> cache)
    {
        Vector2Int c = ToCell(p);
        if (cache != null && cache.TryGetValue(c, out bool known)) return known;

        bool free = true;
        Vector2 checkSize = bodySize + Vector2.one * (bodyPadding * 2f);
        int n = Physics2D.OverlapBox(ToWorld(c) + bodyOffset, checkSize, 0f, solidFilter, overlapBuffer);
        for (int i = 0; i < n; i++)
        {
            var hit = overlapBuffer[i];
            if (System.Array.IndexOf(ownColliders, hit) >= 0) continue;
            if (playerColliders != null && System.Array.IndexOf(playerColliders, hit) >= 0) continue;
            free = false;
            break;
        }
        if (cache != null) cache[c] = free;
        return free;
    }

    List<Vector2> FindPath(Vector2 startPos, Vector2 goalPos)
    {
        var cache = new Dictionary<Vector2Int, bool>();
        Vector2Int start = ToCell(startPos);
        Vector2Int goal = ToCell(goalPos);
        cache[start] = true;  // wherever the demon stands counts as open

        // if the goal itself is blocked (e.g. the player is next to furniture), use the nearest open cell
        if (!Walkable(ToWorld(goal), cache))
        {
            bool found = false;
            for (int r = 1; r <= 2 && !found; r++)
                for (int dx = -r; dx <= r && !found; dx++)
                    for (int dy = -r; dy <= r && !found; dy++)
                    {
                        var c = new Vector2Int(goal.x + dx, goal.y + dy);
                        if (Walkable(ToWorld(c), cache)) { goal = c; found = true; }
                    }
            if (!found) return null;
        }

        var open = new MinHeap();
        var cameFrom = new Dictionary<Vector2Int, Vector2Int>();
        var gScore = new Dictionary<Vector2Int, float> { [start] = 0f };
        open.Push(start, Heuristic(start, goal));
        int expanded = 0;

        while (open.Count > 0 && expanded < maxSearchCells)
        {
            Vector2Int cur = open.Pop();
            if (cur == goal) return BuildPath(cameFrom, cur);
            expanded++;

            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    var nb = new Vector2Int(cur.x + dx, cur.y + dy);
                    if (!Walkable(ToWorld(nb), cache)) continue;
                    // no cutting corners past walls
                    if (dx != 0 && dy != 0 &&
                        (!Walkable(ToWorld(new Vector2Int(cur.x + dx, cur.y)), cache) ||
                         !Walkable(ToWorld(new Vector2Int(cur.x, cur.y + dy)), cache))) continue;

                    float step = (dx != 0 && dy != 0) ? 1.414f : 1f;
                    float g = gScore[cur] + step;
                    if (gScore.TryGetValue(nb, out float old) && g >= old) continue;
                    gScore[nb] = g;
                    cameFrom[nb] = cur;
                    open.Push(nb, g + Heuristic(nb, goal));
                }
        }
        return null;  // unreachable (closed door in the way) or too far
    }

    static float Heuristic(Vector2Int a, Vector2Int b)
    {
        int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
        return Mathf.Max(dx, dy) + 0.414f * Mathf.Min(dx, dy);
    }

    List<Vector2> BuildPath(Dictionary<Vector2Int, Vector2Int> cameFrom, Vector2Int cur)
    {
        var cells = new List<Vector2> { ToWorld(cur) };
        while (cameFrom.TryGetValue(cur, out var prev))
        {
            cur = prev;
            cells.Add(ToWorld(cur));
        }
        cells.Reverse();
        if (cells.Count > 1) cells.RemoveAt(0);  // skip the cell it's already standing in
        return cells;
    }

    // small priority queue for A*
    class MinHeap
    {
        private readonly List<(Vector2Int cell, float f)> items = new List<(Vector2Int, float)>();
        public int Count => items.Count;

        public void Push(Vector2Int cell, float f)
        {
            items.Add((cell, f));
            int i = items.Count - 1;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (items[parent].f <= items[i].f) break;
                (items[parent], items[i]) = (items[i], items[parent]);
                i = parent;
            }
        }

        public Vector2Int Pop()
        {
            var top = items[0].cell;
            items[0] = items[items.Count - 1];
            items.RemoveAt(items.Count - 1);
            int i = 0;
            while (true)
            {
                int l = i * 2 + 1, r = l + 1, smallest = i;
                if (l < items.Count && items[l].f < items[smallest].f) smallest = l;
                if (r < items.Count && items[r].f < items[smallest].f) smallest = r;
                if (smallest == i) break;
                (items[smallest], items[i]) = (items[i], items[smallest]);
                i = smallest;
            }
            return top;
        }
    }

    // ------------------------------------------------------------------ editor helpers

    // select the Demon to see its ranges in the Scene view
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, sightRange);
        Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, walkNoiseRange);
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, sprintNoiseRange);
    }
}
