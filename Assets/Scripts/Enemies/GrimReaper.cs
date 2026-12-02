using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The Lich King, a three-phase boss in the manner of Castlevania's Death (the class keeps the name it was first
// built under, so the arena's links to it survive).
//
// Phase 1: he floats around the hero, glides in to sweep his staff at them, conjures spinning scythes that hunt
// the hero, and fires Soul Bolts. Phase 2 (below two thirds of his health): faster; bolts can chain into a sweep,
// rings of blood erupt under the hero, and he adds the dash slash: he teleports out, reappears at the far edge of
// the screen at the hero's height, the screen darkens for a moment with a cry, and he slashes across the screen and
// back. Phase 3 (below a third): more scythes, bolts in a fan of three, several rings at once, the dash far more often
// with an extra pass, and he teleports around the hero. He stays beaten (saved with the world).
//
// With a Defeat Dialogue set, he isn't destroyed when beaten: he hangs in the air, has his last words (the hero
// stands still for them) and floats off the screen; then what he carried falls into the arena. Without one, he crumbles to bones.
public class GrimReaper : Enemy
{
    private enum Move { Sweep, Scythes, Bolt, Dash, Blink, Circles }

    [Header("Waking")]
    [Tooltip("Waits until Begin Fight is called or he is hit, instead of waking when the hero comes near.")]
    [SerializeField] private bool waitsForCue;
    [Tooltip("He rises once the hero is in his room and this close, in units.")]
    [SerializeField] private float wakeRadius = 12f;

    [Header("Floating")]
    [Tooltip("How far to the side of the hero he floats, in units.")]
    [SerializeField] private Vector2 hoverDistance = new Vector2(4.5f, 7f);
    [Tooltip("How far above the hero's feet he floats, in units.")]
    [SerializeField] private Vector2 hoverHeight = new Vector2(2.6f, 4.2f);
    [SerializeField] private float flySpeed = 6f;
    [SerializeField] private float acceleration = 20f;
    [Tooltip("Seconds he floats between moves, per phase.")]
    [SerializeField] private float[] restTime = { 1.4f, 1f, 0.65f };
    [Tooltip("How much faster he moves in each phase.")]
    [SerializeField] private float[] speedScale = { 1f, 1.2f, 1.4f };
    [Tooltip("Share of his health at which phase 2 and phase 3 begin.")]
    [SerializeField] private Vector2 phaseAt = new Vector2(0.66f, 0.33f);

    [Header("Staff sweep")]
    [SerializeField] private float approachSpeed = 12f;
    [Tooltip("How far beside the hero he stops to sweep, in units.")]
    [SerializeField] private float sweepReach = 2.6f;
    [SerializeField] private int sweepDamage = 9;
    [Tooltip("Where the staff's arc hurts, in front of him, in units.")]
    [SerializeField] private Vector2 sweepOffset = new Vector2(2.7f, 0.2f);
    [SerializeField] private Vector2 sweepSize = new Vector2(3.8f, 3.7f);
    [Tooltip("Seconds into the sweep when the arc starts and stops hurting.")]
    [SerializeField] private Vector2 sweepWindow = new Vector2(0.3f, 0.51f);
    [SerializeField] private float sweepTime = 1.19f;

    [Header("Soul Bolt")]
    [SerializeField] private LichBolt boltPrefab;
    [SerializeField] private float boltSpeed = 11f;
    [Tooltip("Bolts per cast, per phase; more than one fan out.")]
    [SerializeField] private int[] boltsPerPhase = { 1, 1, 3 };
    [SerializeField] private float boltSpread = 16f;
    [Tooltip("Where the bolt leaves the staff, in front of him, in units.")]
    [SerializeField] private Vector2 boltOrigin = new Vector2(4f, 1.15f);
    [Tooltip("Seconds into the cast when the bolt leaves the staff, and when the cast can turn into a sweep.")]
    [SerializeField] private Vector2 castTimes = new Vector2(0.65f, 1.13f);
    [SerializeField] private float castTime = 1.55f;
    [Tooltip("From phase 2, a cast turns into a sweep when the hero is this close, in units.")]
    [SerializeField] private float comboRange = 6f;

