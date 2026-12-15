using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Goes on a door that leads to another scene.
// Walk up to it and press F: the screen fades to black and the next scene loads.
// In the next scene, a SpawnPoint with the matching name decides where the player appears.
public class SceneDoor : MonoBehaviour
{
    [Header("Destination")]
    [SerializeField] private string sceneToLoad = "Hallway";      // exact name of the scene file
    [SerializeField] private string spawnPointName = "FromDiningRoom"; // SpawnPoint to arrive at

    [Header("Interaction")]
    [SerializeField] private float interactDistance = 1f;
    [SerializeField] private string prompt = "Press F to enter";
    [SerializeField] private int promptFontSize = 28;
    [SerializeField] private float fadeTime = 0.6f;

    // Read by SpawnPoint in the next scene
    public static string NextSpawn;

    private Bounds doorBounds;
    private Transform player;
    private PlayerMovement movement;
    private PlayerHiding hiding;
    private bool leaving;
    private float fade;  // 0 = clear, 1 = black
    private GUIStyle promptStyle;
    private Texture2D pixel;

    void Awake()
    {
        var rend = GetComponent<Renderer>();
        doorBounds = rend != null ? rend.bounds : new Bounds(transform.position, Vector3.one);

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
        if (player == null || leaving) return false;
        if (hiding != null && hiding.IsHidden) return false;
        Vector3 nearest = doorBounds.ClosestPoint(player.position);
        return Vector2.Distance(nearest, player.position) <= interactDistance;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.fKey.wasPressedThisFrame && PlayerIsClose())
            StartCoroutine(Leave());
    }

    IEnumerator Leave()
    {
        leaving = true;
        if (movement != null) movement.enabled = false;

        for (float t = 0f; t < fadeTime; t += Time.deltaTime)
        {
            fade = t / fadeTime;
            yield return null;
        }
        fade = 1f;

        NextSpawn = spawnPointName;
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
        if (!PlayerIsClose() || Camera.main == null) return;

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
        Vector2 size = promptStyle.CalcSize(new GUIContent(prompt));
        GUI.Box(new Rect(screen.x - size.x / 2f, Screen.height - screen.y - size.y, size.x, size.y), prompt, promptStyle);
    }
}
