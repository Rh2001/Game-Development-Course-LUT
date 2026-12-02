using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(HeroStats))]
public class HeroController : MonoBehaviour
{
    // Character states as enums.
    private enum State { Normal, Crouching, Attacking, Drinking, Hurt, Dead }

    private enum AttackKind { Ground, Air, Crouch, Charge, Special }

    [Serializable]
    private class AttackSettings
    {
        [Tooltip("Seconds the attack lasts, from starting until the hero can act again.")]
        public float duration = 0.4f;

        [Tooltip("Seconds into the attack when the hitbox starts dealing damage.")]
        public float hitStart = 0.1f;

        [Tooltip("Seconds into the attack when the hitbox stops dealing damage.")]
        public float hitEnd = 0.3f;

        [Tooltip("Where the hitbox sits relative to the hero's feet, in units.")]
        public Vector2 hitboxOffset = new Vector2(2f, 1.5f);

        [Tooltip("Width and height of the hitbox, in units.")]
        public Vector2 hitboxSize = new Vector2(2f, 1f);

        [Tooltip("Damage dealt is the hero's Attack stat multiplied by this.")]
        public float damageMultiplier = 1f;

        public AttackSettings()
        {
        }

        public AttackSettings(float duration, float hitStart, float hitEnd, Vector2 hitboxOffset, Vector2 hitboxSize, float damageMultiplier)
        {
            this.duration = duration;
            this.hitStart = hitStart;
            this.hitEnd = hitEnd;
            this.hitboxOffset = hitboxOffset;
            this.hitboxSize = hitboxSize;
            this.damageMultiplier = damageMultiplier;
        }
    }

    [Serializable]
    private class ComboStep
    {
        [Tooltip("Name of the Animator state played for this hit.")]
        public string animation = "Attack2";

        [Tooltip("Timing, hitbox and damage of this hit.")]
        public AttackSettings attack = new AttackSettings();

        [Tooltip("Seconds into this hit when the next one can start, if Attack was pressed again before then.")]
        public float chainTime = 0.3f;

        [Tooltip("Played when this hit starts, or Sound Delay later.")]
        public AudioClip sound = null;

        [Tooltip("Seconds into this hit before its sound plays.")]
        public float soundDelay = 0f;
    }

    [Serializable]
    private class ArcHitbox
    {
        [Tooltip("Centre of the swing relative to the hero's feet, in units.")]
        public Vector2 center = new Vector2(0.3f, 1.4f);

        [Tooltip("How far the swing reaches from its centre, in units.")]
        public float radius = 2.8f;

        [Tooltip("Targets closer to the centre than this aren't hit.")]
        public float innerRadius = 0.3f;

        [Tooltip("Angle the swing starts at, in degrees.")]
        public float startAngle = 100f;

        [Tooltip("Angle the swing ends at, in degrees.")]
        public float endAngle = -80f;

        [Tooltip("Grow the arc from Start Angle to End Angle during the attack's hit window, following the spear.")]
        public bool sweep = true;
    }

    [Header("Character")]
    [Tooltip("Name save files use to remember which character the player is.")]
    [SerializeField] private string characterId = "hero";

    [Header("Running")]
    [Tooltip("Top running speed, in units per second.")]
    [SerializeField] private float maxSpeed = 7f;

    [Tooltip("How quickly the hero speeds up to Max Speed on the ground.")]
    [SerializeField] private float groundAcceleration = 70f;

    [Tooltip("How quickly the hero slows down on the ground when you let go or turn around.")]
    [SerializeField] private float groundDeceleration = 90f;

    [Tooltip("How quickly the hero speeds up while in the air.")]
    [SerializeField] private float airAcceleration = 55f;

    [Tooltip("How quickly the hero slows down in the air when you let go or turn around.")]
    [SerializeField] private float airDeceleration = 45f;

    [Header("Jumping")]
    [Tooltip("Height of a full jump, in units.")]
    [SerializeField] private float jumpHeight = 4f;

    [Tooltip("How much upward speed is kept when you let go of Jump early.")]
    [SerializeField] private float jumpCutMultiplier = 0.5f;

    [Tooltip("How strongly gravity pulls the hero while rising.")]
    [SerializeField] private float gravityScale = 3f;

    [Tooltip("Gravity Scale is multiplied by this while falling.")]
    [SerializeField] private float fallGravityMultiplier = 1.6f;

    [Tooltip("The fastest the hero can fall, in units per second.")]
    [SerializeField] private float maxFallSpeed = 20f;

    [Tooltip("Seconds after running off a ledge during which you can still jump.")]
    [SerializeField] private float coyoteTime = 0.1f;

    [Tooltip("Seconds before landing during which a Jump press is remembered and used as soon as you touch the ground.")]
    [SerializeField] private float jumpBufferTime = 0.12f;

    [Tooltip("Jumps the hero can make in mid-air once Double Jump is unlocked.")]
    [SerializeField, Min(0)] private int airJumps = 1;

    [Tooltip("Height of a mid-air jump, in units.")]
    [SerializeField] private float airJumpHeight = 3.5f;

    [Header("Collision")]
    [Tooltip("Width and height of the hero's hitbox while standing, in units.")]
    [SerializeField] private Vector2 standingSize = new Vector2(1.2f, 2.6f);

    [Tooltip("Width and height of the hero's hitbox while crouching, in units.")]
    [SerializeField] private Vector2 crouchingSize = new Vector2(1.2f, 1.8f);

    [Tooltip("Which physics layers count as ground and ceilings for the hero.")]
    [SerializeField] private LayerMask groundLayers = ~0;

    [Header("Slopes")]
    [Tooltip("Steepest slope, in degrees, the hero can stand and walk on.")]
    [SerializeField, Range(0f, 80f)] private float maxSlopeAngle = 50f;

    [Tooltip("How far down the hero is pulled to stay on the ground when walking down slopes or stairs, in units.")]
    [SerializeField] private float groundSnapDistance = 0.3f;

    [Header("Attack")]
    [Tooltip("Seconds an attack lasts, from the swing starting until the hero can act again.")]
    [SerializeField] private float attackDuration = 0.42f;

