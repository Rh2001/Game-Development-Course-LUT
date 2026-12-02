using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Dragul, the final boss: a shape shifter.
//
// He starts as the Cultist Priest, a plain brawler: he walks at the hero and clubs them, or now and then leaps right
// over them. Once the priest's health is spent he collapses, the screen goes black, and he rises as the Necromancer.
// The Necromancer floats from perch to perch over the platforms, summons ordinary enemies and casts dark bolts,
// and every so often turns into the Nightborne, drops to the floor and attacks: lunging sword cuts up
// close and dark orbs from range, before taking to the air again as the Necromancer. He stays beaten (saved).
public class Dragul : Enemy
{
    private enum Form { Priest, Necromancer, Nightborne }

    [System.Serializable]
    public class Stage
    {
        [Tooltip("Share of the final form's health at or below which this stage begins.")]
        [Range(0f, 1f)] public float startsAt = 1f;
        [Header("Necromancer")]
        [Tooltip("Seconds he hovers at a perch before doing something.")]
        public Vector2 perchTime = new Vector2(1f, 1.5f);
        [Tooltip("Chance, each time he's done hovering, that he turns into the Nightborne.")]
        [Range(0f, 1f)] public float shiftChance = 0.3f;
        [Tooltip("Chance he summons, rather than casts bolts, when he doesn't change shape.")]
        [Range(0f, 1f)] public float summonChance = 0.5f;
        [Min(1)] public int boltsPerCast = 3;
        public float boltSpeed = 9f;
        [Header("Nightborne")]
        public float runSpeed = 9f;
        [Tooltip("Seconds between single orbs.")]
        public float orbCooldown = 1.5f;
        [Tooltip("Seconds he pauses after a cut.")]
        public float slashRecovery = 0.2f;
        [Tooltip("Chance, at each check, that he runs to a side of the screen and fires a barrage of orbs.")]
        [Range(0f, 1f)] public float barrageChance = 0.3f;
        [Min(1)] public int barrageShots = 4;
        [Tooltip("Seconds between the orbs of a barrage.")]
        public float barrageInterval = 0.3f;
    }

    [System.Serializable]
    public class FormLook
    {
        [Tooltip("Size of the art.")]
        public float scale = 1f;
        [Tooltip("The art faces right.")]
        public bool facesRight = true;
        [Tooltip("Size of the solid body, standing on the ground, in units.")]
        public Vector2 bodySize = new Vector2(1.4f, 3f);
        [Tooltip("Size of the area that hurts the hero on touch and takes hits, in units.")]
        public Vector2 hitboxSize = new Vector2(1.8f, 3.2f);
    }

    [Header("Waking")]
    [Tooltip("Waits until Begin Fight is called or he is hit, instead of waking when the hero comes near.")]
    [SerializeField] private bool waitsForCue = true;
    [SerializeField] private float wakeRadius = 12f;

    [Header("Health")]
    [Tooltip("Health of the Cultist Priest.")]
    [SerializeField, Min(1)] private int priestHealth = 200;
    [Tooltip("Health of the Necromancer and Nightborne together.")]
    [SerializeField, Min(1)] private int finalHealth = 450;

    [Header("Forms")]
    [SerializeField] private FormLook priestLook = new FormLook { scale = 0.29f, facesRight = true, bodySize = new Vector2(1.2f, 2.7f), hitboxSize = new Vector2(1.5f, 2.9f) };
    [SerializeField] private FormLook necromancerLook = new FormLook { scale = 1.1f, facesRight = true, bodySize = new Vector2(1.5f, 3.4f), hitboxSize = new Vector2(1.9f, 3.7f) };
    [SerializeField] private FormLook nightborneLook = new FormLook { scale = 1.8f, facesRight = true, bodySize = new Vector2(1.5f, 3.3f), hitboxSize = new Vector2(1.9f, 3.6f) };