    [Header("Conjured scythes")]
    [SerializeField] private GrimScythe scythePrefab;
    [SerializeField] private int[] scythesPerPhase = { 2, 3, 5 };
    [SerializeField] private float[] scytheSpeed = { 6.5f, 7.5f, 8.5f };
    [Tooltip("Seconds into the summon when the scythes appear, and the whole summon.")]
    [SerializeField] private Vector2 summonTimes = new Vector2(0.57f, 1.31f);

    [Header("Blood circles (phase 2 on)")]
    [SerializeField] private BloodCircle circlePrefab;
    [SerializeField] private int[] circlesPerPhase = { 0, 1, 3 };
    [Tooltip("Gap between rings when he calls up several, in units.")]
    [SerializeField] private float circleGap = 5f;

    [Header("Dash slash (phase 2 on)")]
    [SerializeField] private int[] dashPasses = { 0, 2, 3 };
    [SerializeField] private float dashSpeed = 26f;
    [SerializeField] private int dashDamage = 10;
    [SerializeField] private Vector2 dashSize = new Vector2(4.5f, 3f);
    [Tooltip("Seconds he waits at the edge of the screen, after the darkness, before he dashes.")]
    [SerializeField] private float dashWindup = 0.45f;
    [Tooltip("How far in from the edge of the screen he appears, in units.")]
    [SerializeField] private float edgeMargin = 3f;
    [SerializeField, Range(0f, 1f)] private float darkness = 0.75f;
    [SerializeField] private float darkTime = 0.4f;
    [SerializeField] private Color afterimageTint = new Color(1f, 0.25f, 0.3f, 0.6f);

    [Header("Teleporting")]
    [SerializeField] private float teleportOutTime = 0.75f;
    [SerializeField] private float teleportInTime = 0.74f;
    [SerializeField] private float tauntTime = 1.54f;

    [Header("Chances of each move, per phase (sweep, scythes, bolt, dash, blink, circles)")]
    [SerializeField] private float[] phaseOneOdds = { 0.45f, 0.3f, 0.25f, 0f, 0f, 0f };
    [SerializeField] private float[] phaseTwoOdds = { 0.24f, 0.2f, 0.18f, 0.2f, 0.06f, 0.12f };
    [SerializeField] private float[] phaseThreeOdds = { 0.15f, 0.22f, 0.13f, 0.28f, 0.08f, 0.14f };

    [Header("Sounds")]
    [Tooltip("His laughs; one is picked at random each time, never the same twice in a row.")]
    [SerializeField] private AudioClip[] laughSounds;
    [SerializeField] private AudioClip swingSound;
    [SerializeField] private AudioClip conjureSound;
    [SerializeField] private AudioClip boltSound;
    [SerializeField] private AudioClip dashCueSound;
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;
    [SerializeField, Min(0f)] private float musicFadeOnDefeat = 5f;

    [Header("Defeat")]
    [Tooltip("His parting words once beaten.")]
    [SerializeField] private Dialogue defeatDialogue;
    [Tooltip("Seconds he hangs in the air in silence before he speaks.")]
    [SerializeField, Min(0f)] private float lastWordsDelay = 1f;
    [Tooltip("Falls into the arena once he has left.")]
    [SerializeField] private ItemPickup dropOnDefeat;
    [Tooltip("Name the drop's collection is saved under.")]
    [SerializeField] private string dropSaveId = "";
    [Tooltip("Seconds after he has left the screen before what he carried falls into the arena.")]
    [SerializeField, Min(0f)] private float dropDelay = 0.6f;
    [Tooltip("How fast he floats off the screen, in units per second.")]
    [SerializeField] private float leaveSpeed = 12f;

    [Header("Death (no defeat dialogue)")]
    [Tooltip("Length of the dying animation, in seconds; the remains go once it's done.")]
    [SerializeField] private float dyingTime = 3.1f;

    private static readonly int IdleAnim = Animator.StringToHash("Idle");
    private static readonly int FloatAnim = Animator.StringToHash("Float");
    private static readonly int CastAnim = Animator.StringToHash("Cast");
    private static readonly int SweepAnim = Animator.StringToHash("StaffSweep");
    private static readonly int SummonAnim = Animator.StringToHash("Summon");
    private static readonly int TauntAnim = Animator.StringToHash("Taunt");
    private static readonly int TeleportOutAnim = Animator.StringToHash("TeleportOut");
    private static readonly int TeleportInAnim = Animator.StringToHash("TeleportIn");
    private static readonly int LungeAnim = Animator.StringToHash("Lunge");
    private static readonly int DieAnim = Animator.StringToHash("Death");

