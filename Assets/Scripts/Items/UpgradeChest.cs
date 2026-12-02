using System.Collections;
using UnityEngine;

// A chest the hero opens with Interact. It raises max health or max hearts for good, or gives an item (e.g. a key),
// shows a message above the hero in the level up style, and stays open: being opened is saved with the world state, so it's already open
// (and can't be opened again) whenever the scene loads after that.
[RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D), typeof(InteractionPrompt))]
public class UpgradeChest : MonoBehaviour, IInteractable
{
    public enum Upgrade
    {
        MaxHealth,
        MaxHearts,
        Item,
    }

    [Header("Upgrade")]
    [Tooltip("What opening the chest gives.")]
    [SerializeField] private Upgrade upgrade = Upgrade.MaxHealth;

    [Tooltip("How much it's raised by, or how many of the item it gives.")]
    [SerializeField, Min(1)] private int amount = 8;

    [Tooltip("The item it gives, when it gives an item.")]
    [SerializeField] private ItemDefinition item;

    [Tooltip("Shown above the hero when the chest opens, exactly like a level up: same text, glow, sound and freeze.")]
    [SerializeField] private string message = "Max health increased";

    [Header("Art")]
    [Tooltip("Shown while the chest is closed.")]
    [SerializeField] private Sprite closedSprite;

    [Tooltip("Played in order when the chest opens.")]
    [SerializeField] private Sprite[] openFrames;

    [Tooltip("Speed of the opening animation.")]
    [SerializeField, Min(1f)] private float framesPerSecond = 16f;

    [Tooltip("Frame of the opening animation on which the upgrade is given and the message appears.")]
    [SerializeField, Min(0)] private int rewardFrame = 10;

    [Header("Sound")]
    [Tooltip("Played when the chest starts to open.")]
    [SerializeField] private AudioClip[] openSounds;

    [Tooltip("Played when the upgrade is given, on top of the level up sound the message brings.")]
    [SerializeField] private AudioClip[] rewardSounds;

    [SerializeField, Range(0f, 1f)] private float volume = 1f;

    [Header("Save")]
    [Tooltip("Name the opened chest is saved under.")]
    [SerializeField] private string saveId = "";

    private SpriteRenderer sprite;
    private Collider2D area;
    private AudioSource audioSource;
    private bool opened;

    private string SaveKey => !string.IsNullOrEmpty(saveId) ? saveId : WorldState.SceneKey("chest", this);

    public bool IsOpen => opened;

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
        area = GetComponent<Collider2D>();
    }

    // The world state is restored before Start, both when a save loads and when the hero travels between scenes.
    private void Start()
    {
        if (WorldState.IsSet(SaveKey)) ShowOpened();
        else if (closedSprite != null) sprite.sprite = closedSprite;
    }

    public void Interact(HeroController hero)
    {
        if (opened) return;

        opened = true;
        WorldState.Set(SaveKey);
        // Switching the trigger off also hides the prompt and stops the hero interacting again.
        area.enabled = false;
        StartCoroutine(Open(hero));
    }

    private IEnumerator Open(HeroController hero)
    {
        PlayOne(openSounds);

        bool rewarded = false;
        var wait = new WaitForSeconds(1f / framesPerSecond);
        int count = openFrames != null ? openFrames.Length : 0;

        for (int i = 0; i < count; i++)
        {
            if (openFrames[i] != null) sprite.sprite = openFrames[i];
            if (!rewarded && i >= rewardFrame)
            {
                Reward(hero);
                rewarded = true;
            }
            yield return wait;
        }

        if (!rewarded) Reward(hero);
        ShowOpened();
    }

    private void Reward(HeroController hero)
    {
        if (hero == null) return;

        if (upgrade == Upgrade.MaxHealth) hero.Stats.IncreaseMaxHealth(amount);
        else if (upgrade == Upgrade.MaxHearts) hero.Stats.IncreaseMaxHearts(amount);
        else if (item != null) hero.Inventory.Add(item, amount);

        if (hero.TryGetComponent(out LevelUpPopup popup)) popup.ShowMessage(message);
        PlayOne(rewardSounds);
    }

    private void ShowOpened()
    {
        opened = true;
        area.enabled = false;
        if (openFrames != null && openFrames.Length > 0 && openFrames[openFrames.Length - 1] != null)
            sprite.sprite = openFrames[openFrames.Length - 1];
    }

    private void PlayOne(AudioClip[] clips)
    {
        AudioClip clip = Sfx.Pick(clips);
        if (clip == null) return;

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.outputAudioMixerGroup = VolumeSettings.SfxGroup;
        }
        audioSource.PlayOneShot(clip, volume);
    }
}