    [Header("Cultist Priest")]
    [SerializeField] private float walkSpeed = 3.5f;
    [SerializeField] private float attackRange = 2f;
    [SerializeField] private int clubDamage = 7;
    [SerializeField] private Vector2 clubOffset = new Vector2(1.1f, 1.1f);
    [SerializeField] private Vector2 clubSize = new Vector2(1.9f, 2f);
    [Tooltip("Seconds into the swing when the club starts and stops hurting, and the whole swing.")]
    [SerializeField] private Vector3 clubTimes = new Vector3(0.2f, 0.4f, 0.6f);
    [Tooltip("Chance, each time he's close, that he leaps over the hero instead of swinging.")]
    [SerializeField, Range(0f, 1f)] private float leapChance = 0.3f;
    [SerializeField] private float leapHeight = 3.5f;

    [Header("Shape shifting")]
    [Tooltip("Seconds the screen takes to go black, and to come back, as the priest becomes the Necromancer.")]
    [SerializeField] private float blackoutFade = 0.7f;
    [Tooltip("What he says as he rises as the Necromancer.")]
    [SerializeField] private Dialogue transformDialogue;
    [Tooltip("Seconds a quicker change between the Necromancer and the Nightborne takes.")]
    [SerializeField] private float shiftTime = 0.45f;
    [SerializeField] private Color shiftFlash = new Color(0.75f, 0.45f, 1f);

    [Header("Necromancer")]
    [SerializeField] private float floatSpeed = 5f;
    [Tooltip("How far above a platform or the floor he perches, in units.")]
    [SerializeField] private float perchHeight = 3.2f;
    [Tooltip("The enemies he can summon, one picked at random each time.")]
    [SerializeField] private Enemy[] summonable;
    [Tooltip("Seconds into the summoning when the enemy appears, and the whole summoning.")]
    [SerializeField] private Vector2 summonTimes = new Vector2(0.85f, 1.4f);
    [Tooltip("Angle between the dark bolts he casts at the hero, in degrees.")]
    [SerializeField] private float boltSpread = 14f;
    [Tooltip("Seconds into the cast when the bolts leave the staff, and the whole cast.")]
    [SerializeField] private Vector2 castTimes = new Vector2(0.57f, 0.95f);

    [Header("Nightborne")]
    [SerializeField] private float slashRange = 2.6f;
    [SerializeField] private int slashDamage = 10;
    [SerializeField] private Vector2 slashOffset = new Vector2(1.7f, 1.3f);
    [SerializeField] private Vector2 slashSize = new Vector2(3.4f, 2.8f);
    [Tooltip("Seconds into the attack when the blade starts and stops hurting (or the orb leaves), and the whole attack.")]
    [SerializeField] private Vector3 slashTimes = new Vector3(0.62f, 0.8f, 0.86f);
    [SerializeField] private LichBolt orbPrefab;
    [SerializeField] private float orbSpeed = 10f;
    [Tooltip("Fires an orb instead of closing in when the hero is at least this far away, in units.")]
    [SerializeField] private float orbRange = 4.5f;
    [Tooltip("Seconds he fights as the Nightborne before taking to the air again.")]
    [SerializeField] private Vector2 nightborneTime = new Vector2(7f, 10f);

    [Header("Stages of the final form")]
    [Tooltip("How he fights as his health runs down, calm first and more and more aggressive. A stage begins once his health is at or below its Starts At share of the final form's health. He never becomes the Nightborne while Shift Chance is 0.")]
    [SerializeField] private Stage[] stages =
    {
        new Stage { startsAt = 1f, perchTime = new Vector2(1.4f, 2.2f), shiftChance = 0f, summonChance = 0.45f, boltsPerCast = 1, boltSpeed = 7.5f,
                    runSpeed = 8f, orbCooldown = 2.2f, slashRecovery = 0.35f, barrageChance = 0f, barrageShots = 3, barrageInterval = 0.4f },
        new Stage { startsAt = 0.6f, perchTime = new Vector2(0.8f, 1.5f), shiftChance = 0.3f, summonChance = 0.5f, boltsPerCast = 3, boltSpeed = 9f,
                    runSpeed = 8.5f, orbCooldown = 1.8f, slashRecovery = 0.25f, barrageChance = 0.3f, barrageShots = 4, barrageInterval = 0.32f },
        new Stage { startsAt = 0.4f, perchTime = new Vector2(0.35f, 0.8f), shiftChance = 0.45f, summonChance = 0.5f, boltsPerCast = 5, boltSpeed = 10.5f,
                    runSpeed = 10.5f, orbCooldown = 1f, slashRecovery = 0.08f, barrageChance = 0.5f, barrageShots = 6, barrageInterval = 0.22f },
    };
    [Tooltip("Colour the screen flashes as he enters his last stage.")]
    [SerializeField] private Color enrageFlash = new Color(0.8f, 0.1f, 0.25f);
    [Tooltip("Seconds between the Nightborne's chances to run to a side of the screen and fire a barrage.")]
    [SerializeField] private float barrageCheckEvery = 2.5f;

