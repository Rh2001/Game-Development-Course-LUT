using System.Collections;
using UnityEngine;

// A knight who fights the way the hero does: he runs, leaps, slashes high and low, cuts upwards at a hero who
// jumps over him and throws daggers, high (duck under it) or low (jump over it). He stands still until
// BeginFight is called (the DialogueTrigger before his fight does this), or until he's hit.
// Taking enough hits in a row knocks him off balance; below Rage Health he moves faster and rests less.
public class TerribleKnight : Enemy
{
    [System.Serializable]
    public class Move
    {
        [Tooltip("Animator state the move plays.")]
        public string animation;

        [Tooltip("Length of the whole move, in seconds.")]
        public float duration = 0.6f;

        [Tooltip("Seconds into the move when the blade starts and stops hurting.")]
        public Vector2 hitWindow;

        [Tooltip("Centre of the blade's reach, in units from the knight's feet, for a knight facing right.")]
        public Vector2 hitOffset;

        [Tooltip("Size of the blade's reach, in units.")]
        public Vector2 hitSize;

        [Tooltip("Damage the blade does to the hero, before the hero's defense.")]
        public int damage = 10;

        [Tooltip("How fast he steps forward from the start of the move until the blade stops hurting, in units per second.")]
        public float stepSpeed;

        [System.NonSerialized] public int hash;

        public Move()
        {
        }

        public Move(string animation, float duration, Vector2 hitWindow, Vector2 hitOffset, Vector2 hitSize, int damage, float stepSpeed)
        {
            this.animation = animation;
            this.duration = duration;
            this.hitWindow = hitWindow;
            this.hitOffset = hitOffset;
            this.hitSize = hitSize;
            this.damage = damage;
            this.stepSpeed = stepSpeed;
        }

        public bool Hurts => hitWindow.y > hitWindow.x && hitSize.x > 0f && hitSize.y > 0f;
    }

    private enum State { Dormant, Ready, Run, Attack, LeapWindup, Leap, AirAttack, Land, Hurt, Flash, Barrage }
    private enum Plan { Slash, LowSweep, Uppercut, ThrowHigh, ThrowLow, LeapSlash, JumpStrike, Retreat, Vault, Counter, Barrage, Run }

    [Header("Fight")]
    [Tooltip("Seconds he pauses after an attack before choosing the next one.")]
    [SerializeField] private Vector2 restTime = new Vector2(0.4f, 0.9f);

    [Tooltip("Below this share of his health his second phase starts: he leaps back, flashes red and throws a knife barrage, and from then on he's faster, rests less and throws more barrages.")]
    [SerializeField, Range(0f, 1f)] private float rageHealth = 0.5f;

    [Tooltip("How much faster he moves and attacks once enraged.")]
    [SerializeField, Min(1f)] private float rageSpeed = 1.25f;

    [Tooltip("Share of his rest time he still takes once enraged.")]
    [SerializeField, Range(0.1f, 1f)] private float rageRest = 0.55f;

    [Tooltip("Played each time he flashes red before a barrage.")]
    [SerializeField] private AudioClip[] rageSounds;

    [Header("Knife Barrage (Second Phase)")]
    [Tooltip("How far he leaps back, away from the hero, before a barrage, in units.")]
    [SerializeField] private float barrageLeapDistance = 7f;

    [Tooltip("Seconds he flashes red when the second phase starts.")]
    [SerializeField] private float phaseFlashTime = 1f;

    [Tooltip("Seconds he flashes red before each later barrage.")]
    [SerializeField] private float barrageFlashTime = 0.5f;

    [SerializeField] private Color flashColor = new Color(1f, 0.2f, 0.2f);

    [Tooltip("Red pulses per second while flashing.")]
    [SerializeField, Min(0.1f)] private float flashRate = 6f;

    [Tooltip("Volleys in a barrage.")]
    [SerializeField, Min(1)] private int barrageVolleys = 6;

    [Tooltip("Seconds between volleys.")]
    [SerializeField, Min(0.1f)] private float volleyInterval = 0.55f;

    [Tooltip("Knives in the closing fan.")]
    [SerializeField, Min(1)] private int fanKnives = 3;

    [Tooltip("Angle between the knives of the fan, in degrees.")]
    [SerializeField] private float fanSpread = 14f;

    [Tooltip("Speed of barrage knives, in units per second.")]
    [SerializeField] private float barrageKnifeSpeed = 12f;

    [Tooltip("Shortest time between the end of one barrage and the start of the next, in seconds.")]
    [SerializeField] private float barrageCooldown = 9f;

    [Tooltip("How dark the screen flashes as the second phase starts: 0 not at all, 1 fully black for a moment.")]
    [SerializeField, Range(0f, 1f)] private float phaseScreenDarkness = 0.7f;

    [Header("Ranges")]
    [Tooltip("Within this horizontal distance of the hero he uses his sword, in units.")]
    [SerializeField] private float meleeRange = 2.8f;

    [Tooltip("Within this horizontal distance he may leap at the hero; further away he runs or throws daggers.")]
    [SerializeField] private float leapRange = 10f;

