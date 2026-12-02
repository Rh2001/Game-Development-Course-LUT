using System.Collections.Generic;
using UnityEngine;

// A sub weapon the hero throws with Up + Attack, paid for in hearts. They're bought
// and equipped at a shop. Every sub weapon lives in Resources/SubWeapons so save files can find them by Id.
[CreateAssetMenu(menuName = "Items/Sub Weapon", fileName = "New Sub Weapon")]
public class SubWeapon : ScriptableObject
{
    public const string ResourceFolder = "SubWeapons";

    [Tooltip("Unique name the save file remembers this sub weapon by.")]
    [SerializeField] private string id = "";

    [Tooltip("Name shown in the shop.")]
    [SerializeField] private string displayName = "";

    [Tooltip("Small picture for the shop and the HUD.")]
    [SerializeField] private Sprite icon;

    [Tooltip("What's thrown.")]
    [SerializeField] private ThrownWeapon projectile;

    [Tooltip("Damage each hit does: always this much, whatever the hero's Attack or the enemy's defense.")]
    [SerializeField, Min(0.1f)] private float damage = 3.5f;

    [Tooltip("Hearts each throw costs.")]
    [SerializeField, Min(0)] private int heartCost = 2;

    [Tooltip("Speed it flies at, in units per second.")]
    [SerializeField, Min(0.1f)] private float speed = 18f;

    [Tooltip("Shortest time between two throws, in seconds.")]
    [SerializeField, Min(0f)] private float cooldown = 0.12f;

    [Tooltip("Played on each throw.")]
    [SerializeField] private AudioClip[] throwSounds;

    public string Id => id;
    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    public Sprite Icon => icon;
    public ThrownWeapon Projectile => projectile;
    public float Damage => damage;
    public int HeartCost => heartCost;
    public float Speed => speed;
    public float Cooldown => cooldown;
    public AudioClip[] ThrowSounds => throwSounds;

    // e.g. "3.5" or "4": damage as the shop shows it.
    public string DamageText => damage.ToString(Mathf.Approximately(damage, Mathf.Round(damage)) ? "0" : "0.#");

    private static Dictionary<string, SubWeapon> byId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        byId = null;
    }

    public static SubWeapon Find(string weaponId)
    {
        if (string.IsNullOrEmpty(weaponId)) return null;
        if (byId == null)
        {
            byId = new Dictionary<string, SubWeapon>();
            foreach (SubWeapon weapon in Resources.LoadAll<SubWeapon>(ResourceFolder))
            {
                if (!string.IsNullOrEmpty(weapon.id)) byId[weapon.id] = weapon;
            }
        }
        return byId.TryGetValue(weaponId, out SubWeapon found) ? found : null;
    }
}
