using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(BoxCollider2D))]
public class RoomTransition : MonoBehaviour
{
    public enum ExitDirection { Auto, Any, Left, Right, Up, Down }

    [Tooltip("Where the hero appears in the next room. With Keep Momentum off, they also face the spawn point's direction.")]
    [SerializeField] private SpawnPoint destination;

    [Tooltip("The room the hero is moving into. Its camera bounds become active.")]
    [SerializeField] private Room destinationRoom;

    [Tooltip("Which way the hero must be moving for this exit to fire. Auto picks the side of the room this exit sits on. Any fires regardless of direction.")]
    [SerializeField] private ExitDirection direction = ExitDirection.Auto;

    [Tooltip("How fast (units per second) the hero must be moving in the exit's direction for it to fire.")]
    [SerializeField] private float minExitSpeed = 0.1f;

    [Tooltip("Seconds for each half of the fade (out, then in).")]
    [SerializeField] private float fadeDuration = 0.3f;

    [Tooltip("Keep the hero moving through the transition so running or falling carries into the next room. Off makes the hero arrive standing still, facing the spawn point's direction, with control returning after the fade.")]
    [SerializeField] private bool keepMomentum = true;

    [Tooltip("Called when the hero goes through this exit, e.g. for a door sound.")]
    [SerializeField] private UnityEvent onTransition;

    private static readonly System.Collections.Generic.List<Collider2D> arrivalOverlaps = new System.Collections.Generic.List<Collider2D>();

    private Vector2 exitVector;
    private bool armed = true;

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void Start()
    {
        exitVector = ResolveDirection();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!ScreenFader.IsBusy && IsHero(other, out HeroController hero))
            TryTravel(hero, other.attachedRigidbody);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (!ScreenFader.IsBusy && IsHero(other, out HeroController hero))
            TryTravel(hero, other.attachedRigidbody);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (IsHero(other, out _)) armed = true;
    }

    private static bool IsHero(Collider2D other, out HeroController hero)
    {
        hero = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<HeroController>() : null;
        return hero != null;
    }

    private void TryTravel(HeroController hero, Rigidbody2D body)
    {
        if (!armed || destination == null) return;
        if (exitVector != Vector2.zero && Vector2.Dot(body.linearVelocity, exitVector) <= minExitSpeed) return;

        Travel(hero);
    }

    private void Travel(HeroController hero)
    {
        Room leaving = Room.Current;
        bool hadInput = hero.InputEnabled;

        bool started = ScreenFader.FadeAndRun(
            whileBlack: () =>
            {
                if (leaving != null && leaving != destinationRoom) leaving.Leave();

                if (keepMomentum)
                    hero.PlaceAt(ArrivalPosition(hero), hero.Facing, keepVelocity: true);
                else
                    hero.PlaceAt(destination.transform.position, destination.Facing);

                DisarmExitsUnder(hero);
                if (destinationRoom != null) destinationRoom.Enter();
            },
            onComplete: () =>
            {
                if (!keepMomentum && hadInput) hero.SetInputEnabled(true);
            },
            duration: fadeDuration);

        if (!started) return;

        if (!keepMomentum) hero.SetInputEnabled(false);
        onTransition?.Invoke();
    }

    // An exit the hero lands on top of stays disarmed until they step back out of it,
    // so a spawn placed next to an exit can never bounce the hero straight back.
    private static void DisarmExitsUnder(HeroController hero)
    {
        Physics2D.SyncTransforms();

        var filter = new ContactFilter2D { useTriggers = true };
        int count = hero.GetComponent<Collider2D>().Overlap(filter, arrivalOverlaps);
        for (int i = 0; i < count; i++)
        {
            if (arrivalOverlaps[i].TryGetComponent(out RoomTransition exit))
                exit.armed = false;
        }
    }

    // Keeps where the hero was inside the doorway: height above the exit's floor for side exits,
    // or sideways position for up/down exits, so a jump or fall carries on in the next room.
    private Vector2 ArrivalPosition(HeroController hero)
    {
        Vector2 arrival = destination.transform.position;
        Vector2 heroPosition = hero.transform.position;
        Bounds doorway = GetComponent<Collider2D>().bounds;

        if (exitVector.y != 0f)
            arrival.x += Mathf.Clamp(heroPosition.x - doorway.center.x, -doorway.extents.x, doorway.extents.x);
        else
            arrival.y += Mathf.Clamp(heroPosition.y - doorway.min.y, 0f, doorway.size.y);

        return arrival;
    }

    private Vector2 ResolveDirection()
    {
        switch (direction)
        {
            case ExitDirection.Left: return Vector2.left;
            case ExitDirection.Right: return Vector2.right;
            case ExitDirection.Up: return Vector2.up;
            case ExitDirection.Down: return Vector2.down;
            case ExitDirection.Any: return Vector2.zero;
            default: return DirectionFromRoomEdge();
        }
    }

    // Finds the room this exit belongs to (the one whose bounds it is inside or closest to)
    // and points the exit at whichever edge of that room it is nearest.
    private Vector2 DirectionFromRoomEdge()
    {
        Vector2 position = GetComponent<Collider2D>().bounds.center;
        Collider2D closestBounds = null;
        float closestDistance = float.MaxValue;

        foreach (Room room in FindObjectsByType<Room>(FindObjectsSortMode.None))
        {
            if (room.CameraBounds == null || room == destinationRoom) continue;

            float distance = Vector2.Distance(room.CameraBounds.ClosestPoint(position), position);
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestBounds = room.CameraBounds;
            }
        }

        if (closestBounds == null) return Vector2.zero;

        Bounds bounds = closestBounds.bounds;
        float left = position.x - bounds.min.x;
        float right = bounds.max.x - position.x;
        float down = position.y - bounds.min.y;
        float up = bounds.max.y - position.y;

        float nearest = Mathf.Min(Mathf.Min(left, right), Mathf.Min(down, up));
        if (nearest == right) return Vector2.right;
        if (nearest == left) return Vector2.left;
        if (nearest == up) return Vector2.up;
        return Vector2.down;
    }

    private void OnDrawGizmos()
    {
        if (destination == null) return;

        Gizmos.color = Color.magenta;
        Gizmos.DrawLine(transform.position, destination.transform.position);
    }

    private void OnDrawGizmosSelected()
    {
        Vector2 arrow = Application.isPlaying ? exitVector : ResolveDirection();
        if (arrow == Vector2.zero) return;

        Vector3 start = GetComponent<Collider2D>().bounds.center;
        Vector3 end = start + (Vector3)arrow * 1.5f;
        Vector3 side = new Vector3(-arrow.y, arrow.x) * 0.4f;

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(start, end);
        Gizmos.DrawLine(end, end - (Vector3)arrow * 0.5f + side);
        Gizmos.DrawLine(end, end - (Vector3)arrow * 0.5f - side);
    }
}
