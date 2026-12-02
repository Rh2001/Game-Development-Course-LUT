using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

// The town's opening, played once, straight after the intro's story: the camera holds still while the hero walks in
// from past the left edge of the screen and says their piece, then they head off to the right with the camera
// following, and get control back as the town's music starts and the HUD fades in. Any other arrival, e.g. coming
// back from a level or loading a save, starts straight away with the music playing and the HUD showing.
[DefaultExecutionOrder(-500)]
public class HubOpening : MonoBehaviour
{
    [Tooltip("World flag the intro sets as it hands over to this scene. The opening only plays while it's set, and clears it.")]
    [SerializeField] private string pendingFlag = "hub_opening_pending";

    [Tooltip("What the hero says once they've walked in.")]
    [SerializeField] private Dialogue monologue;

    [Tooltip("The scene's music, held back until the hero gets control, then faded in.")]
    [SerializeField] private AudioSource music;

    [Tooltip("Played while the hero talks, then crossfaded into the scene's music as they get control.")]
    [SerializeField] private AudioClip monologueMusic;
    [SerializeField, Range(0f, 1f)] private float monologueVolume = 0.8f;
    [Tooltip("Seconds the talking music takes to fade in.")]
    [SerializeField] private float monologueFadeIn = 1.5f;
    [Tooltip("Seconds the talking music takes to give way to the scene's music.")]
    [SerializeField] private float crossfadeTime = 3f;

    [Tooltip("Seconds the scene takes to fade in from black.")]
    [SerializeField] private float sceneFadeIn = 2.5f;

    [Tooltip("The HUD, hidden until the hero gets control, then faded in.")]
    [SerializeField] private CanvasGroup hud;
    [SerializeField] private float hudFadeTime = 1.2f;

    [Header("Walking in")]
    [SerializeField] private CinemachineCamera followCamera;
    [Tooltip("What the camera looks at while the hero walks in and talks. The hero starts just past the left edge of the view.")]
    [SerializeField] private Transform cameraHold;
    [Tooltip("The ground at the left end of the town. While the hero walks in, an invisible floor carries on from its left end, so on any screen width they can start out of sight.")]
    [SerializeField] private Collider2D leftmostGround;
    [Tooltip("Colliders switched off while the hero walks in, e.g. the town's left wall, so they can start out of sight beyond it.")]
    [SerializeField] private Collider2D[] openWhileEntering = new Collider2D[0];
    [Tooltip("Where the hero stops to talk.")]
    [SerializeField] private Transform standSpot;
    [Tooltip("How fast the hero walks, as a share of their running speed.")]
    [SerializeField, Range(0.1f, 1f)] private float walkPace = 1f;
    [Tooltip("Seconds after the scene starts fading in before the hero walks in.")]
    [SerializeField] private float startDelay = 0.6f;
    [Tooltip("Seconds between stopping and the first line.")]
    [SerializeField] private float pauseBeforeTalking = 0.6f;

    [Header("Walking on")]
    [Tooltip("Seconds the hero walks on to the right, with the camera following, before they get control.")]
    [SerializeField] private float walkOnTime = 1.3f;

    private HeroController hero;
    private bool playing;
    private Image black;
    private AudioSource monologueSource;

    private void Awake()
    {
        playing = WorldState.IsSet(pendingFlag);
        if (!playing) return;

        WorldState.Unset(pendingFlag);
        hero = FindFirstObjectByType<HeroController>();
        if (hero == null) { playing = false; return; }

        if (music != null) music.Stop();
        if (hud != null) hud.alpha = 0f;
        if (followCamera != null && cameraHold != null) followCamera.Follow = cameraHold;

        // Black from the very first frame, until the opening fades the scene in.
        var canvas = new GameObject("Opening Fade").AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        black = new GameObject("Black").AddComponent<Image>();
        black.transform.SetParent(canvas.transform, false);
        black.rectTransform.anchorMin = Vector2.zero;
        black.rectTransform.anchorMax = Vector2.one;
        black.rectTransform.offsetMin = Vector2.zero;
        black.rectTransform.offsetMax = Vector2.zero;
        black.color = Color.black;
        black.raycastTarget = false;
    }

    private void Start()
    {
        if (playing) StartCoroutine(Play());
    }