    [Header("Sounds")]
    [SerializeField] private AudioClip[] swingSounds;
    [SerializeField] private AudioClip[] summonSounds;
    [SerializeField] private AudioClip[] shiftSounds;
    [SerializeField] private AudioClip[] roarSounds;
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;
    [SerializeField, Min(0f)] private float musicFadeOnDefeat = 5f;

    [Header("Death")]
    [Tooltip("Seconds the Necromancer's and the Nightborne's death animations last.")]
    [SerializeField] private Vector2 dyingTimes = new Vector2(1f, 2f);

    private static readonly int PriestIdle = Animator.StringToHash("PriestIdle");
    private static readonly int PriestWalk = Animator.StringToHash("PriestWalk");
    private static readonly int PriestAttack = Animator.StringToHash("PriestAttack");
    private static readonly int PriestDie = Animator.StringToHash("PriestDie");
    private static readonly int NecroIdle = Animator.StringToHash("NecroIdle");
    private static readonly int NecroFloat = Animator.StringToHash("NecroFloat");
    private static readonly int NecroSummon = Animator.StringToHash("NecroSummon");
    private static readonly int NecroCast = Animator.StringToHash("NecroCast");
    private static readonly int NecroDie = Animator.StringToHash("NecroDie");
    private static readonly int NightIdle = Animator.StringToHash("NightIdle");
    private static readonly int NightRun = Animator.StringToHash("NightRun");
    private static readonly int NightAttack = Animator.StringToHash("NightAttack");
    private static readonly int NightDie = Animator.StringToHash("NightDie");

    private readonly List<Enemy> summons = new List<Enemy>();
    private readonly List<LichBolt> orbs = new List<LichBolt>();
    private readonly RaycastHit2D[] groundHits = new RaycastHit2D[8];
    private BoxCollider2D hitbox;
    private Transform art;
    private Room room;
    private Bounds arena;
    private readonly List<Bounds> perches = new List<Bounds>();
    private AudioSource voice;
    private Image blackout;
    private Form form = Form.Priest;
    private bool awake;
    private bool busy;
    private float moveX;
    private bool flying;
    private Vector2 flyTarget;
    private float defaultGravity;
    private float nextOrb;
    private float nextBarrageCheck;
    private int stage;

    private Stage Now => stages[Mathf.Clamp(stage, 0, stages.Length - 1)];

    protected override bool Staggers => false;
    protected override bool StaysDefeated => true;
    protected override bool DealsContactDamage => awake && !busy;
    protected override float CorpseTime => (form == Form.Nightborne ? dyingTimes.y : dyingTimes.x) + 0.6f;

    protected override void Awake()
    {
        base.Awake();
        if (Removed) return;
        foreach (BoxCollider2D box in GetComponents<BoxCollider2D>())
            if (box.isTrigger) hitbox = box;
        art = sprite.transform;
        defaultGravity = rb.gravityScale > 0f ? rb.gravityScale : 3f;
    }

    protected override void Start()
    {
        base.Start();
        room = GetComponentInParent<Room>();
        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.outputAudioMixerGroup = VolumeSettings.SfxGroup;

        health.SetMaxHealth(priestHealth + finalHealth, true);
        FindArena();
        TakeForm(Form.Priest);
        PlayAnimation(PriestIdle);
        StartCoroutine(Fight());
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        health.Damaged += WakeOnHit;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        health.Damaged -= WakeOnHit;
    }

    private void WakeOnHit(Vector2 source) => awake = true;

