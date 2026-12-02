using System.Collections.Generic;
using UnityEngine;

// Waits idle until it notices the hero, then hunts them down at a sprint: it runs after them, leaps up onto
// platforms and over walls to reach them, drops off ledges after them, and pounces once it's close. It never gives
// up while the hero is in its room; when the hero leaves, it goes back to where it was placed and waits again.
// It burns away in the same flames as the wizard when killed.
public class Werewolf : Enemy
{
    private enum State { Idle, Chasing, Coiling, Pouncing, Leaping, Landing, Hurt }

    [Header("Noticing the hero")]
    [Tooltip("Notices the hero up to this many units ahead of it...")]
    [SerializeField] private float sightRange = 9f;

    [Tooltip("...or this close behind it...")]
    [SerializeField] private float nearRange = 3f;

    [Tooltip("...as long as the hero is at most this far above or below it, and there's no wall in between.")]
    [SerializeField] private float sightHeight = 3.5f;

    [Header("Chasing")]
    [Tooltip("Running speed.")]
    [SerializeField] private float runSpeed = 8.5f;

    [Header("Pouncing")]
    [Tooltip("Pounces once the hero is within this many units sideways...")]
    [SerializeField] private float pounceRange = 4.5f;

    [Tooltip("...and at most this far above or below it.")]
    [SerializeField] private float pounceHeightRange = 2f;

    [Tooltip("Seconds it crouches, still, before pouncing: the hero's warning.")]
    [SerializeField] private float coilTime = 0.3f;

    [Tooltip("How high the pounce arcs above the hero.")]
    [SerializeField] private float pounceHeight = 1.5f;

    [Tooltip("Fastest it flies sideways while pouncing.")]
    [SerializeField] private float pounceSpeed = 13f;

    [Tooltip("Seconds it stays put after landing a pounce, the hero's chance to hit back.")]
    [SerializeField] private float pounceRecoverTime = 0.45f;

    [Tooltip("Shortest time between pounces.")]
    [SerializeField] private float pounceCooldown = 1f;

    [Header("Following the hero")]
    [Tooltip("Leaps up after a hero who is above it, up to this many units higher.")]
    [SerializeField] private float maxLeapUp = 7f;

    [Tooltip("...and at most this many units away sideways.")]
    [SerializeField] private float leapReach = 8f;

    [Tooltip("How high a leap arcs above where it's aiming.")]
    [SerializeField] private float leapHeight = 1.2f;

    [Tooltip("Fastest it flies sideways while leaping.")]
    [SerializeField] private float leapSpeed = 10f;

    [Tooltip("Shortest time between leaps.")]
    [SerializeField] private float leapCooldown = 0.5f;

    private static readonly int IdleAnim = Animator.StringToHash("Idle");
    private static readonly int RunAnim = Animator.StringToHash("Run");
    private static readonly int JumpAnim = Animator.StringToHash("Jump");
    private static readonly int FallAnim = Animator.StringToHash("Fall");
    private static readonly int DeathAnim = Animator.StringToHash("Death");

    private State state;
    private float stateTimer;
    private float lastPounceTime = -99f;
    private float lastLeapTime = -99f;
    private Vector3 home;
    private int homeFacing;
    private Room room;
    private ContactFilter2D levelFilter;
    private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();

    // A pounce isn't cut short by being hit: it still takes the damage.
    protected override bool Staggers => state != State.Pouncing && state != State.Coiling;

    protected override void OnEnable()
    {
        base.OnEnable();
        Room.Left += OnRoomLeft;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        Room.Left -= OnRoomLeft;
    }

    protected override void Start()
    {
        base.Start();
        home = transform.position;
        homeFacing = facing;
        levelFilter = new ContactFilter2D { useTriggers = false };
        room = FindRoom();
        Enter(State.Idle);
    }

    private Room FindRoom()
    {
        Room parent = GetComponentInParent<Room>();
        if (parent != null) return parent;

        foreach (Room candidate in FindObjectsByType<Room>(FindObjectsSortMode.None))
        {
            if (candidate.CameraBounds != null && candidate.CameraBounds.OverlapPoint(transform.position)) return candidate;
        }
        return null;
    }

    private bool HeroInMyRoom => room == null || Room.Current == room;

    // The hero got away: back to its spot, waiting as if nothing happened.
    private void OnRoomLeft(Room left)
    {
        if (IsDead || left != room) return;

        rb.linearVelocity = Vector2.zero;
        transform.position = home;
        facing = homeFacing;
        Enter(State.Idle);
    }

    private void Update()
    {
        if (IsDead) return;
        stateTimer += Time.deltaTime;

        switch (state)
        {
            case State.Idle:
                if (NoticesHero()) Enter(State.Chasing);
                break;

            case State.Chasing:
                if (!HeroAlive() || !HeroInMyRoom) Enter(State.Idle);
                else Chase();
                break;

            case State.Coiling:
                FaceHero();
                if (stateTimer >= coilTime) Pounce();
                break;

            case State.Pouncing:
            case State.Leaping:
                ShowAirborne();
                if (stateTimer > 0.15f && grounded) Enter(State.Landing);
                break;

            case State.Landing:
                float recover = lastPounceTime >= lastLeapTime ? pounceRecoverTime : 0.05f;
                if (stateTimer >= recover) Enter(State.Chasing);
                break;

            case State.Hurt:
                ShowAirborne();
                if (stateTimer >= hurtStunTime && grounded) Enter(HeroAlive() ? State.Chasing : State.Idle);
                break;
        }
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (IsDead) return;

        switch (state)
        {
            case State.Chasing: SetHorizontalSpeed(ChaseSpeed()); break;
            case State.Idle:
            case State.Coiling:
            case State.Landing: if (grounded) SetHorizontalSpeed(0f); break;
        }
    }

