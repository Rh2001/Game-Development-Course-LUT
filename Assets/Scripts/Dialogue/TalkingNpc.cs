using UnityEngine;

// Someone to talk to with Interact. The first conversation only ever plays once (it's kept in the save file);
// every talk after that plays the second, usually a single line.
[RequireComponent(typeof(BoxCollider2D), typeof(InteractionPrompt))]
public class TalkingNpc : MonoBehaviour, IInteractable
{
    [Tooltip("Played the first time the hero talks to them.")]
    [SerializeField] private Dialogue firstTalk;

    [Tooltip("Played on every talk after the first.")]
    [SerializeField] private Dialogue laterTalk;

    [Tooltip("Only play the first conversation while the player is this character.")]
    [SerializeField] private string firstTalkCharacterId = "hero";

    [Tooltip("Name the first conversation having played is saved under.")]
    [SerializeField] private string talkedSaveId = "talked:jacob";

    private bool busy;

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void Awake()
    {
        if (!TryGetComponent(out InteractionPrompt _)) gameObject.AddComponent<InteractionPrompt>();
    }

    public void Interact(HeroController hero)
    {
        if (busy || Dialogue.AnyPlaying || ShopMenu.IsOpen || ConfirmPrompt.IsOpen || ScreenFader.IsBusy) return;

        bool rightCharacter = string.IsNullOrEmpty(firstTalkCharacterId) || hero.CharacterId == firstTalkCharacterId;
        bool first = firstTalk != null && rightCharacter && !WorldState.IsSet(talkedSaveId);
        Dialogue talk = first ? firstTalk : laterTalk;
        if (talk == null) return;

        if (first) WorldState.Set(talkedSaveId);
        busy = true;
        talk.PlayCutscene(transform, () =>
        {
            busy = false;
            if (TryGetComponent(out InteractionPrompt prompt)) prompt.ShowAgainIfHeroInside();
        });
    }
}