    // The fight starts, e.g. once the dialogue before it is over.
    public void BeginFight()
    {
        if (!IsDead) awake = true;
    }

    // The room he fights in, and the platforms in it the Necromancer perches over.
    private void FindArena()
    {
        arena = new Bounds(transform.position, new Vector3(40f, 20f, 1f));
        if (room != null)
        {
            if (room.CameraBounds != null) arena = room.CameraBounds.bounds;
            foreach (Collider2D c in room.GetComponentsInChildren<Collider2D>())
            {
                bool platform = c.GetComponent<OneWayPlatform>() != null || (c.transform.parent != null && c.transform.parent.name == "Platforms");
                if (platform && !c.isTrigger) perches.Add(c.bounds);
            }
        }
    }

    // ---------------------------------------------------------------- forms

    private void TakeForm(Form next)
    {
        form = next;
        FormLook look = next == Form.Priest ? priestLook : next == Form.Necromancer ? necromancerLook : nightborneLook;
        art.localScale = new Vector3(look.scale, look.scale, 1f);
        SpriteFacesRight = look.facesRight;
        body.size = look.bodySize;
        body.offset = new Vector2(0f, look.bodySize.y / 2f);
        if (hitbox != null)
        {
            hitbox.size = look.hitboxSize;
            hitbox.offset = new Vector2(0f, look.hitboxSize.y / 2f);
        }

        flying = next == Form.Necromancer;
        rb.bodyType = flying ? RigidbodyType2D.Kinematic : RigidbodyType2D.Dynamic;
        rb.gravityScale = flying ? 0f : defaultGravity;
        rb.linearVelocity = Vector2.zero;
        flyTarget = rb.position;
        moveX = 0f;
    }

    // ---------------------------------------------------------------- the fight

    private IEnumerator Fight()
    {
        while (!awake)
        {
            if (!waitsForCue && HeroAlive() && (room == null || Room.Current == room) && DistanceToHero() <= wakeRadius) awake = true;
            yield return null;
        }
        WakeUp();

        while (!IsDead)
        {
            if (!HeroAlive() || (room != null && Room.Current != room)) { moveX = 0f; yield return null; continue; }

            if (form == Form.Priest)
            {
                if (health.Current <= finalHealth) { yield return BecomeNecromancer(); continue; }
                yield return PriestTurn();
            }
            else
            {
                int reached = StageFromHealth();
                if (reached > stage)
                {
                    stage = reached;
                    if (stage == stages.Length - 1) yield return Enrage();
                }
                if (form == Form.Necromancer) yield return NecromancerTurn();
                else yield return NightborneSpell();
            }
        }
    }

    private int StageFromHealth()
    {
        float share = (float)health.Current / Mathf.Max(1, finalHealth);
        int reached = 0;
        for (int i = 0; i < stages.Length; i++) if (share <= stages[i].startsAt) reached = i;
        return reached;
    }

    // Into his last stage: the screen flashes, he roars, and from here on he's at his most aggressive.
    private IEnumerator Enrage()
    {
        busy = true;
        moveX = 0f;
        health.Invulnerable = true;
        ScreenFlash.Play(enrageFlash, 0.85f, 0.08f, 0.25f, 0.9f);
        Say(roarSounds);
        for (float t = 0f; t < 1.1f; t += Time.deltaTime) { sprite.color = Color.Lerp(Color.white, enrageFlash, Mathf.PingPong(t * 6f, 1f)); yield return null; }
        sprite.color = Color.white;
        health.Invulnerable = false;
        busy = false;
    }

    // Walks at the hero; up close, clubs them, or leaps over them.
    private IEnumerator PriestTurn()
    {
        FaceHero();
        float dx = hero.transform.position.x - transform.position.x;
        bool close = Mathf.Abs(dx) <= attackRange && Mathf.Abs(hero.transform.position.y - transform.position.y) < 2.5f;
        if (!close)
        {
            moveX = facing * walkSpeed;
            PlayAnimation(PriestWalk);
            yield return null;
            yield break;
        }

        moveX = 0f;
        if (grounded && Random.value < leapChance)
        {
            // Over the hero, landing a little past them.
            LaunchToward((Vector2)hero.transform.position + new Vector2(facing * 3f, 0f), leapHeight, 10f);
            PlayAnimation(PriestIdle);
            yield return new WaitForSeconds(0.2f);
            while (!grounded && !IsDead) yield return null;
            FaceHero();
            yield return new WaitForSeconds(0.25f);
            yield break;
        }
        yield return Strike(PriestAttack, clubTimes, clubOffset, clubSize, clubDamage);
        PlayAnimation(PriestIdle);
        yield return new WaitForSeconds(0.45f);
    }

