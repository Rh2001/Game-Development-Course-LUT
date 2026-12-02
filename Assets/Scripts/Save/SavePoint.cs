using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(BoxCollider2D), typeof(InteractionPrompt))]
public class SavePoint : MonoBehaviour, IInteractable
{
    [SerializeField] private int slot;

    [Tooltip("The room this save point is in.")]
    [SerializeField] private Room room;

    [SerializeField] private bool restoreHero = true;

    [Tooltip("Ask the player to confirm before saving.")]
    [SerializeField] private bool askFirst = true;

    [Tooltip("Question shown in the save prompt.")]
    [SerializeField] private string question = "Save your progress?";

    [Tooltip("Shown in the item pickup popup after a successful save.")]
    [SerializeField] private string savedMessage = "Progress saved";

    [Tooltip("Shown in the item pickup popup if the save file couldn't be written.")]
    [SerializeField] private string failedMessage = "Save failed";

    [Tooltip("Played when progress is saved.")]
    [SerializeField] private AudioClip[] saveSounds;

    [Tooltip("Volume of the save sound.")]
    [SerializeField, Range(0f, 1f)] private float saveVolume = 1f;

    [SerializeField] private UnityEvent onSaved;

    private AudioSource audioSource;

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
        if (!askFirst)
        {
            Save(hero);
            return;
        }

        if (ConfirmPrompt.IsOpen) return;

        hero.SetInputEnabled(false);
        ConfirmPrompt.Show(question, accepted =>
        {
            if (hero == null) return;

            hero.SetInputEnabled(true);
            if (accepted) Save(hero);
        });
    }

    private void Save(HeroController hero)
    {
        if (restoreHero)
        {
            hero.Stats.Health.Heal(hero.Stats.MaxHealth);
            hero.Stats.RestoreMana(hero.Stats.MaxMana);
        }

        bool saved = SaveSystem.SaveGame(slot, room);
        if (hero.TryGetComponent(out ItemPickupPopup popup))
            popup.Show(saved ? savedMessage : failedMessage);

        if (!saved) return;

        PlaySaveSound();
        onSaved?.Invoke();
    }

    private void PlaySaveSound()
    {
        AudioClip clip = Sfx.Pick(saveSounds);
        if (clip == null) return;

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.outputAudioMixerGroup = VolumeSettings.SfxGroup;
        }
        audioSource.PlayOneShot(clip, saveVolume);
    }
}
