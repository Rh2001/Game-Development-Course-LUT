using UnityEngine;

// A demon cat that hits and runs. It crouches until the hero comes near, then sprints straight at them. The moment
// it lands a hit it wheels round and runs away from them; if it misses and shoots past, it skids round and charges
// again. Running away, it only turns back if a wall or a drop corners it (or, with Comes Back on, after a moment
// for another pass). Gaps, pit sides and ledges in its way it leaps, never landing on spikes. Once set off, it
// vanishes as soon as it is far enough from the camera to be well off-screen.
public class HellGato : Enemy
{
    private enum State { Waiting, Charging, Fleeing, Jumping, Hurt }

    [Header("Noticing")]
    [Tooltip("It sets off once the hero comes within this distance, in units.")]
    [SerializeField] private float noticeRange = 11f;

    [Tooltip("How far above or below it the hero can be and still be noticed, in units.")]
    [SerializeField] private float noticeHeight = 3f;

    [Header("Running")]
    [Tooltip("Sprinting speed at the hero, in units per second.")]
    [SerializeField] private float chargeSpeed = 10f;

    [Tooltip("Speed running away after a hit, in units per second.")]
    [SerializeField] private float fleeSpeed = 9f;

    [Tooltip("After missing, how far it overshoots the hero before turning to charge again, in units.")]
    [SerializeField] private float overshoot = 2.5f;

    [Tooltip("Turns back for another pass after fleeing, instead of running off-screen and vanishing.")]
    [SerializeField] private bool comesBack;

    [Tooltip("With Comes Back on, seconds it runs away before turning for another pass.")]
    [SerializeField] private float fleeTime = 1.4f;

    [Header("Jumping")]
    [Tooltip("Furthest it can leap across a gap, in units.")]
    [SerializeField] private float maxJumpDistance = 7f;

    [Tooltip("Highest ledge it can leap up onto, in units above its feet.")]
    [SerializeField] private float maxJumpRise = 3.5f;

    [Tooltip("Deepest drop it will leap down to, in units.")]
    [SerializeField] private float maxJumpDrop = 4f;

    [Tooltip("How high the leap arcs above the higher of where it starts and lands, in units.")]
    [SerializeField] private float jumpArc = 1.2f;

    [Header("Leaving")]
    [Tooltip("Once set off, it disappears when it is this far from the camera, in units.")]
    [SerializeField] private float despawnDistance = 30f;

    private static readonly int IdleAnim = Animator.StringToHash("Idle");
    private static readonly int RunAnim = Animator.StringToHash("Run");

    private State state = State.Waiting;
    private float stateTimer;
    private int runDirection;
    private bool active;
    private Camera viewCamera;
    private State afterJump;
    private float jumpSpeedX;
    private ContactFilter2D groundFilter;
    private readonly RaycastHit2D[] groundHits = new RaycastHit2D[8];
    private readonly Collider2D[] spikeHits = new Collider2D[8];

    protected override void Start()
    {
        base.Start();
        viewCamera = Camera.main;
        groundFilter = new ContactFilter2D { useTriggers = false };
        PlayAnimation(IdleAnim);
    }

    private void Update()
    {
        if (IsDead) return;
        stateTimer += Time.deltaTime;

        switch (state)
        {
            case State.Waiting:
                FaceHero();
                if (HeroInSight()) StartCharge();
                break;
            case State.Charging: UpdateCharge(); break;
            case State.Fleeing: UpdateFlee(); break;
            case State.Jumping:
                if (stateTimer > 0.15f && grounded)
                {
                    state = afterJump;
                    stateTimer = 0f;
                }
                break;
            case State.Hurt:
                if (stateTimer >= hurtStunTime && grounded) RunFromHero();
                break;
        }

        if (active && viewCamera != null && Vector2.Distance(transform.position, viewCamera.transform.position) >= despawnDistance)
            Destroy(gameObject);
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (IsDead || state == State.Hurt) return;

        // Keeps driving sideways through the leap: pressed against a pit side, the wall would otherwise stop it
        // dead, and it would rise past the top with nothing left to carry it over.
        if (state == State.Jumping)
        {
            SetHorizontalSpeed(jumpSpeedX);
            return;
        }

        float speed = state == State.Charging ? chargeSpeed : state == State.Fleeing ? fleeSpeed : 0f;
        SetHorizontalSpeed(runDirection * speed);
    }

    // Landed a hit: off it goes, away from the hero.
    protected override void OnHitHero()
    {
        if (state == State.Charging) RunFromHero();
    }

    private void UpdateCharge()
    {
        if (!HeroAlive())
        {
            RunFromHero();
            return;
        }

        // Missed (the hero jumped it, or was still flashing from another hit): skids past, then comes round again.
        float past = (transform.position.x - hero.transform.position.x) * runDirection;
        if (past >= overshoot) StartCharge();
        // A gap, a wall or a pit side between it and the hero: over it goes, or, if it can't, it gives up and runs.
        else if (BlockedAhead() && !TryJump()) RunFromHero();
    }

