using Unity.Cinemachine;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class ParallaxLayer : MonoBehaviour
{
    [Tooltip("How much this layer follows the camera, per axis. 0 = moves with the level (no parallax). 1 = stays fixed on screen (infinitely far, like a sky). 0.5 = half way. Negative values move faster than the level, for foreground layers in front of the hero. Keep Y lower than X so jumping doesn't make the background bob.")]
    [SerializeField] private Vector2 parallax = new Vector2(0.5f, 0.2f);

    [Tooltip("Repeat this sprite endlessly to the left and right so the layer never runs out while scrolling. The sprite should be at least as wide as the screen.")]
    [SerializeField] private bool repeatHorizontally = true;

    [Tooltip("Snap the layer to whole screen pixels relative to the camera, keeping the pixel art crisp while it scrolls.")]
    [SerializeField] private bool snapToPixels = true;

    private SpriteRenderer source;
    private SpriteRenderer[] tiles;
    private Room room;
    private Vector3 authoredPosition;
    private Vector2 anchor;
    private bool hasAnchor;
    private float tileWidth;
    private bool visible = true;
    private bool useLateUpdate;

    private void Awake()
    {
        source = GetComponent<SpriteRenderer>();
        room = GetComponentInParent<Room>();
        authoredPosition = transform.position;
        tiles = repeatHorizontally ? CreateTiles() : new[] { source };
    }

    private void OnEnable()
    {
        CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated);
    }

    private void OnDisable()
    {
        CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated);
    }

    private void Start()
    {
        if (room != null && room.CameraBounds != null)
        {
            anchor = room.CameraBounds.bounds.center;
            hasAnchor = true;
        }

        useLateUpdate = FindFirstObjectByType<CinemachineBrain>() == null;
    }

    private void LateUpdate()
    {
        if (useLateUpdate && Camera.main != null) Apply(Camera.main);
    }

    private void OnCameraUpdated(CinemachineBrain brain)
    {
        if (brain.OutputCamera != null) Apply(brain.OutputCamera);
    }

    // The layer sits at its authored position when the camera is at the anchor (the room's centre,
    // or wherever the camera started if the layer isn't inside a room) and drifts by the camera's
    // movement times the parallax factor from there.
    private void Apply(Camera viewCamera)
    {
        if (room != null) SetVisible(Room.Current == room);
        if (!visible) return;

        Vector2 cameraPosition = viewCamera.transform.position;
        if (!hasAnchor)
        {
            anchor = cameraPosition;
            hasAnchor = true;
        }

        Vector2 position = (Vector2)authoredPosition + Vector2.Scale(cameraPosition - anchor, parallax);

        if (repeatHorizontally && tileWidth > 0f)
            position.x += Mathf.Round((cameraPosition.x - position.x) / tileWidth) * tileWidth;

        if (snapToPixels && viewCamera.orthographic && viewCamera.pixelHeight > 0)
        {
            float screenPixel = 2f * viewCamera.orthographicSize / viewCamera.pixelHeight;
            Vector2 fromCamera = position - cameraPosition;
            fromCamera.x = Mathf.Round(fromCamera.x / screenPixel) * screenPixel;
            fromCamera.y = Mathf.Round(fromCamera.y / screenPixel) * screenPixel;
            position = cameraPosition + fromCamera;
        }

        transform.position = new Vector3(position.x, position.y, authoredPosition.z);
    }

    private SpriteRenderer[] CreateTiles()
    {
        tileWidth = source.bounds.size.x;
        float localWidth = source.localBounds.size.x;

        return new[]
        {
            source,
            CreateTile("Tile Left", -localWidth),
            CreateTile("Tile Right", localWidth),
        };
    }

    private SpriteRenderer CreateTile(string tileName, float localX)
    {
        var tile = new GameObject(tileName).AddComponent<SpriteRenderer>();
        tile.transform.SetParent(transform, false);
        tile.transform.localPosition = new Vector3(localX, 0f, 0f);

        tile.sprite = source.sprite;
        tile.sharedMaterial = source.sharedMaterial;
        tile.color = source.color;
        tile.flipX = source.flipX;
        tile.flipY = source.flipY;
        tile.drawMode = source.drawMode;
        if (source.drawMode != SpriteDrawMode.Simple) tile.size = source.size;
        tile.sortingLayerID = source.sortingLayerID;
        tile.sortingOrder = source.sortingOrder;
        return tile;
    }

    private void SetVisible(bool show)
    {
        if (visible == show) return;

        visible = show;
        foreach (SpriteRenderer tile in tiles) tile.enabled = show;
    }
}
