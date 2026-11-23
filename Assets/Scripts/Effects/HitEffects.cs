using UnityEngine;

// The hit sparks played where blows land, in the style of Symphony of the Night: a white spark when a hero
// hits an enemy, a gold burst when an enemy hits a hero, and bigger ones for heavy hits and killing blows.
// Lives in Resources as "HitEffects", made by Tools > Effects > Build Hit Effects. Plays for every hit that
// does damage; blocked hits and hits during invincibility don't count.
[CreateAssetMenu(fileName = "HitEffects", menuName = "Effects/Hit Effects")]
public class HitEffects : ScriptableObject
{
    public const string ResourcePath = "HitEffects";

    [Tooltip("Played where a hero's attack lands on an enemy.")]
    [SerializeField] private Sprite[] enemyHit = new Sprite[0];

    [Tooltip("Played instead for a heavy hit on an enemy, or the blow that kills it.")]
    [SerializeField] private Sprite[] enemyHeavyHit = new Sprite[0];

    [Tooltip("Played where an enemy's attack lands on a hero.")]
    [SerializeField] private Sprite[] heroHit = new Sprite[0];

    [Tooltip("Played instead for a heavy hit on a hero, or the blow that kills them.")]
    [SerializeField] private Sprite[] heroHeavyHit = new Sprite[0];

    [Tooltip("Frames per second the effects play at.")]
    [SerializeField, Min(1f)] private float framesPerSecond = 20f;

    [Tooltip("Share of the victim's max health a hit has to take to count as heavy.")]
    [SerializeField, Range(0f, 1f)] private float heavyHitShare = 0.25f;

    [Tooltip("Draw order of the effects. Characters use 5 to 20, so this keeps the effect on top of them.")]
    [SerializeField] private int sortingOrder = 50;

    private static HitEffects loaded;
    private static bool searched;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Listen()
    {
        loaded = null;
        searched = false;
        Health.AnyHit -= OnHit;
        Health.AnyHit += OnHit;
    }

    private static void OnHit(Health victim, Vector2 point)
    {
        if (!searched)
        {
            loaded = Resources.Load<HitEffects>(ResourcePath);
            searched = true;
        }
        if (loaded != null) loaded.Play(victim, point);
    }

    private void Play(Health victim, Vector2 point)
    {
        bool heroHurt = victim.GetComponent<HeroController>() != null;
        bool heavy = victim.IsDead || victim.LastDamage >= heavyHitShare * victim.Max;
        Sprite[] frames = heroHurt ? (heavy ? heroHeavyHit : heroHit) : (heavy ? enemyHeavyHit : enemyHit);
        if (frames == null || frames.Length == 0) return;

        SpriteBurst.Spawn(frames, framesPerSecond, new Vector3(point.x, point.y, 0f), 1f, Random.value < 0.5f, "Default", sortingOrder);
    }
}
