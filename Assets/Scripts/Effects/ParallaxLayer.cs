using System.Linq;
using Unity.Cinemachine;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class ParallaxLayer : MonoBehaviour
{
    [Tooltip("How much this layer follows the camera, per axis. 0 = moves with the level (no parallax). 1 = stays fixed on screen (infinitely far, like a sky). 0.5 = half way. Negative values move faster than the level, for foreground layers in front of the hero. Keep Y lower than X so jumping doesn't make the background bob.")]
    [SerializeField] private Vector2 parallax = new Vector2(0.5f, 0.2f);

    [Tooltip("Repeat this layer's art endlessly to the left and right so it never runs out while scrolling. The art is this object's sprite, or, if it has none, all the sprites under it taken together.")]
    [SerializeField] private bool repeatHorizontally = true;

    [Tooltip("Art pixels each repeated copy overlaps the one next to it. Raise it if a thin gap or line shows where the layer repeats, e.g. sprites cut from a sheet with a transparent column at their edges.")]
    [SerializeField, Min(0)] private int repeatOverlap;

    [Tooltip("Scale this layer at runtime so it always covers the camera view, whatever the screen size. Its art (this object's sprite, or all the sprites under it if it has none) is centred on the camera when the camera is at the room's centre. With parallax below 1, it is made just big enough that its edges never show anywhere inside the room's camera bounds. The layer's own X/Y position and scale are ignored while this is on (Z is kept for draw order).")]
    [SerializeField] private bool fitToCamera;

    [Tooltip("Snap the layer to whole screen pixels relative to the camera, keeping the pixel art crisp while it scrolls. With Fit To Camera on, also rounds the scale up so every art pixel covers a whole number of screen pixels.")]
    [SerializeField] private bool snapToPixels = true;

    [Tooltip("Line the layer up at its own art instead of at the room's centre: when the camera is centred on the art, the art sits exactly where you placed it in the Scene view, so you can place it by eye. Off, the layer sits where you placed it when the camera is at the room's centre. Ignored while Fit To Camera is on.")]
    [SerializeField] private bool anchorAtArt;

    private SpriteRenderer source;
    private Renderer[] renderers;
    private bool[] shownByDefault;
    private Room room;
    private Vector3 authoredPosition;
    private Vector2 anchor;
    private bool hasAnchor;
    private float tileWidth;
    private bool visible = true;
    private bool useLateUpdate;

    // The layer's art in its own local space at its authored scale: its sprite, or every sprite under it.
    private Bounds content;
    private bool hasContent;
    private float pixelsPerUnit = 16f;

    private void Awake()
    {
        source = GetComponent<SpriteRenderer>();
        room = GetComponentInParent<Room>();
        authoredPosition = transform.position;
        hasContent = MeasureContent();
        if (repeatHorizontally && hasContent) CreateTiles();

        // Includes child sprites, e.g. a layer that is just a parent for separate trees.
        renderers = GetComponentsInChildren<Renderer>(true);
        shownByDefault = renderers.Select(r => r.enabled).ToArray();
    }

    private bool MeasureContent()
    {
        if (source.sprite != null)
        {
            content = source.sprite.bounds;
            pixelsPerUnit = source.sprite.pixelsPerUnit;
            return true;
        }

        bool found = false;
        foreach (SpriteRenderer part in GetComponentsInChildren<SpriteRenderer>())
        {
            if (part == source || part.sprite == null) continue;

            Bounds world = part.bounds;
            Vector3 min = transform.InverseTransformPoint(world.min);
            Vector3 max = transform.InverseTransformPoint(world.max);
            var local = new Bounds((min + max) / 2f, new Vector3(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y), 0f));
            if (found) content.Encapsulate(local);
            else
            {
                content = local;
                pixelsPerUnit = part.sprite.pixelsPerUnit;
                found = true;
            }
        }
        return found;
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
        if (anchorAtArt && !fitToCamera && hasContent)
        {
            anchor = transform.TransformPoint(content.center);
            hasAnchor = true;
        }
        else if (room != null && room.CameraBounds != null)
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
        if (fitToCamera && viewCamera.orthographic && hasContent)
            basePosition = anchor - FitToView(viewCamera);

        Vector2 position = basePosition + Vector2.Scale(cameraPosition - anchor, parallax);

        // Steps by whole tiles so the middle copy of the art stays centred under the camera.
        if (repeatHorizontally && tileWidth > 0f)
        {
            float middle = position.x + content.center.x * transform.lossyScale.x;
            position.x += Mathf.Round((cameraPosition.x - middle) / tileWidth) * tileWidth;
        }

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

        float scale = Mathf.Max(needed.x / content.size.x, needed.y / content.size.y);

        if (pixelArt)
        {
            float screenPixelsPerTexel = scale * viewCamera.pixelHeight / viewHeight / pixelsPerUnit;
            scale *= Mathf.Ceil(screenPixelsPerTexel - 0.001f) / screenPixelsPerTexel;
        }

        transform.localScale = new Vector3(scale, scale, 1f);
        tileWidth = RepeatWidth * scale;
        return content.center * scale;
    }

    // How far apart the repeated copies sit, in the layer's own space.
    private float RepeatWidth => Mathf.Max(0.01f, content.size.x - repeatOverlap / pixelsPerUnit);

    // One copy of the art either side. A layer made of child sprites copies all of them, as a group.
    private void CreateTiles()
    {
        tileWidth = RepeatWidth * Mathf.Abs(transform.lossyScale.x);
        float localWidth = RepeatWidth;

        if (source.sprite != null)
        {
            CreateTile("Tile Left", -localWidth);
            CreateTile("Tile Right", localWidth);
            return;
        }

        var parts = new Transform[transform.childCount];
        for (int i = 0; i < parts.Length; i++) parts[i] = transform.GetChild(i);
        CreateGroupTile("Tile Left", -localWidth, parts);
        CreateGroupTile("Tile Right", localWidth, parts);
    }

    private void CreateGroupTile(string tileName, float localX, Transform[] parts)
    {
        var tile = new GameObject(tileName).transform;
        tile.SetParent(transform, false);
        tile.localPosition = new Vector3(localX, 0f, 0f);
        foreach (Transform part in parts) Instantiate(part.gameObject, tile, false).name = part.name;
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