    [Tooltip("A hero at least this far above his feet counts as above him.")]
    [SerializeField] private float aboveHeight = 2f;

    [Tooltip("Cuts upwards at a hero who is above him and within this horizontal distance.")]
    [SerializeField] private float uppercutReach = 1.6f;

    [Header("Reacting To The Hero")]
    [Tooltip("When the hero starts an attack within this horizontal distance, he may jump out of the way.")]
    [SerializeField] private float dodgeRange = 3.5f;

    [Tooltip("Chance he jumps out of the way of an attack.")]
    [SerializeField, Range(0f, 1f)] private float dodgeChance = 0.45f;

    [Tooltip("Chance a dodge leaps over the hero, to cut at them from behind on landing, instead of hopping back.")]
    [SerializeField, Range(0f, 1f)] private float vaultChance = 0.3f;

    [Tooltip("How far past the hero he lands when he leaps over them, in units.")]
    [SerializeField] private float vaultBeyond = 2.5f;

    [Tooltip("When the hero jumps within this horizontal distance, he may jump up to meet them with a slash.")]
    [SerializeField] private float counterRange = 7f;

    [Tooltip("Chance he answers the hero's jump with one of his own.")]
    [SerializeField, Range(0f, 1f)] private float counterChance = 0.65f;

    [Tooltip("Seconds after a dodge or counter jump before he reacts to the hero again.")]
    [SerializeField] private float reactCooldown = 1.2f;

    [Header("Running")]
    [Tooltip("Running speed, in units per second.")]
    [SerializeField] private float runSpeed = 7f;

    [Tooltip("Longest he runs before choosing something else, in seconds.")]
    [SerializeField] private float maxRunTime = 2.5f;

    [Header("Sword")]
    [SerializeField] private Move slash = new Move("Slash", 0.75f, new Vector2(0.33f, 0.5f), new Vector2(1.7f, 1.2f), new Vector2(2.6f, 2f), 14, 3f);
    [SerializeField] private Move lowSweep = new Move("LowSweep", 0.8f, new Vector2(0.4f, 0.55f), new Vector2(1.7f, 0.5f), new Vector2(2.8f, 1f), 12, 0f);
    [SerializeField] private Move uppercut = new Move("Uppercut", 0.6f, new Vector2(0.25f, 0.5f), new Vector2(0.3f, 2.6f), new Vector2(2f, 1.8f), 14, 0f);

    [Header("Daggers")]
    [SerializeField] private Move throwHigh = new Move("ThrowHigh", 0.55f, Vector2.zero, Vector2.zero, Vector2.zero, 0, 0f);
    [SerializeField] private Move throwLow = new Move("ThrowLow", 0.55f, Vector2.zero, Vector2.zero, Vector2.zero, 0, 0f);

    [Tooltip("The dagger he throws.")]
    [SerializeField] private Fireball daggerPrefab;

    [Tooltip("Seconds into a throw when the dagger leaves his hand.")]
    [SerializeField] private float throwTime = 0.25f;

    [Tooltip("Dagger speed, in units per second.")]
    [SerializeField] private float daggerSpeed = 15f;

    [Tooltip("How far in front of his feet the dagger starts, in units.")]
    [SerializeField] private float daggerForward = 0.8f;

    [Tooltip("Height of the high dagger above the floor: over a crouching hero, into a standing one.")]
    [SerializeField] private float highDaggerHeight = 2.25f;

    [Tooltip("Height of the low dagger above the floor.")]
    [SerializeField] private float lowDaggerHeight = 0.6f;

    [Tooltip("Chance he throws a dagger as soon as he lands from a leap backwards.")]
    [SerializeField, Range(0f, 1f)] private float throwAfterRetreat = 0.6f;

    [Header("Leaping")]
    [Tooltip("Seconds he crouches before he leaps.")]
    [SerializeField] private float leapWindup = 0.25f;

    [Tooltip("How high a leap arcs above the higher of its start and landing spot, in units.")]
    [SerializeField] private float leapHeight = 3.5f;

    [Tooltip("Fastest he moves sideways in a leap, in units per second.")]
    [SerializeField] private float maxLeapSpeed = 13f;

    [Tooltip("How far he leaps backwards away from the hero, in units.")]
    [SerializeField] private float retreatDistance = 5f;

    [Tooltip("Swings in the air once within this horizontal distance of the hero.")]
    [SerializeField] private float airAttackReach = 2.2f;

    [SerializeField] private Move leapSlash = new Move("AirSlash", 0.36f, new Vector2(0.12f, 0.3f), new Vector2(1.1f, 1.7f), new Vector2(2.8f, 2.5f), 14, 0f);
    [SerializeField] private Move jumpStrike = new Move("JumpStrike", 0.3f, new Vector2(0.06f, 0.26f), new Vector2(0.9f, 1.3f), new Vector2(1.7f, 2.1f), 12, 0f);

    [Tooltip("Seconds he stays crouched after landing.")]
    [SerializeField] private float landTime = 0.2f;