    private IEnumerator Play()
    {
        // Music set to play on awake may have started after Awake; the opening is silent until the hero gets control.
        if (music != null) music.Stop();
        hero.SetInputEnabled(false);

        // Just out of sight past the left edge of the view, once the camera has settled on its hold (still black).
        yield return null;
        yield return null;
        Camera view = Camera.main;
        float halfWidth = view != null ? view.orthographicSize * view.aspect : 10f;
        float cameraX = view != null ? view.transform.position.x : (cameraHold != null ? cameraHold.position.x : hero.transform.position.x);
        foreach (Collider2D blocker in openWhileEntering) if (blocker != null) blocker.enabled = false;
        hero.PlaceAt(hero.transform.position, 1);
        float startX = cameraX - halfWidth - VisibleReach(hero) - 0.5f;
        GameObject floor = ExtendGround(startX - 2f);
        hero.PlaceAt(new Vector2(startX, hero.transform.position.y), 1);

        // He walks in while the scene is still fading in.
        StartCoroutine(FadeIn());
        yield return new WaitForSeconds(startDelay);

        float stopAt = standSpot != null ? standSpot.position.x : cameraX;
        while (hero.transform.position.x < stopAt)
        {
            hero.WalkScripted(walkPace);
            yield return null;
        }
        hero.WalkScripted(0f);
        foreach (Collider2D blocker in openWhileEntering) if (blocker != null) blocker.enabled = true;
        if (floor != null) Destroy(floor);
        yield return new WaitForSeconds(pauseBeforeTalking);

        if (monologueMusic != null) StartCoroutine(StartMonologueMusic());
        if (monologue != null)
        {
            bool done = false;
            monologue.Play(() => done = true);
            while (!done) yield return null;
        }

        // Off to the right, the camera catching up with him.
        if (followCamera != null) followCamera.Follow = hero.transform;
        for (float t = 0f; t < walkOnTime; t += Time.deltaTime)
        {
            hero.WalkScripted(walkPace);
            yield return null;
        }

        hero.SetInputEnabled(true);

        // The talking music gives way to the scene's music as the HUD fades in.
        float musicVolume = music != null ? music.volume : 0f;
        float talkVolume = monologueSource != null ? monologueSource.volume : 0f;
        if (music != null)
        {
            music.volume = 0f;
            music.Play();
        }
        float fadeTime = Mathf.Max(hudFadeTime, crossfadeTime);
        for (float t = 0f; t < fadeTime; t += Time.deltaTime)
        {
            if (hud != null) hud.alpha = Mathf.Clamp01(t / hudFadeTime);
            float k = Mathf.Clamp01(t / crossfadeTime);
            if (music != null) music.volume = musicVolume * k;
            if (monologueSource != null) monologueSource.volume = talkVolume * (1f - k);
            yield return null;
        }
        if (hud != null) hud.alpha = 1f;
        if (music != null) music.volume = musicVolume;
        if (monologueSource != null) Destroy(monologueSource);
    }

    // How far the hero's drawn art reaches past their position, ahead of them: the outline of the sprite, not its
    // frame, which has a lot of empty space around the art. A little extra for running frames reaching further.
    private static float VisibleReach(HeroController hero)
    {
        var look = hero.GetComponentInChildren<SpriteRenderer>();
        if (look == null || look.sprite == null) return 1.5f;
        float reach = 0f;
        foreach (Vector2 point in look.sprite.vertices)
        {
            Vector3 world = look.transform.TransformPoint(look.flipX ? new Vector3(-point.x, point.y) : (Vector3)point);
            reach = Mathf.Max(reach, world.x - hero.transform.position.x);
        }
        return reach + 0.5f;
    }

    // A temporary invisible floor from the left end of the town's ground out to fromX.
    private GameObject ExtendGround(float fromX)
    {
        if (leftmostGround == null) return null;
        Bounds ground = leftmostGround.bounds;
        if (fromX >= ground.min.x) return null;

        var floor = new GameObject("Entrance Floor");
        floor.layer = leftmostGround.gameObject.layer;
        floor.transform.position = new Vector3((fromX + ground.min.x + 0.5f) / 2f, ground.center.y, 0f);
        var box = floor.AddComponent<BoxCollider2D>();
        box.size = new Vector2(ground.min.x + 0.5f - fromX, ground.size.y);
        box.sharedMaterial = leftmostGround.sharedMaterial;
        return floor;
    }

    private IEnumerator FadeIn()
    {
        for (float t = 0f; t < sceneFadeIn; t += Time.deltaTime)
        {
            black.color = new Color(0f, 0f, 0f, 1f - t / sceneFadeIn);
            yield return null;
        }
        Destroy(black.canvas.gameObject);
    }

    private IEnumerator StartMonologueMusic()
    {
        monologueSource = gameObject.AddComponent<AudioSource>();
        monologueSource.clip = monologueMusic;
        monologueSource.loop = true;
        monologueSource.volume = 0f;
        monologueSource.outputAudioMixerGroup = music != null && music.outputAudioMixerGroup != null ? music.outputAudioMixerGroup : VolumeSettings.MasterGroup;
        monologueSource.Play();
        for (float t = 0f; t < monologueFadeIn && monologueSource != null; t += Time.deltaTime)
        {
            monologueSource.volume = monologueVolume * t / monologueFadeIn;
            yield return null;
        }
        if (monologueSource != null) monologueSource.volume = monologueVolume;
    }
}
