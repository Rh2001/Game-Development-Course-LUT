using UnityEngine;

// The Lich's Soul Bolt: a burning skull that flies straight, turned to face where it's going. It bursts on the hero
// (hurting them) or on the level's walls and floors; one-way platforms and other bodies don't stop it.
[RequireComponent(typeof(SpriteRenderer))]
public class LichBolt : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField, Min(1f)] private float framesPerSecond = 14f;
    [Tooltip("The burst it ends in.")]
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField, Min(1f)] private float impactFramesPerSecond = 12f;
    [SerializeField, Min(1)] private int damage = 8;
    [Tooltip("Radius of the skull that hurts, in units, around a point a little behind its front.")]
    [SerializeField, Min(0.05f)] private float hitRadius = 0.45f;
    [SerializeField, Min(0.1f)] private float lifetime = 3.5f;

    private SpriteRenderer sprite;
    private HeroController hero;
    private Vector2 velocity;
    private float age;
    private float burstAge = -1f;

    public void Launch(HeroController target, Vector2 move)
    {
        hero = target;
        velocity = move;
        // The art flies to the right; turn it to the way it's going, upright either way.
        float angle = Mathf.Atan2(move.y, move.x) * Mathf.Rad2Deg;
        bool left = move.x < 0f;
        sprite.flipX = left;
        transform.rotation = Quaternion.Euler(0f, 0f, left ? angle - 180f : angle);
    }

    private void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (burstAge >= 0f)
        {
            burstAge += dt;
            int frame = (int)(burstAge * impactFramesPerSecond);
            if (impactFrames == null || frame >= impactFrames.Length) { Destroy(gameObject); return; }
            sprite.sprite = impactFrames[frame];
            return;
        }

        age += dt;
        if (frames != null && frames.Length > 0) sprite.sprite = frames[(int)(age * framesPerSecond) % frames.Length];
        transform.position += (Vector3)(velocity * dt);

        Vector2 core = (Vector2)transform.position - velocity.normalized * hitRadius;
        if (hero != null && !hero.Stats.Health.IsDead && TouchesHero(core))
        {
            hero.Stats.Health.TakeDamage(damage, transform.position, core);
            Burst();
        }
        else if (HitsWall(core) || age >= lifetime) Burst();
    }

    private bool TouchesHero(Vector2 core)
    {
        foreach (Collider2D part in hero.GetComponents<Collider2D>())
            if (!part.isTrigger && Vector2.Distance(part.ClosestPoint(core), core) <= hitRadius) return true;
        return false;
    }

    private static bool HitsWall(Vector2 point)
    {
        foreach (Collider2D c in Physics2D.OverlapPointAll(point))
            if (!c.isTrigger && c.attachedRigidbody == null && !OneWayPlatform.IsOneWay(c)) return true;
        return false;
    }

    // Bursts where it is, hurting no one; also how the Lich clears his bolts when he's beaten.
    public void Burst()
    {
        if (burstAge >= 0f) return;
        burstAge = 0f;
        transform.rotation = Quaternion.identity;
        velocity = Vector2.zero;
    }
}
