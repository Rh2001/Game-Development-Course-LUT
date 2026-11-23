using UnityEngine;

// A flying boss. Hovers until the hero comes near, then circles them erratically. Every so often it closes in
// and either lunges with its claws or rears up and breathes fire over a wide area in front of and below it.
// Flies through walls, but stays inside its room's camera bounds when it is placed inside a Room.
public class DemonBoss : Enemy
{
    private enum State { Dormant, Circling, Approach, Claw, Breath, ChargeWindup, Charge, Recover }
    private enum Attack { Claw, Breath, Charge }

    [Header("Waking")]
    [Tooltip("How close (in units) the hero has to come before the demon wakes up. Yellow circle when selected.")]
    [SerializeField] private float wakeRadius = 11f;

    [Tooltip("How far (in units) the demon bobs up and down while dormant.")]
    [SerializeField] private float dormantBob = 0.3f;

    [Header("Circling")]
    [Tooltip("Closest and furthest (in units) the demon circles from the hero. Cyan circles when selected.")]
    [SerializeField] private Vector2 orbitRadius = new Vector2(4f, 7f);

    [Tooltip("How fast it circles, in degrees per second. A new speed in this range is picked every few moments.")]
    [SerializeField] private Vector2 orbitSpeed = new Vector2(50f, 130f);

    [Tooltip("Chance, each time it changes speed, that it also reverses direction.")]
    [SerializeField, Range(0f, 1f)] private float reverseChance = 0.35f;

    [Tooltip("Seconds between speed and distance changes.")]
    [SerializeField] private Vector2 changeInterval = new Vector2(0.6f, 1.6f);

    [Tooltip("How far (in units) random wobble pushes it off the circle.")]
    [SerializeField] private float wobble = 1.2f;

    [Tooltip("Lowest the demon goes, in units above the hero's middle, so it doesn't sink into the floor.")]
    [SerializeField] private float minHeightAboveHero = 1f;

    [Tooltip("Top flying speed, in units per second.")]
    [SerializeField] private float maxSpeed = 8f;

    [Tooltip("How quickly it changes speed and direction, in units per second squared.")]
    [SerializeField] private float acceleration = 18f;

    [Tooltip("Seconds it circles before attacking. A new value in this range is picked each time.")]
    [SerializeField] private Vector2 circleTime = new Vector2(2.5f, 5f);

    [Tooltip("Chance the next attack is the fire breath instead of the claw lunge.")]
    [SerializeField, Range(0f, 1f)] private float breathChance = 0.35f;

    [Tooltip("Chance the next attack is the low ground charge. Whatever is left after the breath and charge chances goes to the claw lunge.")]
    [SerializeField, Range(0f, 1f)] private float chargeChance = 0.3f;

    [Header("Approach")]
    [Tooltip("Speed while moving into position for an attack, in units per second.")]
    [SerializeField] private float approachSpeed = 10f;

    [Tooltip("Longest it spends getting into position before attacking anyway, in seconds.")]
    [SerializeField] private float approachTimeout = 2f;

    [Header("Claw Lunge")]
    [Tooltip("Where it starts the lunge from, in units from the hero's middle (x away from the hero, y above).")]
    [SerializeField] private Vector2 clawStart = new Vector2(3f, 1f);

    [Tooltip("Damage the claws deal.")]
    [SerializeField] private int clawDamage = 10;

    [Tooltip("Speed of the lunge, in units per second.")]
    [SerializeField] private float lungeSpeed = 12f;

    [Tooltip("Length of the whole claw animation, in seconds.")]
    [SerializeField] private float clawDuration = 0.67f;

    [Tooltip("Seconds into the claw animation when it lunges and its claws hurt.")]
    [SerializeField] private Vector2 clawWindow = new Vector2(0.17f, 0.5f);

    [Tooltip("Centre of the claws' reach, in units from the demon's middle, for a demon facing right. Red box when selected.")]
    [SerializeField] private Vector2 clawOffset = new Vector2(1.5f, -0.5f);

    [Tooltip("Size of the claws' reach, in units.")]
    [SerializeField] private Vector2 clawSize = new Vector2(4f, 4.5f);