    private readonly List<GrimScythe> scythes = new List<GrimScythe>();
    private readonly List<LichBolt> bolts = new List<LichBolt>();
    private readonly List<BloodCircle> circles = new List<BloodCircle>();
    private readonly RaycastHit2D[] groundHits = new RaycastHit2D[8];
    private Room room;
    private AudioSource voice;
    private Image dark;
    private int phase;
    private bool awake;
    private bool vanished;
    private bool steering;
    private bool dashing;
    private bool gone;
    private Vector2 moveTarget;
    private float moveSpeed;
    private Vector2 velocity;
    private int side = 1;
    private float swayTime;

    protected override bool Staggers => false;
    protected override bool StaysDefeated => true;
    protected override bool DealsContactDamage => awake && !vanished;
    protected override float CorpseTime => defeatDialogue != null ? 0.1f : dyingTime + 0.2f;
    protected override bool HoldsCorpse => defeatDialogue != null && !gone;

    private float Speed => PhaseValue(speedScale);
    private int PhaseValue(int[] values) => values[Mathf.Clamp(phase, 0, values.Length - 1)];
    private float PhaseValue(float[] values) => values[Mathf.Clamp(phase, 0, values.Length - 1)];

    protected override void Start()
    {
        base.Start();
        room = GetComponentInParent<Room>();
        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.outputAudioMixerGroup = VolumeSettings.SfxGroup;

        PlayAnimation(IdleAnim);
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

    // ---------------------------------------------------------------- the fight

    private IEnumerator Fight()
    {
        // Floats, still, until his cue, or until the hero comes into his room and close enough.
        while (!awake)
        {
            if (!waitsForCue && HeroAlive() && (room == null || Room.Current == room) && DistanceToHero() <= wakeRadius) awake = true;
            yield return null;
        }
        WakeUp();
        FaceHero();
        Laugh();
        yield return Play(TauntAnim, tauntTime);

        while (!IsDead)
        {
            int now = PhaseFromHealth();
            if (now > phase) { phase = now; yield return PhaseShift(); }

            yield return Hover(PhaseValue(restTime));
            // Holds off while the hero is dead or out of his room (knocked through a door, say).
            if (IsDead || !HeroAlive() || (room != null && Room.Current != room)) { yield return null; continue; }

            switch (Pick())
            {
                case Move.Sweep: yield return Sweep(); break;
                case Move.Scythes: yield return Conjure(PhaseValue(scythesPerPhase)); break;
                case Move.Bolt: yield return Bolt(); break;
                case Move.Dash: yield return DashSlash(PhaseValue(dashPasses)); break;
                case Move.Blink: yield return Blink(); break;
                case Move.Circles: yield return Circles(PhaseValue(circlesPerPhase)); break;
            }
        }
    }

    private int PhaseFromHealth()
    {
        float share = (float)health.Current / Mathf.Max(1, health.Max);
        return share <= phaseAt.y ? 2 : share <= phaseAt.x ? 1 : 0;
    }

    private Move Pick()
    {
        float[] odds = phase == 0 ? phaseOneOdds : phase == 1 ? phaseTwoOdds : phaseThreeOdds;
        float total = 0f; foreach (float o in odds) total += o;
        float roll = Random.value * total;
        for (int i = 0; i < odds.Length; i++) { roll -= odds[i]; if (roll <= 0f) return (Move)i; }
        return Move.Sweep;
    }

    // Plays a one-shot animation where he is and waits for it.
    private IEnumerator Play(int animation, float time)
    {
        Stop();
        PlayAnimation(animation, true);
        yield return new WaitForSeconds(time);
    }

    private void Stop()
    {
        steering = false; velocity = Vector2.zero;
    }

    // Floats to one side of the hero and a little above, swaying, facing them.
    private IEnumerator Hover(float time)
    {
        steering = true;
        side = rb.position.x >= hero.transform.position.x ? 1 : -1;
        float t = 0f;
        while (t < time && !IsDead)
        {
            swayTime += Time.deltaTime; t += Time.deltaTime;
            float d = Mathf.Lerp(hoverDistance.x, hoverDistance.y, 0.5f + 0.5f * Mathf.Sin(swayTime * 0.9f));
            float h = Mathf.Lerp(hoverHeight.x, hoverHeight.y, 0.5f + 0.5f * Mathf.Sin(swayTime * 1.7f));
            moveTarget = ClampToView((Vector2)hero.transform.position + new Vector2(side * d, h));
            moveSpeed = flySpeed * Speed;
            FaceHero();
            PlayAnimation(velocity.magnitude > 1.5f ? FloatAnim : IdleAnim);
            yield return null;
        }
    }

    // Glides in beside the hero and sweeps his staff through them.
    private IEnumerator Sweep()
    {
        steering = true;
        PlayAnimation(FloatAnim);
        for (float t = 0f; t < 1.6f && !IsDead; t += Time.deltaTime)
        {
            side = rb.position.x >= hero.transform.position.x ? 1 : -1;
            moveTarget = (Vector2)hero.transform.position + new Vector2(side * sweepReach, 2.6f);
            moveSpeed = approachSpeed * Speed;
            FaceHero();
            if (Vector2.Distance(rb.position, moveTarget) < 0.6f) break;
            yield return null;
        }
        if (IsDead) yield break;
        yield return SweepHere();
    }

    private IEnumerator SweepHere()
    {
        Stop();
        FaceHero();
        PlayAnimation(SweepAnim, true);
        bool landed = false, swung = false;
        for (float t = 0f; t < sweepTime && !IsDead; t += Time.deltaTime)
        {
            if (!swung && t >= sweepWindow.x - 0.1f) { swung = true; Say(swingSound); }
            if (!landed && t >= sweepWindow.x && t <= sweepWindow.y)
                landed = Strike((Vector2)transform.position + new Vector2(facing * sweepOffset.x, sweepOffset.y), sweepSize, sweepDamage);
            yield return null;
        }
    }

    // Raises his staff and looses a Soul Bolt at the hero (a fan of them in phase 3). From phase 2, with the hero
    // close, he follows it straight into a sweep.
    private IEnumerator Bolt()
    {
        Stop();
        FaceHero();
        PlayAnimation(CastAnim, true);
        yield return new WaitForSeconds(castTimes.x);
        if (IsDead) yield break;

        Say(boltSound);
        Vector2 from = (Vector2)transform.position + new Vector2(facing * boltOrigin.x, boltOrigin.y);
        Vector2 toHero = (Vector2)hero.transform.position + Vector2.up * 1.2f - from;
        if (toHero.x * facing < 0.5f) toHero.x = facing * 0.5f;
        float aim = Mathf.Atan2(toHero.y, toHero.x) * Mathf.Rad2Deg;
        // Kept within 35 degrees of level, so it can't be fired straight down at a hero underneath.
        aim = facing > 0 ? Mathf.Clamp(aim, -35f, 35f) : (aim > 0f ? Mathf.Clamp(aim, 145f, 180f) : Mathf.Clamp(aim, -180f, -145f));
        int count = PhaseValue(boltsPerPhase);
        for (int i = 0; i < count; i++)
        {
            float angle = (aim + (i - (count - 1) / 2f) * boltSpread) * Mathf.Deg2Rad;
            var bolt = Instantiate(boltPrefab, from, Quaternion.identity);
            bolt.Launch(hero, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * boltSpeed * Speed);
            bolts.Add(bolt);
        }

        yield return new WaitForSeconds(castTimes.y - castTimes.x);
        if (IsDead) yield break;
        if (phase >= 1 && HeroAlive() && DistanceToHero() <= comboRange) { yield return SweepHere(); yield break; }
        yield return new WaitForSeconds(castTime - castTimes.y);
    }

    // Raises his staff and calls up scythes that spread out around him, then hunt the hero.
    private IEnumerator Conjure(int count)
    {
        Stop();
        FaceHero();
        PlayAnimation(SummonAnim, true);
        yield return new WaitForSeconds(summonTimes.x);
        if (IsDead) yield break;
        Say(conjureSound);
        float start = Random.value * 360f;
        for (int i = 0; i < count; i++)
        {
            float angle = (start + 360f * i / count) * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var s = Instantiate(scythePrefab, (Vector2)transform.position + dir * 1.2f, Quaternion.identity);
            s.Launch(hero, dir * 7f, 0.55f + 0.08f * i, PhaseValue(scytheSpeed));
            scythes.Add(s);
        }
        yield return new WaitForSeconds(summonTimes.y - summonTimes.x);
    }

    // Calls up rings of blood on the ground under the hero (and either side of them in phase 3).
    private IEnumerator Circles(int count)
    {
        if (count <= 0) yield break;
        Stop();
        FaceHero();
        PlayAnimation(SummonAnim, true);
        yield return new WaitForSeconds(summonTimes.x);
        if (IsDead) yield break;
        Say(conjureSound);
        float heroX = hero.transform.position.x;
        for (int i = 0; i < count; i++)
        {
            float x = heroX + (i - (count - 1) / 2f) * circleGap;
            if (!GroundBelow(new Vector2(x, hero.transform.position.y + 0.6f), out Vector2 ground)) continue;
            var c = Instantiate(circlePrefab, ground, Quaternion.identity);
            c.Begin(hero);
            circles.Add(c);
        }
        yield return new WaitForSeconds(summonTimes.y - summonTimes.x);
    }

    // The first floor (or platform) under a point, within a few units.
    private bool GroundBelow(Vector2 from, out Vector2 ground)
    {
        int count = Physics2D.RaycastNonAlloc(from, Vector2.down, groundHits, 8f);
        float best = float.MaxValue; ground = from;
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D h = groundHits[i];
            if (h.collider.isTrigger || h.collider.attachedRigidbody != null || h.normal.y < 0.6f) continue;
            if (h.distance < best) { best = h.distance; ground = h.point; }
        }
        return best < float.MaxValue;
    }

