using System.Collections;
using UnityEngine;

// What happens once the final boss is beaten: the hero loses control, the castle shakes and rumbles, the hero runs
// for the exit, and the screen fades into an interlude chapter, which then carries on to the ending scene.
[DefaultExecutionOrder(10000)]
public class BossEnding : MonoBehaviour
{
    [Tooltip("The boss whose defeat starts the ending.")]
    [SerializeField] private GameObject boss;

    [Tooltip("Seconds after the boss is beaten before the shaking starts, so its death plays out.")]
    [SerializeField] private float delay = 2.5f;

    [Header("Shaking")]
    [SerializeField] private float shakeTime = 2.5f;
    [Tooltip("How far the view jolts, in units.")]
    [SerializeField] private float shakeStrength = 0.25f;
    [Tooltip("Looped while the castle shakes.")]
    [SerializeField] private AudioClip rumble;
    [SerializeField, Range(0f, 1f)] private float rumbleVolume = 0.9f;

    [Header("Leaving")]
    [Tooltip("Which way the hero runs: 1 right, -1 left.")]
    [SerializeField] private int runDirection = 1;
    [Tooltip("How fast the hero walks out, as a share of their running speed.")]
    [SerializeField, Range(0.1f, 1f)] private float walkPace = 0.55f;
    [Tooltip("Seconds the hero walks before the screen starts to fade; they keep walking as it fades.")]
    [SerializeField] private float runTime = 1f;
    [Tooltip("Colliders switched off as the hero leaves, e.g. a blocked doorway they walk out through.")]
    [SerializeField] private Collider2D[] openWhenLeaving = new Collider2D[0];

    [Header("Next")]
    [SerializeField] private string interludeScene = "Interlude";
    [Tooltip("Chapter of the interlude to show.")]
    [SerializeField] private string chapter = "Ending";
    [Tooltip("Scene loaded once the interlude is over.")]
    [SerializeField] private string nextScene = "Ending";

    private string bossKey;
    private bool started;
    private float shakeUntil;
    private AudioSource rumbleSource;

    private void Start()
    {
        var enemy = boss != null ? boss.GetComponent<Enemy>() : null;
        if (enemy != null) bossKey = enemy.DefeatKey;
        // Already beaten when the scene loads (a save made afterwards): nothing to do.
        if (enemy == null || string.IsNullOrEmpty(bossKey) || WorldState.IsSet(bossKey)) enabled = false;
    }

    private void Update()
    {
        if (!started && WorldState.IsSet(bossKey))
        {
            started = true;
            StartCoroutine(Run());
        }
    }

    private IEnumerator Run()
    {
        var hero = FindFirstObjectByType<HeroController>();
        yield return new WaitForSeconds(delay);
        if (hero == null || hero.Stats.Health.IsDead) yield break;

        hero.SetInputEnabled(false);
        hero.WalkScripted(0f);

        // The castle begins to shake and crumble.
        if (rumble != null)
        {
            rumbleSource = gameObject.AddComponent<AudioSource>();
            rumbleSource.clip = rumble;
            rumbleSource.loop = true;
            rumbleSource.volume = rumbleVolume;
            rumbleSource.outputAudioMixerGroup = VolumeSettings.SfxGroup;
            rumbleSource.Play();
        }
        shakeUntil = Time.time + shakeTime + runTime + 2f;
        yield return new WaitForSeconds(shakeTime);

        // The hero walks out, and keeps walking as the screen fades to black.
        foreach (Collider2D c in openWhenLeaving) if (c != null) c.enabled = false;
        hero.WalkScripted(runDirection * walkPace);
        yield return new WaitForSeconds(runTime);
        SceneTravel.TravelThroughInterlude(hero, interludeScene, chapter, nextScene, "");

        // Leaving takes the hero's control away again, which stops them; keep them walking until the scene goes.
        while (hero != null)
        {
            hero.WalkScripted(runDirection * walkPace);
            yield return null;
        }
    }

    // After the camera has been placed for the frame, so the jolt shows on top of where it's following.
    private void LateUpdate()
    {
        if (Time.time >= shakeUntil || Camera.main == null) return;
        Vector2 jolt = Random.insideUnitCircle * shakeStrength;
        Camera.main.transform.position += new Vector3(jolt.x, jolt.y, 0f);
    }
}