    [Header("Losing Balance")]
    [Tooltip("Hits that knock him off balance, if they land within Balance Time of each other.")]
    [SerializeField, Min(1)] private int balanceHits = 7;

    [Tooltip("Seconds without being hit after which he has his balance back.")]
    [SerializeField] private float balanceTime = 2.5f;

    [Tooltip("Seconds he reels once knocked off balance.")]
    [SerializeField] private float reelTime = 0.6f;

    [Tooltip("How hard he's knocked back when he loses his balance, in units per second.")]
    [SerializeField] private Vector2 reelKnockback = new Vector2(5f, 4f);

    [Header("Sounds")]
    [Tooltip("Played as the sword swings.")]
    [SerializeField] private AudioClip[] swingSounds;

    [Tooltip("Played as a dagger is thrown.")]
    [SerializeField] private AudioClip[] throwSounds;

    [Tooltip("Played when he leaps.")]
    [SerializeField] private AudioClip[] leapSounds;

    [Tooltip("Played when he loses his balance.")]
    [SerializeField] private AudioClip[] reelSounds;

    [SerializeField, Range(0f, 1f)] private float effectVolume = 0.9f;

    [Header("Defeat")]
    [Tooltip("His last words, played once he's down: the hero stops and faces him, and he shatters after the last line.")]
    [SerializeField] private Dialogue deathDialogue;

    [Tooltip("Seconds he kneels in silence before his last words.")]
    [SerializeField, Min(0f)] private float lastWordsDelay = 0.8f;

    [Tooltip("Seconds he kneels and flickers before he shatters.")]
    [SerializeField] private float dyingTime = 1.6f;

    [Tooltip("How far he shakes while dying, in units.")]
    [SerializeField] private float dyingShake = 0.1f;

    [Tooltip("Colour he fades to while dying, and the colour of his shards.")]
    [SerializeField] private Color dyingColor = new Color(1f, 0.35f, 0.3f);

    [Tooltip("How many columns and rows of shards he breaks into.")]
    [SerializeField] private Vector2Int shards = new Vector2Int(8, 8);

    [SerializeField] private float shatterForce = 8f;
    [SerializeField] private float shardLifetime = 1.4f;

    [Tooltip("Played when he shatters.")]
    [SerializeField] private AudioClip shatterSound;

    [Tooltip("Seconds the music takes to fade to silence once he's beaten.")]
    [SerializeField, Min(0f)] private float musicFadeOnDefeat = 4f;

    private static readonly int IdleAnim = Animator.StringToHash("Idle");
    private static readonly int RunAnim = Animator.StringToHash("Run");
    private static readonly int CrouchAnim = Animator.StringToHash("Crouch");
    private static readonly int JumpRiseAnim = Animator.StringToHash("JumpRise");
    private static readonly int JumpApexAnim = Animator.StringToHash("JumpApex");
    private static readonly int JumpFallAnim = Animator.StringToHash("JumpFall");
    private static readonly int HurtAnim = Animator.StringToHash("Hurt");
    private static readonly int DeathAnim = Animator.StringToHash("Death");

    private const float ApexSpeed = 2f;

    private State state = State.Dormant;
    private Plan lastPlan = Plan.Run;
    private Plan leapPlan;
    private Move currentMove;
    private float stateTimer;
    private float moveTime;
    private float restLength;
    private bool hitLanded;
    private bool thrown;
    private bool swung;
    private bool enraged;
    private bool phasePending;
    private float flashLength;
    private int volley;
    private float volleyTimer;
    private int sameHeightRun;
    private bool lastVolleyHigh;
    private float nextBarrageTime;
    private bool darkenOnFlash;
    private bool flashBegun;
    private float heroFloorY;
    private bool defeatFinished;
    private readonly System.Collections.Generic.List<Fireball> knives = new System.Collections.Generic.List<Fireball>();
    private bool airAttackDone;
    private int hitsTaken;
    private float lastHitTime = float.NegativeInfinity;
    private Rigidbody2D heroBody;
    private bool heroWasAttacking;
    private bool heroWasGrounded = true;
    private float nextReactTime;
    private AudioSource effectSource;
    private Collider2D[] ownColliders;
    private readonly RaycastHit2D[] wallHits = new RaycastHit2D[8];
    private float heroAttackTime = float.NegativeInfinity;
    private float heroJumpTime = float.NegativeInfinity;

    // How long a hero's swing or jump is still worth reacting to if he was busy when it started.
    private const float ReactWindow = 0.3f;

    // Hits don't knock him about: only losing his balance does.
    protected override bool Staggers => false;

    // Leaping over the hero or hopping away from them doesn't hurt them on the way past.
    protected override bool DealsContactDamage =>
        !(state == State.Leap && (leapPlan == Plan.Vault || leapPlan == Plan.Retreat || leapPlan == Plan.Barrage));

    protected override bool StaysDefeated => true;

    protected override float CorpseTime => dyingTime + 0.4f;

    // His body stays until his last words are said and he has shattered.
    protected override bool HoldsCorpse => !defeatFinished;

