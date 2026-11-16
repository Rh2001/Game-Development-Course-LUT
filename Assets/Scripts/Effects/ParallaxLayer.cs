using System.Linq;
using Unity.Cinemachine;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class ParallaxLayer : MonoBehaviour
{
    [Tooltip("How much this layer follows the camera, per axis. 0 = moves with the level (no parallax). 1 = stays fixed on screen (infinitely far, like a sky). 0.5 = half way. Negative values move faster than the level, for foreground layers in front of the hero. Keep Y lower than X so jumping doesn't make the background bob.")]
    [SerializeField] private Vector2 parallax = new Vector2(0.5f, 0.2f);

    [Tooltip("Repeat this sprite endlessly to the left and right so the layer never runs out while scrolling. The sprite should be at least as wide as the screen.")]
    [SerializeField] private bool repeatHorizontally = true;

    [Tooltip("Scale this layer at runtime so it always covers the camera view, whatever the screen size. It is centred on the camera when the camera is at the room's centre. With parallax below 1, it is made just big enough that its edges never show anywhere inside the room's camera bounds. The layer's own X/Y position and scale are ignored while this is on (Z is kept for draw order).")]
    [SerializeField] private bool fitToCamera;

    [Tooltip("Snap the layer to whole screen pixels relative to the camera, keeping the pixel art crisp while it scrolls. With Fit To Camera on, also rounds the scale up so every art pixel covers a whole number of screen pixels.")]
    [SerializeField] private bool snapToPixels = true;

    private SpriteRenderer source;
    private SpriteRenderer[] tiles;
    private Renderer[] renderers;
    private bool[] shownByDefault;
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

        // Includes child sprites, e.g. a layer that is just a parent for separate trees.
        renderers = GetComponentsInChildren<Renderer>(true);
        shownByDefault = renderers.Select(r => r.enabled).ToArray();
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

    // The layer sits at its authored position (or centred on the anchor, when fitting the camera) when
    // the camera is at the anchor: the room's centre, or wherever the camera started if the layer isn't
    // inside a room. It drifts by the camera's movement times the parallax factor from there.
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

        Vector2 basePosition = authoredPosition;
        if (fitToCamera && viewCamera.orthographic && source.sprite != null)
            basePosition = anchor - FitToView(viewCamera);

        Vector2 position = basePosition + Vector2.Scale(cameraPosition - anchor, parallax);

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

    // Below parallax 1 the layer drifts against the camera as it crosses the room, so on top of the view
    // it needs room for the furthest it can drift: |1 - parallax| times how far the camera can travel
    // inside the room's bounds. A repeating layer only needs half the view's width, since its side tiles
    // cover the rest. Returns the sprite's centre relative to its pivot, so the caller can centre it.
    private Vector2 FitToView(Camera viewCamera)
    {
        float viewHeight = 2f * viewCamera.orthographicSize;
        Vector2 view = new Vector2(viewHeight * viewCamera.aspect, viewHeight);
        Vector2 needed = view;

        if (room != null && room.CameraBounds != null)
        {
            Vector2 travel = Vector2.Max(Vector2.zero, (Vector2)room.CameraBounds.bounds.size - view);
            needed += new Vector2(Mathf.Abs(1f - parallax.x) * travel.x, Mathf.Abs(1f - parallax.y) * travel.y);
        }

        if (repeatHorizontally) needed.x = view.x * 0.5f;

        bool pixelArt = snapToPixels && viewCamera.pixelHeight > 0;
        if (pixelArt) needed += Vector2.one * (2f * viewHeight / viewCamera.pixelHeight);

        Bounds spriteBounds = source.sprite.bounds;
        float scale = Mathf.Max(needed.x / spriteBounds.size.x, needed.y / spriteBounds.size.y);

        if (pixelArt)
        {
            float screenPixelsPerTexel = scale * viewCamera.pixelHeight / viewHeight / source.sprite.pixelsPerUnit;
            scale *= Mathf.Ceil(screenPixelsPerTexel - 0.001f) / screenPixelsPerTexel;
        }

        transform.localScale = new Vector3(scale, scale, 1f);
        tileWidth = spriteBounds.size.x * scale;
        return spriteBounds.center * scale;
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
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null) renderers[i].enabled = show && shownByDefault[i];
        }
    }
}
