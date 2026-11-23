using System.Collections.Generic;
using UnityEngine;

// A flying angel that drifts around where it was placed. When the hero comes into sight it locks on, rears up
// for a moment, then dives straight at where the hero was, carrying on a little past, before gliding back to
// its hover spot to try again. It hurts the hero by touching them, like the other enemies.
public class Angel : Enemy
{
    private enum State { Hover, Lock, Dive, Recover }

    [Header("Hovering")]
    [Tooltip("How far the angel drifts from where it was placed while hovering, in units. X is side to side, Y is up and down. Shown as a cyan box when selected.")]
    [SerializeField] private Vector2 hoverRange = new Vector2(2.5f, 1f);

    [Tooltip("How quickly it drifts around while hovering. Higher is faster.")]
    [SerializeField, Min(0f)] private float hoverSpeed = 0.3f;

    [Header("Sight")]
    [Tooltip("How close the hero has to be for the angel to notice them, in units. Yellow circle when selected.")]
    [SerializeField, Min(0f)] private float sightRange = 9f;

    [Tooltip("Only notice the hero when no wall or floor is between them.")]
    [SerializeField] private bool needsLineOfSight = true;

    [Header("Dive")]
    [Tooltip("Seconds the angel hangs in the air, locked on and rising slightly, before it dives. This is the player's warning.")]
    [SerializeField, Min(0f)] private float lockTime = 0.6f;

    [Tooltip("How far it rises while locking on, in units.")]
    [SerializeField, Min(0f)] private float lockRise = 0.6f;

    [Tooltip("Speed of the dive, in units per second. The hero runs at about 9.")]
    [SerializeField, Min(0.1f)] private float diveSpeed = 13f;

    [Tooltip("How far past the hero the dive carries on, in units. It never goes below the floor the hero was standing on.")]
    [SerializeField, Min(0f)] private float diveOvershoot = 2.5f;

    [Tooltip("Height above the hero's feet the dive aims at, in units. The hero is about 2.6 units tall.")]
    [SerializeField] private float aimHeight = 1.3f;

    [Header("Recovery")]
    [Tooltip("Speed the angel glides back to its hover spot after a dive, in units per second.")]
    [SerializeField, Min(0.1f)] private float returnSpeed = 4f;

    [Tooltip("Seconds it waits after getting back before it can lock on again.")]
    [SerializeField, Min(0f)] private float cooldown = 1f;

    [Tooltip("Speed the angel is knocked back with when hit while hovering or gliding back, in units per second. Hits during a lock-on or dive don't knock it back or stop it.")]
    [SerializeField, Min(0f)] private float hitRecoil = 5f;

    private const float FloorClearance = 0.5f;
    private const float MaxDiveTime = 2f;

    private static readonly int IdleAnim = Animator.StringToHash("Idle");
    private static readonly int AttackAnim = Animator.StringToHash("Attack");

    private readonly List<RaycastHit2D> sightHits = new List<RaycastHit2D>();
    private ContactFilter2D sightFilter;

    private State state;
    private Vector2 home;
    private float hoverTime;
    private float stateTimer;
    private float readyTime;
    private Vector2 lockTarget;
    private Vector2 diveDirection;
    private float diveLength;
    private float diveTravelled;
    private float diveFloor;
    private Vector2 recoil;

    protected override void Awake()
    {
        base.Awake();
        if (Removed) return;
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        sightFilter = new ContactFilter2D { useTriggers = false };
    }