    private void Chase()
    {
        FaceHero();
        Vector2 offset = hero.transform.position - transform.position;

        if (!grounded)
        {
            ShowAirborne();
            return;
        }

        bool canPounce = Time.time - lastPounceTime >= pounceCooldown;
        bool canLeap = Time.time - lastLeapTime >= leapCooldown;

        if (canPounce && Mathf.Abs(offset.x) <= pounceRange && Mathf.Abs(offset.y) <= pounceHeightRange)
        {
            Enter(State.Coiling);
        }
        else if (canLeap && offset.y > 1.5f && offset.y <= maxLeapUp && Mathf.Abs(offset.x) <= leapReach && Mathf.Abs(offset.x) > 0.5f)
        {
            // The hero is up on something: jump up to them.
            Leap(hero.transform.position);
        }
        else if (canLeap && WallAhead())
        {
            Leap((Vector2)transform.position + new Vector2(facing * 2.5f, 3f));
        }
        else if (canLeap && LedgeAhead() && offset.y > -1f)
        {
            // A gap between it and a hero on the same level or higher: jump it rather than drop down.
            Leap(hero.transform.position);
        }
        else
        {
            PlayAnimation(Mathf.Abs(ChaseSpeed()) > 0.01f ? RunAnim : IdleAnim);
        }
    }

    // Runs straight at the hero, off ledges too when the hero is below. Waits under or over a hero it can't reach.
    private float ChaseSpeed()
    {
        if (!HeroAlive()) return 0f;
        float dx = hero.transform.position.x - transform.position.x;
        if (Mathf.Abs(dx) < 0.4f || (grounded && WallAhead())) return 0f;
        return facing * runSpeed;
    }

    private void Pounce()
    {
        lastPounceTime = Time.time;
        Vector2 target = HeroAlive() ? (Vector2)hero.transform.position : (Vector2)transform.position + new Vector2(facing * pounceRange, 0f);
        LaunchToward(target, pounceHeight, pounceSpeed);
        Enter(State.Pouncing);
    }

    private void Leap(Vector2 target)
    {
        lastLeapTime = Time.time;
        LaunchToward(target, leapHeight, leapSpeed);
        Enter(State.Leaping);
    }

    private void ShowAirborne()
    {
        if (grounded) return;
        PlayAnimation(rb.linearVelocity.y > 0f ? JumpAnim : FallAnim);
    }

    protected override void OnHurt()
    {
        Enter(State.Hurt);
    }

    protected override void OnDied()
    {
        state = State.Idle;
        animator.speed = 1f;
        PlayAnimation(DeathAnim, true);
    }

    private void Enter(State next)
    {
        state = next;
        stateTimer = 0f;
        animator.speed = 1f;

        switch (next)
        {
            case State.Idle:
                PlayAnimation(IdleAnim);
                break;
            case State.Chasing:
                WakeUp();
                PlayAnimation(RunAnim);
                break;
            case State.Coiling:
                // Holds the gathered-up running frame: a crouch before the spring.
                PlayAnimation(RunAnim, true);
                animator.speed = 0f;
                break;
            case State.Pouncing:
            case State.Leaping:
                PlayAnimation(JumpAnim);
                break;
            case State.Landing:
                PlayAnimation(IdleAnim);
                break;
            case State.Hurt:
                WakeUp();
                break;
        }
    }

    private bool NoticesHero()
    {
        if (!HeroAlive() || !HeroInMyRoom) return false;

        Vector2 offset = hero.transform.position - transform.position;
        if (Mathf.Abs(offset.y) > sightHeight) return false;

        bool ahead = Mathf.Sign(offset.x) == facing;
        if (Mathf.Abs(offset.x) > (ahead ? sightRange : nearRange)) return false;

        // Walls and floors block its view; one-way platforms, triggers and moving bodies don't.
        int count = Physics2D.Linecast(body.bounds.center, hero.transform.position + Vector3.up, levelFilter, hits);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].rigidbody != null && hits[i].rigidbody.bodyType != RigidbodyType2D.Static) continue;
            if (OneWayPlatform.IsOneWay(hits[i].collider)) continue;
            return false;
        }
        return true;
    }

    private bool WallAhead()
    {
        int count = body.Cast(new Vector2(facing, 0f), levelFilter, hits, 0.15f);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].rigidbody != null && hits[i].rigidbody.bodyType == RigidbodyType2D.Dynamic) continue;
            if (OneWayPlatform.IsOneWay(hits[i].collider)) continue;
            if (Mathf.Abs(hits[i].normal.x) > 0.7f) return true;
        }
        return false;
    }

    private bool LedgeAhead()
    {
        Bounds bounds = body.bounds;
        var frontFoot = new Vector2(facing > 0 ? bounds.max.x + 0.3f : bounds.min.x - 0.3f, bounds.min.y + 0.05f);
        int count = Physics2D.Raycast(frontFoot, Vector2.down, levelFilter, hits, 1.5f);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].rigidbody == null || hits[i].rigidbody.bodyType != RigidbodyType2D.Dynamic) return false;
        }
        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 position = transform.position;
        int look = Application.isPlaying ? facing : -1;

        Gizmos.color = Color.yellow;
        Vector3 center = position + new Vector3(look * (sightRange - nearRange) / 2f, 1f);
        Gizmos.DrawWireCube(center, new Vector3(sightRange + nearRange, sightHeight * 2f, 0f));

        Gizmos.color = Color.red;
        Gizmos.DrawLine(position + Vector3.left * pounceRange + Vector3.up * 0.3f, position + Vector3.right * pounceRange + Vector3.up * 0.3f);
    }
}
