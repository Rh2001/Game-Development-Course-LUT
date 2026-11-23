using System.Collections;
using UnityEngine;
using UnityEngine.Audio;

// A door, like a portcullis, that stays shut while a boss is alive and slides up into the wall once the boss
// is beaten and gone. The boss's defeat is in the save file, so after loading that save the door is open.
[RequireComponent(typeof(SpriteRenderer))]
public class BossDoor : MonoBehaviour
{
    [Tooltip("The boss that keeps this door shut. The door opens once the boss is beaten and its body has gone.")]
    [SerializeField] private GameObject boss;

    [Tooltip("Seconds to wait after the boss has gone before the door starts to rise.")]
    [SerializeField, Min(0f)] private float delay = 0.8f;

    [Tooltip("Seconds the door takes to rise all the way into the wall.")]
    [SerializeField, Min(0.05f)] private float openTime = 2.4f;

    [Tooltip("How far the door jitters sideways while it rises, in art pixels.")]
    [SerializeField, Min(0)] private int shakePixels = 1;

    [Tooltip("How many times per second the door jitters while it rises.")]
    [SerializeField, Min(1f)] private float shakeRate = 24f;

    [Header("Sound")]
    [Tooltip("Mixer group the door's sounds play through, so the SFX volume setting controls them. Left empty, the SFX group is used.")]
    [SerializeField] private AudioMixerGroup output;

    [Tooltip("Looped while the door rises.")]
    [SerializeField] private AudioClip liftLoop;

    [Tooltip("Volume of the rising loop.")]
    [SerializeField, Range(0f, 1f)] private float liftVolume = 0.6f;

    [Tooltip("Played when the door is fully open.")]
    [SerializeField] private AudioClip openedSound;

    [Tooltip("Volume of the sound played once it's open.")]
    [SerializeField, Range(0f, 1f)] private float openedVolume = 0.8f;

    private const float LoopFadeTime = 0.2f;

    public bool IsOpen { get; private set; }
    public bool BossDefeated => WorldState.IsSet(bossKey);

    private SpriteRenderer door;
    private AudioSource loopSource;
    private AudioSource oneShotSource;
    private Sprite maskSprite;
    private GameObject mask;
    private Vector3 home;
    private string bossKey;
    private bool opening;
    private bool audioPaused;

#if UNITY_EDITOR
    private const string DefaultLiftLoop = "Assets/Sound Effects/drawbridge_chain_loop.wav";
    private const string DefaultOpened = "Assets/Sound Effects/drawbridge_lever.wav";

    private void Reset()
    {
        output = VolumeSettings.SfxGroup;
        liftLoop = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultLiftLoop);
        openedSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultOpened);
    }
#endif

    // The boss may already have switched itself off for being beaten in the save, but it still exists this
    // frame, so its save key can be read. The door is lifted one step so it's drawn in front of the wall.
    private void Awake()
    {
        door = GetComponent<SpriteRenderer>();
        door.sortingOrder += 1;
        home = transform.localPosition;

        var enemy = boss != null ? boss.GetComponent<Enemy>() : null;
        if (enemy != null) bossKey = enemy.DefeatKey;
        else Debug.LogWarning($"{name}: no boss with an Enemy component set, so the door never opens.", this);

        AudioMixerGroup group = output != null ? output : VolumeSettings.SfxGroup;
        loopSource = CreateSource(group);
        oneShotSource = CreateSource(group);
    }

    private void Start()
    {
        if (BossDefeated) ShowOpen();
    }

    private void OnDestroy()
    {
        if (maskSprite != null) Destroy(maskSprite);
        if (mask != null) Destroy(mask);
    }

    private AudioSource CreateSource(AudioMixerGroup group)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.outputAudioMixerGroup = group;
        return source;
    }

    private void Update()
    {
        PauseSoundWhileFrozen();
        if (IsOpen || opening || !BossDefeated) return;
        if (boss == null || !boss.activeInHierarchy) StartCoroutine(Open());
    }

    private void ShowOpen()
    {
        IsOpen = true;
        door.enabled = false;
    }

    private IEnumerator Open()
    {
        opening = true;
        yield return new WaitForSeconds(delay);

        Bounds shut = door.bounds;
        HideAbove(shut);
        PlayLoop();

        float pixel = Mathf.Abs(transform.lossyScale.x) / door.sprite.pixelsPerUnit;
        float rise = shut.size.y;
        int jitter = 0;
        float nextJitter = 0f;
        float timer = 0f;
        while (timer < openTime)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / openTime);
            if (timer >= nextJitter)
            {
                nextJitter = timer + 1f / shakeRate;
                jitter = shakePixels > 0 ? Random.Range(-shakePixels, shakePixels + 1) : 0;
            }

            Vector3 world = new Vector3(jitter * pixel, rise * t * t * (3f - 2f * t), 0f);
            transform.localPosition = home + (transform.parent != null ? transform.parent.InverseTransformVector(world) : world);
            yield return null;
        }

        ShowOpen();
        transform.localPosition = home;
        if (openedSound != null) oneShotSource.PlayOneShot(openedSound, openedVolume);
        yield return FadeLoop();
        opening = false;
    }

    // Only the part still inside the doorway is drawn, so the door looks like it rises into the wall above.
    private void HideAbove(Bounds doorway)
    {
        Texture2D white = Texture2D.whiteTexture;
        maskSprite = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);

        var spriteMask = new GameObject($"{name} Doorway Mask").AddComponent<SpriteMask>();
        spriteMask.sprite = maskSprite;
        spriteMask.transform.position = new Vector3(doorway.center.x, doorway.center.y, transform.position.z);
        spriteMask.transform.localScale = new Vector3(doorway.size.x + 0.5f, doorway.size.y, 1f);
        mask = spriteMask.gameObject;

        door.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
    }

    private void PlayLoop()
    {
        if (liftLoop == null) return;

        loopSource.clip = liftLoop;
        loopSource.loop = true;
        loopSource.volume = liftVolume;
        loopSource.Play();
    }

    private IEnumerator FadeLoop()
    {
        while (loopSource.isPlaying && loopSource.volume > 0f)
        {
            loopSource.volume = Mathf.MoveTowards(loopSource.volume, 0f, liftVolume * Time.deltaTime / LoopFadeTime);
            yield return null;
        }
        loopSource.Stop();
    }

    private void PauseSoundWhileFrozen()
    {
        bool frozen = Time.timeScale == 0f;
        if (frozen == audioPaused) return;

        audioPaused = frozen;
        if (frozen)
        {
            loopSource.Pause();
            oneShotSource.Pause();
        }
        else
        {
            loopSource.UnPause();
            oneShotSource.UnPause();
        }
    }
}