    // Teleports out, reappears at the far edge of the screen level with the hero, darkens the screen, and slashes
    // across it with his staff; then back the other way, once per pass.
    private IEnumerator DashSlash(int passes)
    {
        if (passes <= 0) yield break;
        yield return TeleportOut();
        if (IsDead) yield break;

        GetView(out float left, out float right);
        float heroX = hero.transform.position.x;
        int dir = heroX - left > right - heroX ? 1 : -1;     // start from the edge further from the hero
        for (int pass = 0; pass < passes && !IsDead; pass++)
        {
            float startX = dir > 0 ? left : right, endX = dir > 0 ? right : left;
            rb.position = new Vector2(startX, hero.transform.position.y + 2.4f); transform.position = rb.position;
            facing = dir;
            if (pass == 0) yield return TeleportIn();
            StartCoroutine(Darken(pass == 0 ? darkTime : darkTime * 0.7f));
            Say(dashCueSound);
            PlayAnimation(SweepAnim, true);
            yield return new WaitForSeconds(dashWindup / Speed);
            if (IsDead) yield break;

            PlayAnimation(LungeAnim, true);
            Say(swingSound);
            dashing = true;
            bool landed = false;
            float ghostAt = 0f;
            while (!IsDead && (endX - rb.position.x) * dir > 0f)
            {
                Vector2 next = rb.position + new Vector2(dir * dashSpeed * Time.fixedDeltaTime, 0f);
                rb.MovePosition(next);
                if (!landed) landed = Strike(next + new Vector2(dir * 1f, -0.5f), dashSize, dashDamage);
                ghostAt -= Time.fixedDeltaTime;
                if (ghostAt <= 0f) { Afterimage(); ghostAt = 0.045f; }
                yield return new WaitForFixedUpdate();
            }
            dashing = false;
            PlayAnimation(IdleAnim, true);
            yield return new WaitForSeconds(0.3f);
            dir = -dir;
        }
    }