    private float Speed => enraged ? rageSpeed : 1f;

    public bool Fighting => state != State.Dormant && !IsDead;

    protected override void Awake()
    {
        base.Awake();
        if (Removed) return;

        foreach (Move move in new[] { slash, lowSweep, uppercut, throwHigh, throwLow, leapSlash, jumpStrike })
            move.hash = Animator.StringToHash(move.animation);

        effectSource = gameObject.AddComponent<AudioSource>();
        effectSource.playOnAwake = false;
        effectSource.outputAudioMixerGroup = VolumeSettings.SfxGroup;
        ownColliders = GetComponents<Collider2D>();
    }

    protected override void Start()
    {
        base.Start();
        if (hero != null) heroBody = hero.GetComponent<Rigidbody2D>();
        heroFloorY = hero != null ? hero.transform.position.y : transform.position.y;
        PlayAnimation(IdleAnim);
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        health.Damaged += OnHit;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        health.Damaged -= OnHit;
    }

    // Starts the fight: he shouts, and goes for the hero after a moment.
    public void BeginFight()
    {
        if (state != State.Dormant || IsDead) return;

        WakeUp();
        FaceHero();
        Rest(0.35f);
    }

    private void Update()
    {
        if (IsDead) return;

        float dt = Time.deltaTime;
        stateTimer += dt;
        animator.speed = Speed;
        if (state != State.Dormant) WatchHero();
        if (HeroAlive() && hero.IsGrounded) heroFloorY = hero.transform.position.y;

        // The second phase starts as soon as he isn't mid-leap, cutting off whatever he was doing.
        if (phasePending && state != State.Leap && state != State.AirAttack && state != State.LeapWindup)
        {
            phasePending = false;
            StartBarrage(phaseFlashTime);
        }

        switch (state)
        {
            case State.Flash:
                UpdateFlash();
                break;
            case State.Barrage:
                UpdateBarrage(dt);
                break;
            case State.Dormant:
                FaceHero();
                break;
            case State.Ready:
                FaceHero();
                if (stateTimer >= restLength && HeroAlive() && !phasePending) Decide();
                break;
            case State.Run:
                UpdateRun();
                break;
            case State.Attack:
                UpdateMove(dt);
                if (moveTime >= currentMove.duration) Rest();
                break;
            case State.LeapWindup:
                if (stateTimer * Speed >= leapWindup) Launch();
                break;
            case State.Leap:
                UpdateLeap();
                break;
            case State.AirAttack:
                UpdateMove(dt);
                if (moveTime >= currentMove.duration) EnterState(State.Leap);
                else if (grounded && stateTimer > 0.1f && moveTime >= currentMove.hitWindow.y) EnterState(State.Land);
                break;
            case State.Land:
                if (stateTimer * Speed >= landTime) AfterLanding();
                break;
            case State.Hurt:
                if (stateTimer >= reelTime && grounded) Retreat();
                break;
        }
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (IsDead) return;

        switch (state)
        {
            case State.Run:
                SetHorizontalSpeed(BlockedAhead() ? 0f : facing * runSpeed * Speed);
                break;
            case State.Attack:
                bool stepping = moveTime < currentMove.hitWindow.y && currentMove.stepSpeed > 0f && !BlockedAhead();
                SetHorizontalSpeed(stepping ? facing * currentMove.stepSpeed * Speed : 0f);
                break;
            case State.Leap:
            case State.AirAttack:
            case State.Hurt:
                break;
            default:
                if (grounded) SetHorizontalSpeed(0f);
                break;
        }
    }

    // ---- Reacting to the hero ----

    // Between his own attacks he watches the hero: a swing aimed at him may make him jump clear (back, or over
    // the hero to strike from behind), and a jump may be met by one of his own with a slash at the top.
    private void WatchHero()
    {
        if (!HeroAlive()) return;

        bool attacking = hero.IsAttacking;
        bool airborne = !hero.IsGrounded;
        bool rising = heroBody != null && heroBody.linearVelocity.y > 1f;
        if (attacking && !heroWasAttacking) heroAttackTime = Time.time;
        if (airborne && heroWasGrounded && rising) heroJumpTime = Time.time;
        heroWasAttacking = attacking;
        heroWasGrounded = !airborne;

        bool free = state == State.Ready || state == State.Run || state == State.Land;
        if (!free || !grounded || Time.time < nextReactTime) return;

        // Each swing or jump gets one roll, made as soon as he's free to answer it.
        float distance = Mathf.Abs(hero.transform.position.x - transform.position.x);
        float boost = enraged ? 1.33f : 1f;
        if (Time.time - heroAttackTime <= ReactWindow && attacking && distance <= dodgeRange)
        {
            heroAttackTime = float.NegativeInfinity;
            if (Random.value >= dodgeChance * boost) return;
            nextReactTime = Time.time + reactCooldown;
            FaceHero();
            LeapNow(Random.value < vaultChance || !RoomBehind() ? Plan.Vault : Plan.Retreat);
        }
        else if (Time.time - heroJumpTime <= ReactWindow && airborne && rising && distance <= counterRange)
        {
            heroJumpTime = float.NegativeInfinity;
            if (Random.value >= counterChance * boost) return;
            nextReactTime = Time.time + reactCooldown;
            LeapNow(Plan.Counter);
        }
    }