    [Header("Fire Breath")]
    [Tooltip("Where it breathes from, in units from the hero's middle (x away from the hero, y above).")]
    [SerializeField] private Vector2 breathStart = new Vector2(5f, 2.5f);

    [Tooltip("Damage each time the fire catches the hero. The hero's own invincibility after a hit spaces these out.")]
    [SerializeField] private int breathDamage = 8;

    [Tooltip("Length of the whole breath animation, in seconds.")]
    [SerializeField] private float breathDuration = 1.8f;

    [Tooltip("Seconds into the breath animation when the fire starts and stops.")]
    [SerializeField] private Vector2 breathWindow = new Vector2(0.7f, 1.7f);

    [Tooltip("Centre of the fire's area, in units from the demon's middle, for a demon facing right. Orange box when selected.")]
    [SerializeField] private Vector2 breathOffset = new Vector2(4.8f, -0.6f);

    [Tooltip("Size of the fire's area, in units. This is the large area of effect: bigger than the drawn flames.")]
    [SerializeField] private Vector2 breathSize = new Vector2(8.5f, 6f);

    [Header("Boss Sounds")]
    [Tooltip("Looped for as long as the demon is alive, e.g. wings flapping. Leave empty for silence.")]
    [SerializeField] private AudioClip wingFlapSound;

    [Tooltip("Volume of the wing flap loop.")]
    [SerializeField, Range(0f, 1f)] private float wingFlapVolume = 0.6f;

    [Tooltip("Played when the fire starts coming out. One is picked at random if there are several.")]
    [SerializeField] private AudioClip[] fireBreathSounds;

    [Tooltip("Volume of the fire breath sound.")]
    [SerializeField, Range(0f, 1f)] private float fireBreathVolume = 1f;

    [Header("Ground Charge")]
    [Tooltip("How far to the side of the hero (in units) it lines up before charging.")]
    [SerializeField] private float chargeDistance = 9f;

    [Tooltip("Height of the demon's middle above the floor while it hovers low and charges, in units. Its cloak should just clear the ground.")]
    [SerializeField] private float chargeHoverHeight = 2.6f;

    [Tooltip("Seconds it hovers in place, flashing, before it charges. This is the player's warning.")]
    [SerializeField] private float chargeWindup = 0.8f;

    [Tooltip("Colour it pulses while winding up the charge.")]
    [SerializeField] private Color chargeWarningColor = new Color(1f, 0.45f, 0.45f);

    [Tooltip("Speed of the charge, in units per second.")]
    [SerializeField] private float chargeSpeed = 14f;

    [Tooltip("How far past its starting point the charge carries it, in units. Twice the line-up distance takes it out the other side of the hero.")]
    [SerializeField] private float chargeTravel = 18f;

    [Tooltip("Damage the charge deals.")]
    [SerializeField] private int chargeDamage = 12;

    [Tooltip("Centre of the area that hurts during the charge, in units from the demon's middle, for a demon facing right. Only its lower body hurts, so the hero can jump over it. Magenta box when selected.")]
    [SerializeField] private Vector2 chargeOffset = new Vector2(0.5f, -1.6f);

    [Tooltip("Size of the area that hurts during the charge, in units. Keep it low (about 2 tall) so a jump clears it.")]
    [SerializeField] private Vector2 chargeSize = new Vector2(3f, 2f);

    [Header("Recover")]
    [Tooltip("Seconds it drifts after an attack before circling again.")]
    [SerializeField] private float recoverTime = 0.7f;

    [Header("Death")]
    [Tooltip("Frames of the flame burst that engulfs the demon when it dies. Filled in by Tools > Enemies > Build Demon Boss Assets.")]
    [SerializeField] private Sprite[] deathFlameFrames;

    [Tooltip("Seconds the demon burns before it shatters.")]
    [SerializeField] private float burnTime = 1.4f;

    [Tooltip("Seconds the music takes to fade away to silence once the demon is defeated. Walking into another room brings that room's music back. 0 leaves the music playing.")]
    [SerializeField, Min(0f)] private float musicFadeOnDefeat = 5f;

