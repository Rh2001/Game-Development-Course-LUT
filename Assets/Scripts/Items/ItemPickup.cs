using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class ItemPickup : MonoBehaviour
{
    [Tooltip("The item added to the hero's inventory when this is picked up.")]
    [SerializeField] private ItemDefinition item;

    [Tooltip("How many of the item this pickup gives.")]
    [SerializeField, Min(1)] private int amount = 1;

    [Header("Dropping")]
    [Tooltip("Upward speed a dropped pickup pops out with, in units per second.")]
    [SerializeField] private float popSpeed = 8f;

    [Tooltip("Fastest sideways speed a dropped pickup pops out with. Each drop picks a random speed up to this, so several drops spread out.")]
    [SerializeField] private float popSpread = 2.5f;

    [Tooltip("How strongly a dropped pickup is pulled down, in units per second squared.")]
    [SerializeField] private float gravity = 40f;

    [Tooltip("Fastest a dropped pickup can fall, in units per second.")]
    [SerializeField] private float maxFallSpeed = 20f;

    [Tooltip("Seconds after dropping before the hero can collect it, so the pop is seen even if the hero is standing right there.")]
    [SerializeField] private float pickupDelay = 0.25f;

    [Header("Sound")]
    [Tooltip("Played when the hero collects this. One is picked at random. Leave empty for no sound.")]
    [SerializeField] private AudioClip[] pickupSounds;

    private const float Skin = 0.01f;

    private Rigidbody2D rb;
    private BoxCollider2D box;
    private Vector2 velocity;
    private bool falling;
    private bool dropped;
    private bool collected;
    private float collectableAt;
    private ContactFilter2D solidFilter;
    private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();

    public static event System.Action<HeroController, ItemDefinition, int> Collected;

    public ItemDefinition Item => item;

    public static ItemPickup Spawn(ItemPickup prefab, Vector2 position)
    {
        ItemPickup pickup = Instantiate(prefab, position, Quaternion.identity);
        pickup.Pop();
        return pickup;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        box = GetComponent<BoxCollider2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.sleepMode = RigidbodySleepMode2D.NeverSleep;
        box.isTrigger = true;
        solidFilter = new ContactFilter2D { useTriggers = false };
    }

    private void Pop()
    {
        velocity = new Vector2(Random.Range(-popSpread, popSpread), popSpeed);
        falling = true;
        dropped = true;
        collectableAt = Time.time + pickupDelay;
    }

    private void FixedUpdate()
    {
        if (!falling)
        {
            // A dropped pickup falls again if the floor under it goes away, such as a crumbling platform.
            if (!dropped || Blocked(rb.position, Vector2.down, Skin, out _)) return;
            falling = true;
            velocity = Vector2.zero;
        }

        float dt = Time.fixedDeltaTime;
        velocity.y = Mathf.Max(velocity.y - gravity * dt, -maxFallSpeed);
        Vector2 position = rb.position;

        float dx = velocity.x * dt;
        if (dx != 0f && Blocked(position, new Vector2(Mathf.Sign(dx), 0f), Mathf.Abs(dx), out float freeX))
        {
            dx = Mathf.Sign(dx) * freeX;
            velocity.x = 0f;
        }
        position.x += dx;

        float dy = velocity.y * dt;
        if (dy != 0f && Blocked(position, new Vector2(0f, Mathf.Sign(dy)), Mathf.Abs(dy), out float freeY))
        {
            dy = Mathf.Sign(dy) * freeY;
            if (velocity.y < 0f) falling = false;
            velocity.y = 0f;
        }
        position.y += dy;

        rb.MovePosition(position);
    }

    // Pickups only stop on level geometry: the hero, enemies and other pickups don't block them,
    // and one-way platforms only catch them from above.
    private bool Blocked(Vector2 position, Vector2 direction, float distance, out float free)
    {
        free = distance;
        Vector2 scale = transform.lossyScale;
        Vector2 center = position + Vector2.Scale(box.offset, scale);
        Vector2 size = new Vector2(Mathf.Abs(box.size.x * scale.x), Mathf.Abs(box.size.y * scale.y));

        bool blocked = false;
        int count = Physics2D.BoxCast(center, size, 0f, direction, solidFilter, hits, distance + Skin);
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = hits[i];
            if (hit.distance <= 0f) continue;
            if (hit.rigidbody != null && hit.rigidbody.bodyType != RigidbodyType2D.Static) continue;
            if (OneWayPlatform.IsOneWay(hit.collider) && direction.y >= 0f) continue;

            float allowed = Mathf.Max(0f, hit.distance - Skin);
            if (allowed < free)
            {
                free = allowed;
                blocked = true;
            }
        }
        return blocked;
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (collected || Time.time < collectableAt) return;

        Rigidbody2D body = other.attachedRigidbody;
        if (body == null || !body.TryGetComponent(out HeroController hero) || hero.Stats.Health.IsDead) return;

        collected = true;
        hero.Inventory.Add(item, amount);
        Collected?.Invoke(hero, item, amount);
        PlayPickupSound();
        Destroy(gameObject);
    }

    private void PlayPickupSound()
    {
        if (pickupSounds == null || pickupSounds.Length == 0) return;

        AudioClip clip = pickupSounds[Random.Range(0, pickupSounds.Length)];
        if (clip == null) return;

        var player = new GameObject("Pickup Sound").AddComponent<AudioSource>();
        player.outputAudioMixerGroup = VolumeSettings.SfxGroup;
        player.PlayOneShot(clip);
        Destroy(player.gameObject, clip.length);
    }
}