    [Tooltip("Seconds into the attack when the hitbox starts dealing damage.")]
    [SerializeField] private float hitStart = 0.08f;

    [Tooltip("Seconds into the attack when the hitbox stops dealing damage.")]
    [SerializeField] private float hitEnd = 0.35f;

    [Tooltip("Where the attack hitbox sits relative to the hero's feet, in units.")]
    [SerializeField] private Vector2 hitboxOffset = new Vector2(2f, 1.7f);

    [Tooltip("Width and height of the attack hitbox, in units.")]
    [SerializeField] private Vector2 hitboxSize = new Vector2(3f, 1f);

    [Tooltip("Which physics layers the attack can hit.")]
    [SerializeField] private LayerMask hittableLayers = ~0;

    [Header("Ground Combo")]
    [Tooltip("Seconds into the ground attack above when the first combo hit can start, if Attack was pressed again before then.")]
    [SerializeField] private float attackChainTime = 0.25f;

    [Tooltip("Extra hits that follow the ground attack when Attack is pressed again during it, in order.")]
    [SerializeField] private ComboStep[] comboFollowUps = Array.Empty<ComboStep>();

    [Tooltip("Played when the first ground hit starts.")]
    [SerializeField] private AudioClip firstHitSound;

    [Header("Air Attack")]
    [Tooltip("The downward stab used when attacking in the air.")]
    [SerializeField] private AttackSettings airAttack = new AttackSettings(0.43f, 0.2f, 0.43f, new Vector2(1f, 0.5f), new Vector2(2.4f, 1.8f), 1f);

    [Tooltip("Use the arc below as the air attack's hitbox instead of a box.")]
    [SerializeField] private bool airAttackUsesArc = true;

    [Tooltip("The swing shape of the air attack: from the spear raised overhead, forward, down to the stab.")]
    [SerializeField] private ArcHitbox airAttackArc = new ArcHitbox();

    [Header("Crouch Attack")]
    [Tooltip("The low thrust used when attacking while crouched.")]
    [SerializeField] private AttackSettings crouchAttack = new AttackSettings(0.33f, 0.08f, 0.33f, new Vector2(2f, 0.8f), new Vector2(3f, 0.8f), 1f);

    [Tooltip("The crouch attack also blocks: from the moment it starts until it ends, hits from the front do nothing while it still deals its damage.")]
    [SerializeField] private bool crouchAttackBlocks;

    [Header("Charge Attack (ability)")]
    [Tooltip("Seconds Attack must be held before releasing it does a charge attack.")]
    [SerializeField] private float chargeTime = 0.8f;

    [Tooltip("Colour the hero pulses while fully charged.")]
    [SerializeField] private Color chargeColor = new Color(0.75f, 0.6f, 1f);

    [Tooltip("Speed of the charge lunge, in units per second.")]
    [SerializeField] private float chargeDashSpeed = 14f;

    [Tooltip("The charged lunge attack.")]
    [SerializeField] private AttackSettings chargeAttack = new AttackSettings(0.35f, 0f, 0.35f, new Vector2(1.6f, 1.3f), new Vector2(2.6f, 1.2f), 2f);

    [Header("Special Attack (ability)")]
    [Tooltip("The ability that has to be unlocked before this character can use their special attack.")]
    [SerializeField] private HeroAbility specialAbility = HeroAbility.SpecialAttack;

    [Tooltip("Mana spent on each special attack.")]
    [SerializeField] private int specialManaCost = 10;

    [Tooltip("The spirit storm special attack.")]
    [SerializeField] private AttackSettings specialAttack = new AttackSettings(1.25f, 0.75f, 1.17f, new Vector2(0.8f, 2f), new Vector2(7.5f, 4.5f), 3f);

    [Header("Drink")]
    [Tooltip("Seconds the drinking animation takes.")]
    [SerializeField] private float drinkDuration = 0.9f;

    [Header("Sub Weapon")]
    [Tooltip("Holding Look Up while pressing Attack throws the equipped sub weapon.")]
    [SerializeField] private bool upAttackUsesSpecial = true;

    [Header("Hurt")]
    [Tooltip("Speed a normal hit knocks the hero back with, in units per second: a short, low hop away from the enemy, in the style of Symphony of the Night.")]
    [SerializeField] private Vector2 knockback = new Vector2(4.5f, 5f);

    [Tooltip("Speed a heavy hit flings the hero back with, in units per second: further and higher than a normal hit.")]
    [SerializeField] private Vector2 heavyKnockback = new Vector2(7f, 8f);

    [Tooltip("Share of max health a hit has to take before it starts pushing harder than a normal hit, and the share where it counts as fully heavy.")]
    [SerializeField] private Vector2 heavyHitRange = new Vector2(0.1f, 0.3f);

    [Tooltip("Speed the killing blow knocks the hero back with, in units per second.")]
    [SerializeField] private Vector2 deathKnockback = new Vector2(10f, 11f);

    [Tooltip("Minimum seconds the hero stays stunned after a hit.")]
    [SerializeField] private float minHurtTime = 0.2f;

    [Tooltip("Seconds between each blink while the hero is invincible after being hit.")]
    [SerializeField] private float flickerInterval = 0.08f;

    [Header("Interact")]
    [Tooltip("How far from the hero's middle signs, save points and wagons can be reached with Interact, in units.")]
    [SerializeField] private float interactRadius = 1f;

    [Header("Sound Effects")]
    [Tooltip("Played when the hero jumps.")]
    [SerializeField] private AudioClip[] jumpSounds;

    [Tooltip("Played when the hero lands after being in the air.")]
    [SerializeField] private AudioClip[] landSounds;

    [Tooltip("Played repeatedly while running on the ground, every Footstep Interval.")]
    [SerializeField] private AudioClip[] footstepSounds;

    [Tooltip("Played when the hero swings, including air and crouch attacks.")]
    [SerializeField] private AudioClip[] attackSounds;

    [Tooltip("Played when the hero does a charge attack.")]
    [SerializeField] private AudioClip[] chargeAttackSounds;

    [Tooltip("Played when the hero does a special attack.")]
    [SerializeField] private AudioClip[] specialAttackSounds;