    [Tooltip("How many flame bursts cover the demon while it burns. They come faster towards the end.")]
    [SerializeField] private int flameBursts = 16;

    [Tooltip("Frames per second of each flame burst.")]
    [SerializeField] private float flameFramesPerSecond = 14f;

    [Tooltip("Area over the demon's middle the flames appear in, in units.")]
    [SerializeField] private Vector2 flameArea = new Vector2(4.5f, 5f);

    [Tooltip("Colour the demon heats up to while burning, and the colour of its shards.")]
    [SerializeField] private Color burnColor = new Color(0.55f, 1f, 1f);

    [Tooltip("How far (in units) the demon shakes while burning.")]
    [SerializeField] private float burnShake = 0.12f;

    [Tooltip("How many columns and rows of shards it breaks into.")]
    [SerializeField] private Vector2Int shards = new Vector2Int(8, 8);

    [Tooltip("How hard the shards fly apart, in units per second.")]
    [SerializeField] private float shatterForce = 9f;

    [Tooltip("Seconds the shards fly before they have faded away.")]
    [SerializeField] private float shardLifetime = 1.3f;

    private static readonly int IdleAnim = Animator.StringToHash("Idle");
    private static readonly int ClawAnim = Animator.StringToHash("Claw");
    private static readonly int BreathAnim = Animator.StringToHash("Breath");

    private const float RoomMargin = 2.5f;
    private const float HeroMiddle = 1.3f;
    private const float WingFadeTime = 0.5f;

    private State state;
    private float stateTimer;
    private float stateLength;
    private Vector2 velocity;
    private Vector2 home;
    private Room room;

    private float orbitAngle;
    private float orbitDirection = 1f;
    private float currentOrbitSpeed;
    private float currentRadius;
    private float targetRadius;
    private float nextChange;
    private float noiseSeed;
    private Attack nextAttack;
    private float heroFloorY;
    private Vector2 chargeLine;
    private float chargeStartX;
    private bool attackLanded;
    private bool fireSoundPlayed;
    private AudioSource wingSource;
    private AudioSource effectSource;
    private readonly Collider2D[] attackHits = new Collider2D[8];

    protected override bool Staggers => false;

    protected override bool StaysDefeated => true;

    // During the charge only the low charge area hurts, otherwise its tall body couldn't be jumped over.
    protected override bool DealsContactDamage => state != State.ChargeWindup && state != State.Charge;

    // Stays until the burn and shatter have finished, plus a moment for the last shards.
    protected override float CorpseTime => Mathf.Max(base.CorpseTime, burnTime + 0.3f);

    protected override void Start()
    {
        base.Start();
        home = rb.position;
        room = GetComponentInParent<Room>();
        heroFloorY = hero != null ? hero.transform.position.y : rb.position.y - chargeHoverHeight;
        noiseSeed = Random.value * 100f;
        currentRadius = targetRadius = (orbitRadius.x + orbitRadius.y) * 0.5f;

        effectSource = CreateAudioSource();
        wingSource = CreateAudioSource();
        if (wingFlapSound != null)
        {
            wingSource.clip = wingFlapSound;
            wingSource.loop = true;
            wingSource.volume = HeroInMyRoom() ? wingFlapVolume : 0f;
            wingSource.Play();
        }

        EnterState(State.Dormant);
    }