    // A swing that hurts the hero if they're inside the box during its window.
    private IEnumerator Strike(int animation, Vector3 times, Vector2 offset, Vector2 size, int damage)
    {
        busy = true;
        moveX = 0f;
        PlayAnimation(animation, true);
        bool landed = false, swung = false;
        for (float t = 0f; t < times.z && !IsDead; t += Time.deltaTime)
        {
            if (!swung && t >= times.x - 0.08f) { swung = true; Say(swingSounds); }
            if (!landed && t >= times.x && t <= times.y)
                landed = HitHeroInBox((Vector2)transform.position + new Vector2(facing * offset.x, offset.y), size, damage, transform.position);
            yield return null;
        }
        busy = false;
    }

    // The priest falls, the screen goes black, and the Necromancer rises in his place, speaking.
    private IEnumerator BecomeNecromancer()
    {
        busy = true;
        health.Invulnerable = true;
        health.SetCurrent(finalHealth);
        moveX = 0f;
        PlayAnimation(PriestDie, true);
        yield return new WaitForSeconds(0.6f);

        yield return Fade(0f, 1f, blackoutFade);
        TakeForm(Form.Necromancer);
        rb.position += Vector2.up * 0.5f; transform.position = rb.position;
        FaceHero();
        PlayAnimation(NecroIdle, true);
        yield return new WaitForSeconds(0.4f);
        Say(roarSounds);
        yield return Fade(1f, 0f, blackoutFade);

        if (transformDialogue != null && HeroAlive())
        {
            bool done = false;
            transformDialogue.PlayCutscene(transform, () => done = true);
            while (!done) yield return null;
        }
        health.Invulnerable = false;
        busy = false;
    }

    // Floats to a perch over a platform (or the floor), hovers a moment, then summons or changes shape.
    private IEnumerator NecromancerTurn()
    {
        flyTarget = PickPerch();
        PlayAnimation(NecroFloat);
        for (float t = 0f; t < 3f && Vector2.Distance(rb.position, flyTarget) > 0.3f && !IsDead; t += Time.deltaTime)
        {
            FaceHero();
            yield return null;
        }
        PlayAnimation(NecroIdle);
        float wait = Random.Range(Now.perchTime.x, Now.perchTime.y);
        for (float t = 0f; t < wait && !IsDead; t += Time.deltaTime) { FaceHero(); yield return null; }
        if (IsDead || !HeroAlive()) yield break;

        summons.RemoveAll(s => s == null);
        if (Random.value < Now.shiftChance) yield return Shift(Form.Nightborne);
        else if (Random.value < Now.summonChance) yield return Summon();
        else yield return CastBolts();
    }

    private Vector2 PickPerch()
    {
        Vector2 heroPos = hero.transform.position;
        var options = new List<Vector2>();
        foreach (Bounds p in perches) options.Add(new Vector2(p.center.x, p.max.y + perchHeight));
        float floorY = FloorBelow(new Vector2(heroPos.x, heroPos.y + 1f));
        options.Add(new Vector2(arena.min.x + 5f, floorY + perchHeight + 1.5f));
        options.Add(new Vector2(arena.max.x - 5f, floorY + perchHeight + 1.5f));

        // Somewhere not right on top of the hero, and not where he already is.
        Vector2 best = options[Random.Range(0, options.Count)];
        for (int i = 0; i < 6; i++)
        {
            Vector2 candidate = options[Random.Range(0, options.Count)];
            if (Mathf.Abs(candidate.x - heroPos.x) > 3f && Vector2.Distance(candidate, rb.position) > 2f) { best = candidate; break; }
        }
        best.x = Mathf.Clamp(best.x, arena.min.x + 2f, arena.max.x - 2f);
        float ceiling = CeilingAbove(new Vector2(best.x, FloorBelow(new Vector2(best.x, heroPos.y + 2f)) + 0.5f));
        best.y = Mathf.Clamp(best.y, arena.min.y + 3f, Mathf.Min(arena.max.y - 2.5f, ceiling - 3.6f));
        return best;
    }