    // Reactions skip the crouch before the leap, or they'd come too late. A dodge can't be hit until he lands,
    // so jumping clear of a swing always works.
    private void LeapNow(Plan plan)
    {
        leapPlan = plan;
        lastPlan = plan;
        Launch();
        if (plan == Plan.Vault || plan == Plan.Retreat || plan == Plan.Barrage) health.Invulnerable = true;
    }

    // ---- Choosing what to do ----

    private void Decide()
    {
        FaceHero();
        Vector2 toHero = hero.transform.position - transform.position;
        float distance = Mathf.Abs(toHero.x);
        bool heroAbove = toHero.y > aboveHeight;
        bool heroBelow = toHero.y < -aboveHeight;

        Plan plan;
        if (heroAbove && distance <= uppercutReach) plan = Plan.Uppercut;
        else if (heroAbove) plan = Plan.JumpStrike;
        else if (heroBelow) plan = Plan.LeapSlash;
        else if (distance <= meleeRange) plan = Pick((Plan.Slash, 4f), (Plan.LowSweep, 3f), (Plan.Retreat, RoomBehind() ? 2f : 0f));
        else if (distance <= leapRange) plan = Pick((Plan.LeapSlash, 3f), (Plan.ThrowHigh, 2f), (Plan.ThrowLow, 2f), (Plan.Run, 2.5f), (Plan.Barrage, BarrageWeight()));
        else plan = Pick((Plan.Run, 3f), (Plan.ThrowHigh, 2f), (Plan.ThrowLow, 2f), (Plan.Barrage, BarrageWeight()));

        Do(plan);
    }

    private float BarrageWeight()
    {
        return enraged && Time.time >= nextBarrageTime ? 2.5f : 0f;
    }

    // A weighted pick that avoids doing the same attack twice in a row when there's another choice.
    private Plan Pick(params (Plan plan, float weight)[] options)
    {
        float total = 0f;
        foreach (var option in options)
        {
            if (option.plan != lastPlan || option.plan == Plan.Run) total += option.weight;
        }

        float roll = Random.value * total;
        foreach (var option in options)
        {
            if (option.plan == lastPlan && option.plan != Plan.Run) continue;
            roll -= option.weight;
            if (roll <= 0f && option.weight > 0f) return option.plan;
        }
        return options[0].plan;
    }

    private void Do(Plan plan)
    {
        lastPlan = plan;
        switch (plan)
        {
            case Plan.Slash: StartMove(slash); break;
            case Plan.LowSweep: StartMove(lowSweep); break;
            case Plan.Uppercut: StartMove(uppercut); break;
            case Plan.ThrowHigh: StartMove(throwHigh); break;
            case Plan.ThrowLow: StartMove(throwLow); break;
            case Plan.Run: EnterState(State.Run); break;
            case Plan.Barrage: StartBarrage(barrageFlashTime); break;
            default:
                leapPlan = plan;
                EnterState(State.LeapWindup);
                break;
        }
    }

    // Whether there's open floor-level space behind him to hop back into: no wall within Retreat Distance.
    // His own body, the hero, triggers and one-way platforms don't count.
    private bool RoomBehind()
    {
        var filter = new ContactFilter2D { useTriggers = false };
        int count = Physics2D.Raycast(body.bounds.center, new Vector2(-facing, 0f), filter, wallHits, retreatDistance);
        for (int i = 0; i < count; i++)
        {
            Collider2D other = wallHits[i].collider;
            if (System.Array.IndexOf(ownColliders, other) >= 0 || OneWayPlatform.IsOneWay(other)) continue;
            if (other.attachedRigidbody != null && other.attachedRigidbody.bodyType == RigidbodyType2D.Dynamic) continue;
            return false;
        }
        return true;
    }

    // ---- States ----

    private void EnterState(State next)
    {
        state = next;
        stateTimer = 0f;
        health.Invulnerable = next == State.Flash || (next == State.Leap && health.Invulnerable);
        if (next != State.Flash) sprite.color = Color.white;
        else flashBegun = false;

        switch (next)
        {
            case State.Ready:
                PlayAnimation(IdleAnim);
                break;
            case State.Run:
                FaceHero();
                PlayAnimation(RunAnim);
                break;
            case State.LeapWindup:
                FaceHero();
                PlayAnimation(CrouchAnim, true);
                break;
            case State.Land:
                PlayAnimation(CrouchAnim, true);
                break;
            case State.Hurt:
                PlayAnimation(HurtAnim, true);
                break;
        }
    }

    private void Rest(float length = -1f)
    {
        restLength = length >= 0f ? length : Random.Range(restTime.x, restTime.y) * (enraged ? rageRest : 1f);
        EnterState(State.Ready);
    }

