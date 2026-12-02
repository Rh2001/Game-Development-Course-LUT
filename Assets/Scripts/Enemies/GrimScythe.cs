using UnityEngine;

// A spinning scythe the Lich King conjures. It flings outward from him first, slowing, then turns and hunts the
// hero, steering only so fast, so a well-timed dodge makes it overshoot. It cuts through walls, hurts the hero once
// and then flies on and fades away.
[RequireComponent(typeof(SpriteRenderer))]
public class GrimScythe : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField, Min(1f)] private float framesPerSecond = 14f;
    [Tooltip("Extra spin on top of the frames, in degrees per second.")]
    [SerializeField] private float spinSpeed = 540f;
    [SerializeField, Min(1)] private int damage = 6;
    [SerializeField, Min(0.05f)] private float hitRadius = 0.75f;
    [Tooltip("Speed hunting the hero, in units per second.")]
    [SerializeField] private float huntSpeed = 7f;
    [Tooltip("How fast it can turn while hunting, in degrees per second.")]
    [SerializeField] private float turnRate = 110f;
    [SerializeField, Min(0.1f)] private float lifetime = 4.5f;
    [SerializeField, Min(0.01f)] private float fadeTime = 0.35f;

    private SpriteRenderer sprite;
    private HeroController hero;
    private Vector2 velocity;
    private float launchTime;
    private float age;
    private float spin;
    private bool spent;

    // Flung out along 'launch' for 'launchTime' seconds, then hunting at the given speed.
    public void Launch(HeroController target, Vector2 launch, float launchFor, float speed)
    {
        hero = target;
        velocity = launch;
        launchTime = launchFor;
        huntSpeed = speed;
    }

    private void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (frames != null && frames.Length > 0) sprite.sprite = frames[(int)(age * framesPerSecond) % frames.Length];
        spin += spinSpeed * dt;
        transform.rotation = Quaternion.Euler(0f, 0f, -spin);

        if (age < launchTime)
            velocity = Vector2.MoveTowards(velocity, Vector2.zero, velocity.magnitude / Mathf.Max(launchTime - age + dt, 0.01f) * dt * 0.7f);
        else if (!spent && hero != null)
        {
            Vector2 toHero = (Vector2)hero.transform.position + Vector2.up * 1.3f - (Vector2)transform.position;
            Vector2 heading = velocity.sqrMagnitude > 0.01f ? velocity.normalized : toHero.normalized;
            float angle = Vector2.SignedAngle(heading, toHero);
            heading = Quaternion.Euler(0f, 0f, Mathf.Clamp(angle, -turnRate * dt, turnRate * dt)) * heading;
            velocity = heading * Mathf.MoveTowards(velocity.magnitude, huntSpeed, huntSpeed * 2f * dt);
        }
        transform.position += (Vector3)(velocity * dt);

        if (!spent && hero != null && HitsHero())
        {
            spent = true;
            var health = hero.Stats.Health;
            if (!health.IsDead) health.TakeDamage(damage, transform.position, transform.position);
        }

        float left = lifetime - age;
        if (left < fadeTime)
        {
            Color c = sprite.color; c.a = Mathf.Clamp01(left / fadeTime); sprite.color = c;
            if (left <= 0f) Destroy(gameObject);
        }
    }

    private bool HitsHero()
    {
        foreach (Collider2D part in hero.GetComponents<Collider2D>())
            if (!part.isTrigger && Vector2.Distance(part.ClosestPoint(transform.position), transform.position) <= hitRadius) return true;
        return false;
    }

    // Called when the Reaper dies: his scythes fade out at once.
    public void Dispel()
    {
        spent = true;
        age = Mathf.Max(age, lifetime - fadeTime);
    }
}
