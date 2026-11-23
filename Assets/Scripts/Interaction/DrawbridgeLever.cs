using UnityEngine;
using UnityEngine.Audio;

[RequireComponent(typeof(BoxCollider2D), typeof(InteractionPrompt))]
public class DrawbridgeLever : MonoBehaviour, IInteractable
{
    [Tooltip("The drawbridge this lever raises and lowers. Left empty, the nearest drawbridge in the scene is used.")]
    [SerializeField] private Drawbridge bridge;

    [Tooltip("Shows the lever.")]
    [SerializeField] private SpriteRenderer handle;

    [Tooltip("The lever while the bridge is up or going up.")]
    [SerializeField] private Sprite raisedSprite;

    [Tooltip("The lever upright, shown for a moment while it's being pulled.")]
    [SerializeField] private Sprite pullingSprite;

    [Tooltip("The lever while the bridge is down or going down.")]
    [SerializeField] private Sprite loweredSprite;

    [Tooltip("Seconds the lever spends upright when pulled.")]
    [SerializeField, Min(0f)] private float pullTime = 0.08f;

    [Tooltip("The lever can only lower the bridge. Once it's down the lever stops working, for one-way shortcuts.")]
    [SerializeField] private bool lowerOnly;

    [Header("Sound")]
    [Tooltip("Mixer group the lever's sound plays through, so the SFX volume setting controls it. Left empty, the SFX group is used.")]
    [SerializeField] private AudioMixerGroup output;

    [Tooltip("Played when the lever is pulled.")]
    [SerializeField] private AudioClip pullSound;

    [Tooltip("Volume of the pull sound.")]
    [SerializeField, Range(0f, 1f)] private float pullVolume = 0.8f;

    private BoxCollider2D area;
    private AudioSource audioSource;
    private float pullTimer;

#if UNITY_EDITOR
    private const string DefaultPullSound = "Assets/Sound Effects/drawbridge_lever.wav";

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
        handle = GetComponentInChildren<SpriteRenderer>();
        output = VolumeSettings.SfxGroup;
        pullSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultPullSound);
    }
#endif

    private void Awake()
    {
        area = GetComponent<BoxCollider2D>();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.outputAudioMixerGroup = output != null ? output : VolumeSettings.SfxGroup;
        if (bridge == null) bridge = NearestBridge();
    }

    private Drawbridge NearestBridge()
    {
        Drawbridge nearest = null;
        float best = float.MaxValue;
        foreach (Drawbridge candidate in FindObjectsByType<Drawbridge>(FindObjectsSortMode.None))
        {
            float distance = (candidate.transform.position - transform.position).sqrMagnitude;
            if (distance >= best) continue;
            best = distance;
            nearest = candidate;
        }
        return nearest;
    }

    public void Interact(HeroController hero)
    {
        if (bridge == null || bridge.IsMoving || UsedUp()) return;

        bridge.Toggle();
        pullTimer = pullTime;
        if (pullSound != null) audioSource.PlayOneShot(pullSound, pullVolume);
    }

    private bool UsedUp() => lowerOnly && bridge != null && bridge.IsLowered;

    // Switching the trigger off hides the prompt, since there's nothing left to do here.
    private void LateUpdate()
    {
        pullTimer -= Time.deltaTime;
        if (handle != null && bridge != null)
        {
            Sprite shown = pullTimer > 0f && pullingSprite != null ? pullingSprite
                : bridge.IsLowered ? loweredSprite : raisedSprite;
            if (shown != null) handle.sprite = shown;
        }

        if (area.enabled && UsedUp()) area.enabled = false;
    }
}