    [Tooltip("Played when the hero throws a sub weapon that has no throw sounds of its own.")]
    [SerializeField] private AudioClip[] specialItemSounds;

    [Tooltip("Played when the hero starts drinking a potion.")]
    [SerializeField] private AudioClip[] drinkSounds;

    [Tooltip("Played when the hero is hit but survives.")]
    [SerializeField] private AudioClip[] hurtSounds;

    [Tooltip("Played when the hero dies.")]
    [SerializeField] private AudioClip[] deathSounds;

    [Tooltip("Seconds between footstep sounds while running.")]
    [SerializeField] private float footstepInterval = 0.3f;

    [Tooltip("Random pitch change on each sound so repeats don't sound identical.")]
    [SerializeField, Range(0f, 0.3f)] private float pitchVariation = 0.08f;

    public string CharacterId => characterId;
    public float MaxSpeed => maxSpeed;
    public bool IsGrounded { get; private set; }

    // Points straight out of the ground the hero is standing on; straight up on flat ground.
    public Vector2 GroundNormal => groundNormal;
    public bool IsLookingUp { get; private set; }
    public int Facing { get; private set; } = 1;
    public HeroStats Stats => stats;
    public Inventory Inventory => inventory;
    public bool InputEnabled => inputEnabled;
    public bool IsDrinking => state == State.Drinking;
    public bool IsAttacking => state == State.Attacking;
    // True while a crouching attack is under way, e.g. for floors that only break to blows struck from a crouch.
    public bool IsCrouchAttacking => state == State.Attacking && currentKind == AttackKind.Crouch;

    // Every surface under the hero's feet at the last ground check, not just the nearest, so standing across
    // two platforms counts as both. It isn't cleared by jumping until the next check, so a jump made the instant
    // the hero lands still counts as having stood there.
    public bool IsStandingOn(Collider2D surface) => standingOn.Contains(surface);

    private static readonly int IdleAnim = Animator.StringToHash("Idle");
    private static readonly int RunAnim = Animator.StringToHash("Run");
    private static readonly int JumpRiseAnim = Animator.StringToHash("JumpRise");
    private static readonly int JumpFallAnim = Animator.StringToHash("JumpFall");
    private static readonly int CrouchAnim = Animator.StringToHash("Crouch");
    private static readonly int AttackAnim = Animator.StringToHash("Attack");
    private static readonly int AirAttackAnim = Animator.StringToHash("AirAttack");
    private static readonly int CrouchAttackAnim = Animator.StringToHash("CrouchAttack");
    private static readonly int ChargeAttackAnim = Animator.StringToHash("ChargeAttack");
    private static readonly int SpecialAttackAnim = Animator.StringToHash("SpecialAttack");
    private static readonly int DrinkAnim = Animator.StringToHash("Drink");
    private static readonly int HurtAnim = Animator.StringToHash("Hurt");
    private static readonly int DeathAnim = Animator.StringToHash("Death");

    private Rigidbody2D rb;
    private BoxCollider2D box;
    private SpriteRenderer sprite;
    private Animator animator;
    private Health health;
    private HeroStats stats;
    private Inventory inventory;
    private AudioSource sfxSource;

    private InputAction moveLeft, moveRight, lookUp, crouch, jump, attack, specialItem, interact, specialAttackInput;

    private State state;
    private float stateTimer;
    private float moveInput;
    private bool hasControl = true;
    private float diedTime;
    private bool inputEnabled = true;
    private float lastGroundedTime = float.NegativeInfinity;
    private float lastJumpPressedTime = float.NegativeInfinity;
    private float lastJumpTime = float.NegativeInfinity;
    private int airJumpsUsed;
    private Vector2 groundNormal = Vector2.up;
    private readonly List<RaycastHit2D> groundHits = new List<RaycastHit2D>();
    private readonly List<Collider2D> standingOn = new List<Collider2D>();
    private const float StandingOnTolerance = 0.05f;
    private int currentAnimation;
    private bool wasGrounded = true;
    private bool justLanded;
    private Vector2 lastSetVelocity;
    private const float DropThroughGrace = 0.25f;
    private readonly List<Collider2D> droppedThrough = new List<Collider2D>();
    private readonly List<Collider2D> dropCandidates = new List<Collider2D>();
    private float dropThroughTime;
    private bool jumpPressedOnGround;
    private float footstepTimer;
    private ContactFilter2D solidFilter;
    private readonly HashSet<IDamageable> hitThisAttack = new HashSet<IDamageable>();
    private readonly List<Collider2D> overlaps = new List<Collider2D>();

    private AttackSettings groundAttack;
    private AttackSettings currentAttack;
    private AttackKind currentKind;
    private bool chargeHeld;
    private float chargeStartTime;
    private Action pendingDrinkEffect;
    private float nextSubWeaponTime;
    private int comboIndex;
    private bool comboQueued;
    private int[] comboAnimations;
    private AudioClip[] delayedAttackSound;
    private float delayedAttackSoundTime;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        box = GetComponent<BoxCollider2D>();
        sprite = GetComponentInChildren<SpriteRenderer>();
        animator = GetComponentInChildren<Animator>();
        health = GetComponent<Health>();
        stats = GetComponent<HeroStats>();
        if (stats == null) stats = gameObject.AddComponent<HeroStats>();
        inventory = GetComponent<Inventory>();
        if (inventory == null) inventory = gameObject.AddComponent<Inventory>();

        sfxSource = GetComponent<AudioSource>();
        if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        if (sfxSource.outputAudioMixerGroup == null) sfxSource.outputAudioMixerGroup = VolumeSettings.SfxGroup;

        rb.gravityScale = gravityScale;
        rb.freezeRotation = true;
        SetColliderSize(standingSize);

        solidFilter = new ContactFilter2D { useTriggers = false };
        solidFilter.SetLayerMask(groundLayers);

        groundAttack = new AttackSettings(attackDuration, hitStart, hitEnd, hitboxOffset, hitboxSize, 1f);
        comboAnimations = new int[comboFollowUps.Length];
        for (int i = 0; i < comboFollowUps.Length; i++)
            comboAnimations[i] = Animator.StringToHash(comboFollowUps[i].animation);

