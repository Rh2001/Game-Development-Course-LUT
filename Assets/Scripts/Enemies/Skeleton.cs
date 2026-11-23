using UnityEngine;

public class Skeleton : Enemy
{
    private enum State { Dormant, Rising, Walking, Hurt }

    [Header("Rising")]
    [SerializeField] private float riseRadius = 4f;
    [SerializeField] private float riseDuration = 0.75f;

    [Header("Walking")]
    [SerializeField] private float walkSpeed = 1.5f;
    [SerializeField] private float patrolDistance = 4f;

    private static readonly int RiseAnim = Animator.StringToHash("Rise");
    private static readonly int WalkAnim = Animator.StringToHash("Walk");

    private State state;
    private float stateTimer;
    private float homeX;

    protected override bool DealsContactDamage => state == State.Walking || state == State.Hurt;

    protected override void Start()
    {
        base.Start();
        homeX = transform.position.x;

        state = State.Dormant;
        health.Invulnerable = true;
        sprite.enabled = false;
        PlayAnimation(RiseAnim);
        animator.speed = 0f;
    }

    private void Update()
    {
        if (IsDead) return;
        stateTimer += Time.deltaTime;

        switch (state)
        {
            case State.Dormant:
                if (HeroAlive() && DistanceToHero() <= riseRadius) Rise();
                break;
            case State.Rising:
                if (stateTimer >= riseDuration) StartWalking();
                break;
            case State.Walking:
                TurnAtEdges();
                break;
            case State.Hurt:
                if (stateTimer >= hurtStunTime && grounded) StartWalking();
                break;
        }
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();

        if (state == State.Walking) SetHorizontalSpeed(facing * walkSpeed);
        else if (state != State.Hurt) SetHorizontalSpeed(0f);
    }

    protected override void OnHurt()
    {
        state = State.Hurt;
        stateTimer = 0f;
    }

    private void Rise()
    {
        state = State.Rising;
        stateTimer = 0f;
        FaceHero();
        sprite.enabled = true;
        animator.speed = 1f;
        PlayAnimation(RiseAnim, true);
        WakeUp();
    }

    private void StartWalking()
    {
        state = State.Walking;
        stateTimer = 0f;
        health.Invulnerable = false;
        PlayAnimation(WalkAnim);
    }

    private void TurnAtEdges()
    {
        bool pastEdge = patrolDistance > 0f
            && ((facing > 0 && transform.position.x >= homeX + patrolDistance)
                || (facing < 0 && transform.position.x <= homeX - patrolDistance));

        if (pastEdge || BlockedAhead()) facing = -facing;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 position = transform.position;
        float home = Application.isPlaying ? homeX : position.x;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(position, riseRadius);
        if (patrolDistance > 0f)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(new Vector3(home - patrolDistance, position.y + 0.2f), new Vector3(home + patrolDistance, position.y + 0.2f));
        }
    }
}