    private void UpdateFlee()
    {
        if (BlockedAhead())
        {
            // A gap or a ledge in the way: it leaps it. Truly cornered: back at the hero it goes.
            if (TryJump()) return;
            if (HeroAlive()) StartCharge();
            else Turn(-runDirection);
            return;
        }
        if (comesBack && stateTimer >= fleeTime && HeroAlive()) StartCharge();
    }

    private void StartCharge()
    {
        state = State.Charging;
        stateTimer = 0f;
        float dx = hero.transform.position.x - transform.position.x;
        Turn(Mathf.Abs(dx) > 0.05f ? (dx > 0f ? 1 : -1) : -runDirection);
        PlayAnimation(RunAnim);
        if (!active)
        {
            active = true;
            WakeUp();
        }
    }

    private void RunFromHero()
    {
        state = State.Fleeing;
        stateTimer = 0f;
        int away = HeroAlive() ? (transform.position.x >= hero.transform.position.x ? 1 : -1) : (runDirection != 0 ? runDirection : -facing);
        Turn(away);
        // Its back to a wall or a drop it can't leap: it has to get past the hero instead.
        if (BlockedAhead() && !TryJump()) Turn(-away);
        PlayAnimation(RunAnim);
    }

    private void Turn(int direction)
    {
        runDirection = direction;
        facing = direction;
    }

    // Looks ahead for somewhere to land: across a gap, or up on top of a wall or a pit side. Level or higher
    // ground is preferred; failing that, a safe drop. It never picks a spot with spikes on it.
    private bool TryJump()
    {
        if (!grounded || runDirection == 0) return false;

        Bounds bounds = body.bounds;
        float half = bounds.extents.x;
        float feet = bounds.min.y;
        float lead = runDirection > 0 ? bounds.max.x : bounds.min.x;

        for (int pass = 0; pass < 2; pass++)
        {
            float lowest = pass == 0 ? -0.3f : -maxJumpDrop;
            // Start a whole body length ahead, so the landing is past whatever is in the way.
            for (float d = half * 2f + 0.2f; d <= maxJumpDistance; d += 0.25f)
            {
                float centre = lead + runDirection * (d - half);
                if (!GroundAt(centre - half * 0.8f, feet, out float a) || !GroundAt(centre + half * 0.8f, feet, out float b)) continue;
                if (Mathf.Abs(a - b) > 0.3f) continue;

                float top = Mathf.Max(a, b);
                float rise = top - feet;
                if (rise > maxJumpRise || rise < lowest) continue;
                if (SpikesAt(centre, top, half)) continue;

                Jump(new Vector2(centre, top));
                return true;
            }
        }
        return false;
    }

    private void Jump(Vector2 landing)
    {
        afterJump = state == State.Jumping ? afterJump : state;
        state = State.Jumping;
        stateTimer = 0f;
        LaunchToward(landing, jumpArc, Mathf.Max(chargeSpeed, fleeSpeed) * 1.4f);
        jumpSpeedX = rb.linearVelocity.x;
        if (Mathf.Abs(jumpSpeedX) < 3f) jumpSpeedX = runDirection * 3f;
        PlayAnimation(RunAnim);
    }

    // The top of the first solid surface under x, searched from above the highest ledge it could reach.
    private bool GroundAt(float x, float feet, out float top)
    {
        top = 0f;
        float from = feet + maxJumpRise + 0.5f;
        int count = Physics2D.Raycast(new Vector2(x, from), Vector2.down, groundFilter, groundHits, maxJumpRise + 0.5f + maxJumpDrop);
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = groundHits[i];
            if (hit.collider.attachedRigidbody == rb) continue;
            if (hit.rigidbody != null && hit.rigidbody.bodyType == RigidbodyType2D.Dynamic) continue;
            if (hit.distance < best) { best = hit.distance; top = hit.point.y; }
        }
        // Starting inside something solid (a ceiling or a tall wall) means there's no room to land there.
        return best < float.MaxValue && best > 0.001f;
    }

    private bool SpikesAt(float x, float top, float half)
    {
        int count = Physics2D.OverlapBox(new Vector2(x, top + 0.3f), new Vector2(half * 2f, 0.6f), 0f,
            new ContactFilter2D { useTriggers = true }, spikeHits);
        for (int i = 0; i < count; i++)
            if (spikeHits[i].GetComponent<Spikes>() != null) return true;
        return false;
    }

    private bool HeroInSight()
    {
        if (!HeroAlive()) return false;
        Vector2 offset = hero.transform.position - transform.position;
        return Mathf.Abs(offset.x) <= noticeRange && Mathf.Abs(offset.y) <= noticeHeight;
    }

    protected override void OnHurt()
    {
        state = State.Hurt;
        stateTimer = 0f;
        if (!active)
        {
            active = true;
            WakeUp();
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0.2f);
        Gizmos.DrawWireCube(transform.position + Vector3.up * 1f, new Vector3(noticeRange * 2f, noticeHeight * 2f, 0f));
    }
}
