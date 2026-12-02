using System.Collections.Generic;
using UnityEngine;

// A giant floating skull that can't be killed. It follows a path set in the Inspector (or hangs in place without
// one), rising and sinking slowly as it goes, always turned to look at the hero, and hurts on touch. Hits don't
// harm it or knock it about.
public class GiantSkull : Enemy
{
    public enum PathMode
    {
        [Tooltip("After the last point it flies back to the first and goes round again.")]
        Loop,
        [Tooltip("After the last point it turns around and goes back the way it came.")]
        BackAndForth,
    }

    [Header("Path")]
    [Tooltip("Points it flies through, in order, as offsets from where it's placed.")]
    [SerializeField] private List<Vector2> path = new List<Vector2>();

    [SerializeField] private PathMode pathMode = PathMode.BackAndForth;

    [Tooltip("Speed along the path, in units per second.")]
    [SerializeField, Min(0.01f)] private float pathSpeed = 2f;

    [Tooltip("Seconds it hangs at each point before moving on.")]
    [SerializeField, Min(0f)] private float pauseAtPoints = 0.5f;

    [Header("Bobbing")]
    [Tooltip("How far it rises above and sinks below its path, in units.")]
    [SerializeField] private float bobHeight = 1.5f;

    [Tooltip("Rises and sinks this many times per second.")]
    [SerializeField] private float bobFrequency = 0.3f;

    [Header("Looking")]
    [Tooltip("Turns to look at the hero once they're within this many units.")]
    [SerializeField] private float noticeRange = 14f;

    private static readonly int FloatAnim = Animator.StringToHash("Float");

    private Vector2 origin;
    private readonly List<Vector2> points = new List<Vector2>();
    private int target;
    private int step = 1;
    private Vector2 pathPosition;
    private float pauseTimer;
    private float age;

    protected override bool Staggers => false;

    // The path as it is in the scene right now: where the skull was placed first, then its points.
    public IReadOnlyList<Vector2> PathOffsets => path;
    public Vector2 PathOrigin => Application.isPlaying ? origin : (Vector2)transform.position;

    protected override void Awake()
    {
        base.Awake();
        if (Removed) return;

        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
    }

    protected override void Start()
    {
        base.Start();
        health.Invulnerable = true;

        origin = pathPosition = rb.position;
        points.Clear();
        points.Add(origin);
        foreach (Vector2 offset in path) points.Add(origin + offset);
        target = points.Count > 1 ? 1 : 0;

        PlayAnimation(FloatAnim);
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (IsDead) return;

        float dt = Time.fixedDeltaTime;
        age += dt;

        if (HeroAlive() && DistanceToHero() <= noticeRange)
        {
            FaceHero();
            WakeUp();
        }

        FollowPath(dt);

        // Starts at the top of its float, like a slow breath.
        float bob = Mathf.Cos(age * bobFrequency * Mathf.PI * 2f) * bobHeight;
        rb.MovePosition(pathPosition + Vector2.up * bob);
    }

    private void FollowPath(float dt)
    {
        if (points.Count < 2) return;

        if (pauseTimer > 0f)
        {
            pauseTimer -= dt;
            return;
        }

        pathPosition = Vector2.MoveTowards(pathPosition, points[target], pathSpeed * dt);
        if ((pathPosition - points[target]).sqrMagnitude > 0.0001f) return;

        pauseTimer = pauseAtPoints;
        if (pathMode == PathMode.Loop)
        {
            target = (target + 1) % points.Count;
        }
        else
        {
            if (target + step >= points.Count || target + step < 0) step = -step;
            target += step;
        }
    }

    private void OnDrawGizmos()
    {
        if (path == null || path.Count == 0) return;

        Vector2 start = PathOrigin;
        Gizmos.color = new Color(0.4f, 0.9f, 1f);
        Vector2 previous = start;
        foreach (Vector2 offset in path)
        {
            Vector2 point = start + offset;
            Gizmos.DrawLine(previous, point);
            Gizmos.DrawWireSphere(point, 0.25f);
            previous = point;
        }
        if (pathMode == PathMode.Loop) Gizmos.DrawLine(previous, start);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, noticeRange);
    }
}
