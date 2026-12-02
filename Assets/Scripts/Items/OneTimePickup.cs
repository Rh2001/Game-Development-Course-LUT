using UnityEngine;

// A pickup that can only ever be collected once in a playthrough, e.g. a quest item a boss drops. Collecting it
// is saved with the world under Save Id; a copy placed in the level (say under a ShownAfterWorldFlag waiting for
// the boss's defeat, so it's there if the hero left without the dropped one) removes itself once it's been taken.
[RequireComponent(typeof(ItemPickup))]
public class OneTimePickup : MonoBehaviour
{
    [Tooltip("Name the collection is saved under.")]
    [SerializeField] private string saveId = "";

    private ItemPickup pickup;

    // Marks a pickup spawned at runtime, e.g. a boss's drop.
    public static void Remember(ItemPickup pickup, string saveId)
    {
        var once = pickup.gameObject.AddComponent<OneTimePickup>();
        once.saveId = saveId;
    }

    private void Awake()
    {
        pickup = GetComponent<ItemPickup>();
        if (!string.IsNullOrEmpty(saveId) && WorldState.IsSet(saveId)) Destroy(gameObject);
    }

    private void OnEnable()
    {
        ItemPickup.Collected += OnCollected;
    }

    private void OnDisable()
    {
        ItemPickup.Collected -= OnCollected;
    }

    private void OnCollected(HeroController hero, ItemDefinition item, int amount)
    {
        if (!string.IsNullOrEmpty(saveId) && pickup != null && item == pickup.Item) WorldState.Set(saveId);
    }
}