    // Raises his staff and casts a fan of dark bolts at the hero.
    private IEnumerator CastBolts()
    {
        busy = true;
        FaceHero();
        PlayAnimation(NecroCast, true);
        yield return new WaitForSeconds(castTimes.x);
        if (!IsDead && orbPrefab != null && HeroAlive())
        {
            Say(summonSounds);
            Vector2 from = (Vector2)transform.position + new Vector2(facing * 1f, 2.4f);
            Vector2 toHero = (Vector2)hero.transform.position + Vector2.up * 1.2f - from;
            float aim = Mathf.Atan2(toHero.y, toHero.x) * Mathf.Rad2Deg;
            int count = Now.boltsPerCast;
            for (int i = 0; i < count; i++)
            {
                float angle = (aim + (i - (count - 1) / 2f) * boltSpread) * Mathf.Deg2Rad;
                LichBolt bolt = Instantiate(orbPrefab, from, Quaternion.identity);
                bolt.Launch(hero, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Now.boltSpeed);
                orbs.Add(bolt);
            }
        }
        yield return new WaitForSeconds(castTimes.y - castTimes.x);
        busy = false;
    }

    // Raises his hand and calls up one ordinary enemy somewhere in the room, away from the hero.
    private IEnumerator Summon()
    {
        busy = true;
        FaceHero();
        PlayAnimation(NecroSummon, true);
        yield return new WaitForSeconds(summonTimes.x);
        busy = false;
        if (IsDead || summonable == null || summonable.Length == 0) yield break;

        Enemy pick = summonable[Random.Range(0, summonable.Length)];
        if (pick != null)
        {
            bool airborne = pick.TryGetComponent(out Rigidbody2D prb) && (prb.bodyType != RigidbodyType2D.Dynamic || prb.gravityScale <= 0f);
            Vector2 heroPos = hero.transform.position;
            float x = heroPos.x;
            for (int i = 0; i < 8 && Mathf.Abs(x - heroPos.x) < 4f; i++) x = Random.Range(arena.min.x + 3f, arena.max.x - 3f);
            float floorY = FloorBelow(new Vector2(x, heroPos.y + 2f));
            float ceilingY = CeilingAbove(new Vector2(x, floorY + 0.5f));
            Vector2 at = airborne ? new Vector2(x, Mathf.Min(floorY + 4.5f, ceilingY - 1.5f)) : new Vector2(x, floorY);
            Enemy spawned = Instantiate(pick, at, Quaternion.identity, transform.parent);
            spawned.name = pick.name + " (summoned)";
            summons.Add(spawned);
            Say(summonSounds);
        }
        yield return new WaitForSeconds(summonTimes.y - summonTimes.x);
    }

    // As the Nightborne: closes in and cuts, or throws dark orbs from range, until it's time to fly again.
    private IEnumerator NightborneSpell()
    {
        float until = Time.time + Random.Range(nightborneTime.x, nightborneTime.y);
        nextBarrageCheck = Time.time + 1f;
        while (Time.time < until && !IsDead && HeroAlive())
        {
            FaceHero();
            if (Time.time >= nextBarrageCheck)
            {
                nextBarrageCheck = Time.time + barrageCheckEvery;
                if (Random.value < Now.barrageChance) { yield return EdgeBarrage(); continue; }
            }
            float dx = Mathf.Abs(hero.transform.position.x - transform.position.x);
            if (dx <= slashRange)
            {
                yield return Strike(NightAttack, slashTimes, slashOffset, slashSize, slashDamage);
                PlayAnimation(NightIdle);
                yield return new WaitForSeconds(Now.slashRecovery);
            }
            else if (dx >= orbRange && Time.time >= nextOrb)
            {
                nextOrb = Time.time + Now.orbCooldown;
                yield return ThrowOrb();
            }
            else
            {
                moveX = facing * Now.runSpeed;
                PlayAnimation(NightRun);
                yield return null;
            }
        }
        moveX = 0f;
        if (!IsDead) yield return Shift(Form.Necromancer);
    }

