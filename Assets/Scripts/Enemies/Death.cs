using System.Collections.Generic;
using UnityEngine;

// A hooded reaper carrying a lantern. It wanders slowly back and forth around where it was placed until it notices
// the hero (ahead of it within sight, or right behind it, with no wall in between), then walks at the hero faster.
// It gives up once the hero gets far away and wanders again from where it is. It only hurts by touch, and not much.
// Optionally it starts buried and climbs out of the ground when the hero comes near.
public class Death : Enemy
{
    private enum State { Buried, Rising, Wandering, Pausing, Chasing, Hurt }

    [Header("Wandering")]
    [Tooltip("Speed while wandering.")]
    [SerializeField] private float walkSpeed = 1.3f;

    [Tooltip("How far either side of where it was placed it wanders.")]
    [SerializeField] private float wanderDistance = 4f;

    [Tooltip("Seconds it stands still at each end of its walk before turning around.")]
    [SerializeField] private float pauseTime = 0.8f;

    [Header("Noticing the hero")]
    [Tooltip("Notices the hero up to this many units ahead of it...")]
    [SerializeField] private float sightRange = 7f;

    [Tooltip("...or this close behind it...")]
    [SerializeField] private float nearRange = 2.5f;

    [Tooltip("...as long as the hero is at most this far above or below it, and there's no wall in between.")]
    [SerializeField] private float sightHeight = 2.5f;

    [Tooltip("Gives up the chase once the hero is further away than this.")]
    [SerializeField] private float loseRange = 11f;

    [Header("Chasing")]
    [Tooltip("Speed while walking at the hero.")]
    [SerializeField] private float chaseSpeed = 3.2f;

    [Header("Rising")]
    [Tooltip("Starts hidden in the ground and climbs out when the hero comes within Rise Range, then wanders as usual.")]
    [SerializeField] private bool startsBuried;

    [SerializeField] private float riseRange = 5f;

    [Tooltip("Seconds the climb out of the ground takes.")]
    [SerializeField] private float riseTime = 1.1f;

    private static readonly int RiseAnim = Animator.StringToHash("Rise");
    private static readonly int WalkAnim = Animator.StringToHash("Walk");
    private static readonly int ChaseAnim = Animator.StringToHash("Chase");

    private State state;
    private float stateTimer;
    private float homeX;
    private ContactFilter2D wallFilter;
    private readonly List<RaycastHit2D> sightHits = new List<RaycastHit2D>();

    protected override bool DealsContactDamage => state != State.Buried && state != State.Rising;

    protected override void Start()
    {
        base.Start();
        homeX = transform.position.x;
        wallFilter = new ContactFilter2D { useTriggers = false };

        if (startsBuried)
        {
            state = State.Buried;
            health.Invulnerable = true;
            sprite.enabled = false;
            PlayAnimation(RiseAnim);
            animator.speed = 0f;
        }
        else
        {
            Wander();
        }
    }

    private void Update()
    {
        if (IsDead) return;
        stateTimer += Time.deltaTime;

        switch (state)
        {
            case State.Buried:
                if (HeroAlive() && DistanceToHero() <= riseRange) Rise();
                break;

            case State.Rising:
                if (stateTimer >= riseTime) Wander();
                break;

            case State.Wandering:
                if (NoticesHero()) Chase();
                else if (AtEndOfWalk()) Pause();
                break;

            case State.Pausing:
                if (NoticesHero()) Chase();
                else if (stateTimer >= pauseTime)
                {
                    facing = -facing;
                    Wander();
                }
                break;

            case State.Chasing:
                if (!HeroAlive() || DistanceToHero() > loseRange)
                {
                    homeX = transform.position.x;
                    Wander();
                }
                else
                {
                    FaceHero();
                }
                break;

            case State.Hurt:
                if (stateTimer >= hurtStunTime && grounded)
                {
                    if (HeroAlive()) Chase();
                    else Wander();
                }
                break;
        }
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (IsDead || state == State.Hurt) return;

        float speed = 0f;
        if (state == State.Wandering && !BlockedAhead()) speed = facing * walkSpeed;
        else if (state == State.Chasing) speed = ChaseSpeed();
        SetHorizontalSpeed(speed);

        // Stands still on its walk frame rather than walking on the spot, e.g. waiting at a ledge.
        if (state == State.Chasing || state == State.Wandering) animator.speed = Mathf.Abs(speed) > 0.01f ? 1f : 0f;
    }

    // Waits at walls and ledges instead of walking off them, and right under or over the hero instead of
    // turning back and forth.
    private float ChaseSpeed()
    {
        if (!HeroAlive() || BlockedAhead()) return 0f;
        float dx = hero.transform.position.x - transform.position.x;
        return Mathf.Abs(dx) < 0.3f ? 0f : facing * chaseSpeed;
    }

    protected override void OnHurt()
    {
        if (state == State.Buried || state == State.Rising) return;
        state = State.Hurt;
        stateTimer = 0f;
        animator.speed = 0f;
        WakeUp();
    }

    private bool AtEndOfWalk()
    {
        bool pastEdge = wanderDistance > 0f
            && ((facing > 0 && transform.position.x >= homeX + wanderDistance)
                || (facing < 0 && transform.position.x <= homeX - wanderDistance));
        return pastEdge || BlockedAhead();
    }

    private bool NoticesHero()
    {
        if (!HeroAlive()) return false;

        Vector2 offset = hero.transform.position - transform.position;
        if (Mathf.Abs(offset.y) > sightHeight) return false;

        bool ahead = Mathf.Sign(offset.x) == facing;
        if (Mathf.Abs(offset.x) > (ahead ? sightRange : nearRange)) return false;

        return ClearLineToHero();
    }

    // Walls and floors block its view; one-way platforms, triggers and moving bodies don't.
    private bool ClearLineToHero()
    {
        Vector2 eyes = body.bounds.center;
        Vector2 target = hero.transform.position + Vector3.up * 1f;
        int count = Physics2D.Linecast(eyes, target, wallFilter, sightHits);
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = sightHits[i];
            if (hit.rigidbody != null && hit.rigidbody.bodyType != RigidbodyType2D.Static) continue;
            if (OneWayPlatform.IsOneWay(hit.collider)) continue;
            return false;
        }
        return true;
    }

    private void Rise()
    {
        state = State.Rising;
        stateTimer = 0f;
        FaceHero();
        sprite.enabled = true;
        animator.speed = 1f;
        PlayAnimation(RiseAnim, true);
    }

    private void Wander()
    {
        state = State.Wandering;
        stateTimer = 0f;
        health.Invulnerable = false;
        animator.speed = 1f;
        PlayAnimation(WalkAnim);
    }

    private void Pause()
    {
        state = State.Pausing;
        stateTimer = 0f;
        animator.speed = 0f;
    }

    private void Chase()
    {
        state = State.Chasing;
        stateTimer = 0f;
        FaceHero();
        animator.speed = 1f;
        PlayAnimation(ChaseAnim);
        WakeUp();
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 position = transform.position;
        float home = Application.isPlaying ? homeX : position.x;

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(new Vector3(home - wanderDistance, position.y + 0.2f), new Vector3(home + wanderDistance, position.y + 0.2f));

        Gizmos.color = Color.yellow;
        int look = Application.isPlaying ? facing : -1;
        Vector3 center = position + new Vector3(look * (sightRange - nearRange) / 2f, 1f);
        Gizmos.DrawWireCube(center, new Vector3(sightRange + nearRange, sightHeight * 2f, 0f));

        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(position, loseRange);

        if (startsBuried)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(position, riseRange);
        }
    }
}
