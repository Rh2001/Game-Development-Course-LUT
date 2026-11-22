using UnityEngine;
using UnityEngine.Serialization;

public class Bat : Enemy
{
    private enum State { Waiting, Flying }

    [Header("Wake Up")]
    [Tooltip("The bat starts flying once the hero comes within this distance, in units.")]
    [SerializeField] private float wakeRange = 8f;

    [Header("Flight")]
    [Tooltip("Horizontal flying speed, in units per second. The hero runs at 7.")]
    [SerializeField] private float flySpeed = 4f;

    [Tooltip("How far (in units) the bat bobs above and below its flight line.")]
    [SerializeField] private float waveHeight = 0.6f;

    [Tooltip("Up-and-down bobs per second.")]
    [SerializeField] private float waveFrequency = 1.2f;

    [Tooltip("At the start of its flight the bat drops or rises to the hero's height, so its path crosses the hero. Off makes it fly straight across at the height it was placed.")]
    [SerializeField] private bool swoopToHero = true;

    [Tooltip("Height above the hero's feet that the bat aims its flight line at, in units. The hero is about 2.6 units tall.")]
    [SerializeField] private float targetHeight = 1.6f;

    [Tooltip("Seconds the swoop down or up to the hero's height takes.")]
    [SerializeField] private float swoopTime = 0.6f;

    [Tooltip("The bat disappears once it is this far (in units) from the camera, so it is always well off-screen when it goes. The view is about 24 units wide. It comes back when the room resets.")]
    [SerializeField, FormerlySerializedAs("maxFlightDistance")] private float despawnDistance = 30f;

    private static readonly int IdleAnim = Animator.StringToHash("Idle");
    private static readonly int FlyAnim = Animator.StringToHash("Fly");

    private State state;
    private float flightTime;
    private Vector2 start;
    private float flightLineY;
    private int direction;
    private Camera viewCamera;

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
        viewCamera = Camera.main;
        state = State.Waiting;
        PlayAnimation(IdleAnim);
    }

    private void Update()
    {
        if (IsDead || state != State.Waiting) return;

        FaceHero();
        if (HeroAlive() && DistanceToHero() <= wakeRange) StartFlying();
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (IsDead || state != State.Flying) return;

        flightTime += Time.fixedDeltaTime;

        float x = start.x + direction * flySpeed * flightTime;
        float swoop = swoopToHero ? Mathf.SmoothStep(0f, 1f, flightTime / Mathf.Max(swoopTime, 0.01f)) : 1f;
        float y = Mathf.Lerp(start.y, flightLineY, swoop)
            + Mathf.Sin(flightTime * waveFrequency * Mathf.PI * 2f) * waveHeight;

        rb.MovePosition(new Vector2(x, y));

        if (viewCamera != null && Vector2.Distance(new Vector2(x, y), viewCamera.transform.position) >= despawnDistance)
            Destroy(gameObject);
    }

    protected override void OnHurt()
    {
        if (state == State.Waiting) StartFlying();
    }

    private void StartFlying()
    {
        state = State.Flying;
        flightTime = 0f;
        start = rb.position;

        direction = HeroAlive() && hero.transform.position.x < start.x ? -1 : 1;
        facing = direction;
        flightLineY = swoopToHero && HeroAlive() ? hero.transform.position.y + targetHeight : start.y;

        PlayAnimation(FlyAnim);
        WakeUp();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, wakeRange);
    }
}