        InputActionMap map = InputSystem.actions.FindActionMap("Player", true);
        moveLeft = map.FindAction("MoveLeft", true);
        moveRight = map.FindAction("MoveRight", true);
        lookUp = map.FindAction("LookUp", true);
        crouch = map.FindAction("Crouch", true);
        jump = map.FindAction("Jump", true);
        attack = map.FindAction("Attack", true);
        specialItem = map.FindAction("SpecialItem", true);
        interact = map.FindAction("Interact", true);
        specialAttackInput = map.FindAction("SpecialAttack", false);
    }

    public void SetInputEnabled(bool value)
    {
        inputEnabled = value;
        if (!value)
        {
            moveInput = 0f;
            chargeHeld = false;
        }
    }

    // Walks the hero while the player has no control, e.g. in a cutscene: -1 left, 1 right (or anything between
    // for slower), 0 to stop.
    public void WalkScripted(float direction)
    {
        moveInput = Mathf.Clamp(direction, -1f, 1f);
        if (moveInput != 0f) Facing = moveInput > 0f ? 1 : -1;
    }

    public void PlaceAt(Vector2 position, int facing, bool keepVelocity = false)
    {
        transform.position = position;
        rb.position = position;
        if (!keepVelocity) rb.linearVelocity = Vector2.zero;
        Facing = facing < 0 ? -1 : 1;

        if (TryGetComponent(out AfterimageTrail trail)) trail.Clear();
    }

    // Plays the drinking animation, then runs the potion's effect once it finishes.
    // Returns false if the hero can't drink right now. Being hit cancels the drink and its effect.
    public bool TryDrink(Action onFinished = null)
    {
        if (state != State.Normal || !IsGrounded || health.IsDead) return false;

        state = State.Drinking;
        stateTimer = 0f;
        moveInput = 0f;
        chargeHeld = false;
        pendingDrinkEffect = onFinished;
        PlayAnimation(DrinkAnim, true);
        PlaySound(drinkSounds);
        return true;
    }

    private void OnEnable()
    {
        health.Damaged += OnDamaged;
        health.Died += OnDied;
    }

    private void OnDisable()
    {
        health.Damaged -= OnDamaged;
        health.Died -= OnDied;
    }

    private void Update()
    {
        if (IsGrounded && !wasGrounded && state != State.Dead) PlaySound(landSounds);
        wasGrounded = IsGrounded;
        if (IsGrounded && Time.time - lastJumpTime > 0.1f) airJumpsUsed = 0;

        if (!inputEnabled)
        {
            UpdateAnimation();
            return;
        }

        IsLookingUp = lookUp.IsPressed();
        if (jump.WasPressedThisFrame())
        {
            lastJumpPressedTime = Time.time;
            jumpPressedOnGround = IsGrounded;
        }
        stateTimer += Time.deltaTime;

        UpdateCharge();

        switch (state)
        {
            case State.Normal: UpdateNormal(); break;
            case State.Crouching: UpdateCrouching(); break;
            case State.Attacking: UpdateAttacking(); break;
            case State.Drinking: UpdateDrinking(); break;
            case State.Hurt: UpdateHurt(); break;
            case State.Dead: moveInput = 0f; break;
        }

        UpdateFlicker();
        UpdateChargeTint();
        UpdateAnimation();
    }

    private void FixedUpdate()
    {
        RestoreDroppedPlatforms();
        Vector2 velocity = rb.linearVelocity;
        UpdateGround(velocity);
        if (IsGrounded) lastGroundedTime = Time.time;
        SettleBody();

        bool dashing = state == State.Attacking && currentKind == AttackKind.Charge;
        Vector2 along = IsGrounded ? new Vector2(groundNormal.y, -groundNormal.x) : Vector2.right;

        if (dashing)
        {
            float dashSpeed = Facing * chargeDashSpeed;
            if (IsGrounded) velocity = along * dashSpeed;
            else velocity.x = dashSpeed;
        }
        else if (hasControl)
        {
            // On the landing step only the horizontal speed carries over, like on flat ground,
            // so the fall speed doesn't turn into sliding down a slope.
            float current = justLanded ? velocity.x : Vector2.Dot(velocity, along);
            float target = moveInput * maxSpeed;
            bool speedingUp = Mathf.Abs(target) > 0.01f
                && (Mathf.Abs(current) < 0.01f || Mathf.Sign(target) == Mathf.Sign(current));
            float rate = IsGrounded
                ? (speedingUp ? groundAcceleration : groundDeceleration)
                : (speedingUp ? airAcceleration : airDeceleration);
            float speed = Mathf.MoveTowards(current, target, rate * Time.fixedDeltaTime);

            if (IsGrounded) velocity = along * speed;
            else velocity.x = speed;
        }

        if (IsGrounded && hasControl)
            rb.gravityScale = 0f;
        else
            rb.gravityScale = velocity.y < 0f ? gravityScale * fallGravityMultiplier : gravityScale;

        velocity.y = Mathf.Max(velocity.y, -maxFallSpeed);
        rb.linearVelocity = velocity;
        lastSetVelocity = velocity;
    }

    // Casts the whole collider down so slopes are detected even when only one corner touches,
    // then snaps the hero onto the surface so walking over slopes and stairs doesn't launch them into the air.
    private void UpdateGround(Vector2 velocity)
    {
        bool wasOnGround = IsGrounded;
        IsGrounded = false;
        justLanded = false;
        standingOn.Clear();
        if (Time.time - lastJumpTime < 0.1f) return;

        // While falling, look as far down as this physics step will move the hero, so landing is caught
        // before the frictionless collider hits a slope and the physics turns the fall into a slide.
        float distance = wasOnGround ? groundSnapDistance : 0.05f + Mathf.Max(0f, -velocity.y) * Time.fixedDeltaTime;
        int count = box.Cast(Vector2.down, solidFilter, groundHits, distance);
        float minNormalY = Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);

        bool found = false;
        RaycastHit2D best = default;
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = groundHits[i];
            if (!IsStandable(hit, minNormalY)) continue;
            if (!found || hit.distance < best.distance)
            {
                best = hit;
                found = true;
            }
        }

        if (!found) return;

        // Bumping into the bottom of stairs or running over their top only redirects the speed the hero
        // already had, so while walking only a jump (handled above) or a stronger push lifts them off.
        float awaySpeed = Vector2.Dot(velocity, best.normal);
        bool leavingGround = wasOnGround && hasControl
            ? awaySpeed > lastSetVelocity.magnitude + 0.1f
            : awaySpeed > 0.1f && (!wasOnGround || Vector2.Dot(velocity, groundNormal) > 0.1f);
        if (leavingGround) return;

        IsGrounded = true;
        justLanded = !wasOnGround;

        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = groundHits[i];
            if (hit.distance <= best.distance + StandingOnTolerance && IsStandable(hit, minNormalY))
                standingOn.Add(hit.collider);
        }

        // A cast that starts already touching the ground can't measure the slope (Unity reports straight up),
        // so keep the slope from the last step instead of treating stairs as flat for a frame.
        if (best.distance > 0f || !wasOnGround) groundNormal = best.normal;
        if (best.distance > 0.02f)
            rb.position += Vector2.down * (best.distance - 0.01f);
    }

    private bool IsStandable(RaycastHit2D hit, float minNormalY)
    {
        return hit.normal.y >= minNormalY
            && !IsMovingBody(hit.rigidbody)
            && !droppedThrough.Contains(hit.collider)
            && OneWayPlatform.CanStandOn(hit, box);
    }

    private void UpdateNormal()
    {
        moveInput = HorizontalInput();
        if (moveInput != 0f) Facing = (int)moveInput;
        UpdateFootsteps();

        if (IsGrounded && crouch.IsPressed())
        {
            EnterCrouch();
            return;
        }

        TryJump();

        if (attack.WasPressedThisFrame())
            AttackOrSpecial();
        else if ((specialAttackInput != null && specialAttackInput.WasPressedThisFrame()) || specialItem.WasPressedThisFrame())
            TrySpecialAttack();
        else if (interact.WasPressedThisFrame() && IsGrounded)
            TryInteract();
    }

    private void UpdateCrouching()
    {
        moveInput = 0f;

        int input = HorizontalInput();
        if (input != 0) Facing = input;

        if (!IsGrounded || (!crouch.IsPressed() && CanStand()))
        {
            ExitCrouch();
            return;
        }

        if (jumpPressedOnGround && Time.time - lastJumpPressedTime <= jumpBufferTime && TryDropThrough()) return;

        if (attack.WasPressedThisFrame())
        {
            if (crouchAttackBlocks) health.BlockFacing = Facing;
            StartAttack(crouchAttack, CrouchAttackAnim, AttackKind.Crouch, attackSounds);
        }
        else if (specialItem.WasPressedThisFrame() && CanSpecialAttack() && CanStand())
        {
            // The power attack is done standing, so the hero rises into it.
            ExitCrouch();
            TrySpecialAttack();
        }
    }

    private void UpdateAttacking()
    {
        switch (currentKind)
        {
            case AttackKind.Ground:
                moveInput = IsGrounded ? 0f : HorizontalInput();
                TryJumpCut();
                if (TryContinueCombo()) return;
                break;
            case AttackKind.Air:
                moveInput = HorizontalInput();
                TryJumpCut();
                if (IsGrounded && stateTimer > 0.05f)
                {
                    EndAttack();
                    return;
                }
                break;
            default:
                moveInput = 0f;
                break;
        }

        PlayDelayedAttackSound();

        if (stateTimer >= currentAttack.hitStart && stateTimer <= currentAttack.hitEnd)
            DealDamage();

        if (stateTimer >= currentAttack.duration)
            EndAttack();
    }

    private void UpdateDrinking()
    {
        moveInput = 0f;
        if (stateTimer < drinkDuration) return;

        state = State.Normal;
        Action effect = pendingDrinkEffect;
        pendingDrinkEffect = null;
        effect?.Invoke();
    }

    private void UpdateHurt()
    {
        if (stateTimer >= minHurtTime && IsGrounded)
        {
            state = State.Normal;
            hasControl = true;
        }
    }

    // Taking control back with no input is what slows the body down once it lands, since the hero has no
    // friction. Checked in FixedUpdate so it still happens while input is switched off.
    private void SettleBody()
    {
        if (state == State.Dead && !hasControl && IsGrounded && Time.time - diedTime >= minHurtTime)
        {
            moveInput = 0f;
            hasControl = true;
        }
    }

    private void TryJump()
    {
        bool buffered = Time.time - lastJumpPressedTime <= jumpBufferTime;
        bool canJump = Time.time - lastGroundedTime <= coyoteTime;

        if (buffered && canJump)
        {
            lastJumpPressedTime = float.NegativeInfinity;
            lastGroundedTime = float.NegativeInfinity;
            lastJumpTime = Time.time;
            IsGrounded = false;

            float velocity = Mathf.Sqrt(2f * Mathf.Abs(Physics2D.gravity.y) * gravityScale * jumpHeight);
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, velocity);
            PlaySound(jumpSounds);
        }
        else if (jump.WasPressedThisFrame() && !canJump && CanAirJump())
        {
            AirJump();
        }

        TryJumpCut();
    }

    private bool CanAirJump()
    {
        return airJumpsUsed < airJumps && stats.HasAbility(HeroAbility.DoubleJump) && Time.time - lastJumpTime > 0.1f;
    }

    // The same jump again from mid-air: its rising animation starts over and the afterimage trail shows.
    private void AirJump()
    {
        airJumpsUsed++;
        lastJumpPressedTime = float.NegativeInfinity;
        lastJumpTime = Time.time;

        float velocity = Mathf.Sqrt(2f * Mathf.Abs(Physics2D.gravity.y) * gravityScale * airJumpHeight);
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, velocity);
        PlaySound(jumpSounds);
        PlayAnimation(JumpRiseAnim, true);
        if (TryGetComponent(out AfterimageTrail trail)) trail.Trigger();
    }

    private void TryJumpCut()
    {
        if (jump.WasReleasedThisFrame() && rb.linearVelocity.y > 0f)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * jumpCutMultiplier);
    }

    private int HorizontalInput()
    {
        int direction = 0;
        if (moveRight.IsPressed()) direction++;
        if (moveLeft.IsPressed()) direction--;
        return direction;
    }

    private void EnterCrouch()
    {
        state = State.Crouching;
        stateTimer = 0f;
        moveInput = 0f;
        SetColliderSize(crouchingSize);
    }

    private void ExitCrouch()
    {
        state = State.Normal;
        SetColliderSize(standingSize);
    }

    private bool CanStand()
    {
        float gap = standingSize.y - crouchingSize.y;
        Vector2 center = (Vector2)transform.position + new Vector2(0f, crouchingSize.y + gap / 2f + 0.05f);
        int count = Physics2D.OverlapBox(center, new Vector2(standingSize.x * 0.9f, gap), 0f, solidFilter, overlaps);
        for (int i = 0; i < count; i++)
        {
            if (!IsMovingBody(overlaps[i].attachedRigidbody) && !OneWayPlatform.IsOneWay(overlaps[i])) return false;
        }
        return true;
    }

    // Crouch + jump drops through one-way platforms, like in Symphony of the Night.
    // It only happens when everything underfoot is one-way, so it never drops through solid ground.
    private bool TryDropThrough()
    {
        int count = box.Cast(Vector2.down, solidFilter, groundHits, 0.05f);
        float minNormalY = Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);
        dropCandidates.Clear();
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = groundHits[i];
            if (hit.normal.y < minNormalY || IsMovingBody(hit.rigidbody) || droppedThrough.Contains(hit.collider)) continue;
            if (!OneWayPlatform.IsOneWay(hit.collider)) return false;
            dropCandidates.Add(hit.collider);
        }
        if (dropCandidates.Count == 0) return false;

        foreach (Collider2D platform in dropCandidates)
        {
            foreach (Collider2D part in platform.GetComponents<Collider2D>())
            {
                if (droppedThrough.Contains(part) || !OneWayPlatform.IsOneWay(part)) continue;
                Physics2D.IgnoreCollision(box, part, true);
                droppedThrough.Add(part);
            }
        }

        dropThroughTime = Time.time;
        lastJumpPressedTime = float.NegativeInfinity;
        lastGroundedTime = float.NegativeInfinity;
        IsGrounded = false;
        ExitCrouch();
        return true;
    }

    // Platforms dropped through become solid again once the hero is clear of them.
    // A platform that's switched off waits until it's back, since overlap can't be checked while it's inactive.
    private void RestoreDroppedPlatforms()
    {
        if (droppedThrough.Count == 0 || Time.time - dropThroughTime < DropThroughGrace) return;

        for (int i = droppedThrough.Count - 1; i >= 0; i--)
        {
            Collider2D platform = droppedThrough[i];
            if (platform != null)
            {
                if (!platform.isActiveAndEnabled || box.Distance(platform).isOverlapped) continue;
                Physics2D.IgnoreCollision(box, platform, false);
            }
            droppedThrough.RemoveAt(i);
        }
    }

    private static bool IsMovingBody(Rigidbody2D body)
    {
        return body != null && (body.bodyType == RigidbodyType2D.Dynamic || body.TryGetComponent(out Enemy _));
    }

    private void SetColliderSize(Vector2 size)
    {
        box.size = size;
        box.offset = new Vector2(0f, size.y / 2f);
    }

    private void AttackOrSpecial()
    {
        // Up + Attack throws the sub weapon. With none equipped or too few hearts, it's an ordinary attack instead.
        if (upAttackUsesSpecial && IsLookingUp && CanThrowSubWeapon())
        {
            UseSpecialItem();
            return;
        }

        if (IsGrounded)
            StartAttack(groundAttack, AttackAnim, AttackKind.Ground, OrAttackSounds(firstHitSound));
        else
            StartAttack(airAttack, AirAttackAnim, AttackKind.Air, attackSounds);
    }

    private bool CanSpecialAttack()
    {
        return stats.HasAbility(specialAbility) && IsGrounded && stats.Mana >= specialManaCost;
    }

    // The power attack: Special Attack button or Special Item button, once its ability is unlocked (bought at a shop).
    private void TrySpecialAttack()
    {
        if (!CanSpecialAttack()) return;
        if (!stats.TrySpendMana(specialManaCost)) return;

        health.Invulnerable = true;
        StartAttack(specialAttack, SpecialAttackAnim, AttackKind.Special, specialAttackSounds);
    }

    // Charging starts whenever Attack is pressed (the normal swing still happens) and is released
    // as a charge attack if Attack was held for Charge Time and the hero is free to act on the ground.
    private void UpdateCharge()
    {
        if (attack.WasPressedThisFrame())
        {
            chargeHeld = true;
            chargeStartTime = Time.time;
        }

        if (!attack.WasReleasedThisFrame()) return;

        bool charged = IsCharged();
        chargeHeld = false;

        if (charged && state == State.Normal && IsGrounded)
            StartAttack(chargeAttack, ChargeAttackAnim, AttackKind.Charge, chargeAttackSounds);
    }

    private bool IsCharged()
    {
        return chargeHeld
            && stats.HasAbility(HeroAbility.ChargeAttack)
            && Time.time - chargeStartTime >= chargeTime;
    }

    private void StartAttack(AttackSettings settings, int animation, AttackKind kind, AudioClip[] sounds)
    {
        state = State.Attacking;
        stateTimer = 0f;
        currentAttack = settings;
        currentKind = kind;
        comboIndex = 0;
        comboQueued = false;
        delayedAttackSound = null;
        hitThisAttack.Clear();
        PlayAnimation(animation, true);
        PlaySound(sounds);
    }

    // Pressing Attack during a ground hit queues the next one, which starts once this hit reaches its chain
    // time. Pressing it later, during the recovery, still chains straight away. The hero can turn between hits.
    private bool TryContinueCombo()
    {
        if (comboIndex >= comboFollowUps.Length || !IsGrounded) return false;

        if (attack.WasPressedThisFrame() && stateTimer > 0f) comboQueued = true;

        float chainTime = comboIndex == 0 ? attackChainTime : comboFollowUps[comboIndex - 1].chainTime;
        if (!comboQueued || stateTimer < chainTime) return false;

        int next = comboIndex + 1;
        int input = HorizontalInput();
        if (input != 0) Facing = input;

        ComboStep step = comboFollowUps[next - 1];
        bool delayed = step.soundDelay > 0f;
        StartAttack(step.attack, comboAnimations[next - 1], AttackKind.Ground, delayed ? null : OrAttackSounds(step.sound));
        if (delayed)
        {
            delayedAttackSound = OrAttackSounds(step.sound);
            delayedAttackSoundTime = step.soundDelay;
        }
        comboIndex = next;
        return true;
    }

    // A hit's sound waiting for the moment of the strike. Dropped if the hit ends or is interrupted first.
    private void PlayDelayedAttackSound()
    {
        if (delayedAttackSound == null || stateTimer < delayedAttackSoundTime) return;

        PlaySound(delayedAttackSound);
        delayedAttackSound = null;
    }

    private AudioClip[] OrAttackSounds(AudioClip sound)
    {
        return sound != null ? new[] { sound } : attackSounds;
    }

    private void EndAttack()
    {
        if (currentKind == AttackKind.Special) health.Invulnerable = false;
        health.BlockFacing = 0;

        bool crouchHeld = IsGrounded && crouch.IsPressed();

        if (currentKind == AttackKind.Crouch)
        {
            if (crouchHeld || !CanStand())
            {
                state = State.Crouching;
                stateTimer = 0f;
            }
            else
            {
                ExitCrouch();
            }
            return;
        }

        state = State.Normal;
        if (crouchHeld) EnterCrouch();
    }

    private void DealDamage()
    {
        var filter = new ContactFilter2D { useTriggers = true };
        filter.SetLayerMask(hittableLayers);

        int damage = Mathf.Max(1, Mathf.RoundToInt(stats.Attack * currentAttack.damageMultiplier));
        bool useArc = currentKind == AttackKind.Air && airAttackUsesArc;

        Vector2 arcCenter = default;
        float arcFrom = 0f, arcTo = 0f;
        int count;

        if (useArc)
        {
            arcCenter = ArcCenter(airAttackArc, Facing);
            float progress = airAttackArc.sweep
                ? Mathf.InverseLerp(currentAttack.hitStart, currentAttack.hitEnd, stateTimer)
                : 1f;
            arcFrom = airAttackArc.startAngle;
            arcTo = Mathf.Lerp(airAttackArc.startAngle, airAttackArc.endAngle, progress);
            count = Physics2D.OverlapCircle(arcCenter, airAttackArc.radius, filter, overlaps);
        }
        else
        {
            count = Physics2D.OverlapBox(HitboxCenter(currentAttack, Facing), currentAttack.hitboxSize, 0f, filter, overlaps);
        }

        for (int i = 0; i < count; i++)
        {
            Collider2D other = overlaps[i];
            if (other.attachedRigidbody == rb) continue;
            if (useArc && !InsideArc(other, arcCenter, arcFrom, arcTo)) continue;

            var target = other.GetComponentInParent<IDamageable>();
            if (target == null || !hitThisAttack.Add(target)) continue;

            Vector2 impact = useArc
                ? other.ClosestPoint(arcCenter)
                : Health.OverlapCenter(new Bounds(HitboxCenter(currentAttack, Facing), currentAttack.hitboxSize), other.bounds);

            if (target is Health health)
                health.TakeDamage(damage, transform.position, impact);
            else if (target is IDamageableAt precise)
                precise.TakeDamage(damage, transform.position, impact);
            else
                target.TakeDamage(damage, transform.position);
        }
    }

    // A collider counts as inside the swing if the point on it nearest the swing's centre, or its middle,
    // lies within the ring between Inner Radius and Radius and between the two angles.
    // Angles are measured with the hero's facing, so 0 is always straight ahead.
    private bool InsideArc(Collider2D other, Vector2 center, float fromAngle, float toAngle)
    {
        float low = Mathf.Min(fromAngle, toAngle);
        float high = Mathf.Max(fromAngle, toAngle);

        foreach (Vector2 point in new[] { other.ClosestPoint(center), (Vector2)other.bounds.center })
        {
            Vector2 offset = point - center;
            float distance = offset.magnitude;
            if (distance < 0.001f) return true;
            if (distance < airAttackArc.innerRadius || distance > airAttackArc.radius) continue;

            float angle = Mathf.Atan2(offset.y, offset.x * Facing) * Mathf.Rad2Deg;
            if (angle >= low && angle <= high) return true;
        }
        return false;
    }

    private Vector2 ArcCenter(ArcHitbox arc, int facing)
    {
        return (Vector2)transform.position + new Vector2(arc.center.x * facing, arc.center.y);
    }

    private Vector2 HitboxCenter(AttackSettings settings, int facing)
    {
        return (Vector2)transform.position + new Vector2(settings.hitboxOffset.x * facing, settings.hitboxOffset.y);
    }

    private bool CanThrowSubWeapon()
    {
        SubWeapon weapon = stats.EquippedSubWeapon;
        return weapon != null && stats.Hearts >= weapon.HeartCost;
    }

    // Throws the equipped sub weapon, if there are hearts enough. No animation, so it can be thrown standing,
    // jumping or crouching, as fast as the sub weapon's cooldown allows.
    private void UseSpecialItem()
    {
        SubWeapon weapon = stats.EquippedSubWeapon;
        if (weapon == null || Time.time < nextSubWeaponTime) return;
        if (!stats.TrySpendHearts(weapon.HeartCost)) return;

        nextSubWeaponTime = Time.time + weapon.Cooldown;
        Vector2 hand = new Vector2(box.bounds.center.x + Facing * box.bounds.extents.x, box.bounds.center.y + box.bounds.extents.y * 0.25f);
        ThrownWeapon.Throw(weapon, hand, Facing, this);
        PlaySound(weapon.ThrowSounds != null && weapon.ThrowSounds.Length > 0 ? weapon.ThrowSounds : specialItemSounds);
    }

    private void TryInteract()
    {
        var filter = new ContactFilter2D { useTriggers = true };
        Vector2 center = (Vector2)transform.position + new Vector2(0f, standingSize.y / 2f);

        int count = Physics2D.OverlapCircle(center, interactRadius, filter, overlaps);
        for (int i = 0; i < count; i++)
        {
            var target = overlaps[i].GetComponentInParent<IInteractable>();
            if (target != null)
            {
                target.Interact(this);
                return;
            }
        }
    }

    private void OnDamaged(Vector2 source)
    {
        if (state == State.Crouching || (state == State.Attacking && currentKind == AttackKind.Crouch))
            SetColliderSize(standingSize);

        chargeHeld = false;
        pendingDrinkEffect = null;
        delayedAttackSound = null;
        health.BlockFacing = 0;

        int away = source.x > transform.position.x ? -1 : 1;
        Facing = -away;
        state = State.Hurt;
        stateTimer = 0f;
        hasControl = false;
        moveInput = 0f;
        Vector2 push = health.IsDead ? deathKnockback : HitKnockback(health.LastDamage);
        rb.linearVelocity = new Vector2(push.x * away, push.y);

        if (!health.IsDead) PlaySound(hurtSounds);
    }

    private Vector2 HitKnockback(int damage)
    {
        float share = health.Max > 0 ? (float)damage / health.Max : 1f;
        return Vector2.Lerp(knockback, heavyKnockback, Mathf.InverseLerp(heavyHitRange.x, heavyHitRange.y, share));
    }

    // The body flies with the killing blow's knockback until it lands; UpdateDead then brakes it to a stop.
    private void OnDied()
    {
        state = State.Dead;
        diedTime = Time.time;
        hasControl = false;
        moveInput = 0f;
        health.Invulnerable = false;
        health.BlockFacing = 0;
        PlaySound(deathSounds);
    }

    private void UpdateFootsteps()
    {
        bool running = IsGrounded && Mathf.Abs(rb.linearVelocity.x) > 0.5f;
        if (!running)
        {
            footstepTimer = 0f;
            return;
        }

        footstepTimer -= Time.deltaTime;
        if (footstepTimer <= 0f)
        {
            PlaySound(footstepSounds);
            footstepTimer = footstepInterval;
        }
    }

    private void PlaySound(AudioClip[] clips)
    {
        AudioClip clip = Sfx.Pick(clips);
        if (clip == null) return;

        sfxSource.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        sfxSource.PlayOneShot(clip);
    }

    private void UpdateFlicker()
    {
        bool flicker = health.IsInvincible && state != State.Dead;
        sprite.enabled = !flicker || Mathf.Repeat(Time.time, flickerInterval * 2f) < flickerInterval;
    }

    private void UpdateChargeTint()
    {
        if (!IsCharged())
        {
            sprite.color = Color.white;
            return;
        }

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 20f);
        sprite.color = Color.Lerp(Color.white, chargeColor, pulse);
    }

    private void UpdateAnimation()
    {
        sprite.flipX = Facing < 0;

        switch (state)
        {
            case State.Dead: PlayAnimation(DeathAnim); break;
            case State.Hurt: PlayAnimation(HurtAnim); break;
            case State.Crouching: PlayAnimation(CrouchAnim); break;
            case State.Attacking:
            case State.Drinking:
                break;
            default:
                if (!IsGrounded)
                    PlayAnimation(rb.linearVelocity.y > 0f ? JumpRiseAnim : JumpFallAnim);
                else
                    PlayAnimation(moveInput != 0f || Mathf.Abs(rb.linearVelocity.x) > 0.5f ? RunAnim : IdleAnim);
                break;
        }
    }

    private void PlayAnimation(int animation, bool restart = false)
    {
        if (animation == currentAnimation && !restart) return;

        currentAnimation = animation;
        animator.Play(animation, 0, 0f);
    }

    private void OnDrawGizmosSelected()
    {
        int facing = Application.isPlaying ? Facing : 1;

        DrawHitbox(new AttackSettings(attackDuration, hitStart, hitEnd, hitboxOffset, hitboxSize, 1f), facing, Color.red);
        if (comboFollowUps != null)
        {
            foreach (ComboStep step in comboFollowUps)
                DrawHitbox(step.attack, facing, new Color(0.6f, 0f, 0f));
        }
        if (airAttackUsesArc) DrawArc(airAttackArc, facing, new Color(1f, 0.5f, 0f));
        else DrawHitbox(airAttack, facing, new Color(1f, 0.5f, 0f));
        DrawHitbox(crouchAttack, facing, Color.yellow);
        DrawHitbox(chargeAttack, facing, Color.magenta);
        DrawHitbox(specialAttack, facing, new Color(0.3f, 0.6f, 1f));

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * standingSize.y / 2f, interactRadius);

        if (Application.isPlaying && IsGrounded)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(transform.position, transform.position + (Vector3)groundNormal);
        }
    }

    private void DrawHitbox(AttackSettings settings, int facing, Color color)
    {
        if (settings == null) return;

        Gizmos.color = color;
        Gizmos.DrawWireCube(HitboxCenter(settings, facing), settings.hitboxSize);
    }

    private void DrawArc(ArcHitbox arc, int facing, Color color)
    {
        if (arc == null) return;

        Gizmos.color = color;
        Vector2 center = ArcCenter(arc, facing);
        const int segments = 24;

        Vector2 PointAt(float angle, float radius)
        {
            float radians = angle * Mathf.Deg2Rad;
            return center + new Vector2(Mathf.Cos(radians) * facing, Mathf.Sin(radians)) * radius;
        }

        for (int i = 0; i < segments; i++)
        {
            float a = Mathf.Lerp(arc.startAngle, arc.endAngle, (float)i / segments);
            float b = Mathf.Lerp(arc.startAngle, arc.endAngle, (float)(i + 1) / segments);
            Gizmos.DrawLine(PointAt(a, arc.radius), PointAt(b, arc.radius));
            Gizmos.DrawLine(PointAt(a, arc.innerRadius), PointAt(b, arc.innerRadius));
        }

        Gizmos.DrawLine(PointAt(arc.startAngle, arc.innerRadius), PointAt(arc.startAngle, arc.radius));
        Gizmos.DrawLine(PointAt(arc.endAngle, arc.innerRadius), PointAt(arc.endAngle, arc.radius));
    }
}