    private AudioSource CreateAudioSource()
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.outputAudioMixerGroup = VolumeSettings.SfxGroup;
        return source;
    }

    protected override void OnDied()
    {
        if (wingSource != null) wingSource.Stop();
        if (musicFadeOnDefeat > 0f) MusicDirector.Silence(musicFadeOnDefeat, false);
        StartCoroutine(BurnAndShatter());
    }

    // Flames pop up all over the demon, faster and faster, while it heats up and shakes; then it breaks apart.
    private System.Collections.IEnumerator BurnAndShatter()
    {
        if (animator != null) animator.speed = 0f;
        Vector3 rest = sprite.transform.localPosition;
        Color startColor = sprite.color;
        bool hasFlames = deathFlameFrames != null && deathFlameFrames.Length > 0;
        float nextFlame = 0f;
        int spawned = 0;

        for (float t = 0f; t < burnTime; t += Time.deltaTime)
        {
            float progress = t / burnTime;
            sprite.color = Color.Lerp(startColor, burnColor, progress);
            sprite.transform.localPosition = rest + (Vector3)(Random.insideUnitCircle * burnShake * progress);

            if (hasFlames && spawned < flameBursts && t >= nextFlame)
            {
                SpawnFlame(1f + 0.4f * progress);
                spawned++;
                // Gaps shrink as the fire takes hold, so the bursts pile up and cover the body.
                float remaining = Mathf.Max(1, flameBursts - spawned);
                nextFlame = t + (burnTime - t) / remaining * Mathf.Lerp(1.6f, 0.6f, progress);
            }
            yield return null;
        }

        sprite.transform.localPosition = rest;
        SpriteShatter.Spawn(sprite, Mathf.Max(1, shards.x), Mathf.Max(1, shards.y), shatterForce, shardLifetime, 14f, burnColor);
        sprite.enabled = false;

        if (hasFlames)
        {
            for (int i = 0; i < 5; i++) SpawnFlame(1.5f);
        }
    }

    private void SpawnFlame(float scale)
    {
        Vector2 middle = sprite.bounds.center;
        var offset = new Vector2(Random.Range(-0.5f, 0.5f) * flameArea.x, Random.Range(-0.5f, 0.5f) * flameArea.y);
        SpriteBurst.Spawn(deathFlameFrames, flameFramesPerSecond, middle + offset, scale * Random.Range(0.8f, 1.2f),
            Random.value < 0.5f, sprite.sortingLayerName, sprite.sortingOrder + 1);
    }

    private void PlayFireBreathSound()
    {
        if (fireBreathSounds == null || fireBreathSounds.Length == 0) return;

        AudioClip clip = fireBreathSounds[Random.Range(0, fireBreathSounds.Length)];
        if (clip != null) effectSource.PlayOneShot(clip, fireBreathVolume);
    }

    // Without a room, the demon can always be heard and woken; inside one, only while the hero is in it too.
    private bool HeroInMyRoom()
    {
        return room == null || Room.Current == room;
    }

    private void FadeWings()
    {
        if (wingSource == null || wingSource.clip == null) return;

        float target = HeroInMyRoom() ? wingFlapVolume : 0f;
        wingSource.volume = Mathf.MoveTowards(wingSource.volume, target, wingFlapVolume * Time.unscaledDeltaTime / WingFadeTime);
    }

    private void Update()
    {
        if (IsDead) return;
        stateTimer += Time.deltaTime;
        FadeWings();
        if (HeroAlive() && hero.IsGrounded) heroFloorY = hero.transform.position.y;

        switch (state)
        {
            case State.Dormant:
                if (HeroAlive() && HeroInMyRoom() && DistanceToHero() <= wakeRadius) Wake();
                break;
            case State.Circling:
                FaceHero();
                if (stateTimer >= stateLength && HeroAlive()) EnterState(State.Approach);
                break;
            case State.Approach:
                FaceHero();
                if (Vector2.Distance(rb.position, AttackPosition()) < 0.6f || stateTimer >= approachTimeout)
                {
                    EnterState(nextAttack == Attack.Breath ? State.Breath
                        : nextAttack == Attack.Charge ? State.ChargeWindup
                        : State.Claw);
                }
                break;
            case State.ChargeWindup:
                FaceHero();
                float pulse = 0.5f + 0.5f * Mathf.Sin(stateTimer * 30f);
                sprite.color = Color.Lerp(Color.white, chargeWarningColor, pulse);
                if (stateTimer >= chargeWindup) EnterState(State.Charge);
                break;
            case State.Charge:
                HitHero(chargeOffset, chargeSize, chargeDamage);
                break;
            case State.Claw:
                if (!attackLanded && stateTimer >= clawWindow.x && stateTimer <= clawWindow.y)
                    attackLanded = HitHero(clawOffset, clawSize, clawDamage);
                if (stateTimer >= clawDuration) EnterState(State.Recover);
                break;
            case State.Breath:
                if (!fireSoundPlayed && stateTimer >= breathWindow.x)
                {
                    fireSoundPlayed = true;
                    PlayFireBreathSound();
                }
                if (stateTimer >= breathWindow.x && stateTimer <= breathWindow.y)
                    HitHero(breathOffset, breathSize, breathDamage);
                if (stateTimer >= breathDuration) EnterState(State.Recover);
                break;
            case State.Recover:
                if (stateTimer >= recoverTime) EnterState(State.Circling);
                break;
        }
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (IsDead) return;

        float dt = Time.fixedDeltaTime;
        Vector2 desired = Vector2.zero;
        float speedLimit = maxSpeed;

        switch (state)
        {
            case State.Dormant:
                Vector2 bobTarget = home + Vector2.up * Mathf.Sin(Time.time * 2f) * dormantBob;
                desired = (bobTarget - rb.position) * 4f;
                break;
            case State.Circling:
                desired = (OrbitPoint(dt) - rb.position) * 3f;
                break;
            case State.Approach:
                desired = (AttackPosition() - rb.position) * 4f;
                speedLimit = approachSpeed;
                break;
            case State.Claw:
                if (stateTimer >= clawWindow.x && stateTimer <= clawWindow.y)
                {
                    velocity = new Vector2(facing * lungeSpeed, 0f);
                    MoveBy(velocity * dt);
                    return;
                }
                break;
            case State.ChargeWindup:
                desired = (chargeLine - rb.position) * 6f;
                break;
            case State.Charge:
                ChargeForward(dt);
                return;
        }

        desired = Vector2.ClampMagnitude(desired, speedLimit);
        velocity = Vector2.MoveTowards(velocity, desired, acceleration * dt);
        MoveBy(velocity * dt);
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        health.Damaged += WakeWhenHit;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        health.Damaged -= WakeWhenHit;
    }

    private void WakeWhenHit(Vector2 source)
    {
        if (state == State.Dormant && !IsDead) Wake();
    }

    private void Wake()
    {
        WakeUp();
        orbitAngle = Mathf.Atan2(rb.position.y - HeroCenter().y, rb.position.x - HeroCenter().x) * Mathf.Rad2Deg;
        EnterState(State.Circling);
    }

    private void EnterState(State next)
    {
        state = next;
        stateTimer = 0f;

        switch (next)
        {
            case State.Dormant:
            case State.Circling:
            case State.Approach:
            case State.Recover:
                PlayAnimation(IdleAnim);
                if (next == State.Recover) sprite.color = Color.white;
                if (next == State.Circling)
                {
                    stateLength = Random.Range(circleTime.x, circleTime.y);
                    float roll = Random.value;
                    nextAttack = roll < breathChance ? Attack.Breath
                        : roll < breathChance + chargeChance ? Attack.Charge
                        : Attack.Claw;
                }
                break;
            case State.ChargeWindup:
                FaceHero();
                velocity = Vector2.zero;
                chargeLine = AttackPosition();
                break;
            case State.Charge:
                sprite.color = Color.white;
                chargeStartX = rb.position.x;
                velocity = new Vector2(facing * chargeSpeed, 0f);
                break;
            case State.Claw:
                FaceHero();
                attackLanded = false;
                velocity = Vector2.zero;
                PlayAnimation(ClawAnim, true);
                break;
            case State.Breath:
                FaceHero();
                velocity = Vector2.zero;
                fireSoundPlayed = false;
                PlayAnimation(BreathAnim, true);
                break;
        }
    }

    // A point on a wobbly, ever-changing circle around the hero, kept above them and inside the room.
    private Vector2 OrbitPoint(float dt)
    {
        if (Time.time >= nextChange)
        {
            nextChange = Time.time + Random.Range(changeInterval.x, changeInterval.y);
            currentOrbitSpeed = Random.Range(orbitSpeed.x, orbitSpeed.y);
            targetRadius = Random.Range(orbitRadius.x, orbitRadius.y);
            if (Random.value < reverseChance) orbitDirection = -orbitDirection;
        }

        orbitAngle += currentOrbitSpeed * orbitDirection * dt;
        currentRadius = Mathf.MoveTowards(currentRadius, targetRadius, 3f * dt);

        float radians = orbitAngle * Mathf.Deg2Rad;
        var noise = new Vector2(
            Mathf.PerlinNoise(Time.time * 0.8f, noiseSeed) - 0.5f,
            Mathf.PerlinNoise(noiseSeed, Time.time * 0.8f) - 0.5f) * (2f * wobble);

        Vector2 center = HeroCenter();
        Vector2 point = center + new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * currentRadius + noise;
        point.y = Mathf.Max(point.y, center.y + minHeightAboveHero);
        return KeepInRoom(point);
    }

    // Stays on whichever side of the hero it is already on, so it doesn't fly through them to get there.
    // The charge lines up low, just above the floor the hero last stood on.
    private Vector2 AttackPosition()
    {
        Vector2 center = HeroCenter();
        float side = rb.position.x >= center.x ? 1f : -1f;
        if (nextAttack == Attack.Charge)
            return KeepInRoom(new Vector2(center.x + chargeDistance * side, heroFloorY + chargeHoverHeight));

        Vector2 offset = nextAttack == Attack.Breath ? breathStart : clawStart;
        return KeepInRoom(center + new Vector2(offset.x * side, offset.y));
    }

    // Flat out along the ground line until it has gone far enough or the room's edge stops it.
    private void ChargeForward(float dt)
    {
        Vector2 before = rb.position;
        Vector2 next = KeepInRoom(new Vector2(before.x + facing * chargeSpeed * dt, chargeLine.y));
        rb.MovePosition(next);

        bool farEnough = Mathf.Abs(next.x - chargeStartX) >= chargeTravel;
        bool blocked = Mathf.Abs(next.x - before.x) < chargeSpeed * dt * 0.25f;
        if (farEnough || blocked)
        {
            velocity = new Vector2(facing * chargeSpeed * 0.3f, 0f);
            EnterState(State.Recover);
        }
    }

    private Vector2 HeroCenter()
    {
        return HeroAlive() ? (Vector2)hero.transform.position + Vector2.up * HeroMiddle : rb.position;
    }

    private Vector2 KeepInRoom(Vector2 point)
    {
        if (room == null || room.CameraBounds == null) return point;

        Bounds bounds = room.CameraBounds.bounds;
        point.x = Mathf.Clamp(point.x, bounds.min.x + RoomMargin, Mathf.Max(bounds.min.x + RoomMargin, bounds.max.x - RoomMargin));
        point.y = Mathf.Clamp(point.y, bounds.min.y + RoomMargin, Mathf.Max(bounds.min.y + RoomMargin, bounds.max.y - RoomMargin));
        return point;
    }

    private void MoveBy(Vector2 delta)
    {
        rb.MovePosition(KeepInRoom(rb.position + delta));
    }

    private bool HitHero(Vector2 offset, Vector2 size, int damage)
    {
        if (!HeroAlive()) return false;

        Vector2 center = rb.position + new Vector2(offset.x * facing, offset.y);
        var filter = new ContactFilter2D { useTriggers = true };
        int count = Physics2D.OverlapBox(center, size, 0f, filter, attackHits);
        for (int i = 0; i < count; i++)
        {
            Rigidbody2D other = attackHits[i].attachedRigidbody;
            if (other == null || other.gameObject != hero.gameObject) continue;

            heroHealth.TakeDamage(damage, rb.position, Health.OverlapCenter(new Bounds(center, size), attackHits[i].bounds));
            return true;
        }
        return false;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 position = transform.position;
        int side = Application.isPlaying ? facing : -1;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(position, wakeRadius);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(position, orbitRadius.x);
        Gizmos.DrawWireSphere(position, orbitRadius.y);
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(position + new Vector3(clawOffset.x * side, clawOffset.y), clawSize);
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireCube(position + new Vector3(breathOffset.x * side, breathOffset.y), breathSize);
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireCube(position + new Vector3(chargeOffset.x * side, chargeOffset.y), chargeSize);
    }
}
