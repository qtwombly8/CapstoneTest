using UnityEngine;

// Goes on an empty GameObject in a scene, placed where the player should appear
// when arriving through a door. The GameObject's name must match the door's
// "Spawn Point Name" (e.g. FromDiningRoom). The screen fades in on arrival.
public class SpawnPoint : MonoBehaviour
{
    [SerializeField] private float fadeTime = 0.6f;

    // the spawn point the player last arrived at (used when restarting after a game over)
    public static string LastUsed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetLastUsed() => LastUsed = null;

    private float fade;  // 1 = black, 0 = clear
    private Texture2D pixel;

    void Start()
    {
        if (SceneDoor.NextSpawn != gameObject.name) return;  // not the door we came through

        var movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null)
        {
            var rb = movement.GetComponent<Rigidbody2D>();
            movement.transform.position = transform.position;
            if (rb != null) rb.position = transform.position;
        }

        SceneDoor.NextSpawn = null;
        LastUsed = gameObject.name;  // remembered so a restart puts the player back here
        fade = 1f;
        pixel = new Texture2D(1, 1);
        pixel.SetPixel(0, 0, Color.white);
        pixel.Apply();
    }

    void Update()
    {
        if (fade > 0f) fade = Mathf.Max(0f, fade - Time.deltaTime / fadeTime);
    }

    void OnGUI()
    {
        if (fade <= 0f || pixel == null) return;
        GUI.color = new Color(0f, 0f, 0f, fade);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), pixel);
        GUI.color = Color.white;
    }

    // shows the spot in the Scene view so it's easy to place
    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, 0.4f);
    }
}