    // A fading copy of how he looks right now, left behind as he dashes.
    private void Afterimage()
    {
        var ghost = new GameObject("Lich Afterimage").AddComponent<SpriteRenderer>();
        ghost.sprite = sprite.sprite; ghost.flipX = sprite.flipX;
        ghost.sortingLayerID = sprite.sortingLayerID; ghost.sortingOrder = sprite.sortingOrder - 1;
        ghost.transform.SetPositionAndRotation(sprite.transform.position, sprite.transform.rotation);
        ghost.transform.localScale = sprite.transform.lossyScale;
        ghost.color = afterimageTint;
        ghost.gameObject.AddComponent<FadeAway>().Begin(0.3f);
    }

    // Teleports to the other side of the hero.
    private IEnumerator Blink()
    {
        yield return TeleportOut();
        if (IsDead) yield break;
        side = -side;
        rb.position = ClampToView((Vector2)hero.transform.position + new Vector2(side * hoverDistance.x, hoverHeight.y));
        transform.position = rb.position;
        FaceHero();
        yield return TeleportIn();
    }

    // He can't be hurt or hurt anyone from the moment he starts to vanish until he's back.
    private IEnumerator TeleportOut()
    {
        Stop();
        vanished = true; health.Invulnerable = true;
        PlayAnimation(TeleportOutAnim, true);
        yield return new WaitForSeconds(teleportOutTime);
        sprite.enabled = false;
    }