    private void UpdateRun()
    {
        FaceHero();
        if (!HeroAlive())
        {
            Rest();
            return;
        }

        Vector2 toHero = hero.transform.position - transform.position;
        float distance = Mathf.Abs(toHero.x);
        if (toHero.y > aboveHeight && distance <= uppercutReach) Do(Plan.Uppercut);
        else if (distance <= meleeRange * 0.8f) Do(Pick((Plan.Slash, 1f), (Plan.LowSweep, 1f)));
        else if (BlockedAhead()) Do(Plan.LeapSlash);
        else if (stateTimer >= maxRunTime) Rest(0.1f);
        else PlayAnimation(RunAnim);
    }

    private void StartMove(Move move)
    {
        FaceHero();
        currentMove = move;
        moveTime = 0f;
        hitLanded = false;
        thrown = false;
        swung = false;
        state = currentMove == leapSlash || currentMove == jumpStrike ? State.AirAttack : State.Attack;
        stateTimer = 0f;
        PlayAnimation(move.hash, true);
    }

    private void UpdateMove(float dt)
    {
        moveTime += dt * Speed;

        if (currentMove.Hurts)
        {
            if (!swung && moveTime >= currentMove.hitWindow.x)
            {
                swung = true;
                PlayEffect(swingSounds);
            }
            if (!hitLanded && moveTime >= currentMove.hitWindow.x && moveTime <= currentMove.hitWindow.y)
                hitLanded = HitHero(currentMove);
        }

        if (!thrown && (currentMove == throwHigh || currentMove == throwLow) && moveTime >= throwTime)
        {
            thrown = true;
            ThrowDagger(currentMove == throwHigh ? highDaggerHeight : lowDaggerHeight);
        }
    }

    // ---- Leaps ----

    private void Launch()
    {
        Vector2 target;
        int keepFacing;
        if (leapPlan == Plan.Retreat || leapPlan == Plan.Barrage || !HeroAlive())
        {
            if (HeroAlive()) FaceHero();
            float distance = leapPlan == Plan.Barrage ? barrageLeapDistance : retreatDistance;
            target = (Vector2)transform.position + new Vector2(-facing * distance, 0f);
            keepFacing = facing;
        }
        else
        {
            FaceHero();
            keepFacing = facing;
            Vector2 heroAt = hero.transform.position;
            if (leapPlan == Plan.Vault)
                target = new Vector2(heroAt.x + facing * vaultBeyond, transform.position.y);
            else if (leapPlan == Plan.Counter)
                target = new Vector2(heroAt.x + (heroBody != null ? heroBody.linearVelocity.x * 0.35f : 0f), transform.position.y);
            else
                target = heroAt;
        }

        LaunchToward(target, leapHeight, maxLeapSpeed * Speed);
        facing = keepFacing;
        airAttackDone = false;
        PlayEffect(leapSounds);
        EnterState(State.Leap);
        PlayAnimation(JumpRiseAnim);
    }

    private void UpdateLeap()
    {
        float rise = rb.linearVelocity.y;
        if (rise > ApexSpeed) PlayAnimation(JumpRiseAnim);
        else if (rise > -ApexSpeed) PlayAnimation(JumpApexAnim);
        else PlayAnimation(JumpFallAnim);

        // A counter jump swings near the top of the jump, where it meets the hero; a leap at the hero swings as
        // soon as they're in reach.
        bool swings = leapPlan == Plan.LeapSlash || leapPlan == Plan.JumpStrike || leapPlan == Plan.Counter;
        bool timed = leapPlan == Plan.Counter ? rise < 3f : stateTimer > 0.12f;
        float reach = leapPlan == Plan.Counter ? airAttackReach + 1f : airAttackReach;
        if (!airAttackDone && swings && timed && HeroAlive()
            && Mathf.Abs(hero.transform.position.x - transform.position.x) <= reach)
        {
            airAttackDone = true;
            StartMove(leapPlan == Plan.JumpStrike ? jumpStrike : leapSlash);
            return;
        }

        if (stateTimer > 0.15f && grounded) EnterState(State.Land);
    }

    private void AfterLanding()
    {
        if (leapPlan == Plan.Barrage)
        {
            leapPlan = Plan.Run;
            EnterState(State.Flash);
            return;
        }

        // Landed behind the hero: turn and cut at once.
        if (leapPlan == Plan.Vault && HeroAlive()
            && Mathf.Abs(hero.transform.position.x - transform.position.x) <= meleeRange + 1f)
        {
            leapPlan = Plan.Run;
            lastPlan = Plan.Slash;
            StartMove(slash);
            return;
        }

        if (leapPlan == Plan.Retreat && HeroAlive() && Random.value < throwAfterRetreat)
        {
            leapPlan = Plan.Run;
            Do(Random.value < 0.5f ? Plan.ThrowHigh : Plan.ThrowLow);
            return;
        }
        leapPlan = Plan.Run;
        Rest();
    }

