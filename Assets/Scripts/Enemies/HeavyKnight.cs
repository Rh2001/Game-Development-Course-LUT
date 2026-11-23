using UnityEngine;

// Stands still until the hero comes close, then trudges after them, swings when in reach,
// and every so often jumps over the hero to land on their other side.
public class HeavyKnight : Enemy
{
    private enum State { Idle, Chase, Attack, JumpWindup, Jump, Land, Hurt, Dead }

    [Header("Detection")]
    [Tooltip("How close (in units) the hero has to come before the knight notices them. Yellow circle when selected.")]
    [SerializeField] private float detectRadius = 7f;

    [Tooltip("How far (in units) the hero has to get before the knight gives up and goes back to standing still. Orange circle when selected.")]
    [SerializeField] private float loseRadius = 12f;

    [Header("Walking")]
    [Tooltip("Walking speed while following the hero, in units per second.")]
    [SerializeField] private float walkSpeed = 1.6f;

    [Header("Attack")]
    [Tooltip("Horizontal distance (in units) to the hero at which the knight starts a swing.")]
    [SerializeField] private float attackRange = 2.4f;

    [Tooltip("Damage the sword deals.")]
    [SerializeField] private int attackDamage = 12;

    [Tooltip("Length of the whole swing animation, in seconds.")]
    [SerializeField] private float attackDuration = 0.67f;

    [Tooltip("Seconds into the swing when the blade starts and stops hurting.")]
    [SerializeField] private Vector2 attackHitWindow = new Vector2(0.25f, 0.42f);

    [Tooltip("Centre of the sword's reach, in units from the knight's feet, for a knight facing right. Red box when selected.")]
    [SerializeField] private Vector2 hitboxOffset = new Vector2(1.8f, 1.75f);

    [Tooltip("Size of the sword's reach, in units.")]
    [SerializeField] private Vector2 hitboxSize = new Vector2(3.2f, 3.5f);

    [Tooltip("Seconds after a swing before the knight can swing again.")]
    [SerializeField] private float attackCooldown = 1f;

    [Header("Jumping Over")]
    [Tooltip("The knight only jumps over the hero when they're between these horizontal distances (in units).")]
    [SerializeField] private Vector2 jumpDistance = new Vector2(1.5f, 6f);

    [Tooltip("Random wait, in seconds, between jumps over the hero.")]
    [SerializeField] private Vector2 jumpInterval = new Vector2(4f, 8f);

    [Tooltip("How far past the hero (in units) the knight lands.")]
    [SerializeField] private float landBeyondHero = 2.5f;

    [Tooltip("How high (in units) the jump arcs above the higher of its start and landing spot.")]
    [SerializeField] private float jumpHeight = 3f;

    [Tooltip("Fastest the knight moves sideways during a jump, in units per second.")]
    [SerializeField] private float maxJumpSpeed = 9f;

    [Tooltip("Seconds the knight crouches before jumping, which warns the player.")]
    [SerializeField] private float jumpWindup = 0.3f;

    [Tooltip("Seconds the knight takes to recover after landing.")]
    [SerializeField] private float landTime = 0.3f;

    private static readonly int IdleAnim = Animator.StringToHash("Idle");
    private static readonly int WalkAnim = Animator.StringToHash("Walk");
    private static readonly int AttackAnim = Animator.StringToHash("Attack");
    private static readonly int HurtAnim = Animator.StringToHash("Hurt");
    private static readonly int DeathAnim = Animator.StringToHash("Death");
    private static readonly int JumpCrouchAnim = Animator.StringToHash("JumpCrouch");
    private static readonly int JumpRiseAnim = Animator.StringToHash("JumpRise");
    private static readonly int JumpApexAnim = Animator.StringToHash("JumpApex");
    private static readonly int JumpFallAnim = Animator.StringToHash("JumpFall");
    private static readonly int JumpLandAnim = Animator.StringToHash("JumpLand");

    private const float ApexSpeed = 2f;

    private State state;
    private float stateTimer;
    private float moveSpeed;
    private float attackReadyTime;
    private float nextJumpTime;
    private bool swingLanded;
    private Vector2 jumpTarget;
    private ContactFilter2D groundFilter;
    private readonly RaycastHit2D[] groundHits = new RaycastHit2D[8];
    private readonly Collider2D[] swingHits = new Collider2D[8];

    protected override bool Staggers => state != State.Attack && state != State.JumpWindup && state != State.Jump;

    protected override void Start()
    {
        base.Start();
        groundFilter = new ContactFilter2D { useTriggers = false };
        EnterState(State.Idle);
    }

    private void Update()
    {
        if (IsDead) return;
        stateTimer += Time.deltaTime;

        switch (state)
        {
            case State.Idle: UpdateIdle(); break;
            case State.Chase: UpdateChase(); break;
            case State.Attack: UpdateAttack(); break;
            case State.JumpWindup: UpdateJumpWindup(); break;
            case State.Jump: UpdateJump(); break;
            case State.Land: UpdateLand(); break;
            case State.Hurt: UpdateHurt(); break;
        }
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (state == State.Jump || state == State.Hurt) return;
        if (state == State.Dead && !grounded) return;

        SetHorizontalSpeed(moveSpeed);
    }

    protected override void OnHurt()
    {
        EnterState(State.Hurt);
    }

    protected override void OnDied()
    {
        EnterState(State.Dead);
    }