    private IEnumerator TeleportIn()
    {
        sprite.enabled = true;
        PlayAnimation(TeleportInAnim, true);
        yield return new WaitForSeconds(teleportInTime * 0.6f);
        vanished = false; health.Invulnerable = false;
        yield return new WaitForSeconds(teleportInTime * 0.4f);
    }

    // Between phases: he can't be hurt, taunts and laughs, the screen darkens, and a ring of scythes bursts out of him.
    private IEnumerator PhaseShift()
    {
        health.Invulnerable = true;
        FaceHero();
        Laugh();
        StartCoroutine(Darken(darkTime * 1.5f));
        Stop();
        PlayAnimation(TauntAnim, true);
        for (float t = 0f; t < tauntTime; t += Time.deltaTime)
        {
            sprite.color = Color.Lerp(Color.white, new Color(1f, 0.45f, 0.45f), Mathf.PingPong(t * 5f, 1f));
            yield return null;
        }
        sprite.color = Color.white;
        health.Invulnerable = false;
        yield return Conjure(PhaseValue(scythesPerPhase) + 1);
    }

    // ---------------------------------------------------------------- moving and hitting

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (IsDead || dashing) return;
        if (!steering) { rb.MovePosition(rb.position); return; }
        Vector2 to = moveTarget - rb.position;
        Vector2 wanted = to.normalized * moveSpeed * Mathf.Clamp01(to.magnitude / 1.5f);
        velocity = Vector2.MoveTowards(velocity, wanted, acceleration * Speed * Time.fixedDeltaTime);
        rb.MovePosition(rb.position + velocity * Time.fixedDeltaTime);
    }

    private bool Strike(Vector2 centre, Vector2 size, int damage)
    {
        return HitHeroInBox(centre, size, damage, rb.position);
    }

    // The part of the room the camera can see, less a margin, so he stays on screen.
    private void GetView(out float left, out float right)
    {
        Camera cam = Camera.main;
        float half = cam.orthographicSize * cam.aspect;
        left = cam.transform.position.x - half + edgeMargin;
        right = cam.transform.position.x + half - edgeMargin;
    }

    private Vector2 ClampToView(Vector2 p)
    {
        Camera cam = Camera.main;
        if (cam == null) return p;
        GetView(out float left, out float right);
        float top = cam.transform.position.y + cam.orthographicSize - 2.8f, bottom = cam.transform.position.y - cam.orthographicSize + 2.4f;
        return new Vector2(Mathf.Clamp(p.x, left, right), Mathf.Clamp(p.y, bottom, top));
    }

    private int lastLaugh = -1;

    private void Laugh()
    {
        if (laughSounds == null || laughSounds.Length == 0) return;
        int pick = Random.Range(0, laughSounds.Length);
        if (laughSounds.Length > 1 && pick == lastLaugh) pick = (pick + 1 + Random.Range(0, laughSounds.Length - 1)) % laughSounds.Length;
        lastLaugh = pick;
        Say(laughSounds[pick]);
    }

    private void Say(AudioClip clip)
    {
        if (clip != null) voice.PlayOneShot(clip, volume);
    }

    // The whole screen dips dark for a moment.
    private IEnumerator Darken(float time)
    {
        if (dark == null)
        {
            var canvas = new GameObject("Lich Darkness").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            dark = new GameObject("Dark").AddComponent<Image>();
            dark.transform.SetParent(canvas.transform, false);
            dark.rectTransform.anchorMin = Vector2.zero; dark.rectTransform.anchorMax = Vector2.one;
            dark.rectTransform.offsetMin = Vector2.zero; dark.rectTransform.offsetMax = Vector2.zero;
            dark.raycastTarget = false;
        }
        float inTime = time * 0.2f, holdTime = time * 0.3f, outTime = time * 0.5f;
        for (float t = 0f; t < inTime; t += Time.deltaTime) { dark.color = new Color(0f, 0f, 0f, darkness * t / inTime); yield return null; }
        dark.color = new Color(0f, 0f, 0f, darkness);
        yield return new WaitForSeconds(holdTime);
        for (float t = 0f; t < outTime; t += Time.deltaTime) { dark.color = new Color(0f, 0f, 0f, darkness * (1f - t / outTime)); yield return null; }
        dark.color = Color.clear;
    }

    // ---------------------------------------------------------------- the end

    protected override void OnDied()
    {
        StopAllCoroutines();
        steering = false; dashing = false; velocity = Vector2.zero;
        sprite.enabled = true; sprite.color = Color.white;
        if (dark != null) dark.color = Color.clear;
        foreach (var s in scythes) if (s != null) s.Dispel();
        foreach (var b in bolts) if (b != null) b.Burst();
        foreach (var c in circles) if (c != null) c.Dispel();
        if (musicFadeOnDefeat > 0f) MusicDirector.Silence(musicFadeOnDefeat, false);
        if (defeatDialogue != null) { StartCoroutine(Leave()); return; }
        PlayAnimation(DieAnim, true);
    }

    // Beaten but not destroyed: he hangs there, has his last words, laughs, floats off, and drops what he carried.
    private IEnumerator Leave()
    {
        FaceHero();
        PlayAnimation(IdleAnim, true);
        yield return new WaitForSeconds(lastWordsDelay);

        if (HeroAlive())
        {
            bool done = false;
            defeatDialogue.PlayCutscene(transform, () => done = true);
            while (!done) yield return null;
        }

        Laugh();
        PlayAnimation(TauntAnim, true);
        yield return new WaitForSeconds(tauntTime);

        // Up and away over whichever side of the screen is nearer.
        Camera cam = Camera.main;
        int away = cam == null || rb.position.x >= cam.transform.position.x ? 1 : -1;
        facing = away;
        PlayAnimation(FloatAnim, true);
        Vector2 heading = new Vector2(away, 0.45f).normalized;
        for (float t = 0f; t < 5f; t += Time.fixedDeltaTime)
        {
            rb.MovePosition(rb.position + heading * leaveSpeed * Mathf.Clamp01(t / 0.6f) * Time.fixedDeltaTime);
            yield return new WaitForFixedUpdate();
            if (cam != null && OffScreen(cam)) break;
        }
        sprite.enabled = false;

        // Once he's gone, what he carried falls out of the sky where he left, into the arena.
        if (dropOnDefeat != null)
        {
            yield return new WaitForSeconds(dropDelay);
            ItemPickup drop = ItemPickup.Spawn(dropOnDefeat, DropPoint(cam));
            if (!string.IsNullOrEmpty(dropSaveId)) OneTimePickup.Remember(drop, dropSaveId);
        }
        gone = true;
    }

    // Just under the top of the screen, above where he left it, kept a few units inside its sides.
    private Vector2 DropPoint(Camera cam)
    {
        if (cam == null) return hero != null ? (Vector2)hero.transform.position + Vector2.up * 6f : rb.position;
        GetView(out float left, out float right);
        float top = cam.transform.position.y + cam.orthographicSize - 2f;
        return new Vector2(Mathf.Clamp(rb.position.x, left, right), top);
    }

    private bool OffScreen(Camera cam)
    {
        Bounds drawn = sprite.bounds;
        float halfWidth = cam.orthographicSize * cam.aspect, halfHeight = cam.orthographicSize;
        Vector3 c = cam.transform.position;
        return drawn.min.x > c.x + halfWidth || drawn.max.x < c.x - halfWidth || drawn.min.y > c.y + halfHeight;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (dark != null) Destroy(dark.canvas.gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, wakeRadius);
        Gizmos.DrawWireCube(transform.position + new Vector3(sweepOffset.x, sweepOffset.y, 0f), sweepSize);
        Gizmos.DrawWireCube(transform.position + new Vector3(boltOrigin.x, boltOrigin.y, 0f), Vector3.one * 0.3f);
    }
}
