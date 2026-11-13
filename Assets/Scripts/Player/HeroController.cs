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
        [Tooltip("Seconds the attack lasts, from starting until the hero can act again. Should match the animation's length.")]
        public float duration = 0.4f;

        [Tooltip("Seconds into the attack when the hitbox starts dealing damage.")]
        public float hitStart = 0.1f;

        [Tooltip("Seconds into the attack when the hitbox stops dealing damage.")]
        public float hitEnd = 0.3f;

        [Tooltip("Where the hitbox sits relative to the hero's feet, in units. X is how far in front, Y is how high.")]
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

    [Header("Running")]
    [Tooltip("Top running speed, in units per second.")]
    [SerializeField] private float maxSpeed = 7f;

    [Tooltip("How quickly the hero speeds up to Max Speed on the ground. Higher feels snappier, lower feels heavier.")]
    [SerializeField] private float groundAcceleration = 70f;

    [Tooltip("How quickly the hero slows down on the ground when you let go or turn around. Higher stops sharper, lower slides more.")]
    [SerializeField] private float groundDeceleration = 90f;

    [Tooltip("How quickly the hero speeds up while in the air. Lower values give less air control.")]
    [SerializeField] private float airAcceleration = 55f;

    [Tooltip("How quickly the hero slows down in the air when you let go or turn around. Lower values keep more momentum mid-jump.")]
    [SerializeField] private float airDeceleration = 45f;

    [Header("Jumping")]
    [Tooltip("Height of a full jump (holding the button), in units. The hero is about 2.6 units tall.")]
    [SerializeField] private float jumpHeight = 4f;

    [Tooltip("How much upward speed is kept when you let go of Jump early. Lower makes short taps give smaller hops. 1 turns variable jump height off.")]
    [SerializeField] private float jumpCutMultiplier = 0.5f;

    [Tooltip("How strongly gravity pulls the hero while rising. Higher makes jumps quicker and less floaty.")]
    [SerializeField] private float gravityScale = 3f;

    [Tooltip("Gravity Scale is multiplied by this while falling. Above 1 makes the hero drop faster than they rise, which feels snappier. 1 makes rising and falling equal.")]
    [SerializeField] private float fallGravityMultiplier = 1.6f;

    [Tooltip("The fastest the hero can fall, in units per second.")]
    [SerializeField] private float maxFallSpeed = 20f;

    [Tooltip("Seconds after running off a ledge during which you can still jump.")]
    [SerializeField] private float coyoteTime = 0.1f;

    [Tooltip("Seconds before landing during which a Jump press is remembered and used as soon as you touch the ground.")]
    [SerializeField] private float jumpBufferTime = 0.12f;

    [Header("Collision")]
    [Tooltip("Width and height of the hero's hitbox while standing, in units. It sits on the hero's feet.")]
    [SerializeField] private Vector2 standingSize = new Vector2(1.2f, 2.6f);

    [Tooltip("Width and height of the hero's hitbox while crouching, in units. Lower than standing so the hero fits under low ceilings.")]
    [SerializeField] private Vector2 crouchingSize = new Vector2(1.2f, 1.8f);

    [Tooltip("Which physics layers count as ground and ceilings for the hero.")]
    [SerializeField] private LayerMask groundLayers = ~0;

    [Header("Slopes")]
    [Tooltip("Steepest slope, in degrees, the hero can stand and walk on. Anything steeper acts like a wall.")]
    [SerializeField, Range(0f, 80f)] private float maxSlopeAngle = 50f;

    [Tooltip("How far down (in units) the hero is pulled to stay on the ground when walking down slopes or stairs. Raise it if the hero hops off steep slopes.")]
    [SerializeField] private float groundSnapDistance = 0.3f;

    [Header("Attack")]
    [Tooltip("Seconds an attack lasts, from the swing starting until the hero can act again. Should match the attack animation's length.")]
    [SerializeField] private float attackDuration = 0.42f;

    [Tooltip("Seconds into the attack when the hitbox starts dealing damage.")]
    [SerializeField] private float hitStart = 0.08f;

    [Tooltip("Seconds into the attack when the hitbox stops dealing damage.")]
    [SerializeField] private float hitEnd = 0.35f;

    [Tooltip("Where the attack hitbox sits relative to the hero's feet, in units. X is how far in front, Y is how high. Shown as a red box when the hero is selected.")]
    [SerializeField] private Vector2 hitboxOffset = new Vector2(2f, 1.7f);

    [Tooltip("Width and height of the attack hitbox, in units.")]
    [SerializeField] private Vector2 hitboxSize = new Vector2(3f, 1f);

    [Tooltip("Which physics layers the attack can hit.")]
    [SerializeField] private LayerMask hittableLayers = ~0;

    [Header("Air Attack")]
    [Tooltip("The downward stab used when attacking in the air. Ends early if the hero lands. Shown as an orange box when the hero is selected.")]
    [SerializeField] private AttackSettings airAttack = new AttackSettings(0.43f, 0.2f, 0.43f, new Vector2(1f, 0.5f), new Vector2(2.4f, 1.8f), 1f);

    [Header("Crouch Attack")]
    [Tooltip("The low thrust used when attacking while crouched. The hero stays crouched. Shown as a yellow box when the hero is selected.")]
    [SerializeField] private AttackSettings crouchAttack = new AttackSettings(0.33f, 0.08f, 0.33f, new Vector2(2f, 0.8f), new Vector2(3f, 0.8f), 1f);

    [Header("Charge Attack (ability)")]
    [Tooltip("Seconds Attack must be held before releasing it does a charge attack. Needs the Charge Attack ability.")]
    [SerializeField] private float chargeTime = 0.8f;

    [Tooltip("Colour the hero pulses while fully charged.")]
    [SerializeField] private Color chargeColor = new Color(0.75f, 0.6f, 1f);

    [Tooltip("Speed of the charge lunge, in units per second. Max Speed is 7 for comparison.")]
    [SerializeField] private float chargeDashSpeed = 14f;

    [Tooltip("The lunge itself. Duration is how long the dash lasts. Shown as a magenta box when the hero is selected.")]
    [SerializeField] private AttackSettings chargeAttack = new AttackSettings(0.35f, 0f, 0.35f, new Vector2(1.6f, 1.3f), new Vector2(2.6f, 1.2f), 2f);

    [Header("Special Attack (ability)")]
    [Tooltip("Mana spent on each special attack. Needs the Special Attack ability.")]
    [SerializeField] private int specialManaCost = 10;

    [Tooltip("The spirit storm. The hero can't be hurt while it plays. Shown as a blue box when the hero is selected.")]
    [SerializeField] private AttackSettings specialAttack = new AttackSettings(1.25f, 0.75f, 1.17f, new Vector2(0.8f, 2f), new Vector2(7.5f, 4.5f), 3f);

    [Header("Drink")]
    [Tooltip("Seconds the drinking animation takes. A potion's effect happens when it finishes.")]
    [SerializeField] private float drinkDuration = 0.9f;

    [Header("Special Item")]
    [Tooltip("Holding Look Up while pressing Attack uses the special item, as well as the Special Item button.")]
    [SerializeField] private bool upAttackUsesSpecial = true;

    [Header("Hurt")]
    [Tooltip("Speed the hero is knocked back with when hit, in units per second. X pushes away from the enemy, Y pops them upwards.")]
    [SerializeField] private Vector2 knockback = new Vector2(4f, 6f);

    [Tooltip("Minimum seconds the hero stays stunned after a hit. They also stay stunned until they land.")]
    [SerializeField] private float minHurtTime = 0.2f;

    [Tooltip("Seconds between each blink while the hero is invincible after being hit.")]
    [SerializeField] private float flickerInterval = 0.08f;

    [Header("Interact")]
    [Tooltip("How far (in units) from the hero's middle signs, save points and wagons can be reached with Interact. Shown as a cyan circle when the hero is selected.")]
    [SerializeField] private float interactRadius = 1f;

    [Header("Sound Effects")]
    [Tooltip("Played when the hero jumps. One clip is picked at random.")]
    [SerializeField] private AudioClip[] jumpSounds;

    [Tooltip("Played when the hero lands after being in the air. One clip is picked at random.")]
    [SerializeField] private AudioClip[] landSounds;

    [Tooltip("Played repeatedly while running on the ground, every Footstep Interval. One clip is picked at random each step.")]
    [SerializeField] private AudioClip[] footstepSounds;

    [Tooltip("Played when the hero swings, including air and crouch attacks. One clip is picked at random.")]
    [SerializeField] private AudioClip[] attackSounds;

    [Tooltip("Played when the hero does a charge attack. One clip is picked at random.")]
    [SerializeField] private AudioClip[] chargeAttackSounds;

    [Tooltip("Played when the hero does a special attack. One clip is picked at random.")]
    [SerializeField] private AudioClip[] specialAttackSounds;

    [Tooltip("Played when the hero uses a special item. One clip is picked at random.")]
    [SerializeField] private AudioClip[] specialItemSounds;

    [Tooltip("Played when the hero starts drinking a potion. One clip is picked at random.")]
    [SerializeField] private AudioClip[] drinkSounds;

    [Tooltip("Played when the hero is hit but survives. One clip is picked at random.")]
    [SerializeField] private AudioClip[] hurtSounds;

    [Tooltip("Played when the hero dies. One clip is picked at random.")]
    [SerializeField] private AudioClip[] deathSounds;

    [Tooltip("Seconds between footstep sounds while running.")]
    [SerializeField] private float footstepInterval = 0.3f;

    [Tooltip("Random pitch change on each sound so repeats don't sound identical. 0.08 means up to 8% higher or lower.")]
    [SerializeField, Range(0f, 0.3f)] private float pitchVariation = 0.08f;

    public bool IsGrounded { get; private set; }
    public bool IsLookingUp { get; private set; }
    public int Facing { get; private set; } = 1;
    public HeroStats Stats => stats;
    public bool InputEnabled => inputEnabled;
    public bool IsDrinking => state == State.Drinking;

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
    private AudioSource sfxSource;

    private InputAction moveLeft, moveRight, lookUp, crouch, jump, attack, specialItem, interact, specialAttackInput;

    private State state;
    private float stateTimer;
    private float moveInput;
    private bool hasControl = true;
    private bool inputEnabled = true;
    private float lastGroundedTime = float.NegativeInfinity;
    private float lastJumpPressedTime = float.NegativeInfinity;
    private float lastJumpTime = float.NegativeInfinity;
    private Vector2 groundNormal = Vector2.up;
    private readonly List<RaycastHit2D> groundHits = new List<RaycastHit2D>();
    private int currentAnimation;
    private bool wasGrounded = true;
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

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        box = GetComponent<BoxCollider2D>();
        sprite = GetComponentInChildren<SpriteRenderer>();
        animator = GetComponentInChildren<Animator>();
        health = GetComponent<Health>();
        stats = GetComponent<HeroStats>();
        if (stats == null) stats = gameObject.AddComponent<HeroStats>();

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

        if (!inputEnabled)
        {
            UpdateAnimation();
            return;
        }

        IsLookingUp = lookUp.IsPressed();
        if (jump.WasPressedThisFrame()) lastJumpPressedTime = Time.time;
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
        Vector2 velocity = rb.linearVelocity;
        UpdateGround(velocity);
        if (IsGrounded) lastGroundedTime = Time.time;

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
            float current = Vector2.Dot(velocity, along);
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
    }

    // Casts the whole collider down so slopes are detected even when only one corner touches,
    // then snaps the hero onto the surface so walking down slopes doesn't launch them into the air.
    private void UpdateGround(Vector2 velocity)
    {
        bool wasOnGround = IsGrounded;
        IsGrounded = false;
        if (Time.time - lastJumpTime < 0.1f) return;

        float distance = wasOnGround ? groundSnapDistance : 0.05f;
        int count = box.Cast(Vector2.down, solidFilter, groundHits, distance);
        float minNormalY = Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);

        bool found = false;
        RaycastHit2D best = default;
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = groundHits[i];
            if (hit.normal.y < minNormalY || IsMovingBody(hit.rigidbody)) continue;
            if (!found || hit.distance < best.distance)
            {
                best = hit;
                found = true;
            }
        }

        if (!found || Vector2.Dot(velocity, best.normal) > 0.1f) return;

        IsGrounded = true;
        groundNormal = best.normal;
        if (best.distance > 0.02f)
            rb.position += Vector2.down * (best.distance - 0.01f);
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
        else if (specialAttackInput != null && specialAttackInput.WasPressedThisFrame())
            TrySpecialAttack();
        else if (specialItem.WasPressedThisFrame())
            UseSpecialItem();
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

        if (attack.WasPressedThisFrame())
            StartAttack(crouchAttack, CrouchAttackAnim, AttackKind.Crouch, attackSounds);
        else if (specialItem.WasPressedThisFrame())
            UseSpecialItem();
    }

    private void UpdateAttacking()
    {
        switch (currentKind)
        {
            case AttackKind.Ground:
                moveInput = IsGrounded ? 0f : HorizontalInput();
                TryJumpCut();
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

        TryJumpCut();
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
            if (!IsMovingBody(overlaps[i].attachedRigidbody)) return false;
        }
        return true;
    }

    private static bool IsMovingBody(Rigidbody2D body)
    {
        return body != null && body.bodyType == RigidbodyType2D.Dynamic;
    }

    private void SetColliderSize(Vector2 size)
    {
        box.size = size;
        box.offset = new Vector2(0f, size.y / 2f);
    }

    private void AttackOrSpecial()
    {
        if (upAttackUsesSpecial && IsLookingUp)
        {
            UseSpecialItem();
            return;
        }

        if (IsGrounded)
            StartAttack(groundAttack, AttackAnim, AttackKind.Ground, attackSounds);
        else
            StartAttack(airAttack, AirAttackAnim, AttackKind.Air, attackSounds);
    }

    private void TrySpecialAttack()
    {
        if (!stats.HasAbility(HeroAbility.SpecialAttack) || !IsGrounded) return;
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
        hitThisAttack.Clear();
        PlayAnimation(animation, true);
        PlaySound(sounds);
    }

    private void EndAttack()
    {
        if (currentKind == AttackKind.Special) health.Invulnerable = false;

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
        int count = Physics2D.OverlapBox(HitboxCenter(currentAttack, Facing), currentAttack.hitboxSize, 0f, filter, overlaps);
        for (int i = 0; i < count; i++)
        {
            Collider2D other = overlaps[i];
            if (other.attachedRigidbody == rb) continue;

            var target = other.GetComponentInParent<IDamageable>();
            if (target != null && hitThisAttack.Add(target))
                target.TakeDamage(damage, transform.position);
        }
    }

    private Vector2 HitboxCenter(AttackSettings settings, int facing)
    {
        return (Vector2)transform.position + new Vector2(settings.hitboxOffset.x * facing, settings.hitboxOffset.y);
    }

    private void UseSpecialItem()
    {
        PlaySound(specialItemSounds);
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

        int away = source.x > transform.position.x ? -1 : 1;
        Facing = -away;
        state = State.Hurt;
        stateTimer = 0f;
        hasControl = false;
        moveInput = 0f;
        rb.linearVelocity = new Vector2(knockback.x * away, knockback.y);

        if (!health.IsDead) PlaySound(hurtSounds);
    }

    private void OnDied()
    {
        state = State.Dead;
        hasControl = true;
        moveInput = 0f;
        health.Invulnerable = false;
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
        if (clips == null || clips.Length == 0) return;

        AudioClip clip = clips[Random.Range(0, clips.Length)];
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
        DrawHitbox(airAttack, facing, new Color(1f, 0.5f, 0f));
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
}
