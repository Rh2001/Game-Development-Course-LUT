using UnityEngine;

// Unlocks an ability when the hero touches it, e.g. the water priestess's special attack. Abilities are kept in
// save files, so the unlock lasts; the pickup hides itself if the hero already has the ability.
[RequireComponent(typeof(Collider2D))]
public class AbilityUnlock : MonoBehaviour
{
    [Tooltip("The ability to unlock.")]
    [SerializeField] private HeroAbility ability = HeroAbility.WaterSpecial;

    [Tooltip("Shown in the item pickup popup when it unlocks.")]
    [SerializeField] private string message = "Special attack unlocked";

    [Tooltip("Played when it unlocks. One clip is picked at random.")]
    [SerializeField] private AudioClip[] unlockSounds;

    private void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    private void Start()
    {
        var hero = FindFirstObjectByType<HeroController>();
        if (hero != null && hero.Stats.HasAbility(ability)) gameObject.SetActive(false);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        HeroController hero = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<HeroController>() : null;
        if (hero == null) return;

        if (!hero.Stats.HasAbility(ability))
        {
            hero.Stats.UnlockAbility(ability);
            if (hero.TryGetComponent(out ItemPickupPopup popup)) popup.Show(message);
            PlaySound();
        }
        gameObject.SetActive(false);
    }

    private void PlaySound()
    {
        if (unlockSounds == null || unlockSounds.Length == 0) return;

        AudioClip clip = unlockSounds[Random.Range(0, unlockSounds.Length)];
        if (clip == null) return;

        var player = new GameObject("Unlock Sound").AddComponent<AudioSource>();
        player.outputAudioMixerGroup = VolumeSettings.SfxGroup;
        player.PlayOneShot(clip);
        Destroy(player.gameObject, clip.length);
    }
}
