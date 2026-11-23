using System.Collections.Generic;
using UnityEngine;

// A wizard that stands its ground and throws fireballs at the hero whenever it can see them. Each cast plays
// the Fire animation; the fireball leaves its hand partway through, aimed at where the hero is at that moment.
// A hit before the fireball is thrown interrupts the cast.
public class Wizard : Enemy
{
    private enum State { Idle, Casting }

    [Header("Sight")]
    [Tooltip("How close the hero has to be for the wizard to start casting, in units. Yellow circle when selected.")]
    [SerializeField, Min(0f)] private float sightRange = 12f;

    [Tooltip("Only cast when no wall or floor is between the wizard and the hero.")]
    [SerializeField] private bool needsLineOfSight = true;

    [Header("Casting")]
    [Tooltip("The fireball it throws.")]
    [SerializeField] private Fireball fireballPrefab;

    [Tooltip("Seconds the whole Fire animation lasts.")]
    [SerializeField, Min(0.1f)] private float castTime = 1f;

    [Tooltip("Seconds into the cast when the fireball leaves the wizard's hand.")]
    [SerializeField, Min(0f)] private float releaseTime = 0.6f;

    [Tooltip("Seconds between the end of one cast and the start of the next.")]
    [SerializeField, Min(0f)] private float castInterval = 1.6f;

    [Tooltip("Speed of the fireball, in units per second. The hero runs at about 9.")]
    [SerializeField, Min(0.1f)] private float fireballSpeed = 7f;

    [Tooltip("Where the fireball appears, relative to the wizard's feet, in units. X is in front of it, Y is up. Orange dot when selected.")]
    [SerializeField] private Vector2 handOffset = new Vector2(1.1f, 2f);

    [Tooltip("Height above the hero's feet the fireball is aimed at, in units. The hero is about 2.6 units tall.")]
    [SerializeField] private float aimHeight = 1.2f;

    [Header("Cast Sound")]
    [Tooltip("Played when the wizard starts a cast. It's cut short if a hit interrupts the cast before the fireball is thrown.")]
    [SerializeField] private AudioClip castSound;

    [Tooltip("Volume of the cast sound.")]
    [SerializeField, Range(0f, 1f)] private float castVolume = 0.8f;

    [Tooltip("Seconds after the cast starts before the sound plays, to line its loudest part up with the throw.")]
    [SerializeField, Min(0f)] private float castSoundDelay;

    private static readonly int IdleAnim = Animator.StringToHash("Idle");
    private static readonly int FireAnim = Animator.StringToHash("Fire");
    private static readonly int DeathAnim = Animator.StringToHash("Death");

    private readonly List<RaycastHit2D> sightHits = new List<RaycastHit2D>();
    private ContactFilter2D sightFilter;

    private State state;
    private float castTimer;
    private float readyTime;
    private bool thrown;
    private float hurtUntil;
    private AudioSource castSource;

    protected override void Start()
    {
        base.Start();
        castSource = gameObject.AddComponent<AudioSource>();
        castSource.playOnAwake = false;
        castSource.outputAudioMixerGroup = VolumeSettings.SfxGroup;
        sightFilter = new ContactFilter2D { useTriggers = false };
        readyTime = Time.time + 0.5f;
        PlayAnimation(IdleAnim);
    }

    private void Update()
    {
        if (IsDead) return;

        if (state == State.Idle)
        {
            if (HeroAlive() && DistanceToHero() <= sightRange) FaceHero();
            if (Time.time >= readyTime && CanSeeHero()) StartCast();
            return;
        }

        castTimer += Time.deltaTime;
        if (!thrown && castTimer >= releaseTime) Throw();
        if (castTimer >= castTime) EndCast();
    }

    // Stands its ground, except while a hit is knocking it back.
    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (!IsDead && grounded && Time.time >= hurtUntil) SetHorizontalSpeed(0f);
    }

    private bool CanSeeHero()
    {
        if (!HeroAlive() || DistanceToHero() > sightRange) return false;
        if (!needsLineOfSight) return true;

        int count = Physics2D.Linecast(HandPosition(), AimPoint(), sightFilter, sightHits);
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

    private Vector2 HandPosition() => (Vector2)transform.position + new Vector2(handOffset.x * facing, handOffset.y);
    private Vector2 AimPoint() => (Vector2)hero.transform.position + Vector2.up * aimHeight;

    private void StartCast()
    {
        state = State.Casting;
        castTimer = 0f;
        thrown = false;
        FaceHero();
        PlayAnimation(FireAnim, true);
        WakeUp();

        if (castSound == null) return;
        castSource.clip = castSound;
        castSource.volume = castVolume;
        castSource.PlayDelayed(castSoundDelay);
    }

    // Aimed at the hero when it leaves the hand. A hero behind the wizard by then gets a fireball straight ahead.
    private void Throw()
    {
        thrown = true;
        if (fireballPrefab == null) return;

        Vector2 from = HandPosition();
        Vector2 direction = HeroAlive() ? (AimPoint() - from).normalized : new Vector2(facing, 0f);
        if (direction.x * facing <= 0f) direction = new Vector2(facing, 0f);
        Fireball.Launch(fireballPrefab, from, direction * fireballSpeed, transform, GroundUnderFeet());
    }

    // Whatever the wizard is standing on, so its fireballs can fly down past the edge of its own ledge.
    private List<Collider2D> GroundUnderFeet()
    {
        var ground = new List<Collider2D>();
        int count = body.Cast(Vector2.down, sightFilter, sightHits, 0.1f);
        for (int i = 0; i < count; i++)
        {
            Rigidbody2D other = sightHits[i].rigidbody;
            if (other != null && other.bodyType == RigidbodyType2D.Dynamic) continue;
            if (!ground.Contains(sightHits[i].collider)) ground.Add(sightHits[i].collider);
        }
        return ground;
    }

    private void EndCast()
    {
        state = State.Idle;
        readyTime = Time.time + castInterval;
        PlayAnimation(IdleAnim);
    }

    // The wizard bursts into flames and burns away. The body stays for Corpse Time so the animation can finish.
    protected override void OnDied()
    {
        if (!thrown && castSource != null) castSource.Stop();
        state = State.Idle;
        PlayAnimation(DeathAnim, true);
    }

    protected override void OnHurt()
    {
        hurtUntil = Time.time + hurtStunTime;
        if (state == State.Casting && !thrown)
        {
            castSource.Stop();
            EndCast();
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, sightRange);
        Gizmos.color = new Color(1f, 0.5f, 0.1f);
        Gizmos.DrawSphere(HandPosition(), 0.12f);
    }
}