    // Runs to the side of the screen away from the hero, turns, and fires a quick barrage of orbs at them.
    private IEnumerator EdgeBarrage()
    {
        Camera cam = Camera.main;
        float half = cam != null ? cam.orthographicSize * cam.aspect : 10f;
        float centre = cam != null ? cam.transform.position.x : arena.center.x;
        float left = Mathf.Max(centre - half + 2f, arena.min.x + 2f), right = Mathf.Min(centre + half - 2f, arena.max.x - 2f);
        float targetX = hero.transform.position.x < centre ? right : left;

        for (float t = 0f; t < 2.5f && !IsDead && Mathf.Abs(targetX - transform.position.x) > 0.4f; t += Time.deltaTime)
        {
            facing = targetX > transform.position.x ? 1 : -1;
            moveX = facing * Now.runSpeed * 1.15f;
            PlayAnimation(NightRun);
            yield return null;
        }
        moveX = 0f;
        if (IsDead || !HeroAlive()) yield break;

        busy = true;
        FaceHero();
        const float speedUp = 1.6f;
        animator.speed = speedUp;
        for (int i = 0; i < Now.barrageShots && !IsDead && HeroAlive(); i++)
        {
            FaceHero();
            PlayAnimation(NightAttack, true);
            yield return new WaitForSeconds(slashTimes.x / speedUp);
            Say(swingSounds);
            Vector2 from = (Vector2)transform.position + new Vector2(facing * 1.3f, 1.4f);
            Vector2 aim = ((Vector2)hero.transform.position + Vector2.up * 1.2f - from).normalized;
            aim = Quaternion.Euler(0f, 0f, Random.Range(-6f, 6f)) * aim;
            LichBolt orb = Instantiate(orbPrefab, from, Quaternion.identity);
            orb.Launch(hero, aim * orbSpeed);
            orbs.Add(orb);
            yield return new WaitForSeconds(Now.barrageInterval);
        }
        animator.speed = 1f;
        PlayAnimation(NightIdle);
        yield return new WaitForSeconds(0.3f);
        busy = false;
    }

    private IEnumerator ThrowOrb()
    {
        busy = true;
        moveX = 0f;
        PlayAnimation(NightAttack, true);
        yield return new WaitForSeconds(slashTimes.x);
        if (!IsDead && orbPrefab != null)
        {
            Say(swingSounds);
            Vector2 from = (Vector2)transform.position + new Vector2(facing * 1.3f, 1.4f);
            Vector2 aim = (Vector2)hero.transform.position + Vector2.up * 1.2f - from;
            aim = new Vector2(Mathf.Sign(aim.x == 0f ? facing : aim.x), Mathf.Clamp(aim.y / Mathf.Max(1f, Mathf.Abs(aim.x)), -0.35f, 0.35f)).normalized;
            LichBolt orb = Instantiate(orbPrefab, from, Quaternion.identity);
            orb.Launch(hero, aim * orbSpeed);
            orbs.Add(orb);
        }
        yield return new WaitForSeconds(slashTimes.z - slashTimes.x);
        busy = false;
    }

    // A quick change of shape between the Necromancer and the Nightborne, in a flash.
    private IEnumerator Shift(Form next)
    {
        busy = true;
        moveX = 0f;
        Say(shiftSounds);
        for (float t = 0f; t < shiftTime / 2f; t += Time.deltaTime) { sprite.color = Color.Lerp(Color.white, shiftFlash, t / (shiftTime / 2f)); yield return null; }
        TakeForm(next);
        PlayAnimation(next == Form.Nightborne ? NightIdle : NecroFloat, true);
        FaceHero();
        for (float t = 0f; t < shiftTime / 2f; t += Time.deltaTime) { sprite.color = Color.Lerp(shiftFlash, Color.white, t / (shiftTime / 2f)); yield return null; }
        sprite.color = Color.white;

        // The Nightborne drops from where the Necromancer was hovering before it attacks.
        if (next == Form.Nightborne)
            while (!grounded && !IsDead) yield return null;
        busy = false;
    }