    private void Retreat()
    {
        FaceHero();
        if (RoomBehind())
        {
            leapPlan = Plan.Retreat;
            lastPlan = Plan.Retreat;
            EnterState(State.LeapWindup);
        }
        else
        {
            Rest(0.2f);
        }
    }

    // ---- Knife barrage ----

    // Leaps back out of reach (if there's room), then flashes red and throws. The first one opens his second
    // phase with a longer flash and the screen going dark.
    private void StartBarrage(float flash)
    {
        flashLength = flash;
        darkenOnFlash = flash >= phaseFlashTime;
        lastPlan = Plan.Barrage;
        FaceHero();
        if (RoomBehind()) LeapNow(Plan.Barrage);
        else EnterState(State.Flash);
    }

    private void UpdateFlash()
    {
        FaceHero();
        if (!flashBegun)
        {
            flashBegun = true;
            PlayEffect(rageSounds);
            PlayAnimation(IdleAnim);
            if (darkenOnFlash && phaseScreenDarkness > 0f) ScreenFlash.Play(Color.black, phaseScreenDarkness, 0.06f, 0.2f, Mathf.Max(0.3f, flashLength));
        }

        float pulse = 0.5f + 0.5f * Mathf.Sin(stateTimer * flashRate * Mathf.PI * 2f);
        sprite.color = Color.Lerp(Color.white, flashColor, pulse);

        if (stateTimer < flashLength) return;
        volley = 0;
        volleyTimer = volleyInterval;
        sameHeightRun = 0;
        EnterState(State.Barrage);
    }

    private void UpdateBarrage(float dt)
    {
        FaceHero();
        volleyTimer += dt * Speed;
        if (volleyTimer < volleyInterval) return;
        volleyTimer = 0f;

        if (volley >= barrageVolleys)
        {
            nextBarrageTime = Time.time + barrageCooldown;
            Rest();
            return;
        }

        bool last = volley == barrageVolleys - 1;
        volley++;
        if (last)
        {
            PlayAnimation(throwHigh.hash, true);
            StartCoroutine(ThrowAfter(throwTime * 0.6f, ThrowFan));
            return;
        }

        // High or low at random, but never the same three times running, so it has to be watched.
        bool high = sameHeightRun >= 2 ? !lastVolleyHigh : Random.value < 0.5f;
        sameHeightRun = high == lastVolleyHigh ? sameHeightRun + 1 : 1;
        lastVolleyHigh = high;
        PlayAnimation(high ? throwHigh.hash : throwLow.hash, true);
        float height = high ? highDaggerHeight : lowDaggerHeight;
        StartCoroutine(ThrowAfter(throwTime * 0.6f, () => ThrowKnife(height, AimAtHeroFloor(height))));
    }

    // Single knives fly at a set height above the floor the hero last stood on, so high still means crouch and
    // low still means jump when he throws from a platform or the hero is on one.
    private float AimAtHeroFloor(float height)
    {
        if (!HeroAlive()) return 0f;

        Vector2 start = (Vector2)transform.position + new Vector2(facing * daggerForward, height);
        var target = new Vector2(hero.transform.position.x, heroFloorY + height);
        float across = Mathf.Max(Mathf.Abs(target.x - start.x), 1f);
        return Mathf.Clamp(Mathf.Atan2(target.y - start.y, across) * Mathf.Rad2Deg, -40f, 40f);
    }

    private IEnumerator ThrowAfter(float delay, System.Action toss)
    {
        yield return new WaitForSeconds(delay / Speed);
        if (!IsDead && state == State.Barrage) toss();
    }

    // Knives spread around a line to the hero's middle; the gaps between them are where the hero can be.
    private void ThrowFan()
    {
        float height = (highDaggerHeight + lowDaggerHeight) * 0.5f;
        Vector2 start = (Vector2)transform.position + new Vector2(facing * daggerForward, height);
        Vector2 aim = HeroAlive() ? (Vector2)hero.transform.position + Vector2.up * 1.3f - start : new Vector2(facing, 0f);
        float centre = Mathf.Atan2(aim.y, Mathf.Abs(aim.x)) * Mathf.Rad2Deg;

        for (int i = 0; i < fanKnives; i++)
        {
            float offset = (i - (fanKnives - 1) * 0.5f) * fanSpread;
            ThrowKnife(height, centre + offset, false);
        }
        PlayEffect(throwSounds);
    }

    // angle: degrees above the straight-ahead line (negative is downwards).
    private void ThrowKnife(float height, float angle, bool sound = true)
    {
        if (sound) PlayEffect(throwSounds);
        if (daggerPrefab == null) return;

        float radians = angle * Mathf.Deg2Rad;
        var velocity = new Vector2(facing * Mathf.Cos(radians), Mathf.Sin(radians)) * barrageKnifeSpeed;
        Vector2 start = (Vector2)transform.position + new Vector2(facing * daggerForward, height);
        Fireball knife = Fireball.Launch(daggerPrefab, start, velocity, transform, ownColliders);
        Track(knife);

        // The art points right and is mirrored for knives going left, so the tilt is mirrored too.
        knife.transform.rotation = Quaternion.Euler(0f, 0f, facing > 0 ? angle : -angle);
    }

