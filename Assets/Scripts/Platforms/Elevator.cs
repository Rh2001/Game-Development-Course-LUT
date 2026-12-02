using UnityEngine;

// A one-way platform that runs between two stations on a vertical track. Step on it and, after a moment,
// it carries the hero to the other station; step off and back on to ride it back. Standing at the station
// it isn't at calls it over, so the hero can't be stranded on the wrong side of it.
[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class Elevator : MonoBehaviour
{
    private enum Phase { Waiting, Starting, Moving }

    [Tooltip("How far the top station is above where the platform starts, in units.")]
    [SerializeField, Min(0.5f)] private float travel = 16f;

    [Tooltip("Units per second at full speed.")]
    [SerializeField, Min(0.1f)] private float speed = 3.5f;

    [Tooltip("Seconds the hero must stand on it before it sets off.")]
    [SerializeField, Min(0f)] private float startDelay = 0.35f;

    [Tooltip("How close to the empty station the hero must stand to call the platform there.")]
    [SerializeField] private Vector2 callRange = new Vector2(3f, 2f);

    [Tooltip("Optional sound played while it moves.")]
    [SerializeField] private AudioClip moveSound;
    [SerializeField, Range(0f, 1f)] private float moveVolume = 0.35f;

    private Rigidbody2D body;
    private BoxCollider2D surface;
    private HeroController hero;
    private Rigidbody2D heroBody;
    private AudioSource audioSource;
    private Vector2 bottom;
    private Phase phase = Phase.Waiting;
    private bool atTop;
    private bool riderMustStepOff;
    private bool departedWithRider;
    private float timer;
    private Vector2 target;

    public Vector2 BottomStation => Application.isPlaying ? bottom : (Vector2)transform.position;
    public Vector2 TopStation => BottomStation + Vector2.up * travel;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        surface = GetComponent<BoxCollider2D>();
        bottom = transform.position;
        if (moveSound != null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.clip = moveSound;
            audioSource.loop = true;
            audioSource.playOnAwake = false;
            audioSource.volume = moveVolume;
            audioSource.spatialBlend = 0f;
        }
    }

    private void FixedUpdate()
    {
        if (hero == null)
        {
            hero = FindFirstObjectByType<HeroController>();
            if (hero != null) heroBody = hero.GetComponent<Rigidbody2D>();
        }

        bool riding = IsRiding();
        if (!riding) riderMustStepOff = false;

        switch (phase)
        {
            case Phase.Waiting:
                if (riding && !riderMustStepOff)
                {
                    phase = Phase.Starting;
                    timer = 0f;
                }
                else if (!riding && HeroWaitingAt(atTop ? bottom : TopStation))
                    SetOff(withRider: false);
                break;

            case Phase.Starting:
                if (!riding) { phase = Phase.Waiting; break; }
                timer += Time.fixedDeltaTime;
                if (timer >= startDelay) SetOff(withRider: true);
                break;

            case Phase.Moving:
                Vector2 from = body.position;
                Vector2 next = Vector2.MoveTowards(from, target, speed * Time.fixedDeltaTime);
                // Platform and rider are moved together, directly: pushing the hero with the physics would
                // throw them off the ground every step on the way up.
                body.position = next;
                if (riding && heroBody != null)
                {
                    heroBody.position += next - from;
                    Vector2 v = heroBody.linearVelocity;
                    if (v.y > 0f && v.y < speed * 2f) heroBody.linearVelocity = new Vector2(v.x, 0f);
                }
                if (next == target) Arrive(riding);
                break;
        }
    }

    private void SetOff(bool withRider)
    {
        target = atTop ? bottom : TopStation;
        phase = Phase.Moving;
        departedWithRider = withRider;
        if (audioSource != null) audioSource.Play();
    }

    // Someone who rode it here has to step off and back on to go back. Someone it came to fetch (it arrives
    // flush under their feet) can ride straight away.
    private void Arrive(bool riding)
    {
        atTop = !atTop;
        phase = Phase.Waiting;
        riderMustStepOff = riding && departedWithRider;
        if (audioSource != null) audioSource.Stop();
    }

    // On the platform: either the hero's own ground check says so, or their feet are on its surface and they
    // aren't jumping off it.
    private bool IsRiding()
    {
        if (hero == null) return false;
        if (hero.IsStandingOn(surface)) return true;
        if (heroBody == null || heroBody.linearVelocity.y > speed * 2f) return false;

        Vector2 feet = heroBody.position;
        float top = body.position.y + surface.offset.y + surface.size.y / 2f;
        float halfWidth = surface.size.x / 2f;
        return Mathf.Abs(feet.x - body.position.x) <= halfWidth && Mathf.Abs(feet.y - top) <= 0.12f;
    }

    // The hero is standing on solid ground right by an empty station.
    private bool HeroWaitingAt(Vector2 station)
    {
        if (hero == null || !hero.IsGrounded) return false;
        Vector2 feet = hero.transform.position;
        float top = station.y + surface.offset.y + surface.size.y / 2f;
        return Mathf.Abs(feet.x - station.x) <= callRange.x && Mathf.Abs(feet.y - top) <= callRange.y;
    }

    private void OnDrawGizmosSelected()
    {
        Vector2 a = BottomStation, b = TopStation;
        Gizmos.color = new Color(1f, 0.8f, 0.3f);
        Gizmos.DrawLine(a, b);
        Vector2 size = GetComponent<BoxCollider2D>() is BoxCollider2D box ? box.size : Vector2.one;
        Gizmos.DrawWireCube(a, size);
        Gizmos.DrawWireCube(b, size);
    }
}