    // ---------------------------------------------------------------- moving

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (IsDead) return;
        if (flying)
        {
            Vector2 to = flyTarget - rb.position;
            float step = floatSpeed * Time.fixedDeltaTime;
            rb.MovePosition(to.magnitude <= step ? flyTarget : rb.position + to.normalized * step);
            return;
        }
        SetHorizontalSpeed(busy ? 0f : moveX);
    }

    // The highest floor or platform top under a point.
    private float FloorBelow(Vector2 from)
    {
        int count = Physics2D.Raycast(from, Vector2.down, new ContactFilter2D { useTriggers = false }, groundHits, 30f);
        float best = float.MaxValue, y = arena.min.y + 2f;
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D h = groundHits[i];
            // Not something the cast started inside (a ceiling or wall above the point), nor a moving body.
            if (h.distance <= 0.01f || h.collider.attachedRigidbody != null || h.normal.y < 0.6f) continue;
            if (h.distance < best) { best = h.distance; y = h.point.y; }
        }
        return y;
    }

    // The underside of the first solid ceiling over a point (one-way platforms don't count).
    private float CeilingAbove(Vector2 from)
    {
        int count = Physics2D.Raycast(from, Vector2.up, new ContactFilter2D { useTriggers = false }, groundHits, 30f);
        float best = float.MaxValue, y = arena.max.y;
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D h = groundHits[i];
            if (h.distance <= 0.01f || h.collider.attachedRigidbody != null || OneWayPlatform.IsOneWay(h.collider)) continue;
            if (h.distance < best) { best = h.distance; y = h.point.y; }
        }
        return Mathf.Min(y, arena.max.y);
    }

    // ---------------------------------------------------------------- screen and sound

    private IEnumerator Fade(float from, float to, float time)
    {
        if (blackout == null)
        {
            var canvas = new GameObject("Dragul Blackout").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            blackout = new GameObject("Black").AddComponent<Image>();
            blackout.transform.SetParent(canvas.transform, false);
            blackout.rectTransform.anchorMin = Vector2.zero; blackout.rectTransform.anchorMax = Vector2.one;
            blackout.rectTransform.offsetMin = Vector2.zero; blackout.rectTransform.offsetMax = Vector2.zero;
            blackout.raycastTarget = false;
        }
        for (float t = 0f; t < time; t += Time.deltaTime) { blackout.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, t / time)); yield return null; }
        blackout.color = new Color(0f, 0f, 0f, to);
    }

    private void Say(AudioClip[] clips)
    {
        AudioClip clip = Sfx.Pick(clips);
        if (clip != null) voice.PlayOneShot(clip, volume);
    }

    // ---------------------------------------------------------------- the end

    protected override void OnDied()
    {
        StopAllCoroutines();
        busy = true;
        moveX = 0f;
        animator.speed = 1f;
        sprite.color = Color.white;
        if (blackout != null) blackout.color = Color.clear;
        if (flying) { flying = false; rb.bodyType = RigidbodyType2D.Dynamic; rb.gravityScale = defaultGravity; }
        foreach (Enemy s in summons) if (s != null) Destroy(s.gameObject);
        foreach (LichBolt o in orbs) if (o != null) o.Burst();
        if (musicFadeOnDefeat > 0f) MusicDirector.Silence(musicFadeOnDefeat, false);
        PlayAnimation(form == Form.Nightborne ? NightDie : form == Form.Necromancer ? NecroDie : PriestDie, true);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (blackout != null) Destroy(blackout.canvas.gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Vector3 p = transform.position;
        Gizmos.DrawWireCube(p + new Vector3(clubOffset.x, clubOffset.y), clubSize);
        Gizmos.color = new Color(0.7f, 0.4f, 1f);
        Gizmos.DrawWireCube(p + new Vector3(slashOffset.x, slashOffset.y), slashSize);
    }
}