    private void UpdateIdle()
    {
        if (HeroAlive() && DistanceToHero() <= detectRadius)
        {
            WakeUp();
            nextJumpTime = Time.time + Random.Range(jumpInterval.x, jumpInterval.y);
            EnterState(State.Chase);
        }
    }

    private void UpdateChase()
    {
        if (!HeroAlive() || DistanceToHero() > loseRadius)
        {
            EnterState(State.Idle);
            return;
        }

        FaceHero();
        Vector2 toHero = hero.transform.position - transform.position;
        float distance = Mathf.Abs(toHero.x);

        if (distance <= attackRange && Mathf.Abs(toHero.y) < 2f && Time.time >= attackReadyTime)
        {
            EnterState(State.Attack);
        }
        else if (grounded && Time.time >= nextJumpTime && distance >= jumpDistance.x && distance <= jumpDistance.y && FindLandingSpot(out jumpTarget))
        {
            EnterState(State.JumpWindup);
        }
        else if (distance <= attackRange * 0.6f || BlockedAhead())
        {
            moveSpeed = 0f;
            PlayAnimation(IdleAnim);
        }
        else
        {
            moveSpeed = facing * walkSpeed;
            PlayAnimation(WalkAnim);
        }
    }

    private void UpdateAttack()
    {
        moveSpeed = 0f;

        if (!swingLanded && stateTimer >= attackHitWindow.x && stateTimer <= attackHitWindow.y)
            swingLanded = SwingHitsHero();

        if (stateTimer >= attackDuration)
        {
            attackReadyTime = Time.time + attackCooldown;
            EnterState(State.Chase);
        }
    }

    private void UpdateJumpWindup()
    {
        moveSpeed = 0f;
        if (stateTimer < jumpWindup) return;

        EnterState(State.Jump);
    }

    private void UpdateJump()
    {
        float verticalSpeed = rb.linearVelocity.y;
        if (verticalSpeed > ApexSpeed) PlayAnimation(JumpRiseAnim);
        else if (verticalSpeed > -ApexSpeed) PlayAnimation(JumpApexAnim);
        else PlayAnimation(JumpFallAnim);

        if (stateTimer > 0.15f && grounded) EnterState(State.Land);
    }

    private void UpdateLand()
    {
        moveSpeed = 0f;
        if (stateTimer < landTime) return;

        nextJumpTime = Time.time + Random.Range(jumpInterval.x, jumpInterval.y);
        EnterState(HeroAlive() ? State.Chase : State.Idle);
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
            case State.Chase:
                PlayAnimation(WalkAnim);
                break;
            case State.Attack:
                moveSpeed = 0f;
                swingLanded = false;
                FaceHero();
                PlayAnimation(AttackAnim, true);
                break;
            case State.JumpWindup:
                moveSpeed = 0f;
                PlayAnimation(JumpCrouchAnim, true);
                break;
            case State.Jump:
                facing = jumpTarget.x > transform.position.x ? 1 : -1;
                LaunchToward(jumpTarget, jumpHeight, maxJumpSpeed);
                PlayAnimation(JumpRiseAnim);
                break;
            case State.Land:
                moveSpeed = 0f;
                FaceHero();
                PlayAnimation(JumpLandAnim, true);
                break;
            case State.Hurt:
                moveSpeed = 0f;
                PlayAnimation(HurtAnim, true);
                break;
            case State.Dead:
                moveSpeed = 0f;
                PlayAnimation(DeathAnim, true);
                break;
        }
    }

    // A spot on solid ground just past the hero, on the side away from the knight. No spot means no jump this time.
    private bool FindLandingSpot(out Vector2 spot)
    {
        spot = default;
        float side = Mathf.Sign(hero.transform.position.x - transform.position.x);
        float x = hero.transform.position.x + side * landBeyondHero;
        float top = Mathf.Max(hero.transform.position.y, transform.position.y) + jumpHeight;

        int count = Physics2D.Raycast(new Vector2(x, top), Vector2.down, groundFilter, groundHits, jumpHeight + 6f);
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = groundHits[i];
            if (hit.collider.attachedRigidbody != null && hit.collider.attachedRigidbody.bodyType == RigidbodyType2D.Dynamic) continue;
            if (hit.normal.y < 0.6f || hit.distance <= 0f) return false;

            spot = hit.point;
            return true;
        }
        return false;
    }

    private bool SwingHitsHero()
    {
        if (!HeroAlive()) return false;

        Vector2 center = (Vector2)transform.position + new Vector2(hitboxOffset.x * facing, hitboxOffset.y);
        var filter = new ContactFilter2D { useTriggers = true };
        int count = Physics2D.OverlapBox(center, hitboxSize, 0f, filter, swingHits);
        for (int i = 0; i < count; i++)
        {
            Rigidbody2D body = swingHits[i].attachedRigidbody;
            if (body == null || body.gameObject != hero.gameObject) continue;

            heroHealth.TakeDamage(attackDamage, transform.position, Health.OverlapCenter(new Bounds(center, hitboxSize), swingHits[i].bounds));
            return true;
        }
        return false;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 position = transform.position;
        int side = Application.isPlaying ? facing : 1;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(position, detectRadius);
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(position, loseRadius);
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(position + new Vector3(hitboxOffset.x * side, hitboxOffset.y), hitboxSize);
    }
}
