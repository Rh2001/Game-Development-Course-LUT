using UnityEngine;

public class HellHound : Enemy
{
    private enum State { Idle, Patrol, Chase, Windup, Leap, Recover, Hurt }

    [Header("Detection")]
    [SerializeField] private float detectRadius = 8f;
    [SerializeField] private float loseRadius = 12f;

    [Header("Patrol")]
    [SerializeField] private float walkSpeed = 2f;
    [SerializeField] private float patrolDistance = 3f;
    [SerializeField] private float idleTime = 1.5f;

    [Header("Chase")]
    [SerializeField] private float runSpeed = 6f;
    [SerializeField] private float leapRange = 4f;

    [Header("Leap")]
    [SerializeField] private float windupTime = 0.4f;
    [SerializeField] private float leapHeight = 2f;
    [SerializeField] private float maxLeapSpeed = 10f;
    [SerializeField] private float landTime = 0.15f;
    [SerializeField] private float recoverTime = 0.6f;

    private static readonly int IdleAnim = Animator.StringToHash("Idle");
    private static readonly int WalkAnim = Animator.StringToHash("Walk");
    private static readonly int RunAnim = Animator.StringToHash("Run");
    private static readonly int WindupAnim = Animator.StringToHash("Windup");
    private static readonly int LeapAnim = Animator.StringToHash("Leap");
    private static readonly int LandAnim = Animator.StringToHash("Land");

    private State state;
    private float stateTimer;
    private float moveSpeed;
    private float homeX;

    protected override void Start()
    {
        base.Start();
        homeX = transform.position.x;
        EnterState(State.Patrol);
    }

    private void Update()
    {
        if (IsDead) return;
        stateTimer += Time.deltaTime;

        switch (state)
        {
            case State.Idle: UpdateIdle(); break;
            case State.Patrol: UpdatePatrol(); break;
            case State.Chase: UpdateChase(); break;
            case State.Windup: UpdateWindup(); break;
            case State.Leap: UpdateLeap(); break;
            case State.Recover: UpdateRecover(); break;
            case State.Hurt: UpdateHurt(); break;
        }
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (state != State.Leap && state != State.Hurt) SetHorizontalSpeed(moveSpeed);
    }

    protected override void OnHurt()
    {
        EnterState(State.Hurt);
    }

    private void UpdateIdle()
    {
        moveSpeed = 0f;
        if (CanSeeHero())
            EnterState(State.Chase);
        else if (stateTimer >= idleTime)
            EnterState(State.Patrol);
    }

    private void UpdatePatrol()
    {
        if (CanSeeHero())
        {
            EnterState(State.Chase);
            return;
        }

        bool pastEdge = (facing > 0 && transform.position.x >= homeX + patrolDistance)
            || (facing < 0 && transform.position.x <= homeX - patrolDistance);

        if (pastEdge || BlockedAhead())
            EnterState(State.Idle);
        else
            moveSpeed = facing * walkSpeed;
    }

    private void UpdateChase()
    {
        if (!HeroAlive() || DistanceToHero() > loseRadius)
        {
            EnterState(State.Idle);
            return;
        }

        FaceHero();
        float dx = hero.transform.position.x - transform.position.x;

        if (grounded && Mathf.Abs(dx) <= leapRange)
        {
            EnterState(State.Windup);
        }
        else if (BlockedAhead())
        {
            moveSpeed = 0f;
            PlayAnimation(IdleAnim);
        }
        else
        {
            moveSpeed = facing * runSpeed;
            PlayAnimation(RunAnim);
        }
    }

    private void UpdateWindup()
    {
        moveSpeed = 0f;
        FaceHero();

        if (stateTimer >= windupTime)
            EnterState(State.Leap);
    }

    private void UpdateLeap()
    {
        if (stateTimer > 0.15f && grounded)
            EnterState(State.Recover);
    }

    private void UpdateRecover()
    {
        moveSpeed = 0f;
        if (stateTimer >= landTime) PlayAnimation(IdleAnim);

        if (stateTimer >= recoverTime)
            EnterState(HeroAlive() && DistanceToHero() <= loseRadius ? State.Chase : State.Idle);
    }

    private void UpdateHurt()
    {
        if (stateTimer >= hurtStunTime && grounded)
            EnterState(HeroAlive() ? State.Chase : State.Idle);
    }

    private void EnterState(State next)
    {
        state = next;
        stateTimer = 0f;

        switch (next)
        {
            case State.Idle:
                moveSpeed = 0f;
                PlayAnimation(IdleAnim);
                break;
            case State.Patrol:
                facing = transform.position.x < homeX ? 1 : -1;
                PlayAnimation(WalkAnim);
                break;
            case State.Chase:
                PlayAnimation(RunAnim);
                break;
            case State.Windup:
                moveSpeed = 0f;
                PlayAnimation(WindupAnim);
                break;
            case State.Leap:
                LeapAtHero();
                PlayAnimation(LeapAnim);
                break;
            case State.Recover:
                PlayAnimation(LandAnim);
                break;
            case State.Hurt:
                PlayAnimation(IdleAnim);
                break;
        }
    }

    // Solves the jump so the arc peaks leapHeight above the higher of the two points
    // and comes down where the hero is standing.
    private void LeapAtHero()
    {
        float gravity = Mathf.Abs(Physics2D.gravity.y) * rb.gravityScale;
        Vector2 target = HeroAlive()
            ? (Vector2)hero.transform.position
            : (Vector2)transform.position + new Vector2(facing * leapRange, 0f);

        float dx = target.x - transform.position.x;
        float dy = target.y - transform.position.y;
        float apex = leapHeight + Mathf.Max(0f, dy);

        float riseSpeed = Mathf.Sqrt(2f * gravity * apex);
        float airTime = riseSpeed / gravity + Mathf.Sqrt(2f * Mathf.Max(apex - dy, 0.01f) / gravity);
        float horizontalSpeed = Mathf.Clamp(dx / airTime, -maxLeapSpeed, maxLeapSpeed);

        rb.linearVelocity = new Vector2(horizontalSpeed, riseSpeed);
    }

    private bool CanSeeHero()
    {
        return HeroAlive() && DistanceToHero() <= detectRadius;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 position = transform.position;
        float home = Application.isPlaying ? homeX : position.x;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(position, detectRadius);
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(position, loseRadius);
        Gizmos.color = Color.red;
        Gizmos.DrawLine(position + Vector3.left * leapRange, position + Vector3.right * leapRange);
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(new Vector3(home - patrolDistance, position.y + 0.2f), new Vector3(home + patrolDistance, position.y + 0.2f));
    }
}