    // ---- Being hit ----

    private void OnHit(Vector2 source)
    {
        if (IsDead) return;

        if (state == State.Dormant)
        {
            BeginFight();
            return;
        }

        // Half beaten: the second phase starts as soon as he's on his feet.
        if (!enraged && health.Current <= health.Max * rageHealth)
        {
            enraged = true;
            phasePending = true;
            hitsTaken = 0;
            return;
        }
        if (state == State.Flash) return;

        if (Time.time - lastHitTime > balanceTime) hitsTaken = 0;
        lastHitTime = Time.time;
        hitsTaken++;

        if (hitsTaken >= balanceHits && grounded && state != State.Hurt)
        {
            hitsTaken = 0;
            int away = source.x > transform.position.x ? -1 : 1;
            facing = -away;
            rb.linearVelocity = new Vector2(reelKnockback.x * away, reelKnockback.y);
            PlayEffect(reelSounds);
            EnterState(State.Hurt);
        }
    }

    protected override void OnDied()
    {
        rb.linearVelocity = new Vector2(0f, Mathf.Min(rb.linearVelocity.y, 0f));
        if (musicFadeOnDefeat > 0f) MusicDirector.Silence(musicFadeOnDefeat, false);

        // Knives still in the air are gone, so nothing hurts the hero during his last words.
        foreach (Fireball knife in knives)
        {
            if (knife != null) Destroy(knife.gameObject);
        }
        knives.Clear();

        StartCoroutine(Defeat());
    }

    // He sinks to one knee facing the hero, says his last words (the hero stands still for them), then shakes,
    // reddens and breaks apart.
    private IEnumerator Defeat()
    {
        FaceHero();
        sprite.color = Color.white;
        animator.speed = 1f;
        PlayAnimation(DeathAnim, true);

        for (float t = 0f; t < 2f && !grounded; t += Time.deltaTime) yield return null;

        if (deathDialogue != null && HeroAlive())
        {
            yield return new WaitForSeconds(lastWordsDelay);
            bool done = false;
            deathDialogue.PlayCutscene(transform, () => done = true);
            while (!done) yield return null;
        }

        yield return Shatter();
        yield return new WaitForSeconds(0.4f);
        defeatFinished = true;
    }

    private IEnumerator Shatter()
    {
        Vector3 rest = sprite.transform.localPosition;

        for (float t = 0f; t < dyingTime; t += Time.deltaTime)
        {
            float progress = t / dyingTime;
            bool flicker = progress > 0.4f && Mathf.Repeat(t * 14f, 1f) < 0.5f;
            sprite.color = flicker ? Color.white : Color.Lerp(Color.white, dyingColor, progress);
            sprite.transform.localPosition = rest + (Vector3)(Random.insideUnitCircle * dyingShake * progress);
            yield return null;
        }

        sprite.transform.localPosition = rest;
        SpriteShatter.Spawn(sprite, Mathf.Max(1, shards.x), Mathf.Max(1, shards.y), shatterForce, shardLifetime, 14f, dyingColor);
        sprite.enabled = false;
        if (shatterSound != null) PlayEffect(new[] { shatterSound });
    }

    // ---- Attacks ----

    private bool HitHero(Move move)
    {
        Vector2 center = (Vector2)transform.position + new Vector2(move.hitOffset.x * facing, move.hitOffset.y);
        return HitHeroInBox(center, move.hitSize, move.damage, transform.position);
    }

    private void ThrowDagger(float height)
    {
        PlayEffect(throwSounds);
        if (daggerPrefab == null) return;

        Vector2 start = (Vector2)transform.position + new Vector2(facing * daggerForward, height);
        Track(Fireball.Launch(daggerPrefab, start, new Vector2(facing * daggerSpeed, 0f), transform, ownColliders));
    }

    private void Track(Fireball knife)
    {
        knives.RemoveAll(k => k == null);
        knives.Add(knife);
    }

    private void PlayEffect(AudioClip[] clips)
    {
        AudioClip clip = Sfx.Pick(clips);
        if (clip != null) effectSource.PlayOneShot(clip, effectVolume);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 position = transform.position;
        int side = Application.isPlaying ? facing : -1;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(position + new Vector3(0f, 1.3f), new Vector3(meleeRange * 2f, 2.6f));
        Gizmos.color = Color.red;
        foreach (Move move in new[] { slash, lowSweep, uppercut, leapSlash, jumpStrike })
        {
            if (move != null && move.hitSize.x > 0f)
                Gizmos.DrawWireCube(position + new Vector3(move.hitOffset.x * side, move.hitOffset.y), move.hitSize);
        }
        Gizmos.color = new Color(1f, 0.6f, 0.2f);
        Gizmos.DrawWireSphere(position + new Vector3(daggerForward * side, highDaggerHeight), 0.2f);
        Gizmos.DrawWireSphere(position + new Vector3(daggerForward * side, lowDaggerHeight), 0.2f);
    }
}