    protected override void Start()
    {
        base.Start();
        home = rb.position;
        hoverTime = Random.value * 10f;
        EnterHover();
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (IsDead) return;

        float dt = Time.fixedDeltaTime;
        stateTimer += dt;
        Vector2 position = rb.position;

        if (recoil.sqrMagnitude > 0.0001f)
        {
            position += recoil * dt;
            recoil = Vector2.MoveTowards(recoil, Vector2.zero, hitRecoil * 3f * dt);
        }

        switch (state)
        {
            case State.Hover:
                hoverTime += dt;
                position = Glide(position, HoverPoint(), returnSpeed * dt);
                if (Time.time >= readyTime && CanSeeHero()) EnterLock(position);
                break;

            case State.Lock:
                FaceHero();
                position = Vector2.MoveTowards(position, lockTarget, lockRise / Mathf.Max(lockTime, 0.01f) * dt);
                if (stateTimer >= lockTime) EnterDive(position);
                break;

            case State.Dive:
                float step = diveSpeed * dt;
                position += diveDirection * step;
                diveTravelled += step;
                bool hitFloor = diveDirection.y < 0f && position.y <= diveFloor;
                if (diveTravelled >= diveLength || hitFloor || stateTimer >= MaxDiveTime) EnterRecover();
                break;

            case State.Recover:
                hoverTime += dt;
                Vector2 spot = HoverPoint();
                position = Glide(position, spot, returnSpeed * dt);
                if (Vector2.Distance(position, spot) < 0.1f) EnterHover();
                break;
        }

        rb.MovePosition(position);
    }

    // A slow figure of eight around the spot it was placed at.
    private Vector2 HoverPoint()
    {
        float t = hoverTime * hoverSpeed * Mathf.PI * 2f;
        return home + new Vector2(Mathf.Sin(t) * hoverRange.x, Mathf.Sin(t * 2f) * hoverRange.y * 0.5f);
    }

    private Vector2 Glide(Vector2 from, Vector2 to, float maxStep)
    {
        float dx = to.x - from.x;
        if (Mathf.Abs(dx) > 0.02f) facing = dx > 0f ? 1 : -1;
        return Vector2.MoveTowards(from, to, maxStep);
    }

    private bool CanSeeHero()
    {
        if (!HeroAlive() || DistanceToHero() > sightRange) return false;
        if (!needsLineOfSight) return true;

        Vector2 eye = rb.position;
        Vector2 target = (Vector2)hero.transform.position + Vector2.up * aimHeight;
        int count = Physics2D.Linecast(eye, target, sightFilter, sightHits);
        for (int i = 0; i < count; i++)
        {
            Rigidbody2D other = sightHits[i].rigidbody;
            if (sightHits[i].collider.transform.IsChildOf(transform)) continue;
            if (other != null && other.bodyType != RigidbodyType2D.Static) continue;
            if (OneWayPlatform.IsOneWay(sightHits[i].collider)) continue;
            return false;
        }
        return true;
    }

    private void EnterHover()
    {
        state = State.Hover;
        stateTimer = 0f;
        readyTime = Time.time + cooldown;
        PlayAnimation(IdleAnim);
    }

    private void EnterLock(Vector2 position)
    {
        state = State.Lock;
        stateTimer = 0f;
        lockTarget = position + Vector2.up * lockRise;
        FaceHero();
        PlayAnimation(AttackAnim);
        WakeUp();
    }

    private void EnterDive(Vector2 position)
    {
        if (!HeroAlive())
        {
            EnterRecover();
            return;
        }

        Vector2 feet = hero.transform.position;
        Vector2 aim = feet + Vector2.up * aimHeight;
        Vector2 toAim = aim - position;
        float distance = toAim.magnitude;

        state = State.Dive;
        stateTimer = 0f;
        diveDirection = distance > 0.01f ? toAim / distance : Vector2.down;
        diveLength = distance + diveOvershoot;
        diveTravelled = 0f;
        diveFloor = feet.y + FloorClearance;
        if (Mathf.Abs(diveDirection.x) > 0.05f) facing = diveDirection.x > 0f ? 1 : -1;
        PlayAnimation(AttackAnim, true);
    }

    private void EnterRecover()
    {
        state = State.Recover;
        stateTimer = 0f;
        PlayAnimation(IdleAnim);
    }

    // Hits never interrupt a lock-on or dive: the angel takes the damage and keeps coming.
    protected override bool Staggers => state != State.Lock && state != State.Dive;

    // Only called when Staggers allows it. The base class has already turned the angel to face whoever hit it.
    protected override void OnHurt()
    {
        recoil = new Vector2(-facing, 0.4f).normalized * hitRecoil;
        readyTime = Time.time + cooldown;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 centre = Application.isPlaying ? (Vector3)home : transform.position;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, sightRange);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(centre, new Vector3(hoverRange.x * 2f, hoverRange.y, 0f));
    }
}
