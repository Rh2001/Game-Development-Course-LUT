using UnityEngine;
using UnityEngine.Audio;

// What every lever shares: pulling it with Interact, the handle flicking upright for a moment as it's pulled, the
// pull sound, and switching its trigger (and with it the prompt) off once there's nothing left to do. Each kind of
// lever says what pulling it does and which sprite the handle rests on.
[RequireComponent(typeof(BoxCollider2D), typeof(InteractionPrompt))]
public abstract class Lever : MonoBehaviour, IInteractable
{
    [Tooltip("Shows the lever.")]
    [SerializeField] private SpriteRenderer handle;

    [Tooltip("The lever upright, shown for a moment while it's being pulled.")]
    [SerializeField] private Sprite pullingSprite;

    [Tooltip("Seconds the lever spends upright when pulled.")]
    [SerializeField, Min(0f)] private float pullTime = 0.08f;

    [Header("Sound")]
    [Tooltip("Mixer group the lever's sound plays through.")]
    [SerializeField] private AudioMixerGroup output;

    [Tooltip("Played when the lever is pulled.")]
    [SerializeField] private AudioClip pullSound;

    [Tooltip("Volume of the pull sound.")]
    [SerializeField, Range(0f, 1f)] private float pullVolume = 0.8f;

    private BoxCollider2D area;
    private AudioSource audioSource;
    private float pullTimer;

    // Whether pulling it would do anything right now.
    protected abstract bool CanPull { get; }

    // What pulling it does.
    protected abstract void Pull();

    // The sprite the handle rests on, or null to leave it as it is.
    protected abstract Sprite RestingSprite { get; }

    // True once there's nothing left to do here; the trigger then goes, taking the prompt with it.
    protected abstract bool Finished { get; }

#if UNITY_EDITOR
    protected virtual void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
        handle = GetComponentInChildren<SpriteRenderer>();
        output = VolumeSettings.SfxGroup;
        pullSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound Effects/drawbridge_lever.wav");
    }
#endif

    protected virtual void Awake()
    {
        area = GetComponent<BoxCollider2D>();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.outputAudioMixerGroup = output != null ? output : VolumeSettings.SfxGroup;
    }

    public void Interact(HeroController hero)
    {
        if (!CanPull) return;

        Pull();
        pullTimer = pullTime;
        if (pullSound != null) audioSource.PlayOneShot(pullSound, pullVolume);
    }

    private void LateUpdate()
    {
        pullTimer -= Time.deltaTime;
        Sprite resting = RestingSprite;
        if (handle != null && resting != null)
            handle.sprite = pullTimer > 0f && pullingSprite != null ? pullingSprite : resting;

        if (area.enabled && Finished) area.enabled = false;
    }
}
