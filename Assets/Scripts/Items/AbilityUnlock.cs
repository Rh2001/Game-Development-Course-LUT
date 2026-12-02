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

    [Tooltip("Show the message with the level-up popup instead of the small item popup, like the upgrade chests.")]
    [SerializeField] private bool levelUpPopup;

    [Tooltip("Played when it unlocks.")]
    [SerializeField] private AudioClip[] unlockSounds;

    [Header("Hover")]
    [Tooltip("The child that bobs up and down.")]
    [SerializeField] private Transform hover;

    [Tooltip("How far it bobs up and down, in units.")]
    [SerializeField] private float hoverHeight = 0.15f;

    [Tooltip("Bobs per second.")]
    [SerializeField] private float hoverSpeed = 0.6f;

    private Vector3 hoverRest;

    private void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    private void Start()
    {
        var hero = FindFirstObjectByType<HeroController>();
        if (hero != null && hero.Stats.HasAbility(ability)) gameObject.SetActive(false);
        if (hover != null) hoverRest = hover.localPosition;
    }

    private void Update()
    {
        if (hover == null) return;
        float offset = Mathf.Sin(Time.time * hoverSpeed * Mathf.PI * 2f) * hoverHeight;
        hover.localPosition = hoverRest + new Vector3(0f, offset / Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y)), 0f);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        HeroController hero = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<HeroController>() : null;
        if (hero == null) return;

        if (!hero.Stats.HasAbility(ability))
        {
            hero.Stats.UnlockAbility(ability);
            if (levelUpPopup && hero.TryGetComponent(out LevelUpPopup celebration)) celebration.ShowMessage(message);
            else if (hero.TryGetComponent(out ItemPickupPopup popup)) popup.Show(message);
            PlaySound();
        }
        gameObject.SetActive(false);
    }

    private void PlaySound()
    {
        Sfx.PlayDetached(unlockSounds, Vector3.zero, 1f, "Unlock Sound");
    }
}
