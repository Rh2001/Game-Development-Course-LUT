using UnityEngine;

// A playable character standing in the world while the player uses another one. Talking to them offers a
// switch: they say their line, the player answers Yes, and behind a quick fade the two trade places. The player
// becomes this character, and the one they were playing waits here instead (the Partner NPC).
//
// They can have to be recruited first: a first meeting, a reminder each later talk until the hero carries the
// Required Item, then a hand-in conversation that takes the item and has them join. Joining is a world flag,
// so it's kept in the save file.
[RequireComponent(typeof(BoxCollider2D), typeof(InteractionPrompt))]
public class CompanionNpc : MonoBehaviour, IInteractable
{
    [Header("Character")]
    [Tooltip("Character Id this NPC stands in for.")]
    [SerializeField] private string characterId = "water_priestess";

    [Tooltip("The NPC standing in for the other character: shown here while the player is this one.")]
    [SerializeField] private CompanionNpc partner;

    [Header("Joining")]
    [Tooltip("World flag set once this character has joined.")]
    [SerializeField] private string joinedSaveId = "joined:water_priestess";

    [Tooltip("World flag set once the first meeting has played.")]
    [SerializeField] private string metSaveId = "met:water_priestess";

    [Tooltip("Played the first time the hero talks to them, before they've joined.")]
    [SerializeField] private Dialogue firstMeeting;

    [Tooltip("Played on every later talk until the hero carries the Required Item.")]
    [SerializeField] private Dialogue waiting;

    [Tooltip("Played when the hero comes back carrying the Required Item.")]
    [SerializeField] private Dialogue handIn;

    [Tooltip("The item they ask for.")]
    [SerializeField] private ItemDefinition requiredItem;

    [Tooltip("Take the Required Item out of the hero's inventory when it's handed in.")]
    [SerializeField] private bool takeItem = true;

    [Header("Switching")]
    [Tooltip("Played when the hero talks to them after they've joined, before the switch is offered.")]
    [SerializeField] private Dialogue switchOffer;

    [Tooltip("Asked with Yes / No after the switch offer.")]
    [SerializeField] private string switchQuestion = "Switch characters?";

    [Tooltip("Played as the two trade places.")]
    [SerializeField] private AudioClip[] switchSounds;

    [SerializeField, Range(0f, 1f)] private float switchVolume = 1f;

    private bool busy;
    private AudioSource audioSource;

    public string CharacterId => characterId;
    public bool Joined => string.IsNullOrEmpty(joinedSaveId) || WorldState.IsSet(joinedSaveId);

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void Awake()
    {
        if (!TryGetComponent(out InteractionPrompt _)) gameObject.AddComponent<InteractionPrompt>();
    }

    // In Start, because a scene change or a loaded save swaps in the right character after Awake.
    private void Start()
    {
        RefreshShown(FindFirstObjectByType<HeroController>());
    }

    public void RefreshShown(HeroController player)
    {
        SetShown(player == null || player.CharacterId != characterId);
    }

    private void SetShown(bool shown)
    {
        foreach (SpriteRenderer part in GetComponentsInChildren<SpriteRenderer>(true)) part.enabled = shown;
        foreach (Collider2D area in GetComponents<Collider2D>()) area.enabled = shown;
        if (TryGetComponent(out Animator animator)) animator.enabled = shown;
        if (TryGetComponent(out InteractionPrompt prompt)) prompt.enabled = shown;
        if (!shown && TryGetComponent(out SpeechBubble bubble)) bubble.Hide();
    }

    public void Interact(HeroController hero)
    {
        if (busy || Dialogue.AnyPlaying || ShopMenu.IsOpen || ConfirmPrompt.IsOpen || ScreenFader.IsBusy) return;
        if (hero.CharacterId == characterId) return;

        if (!Joined) Recruit(hero);
        else Talk(switchOffer, () => OfferSwitch(hero));
    }

    private void Recruit(HeroController hero)
    {
        if (!WorldState.IsSet(metSaveId))
        {
            WorldState.Set(metSaveId);
            Talk(firstMeeting, () =>
            {
                if (requiredItem == null) Join();
            });
            return;
        }

        if (requiredItem == null || hero.Inventory.Count(requiredItem) > 0)
        {
            Talk(handIn, () =>
            {
                if (takeItem && requiredItem != null && hero != null) hero.Inventory.Remove(requiredItem);
                Join();
            });
            return;
        }

        Talk(waiting, null);
    }

    private void Join()
    {
        if (!string.IsNullOrEmpty(joinedSaveId)) WorldState.Set(joinedSaveId);
    }

    // Plays a conversation as a little scene (the hero stops and faces this NPC), then runs after.
    private void Talk(Dialogue dialogue, System.Action after)
    {
        if (dialogue == null)
        {
            after?.Invoke();
            return;
        }

        busy = true;
        dialogue.PlayCutscene(transform, () =>
        {
            busy = false;
            after?.Invoke();
            if (!ConfirmPrompt.IsOpen && !ScreenFader.IsBusy && TryGetComponent(out InteractionPrompt prompt))
                prompt.ShowAgainIfHeroInside();
        });
    }

    private void OfferSwitch(HeroController hero)
    {
        if (hero == null) return;
        if (string.IsNullOrEmpty(switchQuestion))
        {
            Switch(hero);
            return;
        }

        hero.SetInputEnabled(false);
        ConfirmPrompt.Show(switchQuestion, yes =>
        {
            if (hero == null) return;
            if (yes) Switch(hero);
            else
            {
                hero.SetInputEnabled(true);
                if (TryGetComponent(out InteractionPrompt prompt)) prompt.ShowAgainIfHeroInside();
            }
        });
    }

    // Behind a fade: the player becomes this character where they stand, keeping level, health, items and all,
    // and the partner NPC appears here in place of this one.
    private void Switch(HeroController hero)
    {
        HeroSaveData stats = hero.Stats.CaptureState();
        InventorySaveData inventory = hero.Inventory.CaptureState();
        Vector2 position = hero.transform.position;
        int facing = hero.Facing;
        hero.SetInputEnabled(false);
        busy = true;
        PlayOne(switchSounds);

        HeroController player = hero;
        bool started = ScreenFader.FadeAndRun(() =>
        {
            player = CharacterRoster.Ensure(hero, characterId);
            if (player != hero)
            {
                player.Stats.RestoreState(stats);
                player.Inventory.RestoreState(inventory);
                player.PlaceAt(position, facing);
                player.SetInputEnabled(false);
            }

            RefreshShown(player);
            if (partner != null) partner.RefreshShown(player);
        }, () =>
        {
            busy = false;
            if (player != null) player.SetInputEnabled(true);
        });

        if (!started)
        {
            busy = false;
            hero.SetInputEnabled(true);
        }
    }

    private void PlayOne(AudioClip[] clips)
    {
        AudioClip clip = Sfx.Pick(clips);
        if (clip == null) return;

        // Hiding the NPC partway through doesn't cut the sound: only its sprites and colliders are switched off.
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.outputAudioMixerGroup = VolumeSettings.SfxGroup;
        }
        audioSource.PlayOneShot(clip, switchVolume);
    }
}
