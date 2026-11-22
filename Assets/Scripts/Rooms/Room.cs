using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

public class Room : MonoBehaviour
{
    [Tooltip("Collider covering this room's area. The camera is kept inside it while the hero is in this room.")]
    [SerializeField] private Collider2D cameraBounds;

    [Tooltip("Reset this room's enemies when the hero leaves: killed enemies come back and living ones return to where they started.")]
    [SerializeField] private bool respawnEnemies = true;

    [Header("Music")]
    [Tooltip("Music that replaces the level's music while the hero is in this room. The level's music fades out and this fades in; leaving fades back. Leave empty to keep the level's music.")]
    [SerializeField] private AudioClip music;

    [Tooltip("With no Music set: fade the level's music out to silence while the hero is in this room, e.g. a boss room. A Music Trigger inside can then start the boss music. Leaving the room brings the level's music back.")]
    [SerializeField] private bool silenceMusic;

    [Tooltip("Volume of this room's music.")]
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.5f;

    [Tooltip("Seconds the music takes to fade from the level's to this room's, and back again when the hero leaves.")]
    [SerializeField] private float musicFadeTime = 1.5f;

    [Tooltip("Off: the music loops the whole clip. On: it plays the intro once, then loops between Music Loop Start and Music Loop End.")]
    [SerializeField] private bool useMusicLoopPoints;

    [Tooltip("Sample where this room's music loop starts. The music plays from the very beginning once (the intro), then jumps back here every time it reaches Loop End. Only used when Use Music Loop Points is on.")]
    [SerializeField, Min(0)] private int musicLoopStart;

    [Tooltip("Sample where this room's music loop ends and jumps back to Loop Start. Anything after it (usually a fading tail) never plays. Only used when Use Music Loop Points is on.")]
    [SerializeField, Min(0)] private int musicLoopEnd;

    public static Room Current { get; private set; }
    public static event System.Action<Room> Left;
    public Collider2D CameraBounds => cameraBounds;

    private struct EnemySpawn
    {
        public GameObject template;
        public Transform parent;
        public Vector3 position;
        public Quaternion rotation;
    }

    private readonly List<EnemySpawn> spawns = new List<EnemySpawn>();
    private readonly List<GameObject> liveEnemies = new List<GameObject>();

    private CinemachineConfiner2D confiner;
    private CinemachineCamera virtualCamera;
    private float fittedLensSize;

    private static int sceneStartFrame;

    // True while the scene is starting up, e.g. when a save loads straight into this room.
    private static bool SceneStarting => Time.frameCount - sceneStartFrame <= 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Current = null;
        Left = null;
    }

    private void Awake()
    {
        sceneStartFrame = Time.frameCount;
        if (respawnEnemies) RecordEnemies();
    }

    private void OnEnable()
    {
        CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated);
    }

    private void OnDisable()
    {
        CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated);
    }

    // Rooms are identified by their GameObject name, which is what save files record.
    public static Room Find(string roomName)
    {
        if (string.IsNullOrEmpty(roomName)) return null;

        foreach (Room room in FindObjectsByType<Room>(FindObjectsSortMode.None))
        {
            if (room.name == roomName) return room;
        }
        return null;
    }

    private void Start()
    {
        if (Current != null) return;

        var hero = FindFirstObjectByType<HeroController>();
        if (hero != null && cameraBounds != null && cameraBounds.OverlapPoint(hero.transform.position))
            Enter();
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    public void Enter()
    {
        Current = this;
        PointCameraHere();
        if (music == null && silenceMusic)
        {
            MusicDirector.Silence(musicFadeTime, SceneStarting);
            return;
        }

        MusicDirector.Play(music, musicVolume, music != null ? musicFadeTime : -1f, SceneStarting,
            useMusicLoopPoints ? musicLoopStart : 0, useMusicLoopPoints ? musicLoopEnd : 0);
    }

    public void Leave()
    {
        if (Current == this) Current = null;
        if (respawnEnemies) RespawnEnemies();
        Left?.Invoke(this);
    }

    // Copies of the enemies are kept under a disabled object, so they exist as untouched
    // templates without running any of their AI.
    private void RecordEnemies()
    {
        Enemy[] enemies = GetComponentsInChildren<Enemy>(true);

        var holder = new GameObject("Enemy Templates").transform;
        holder.SetParent(transform, false);
        holder.gameObject.SetActive(false);

        foreach (Enemy enemy in enemies)
        {
            Transform source = enemy.transform;
            spawns.Add(new EnemySpawn
            {
                template = Instantiate(enemy.gameObject, holder),
                parent = source.parent,
                position = source.position,
                rotation = source.rotation,
            });
            liveEnemies.Add(enemy.gameObject);
        }
    }

    private void RespawnEnemies()
    {
        foreach (GameObject enemy in liveEnemies)
        {
            if (enemy != null) Destroy(enemy);
        }
        liveEnemies.Clear();

        foreach (EnemySpawn spawn in spawns)
        {
            GameObject enemy = Instantiate(spawn.template, spawn.position, spawn.rotation, spawn.parent);
            enemy.name = spawn.template.name;
            liveEnemies.Add(enemy);
        }
    }

    private void PointCameraHere()
    {
        confiner = FindFirstObjectByType<CinemachineConfiner2D>();
        if (confiner != null && cameraBounds != null)
        {
            confiner.BoundingShape2D = cameraBounds;
            confiner.InvalidateBoundingShapeCache();
        }

        virtualCamera = FindFirstObjectByType<CinemachineCamera>();
        if (virtualCamera != null)
        {
            // A character dragged in to replace the hero (deleted or just disabled) would leave the camera
            // following nothing, or a hero who isn't there, so it follows whichever hero is active.
            if (virtualCamera.Follow == null || !virtualCamera.Follow.gameObject.activeInHierarchy)
            {
                var hero = FindFirstObjectByType<HeroController>();
                if (hero != null) virtualCamera.Follow = hero.transform;
            }
            virtualCamera.PreviousStateIsValid = false;
        }
        fittedLensSize = 0f;
    }

    // The confiner fits the bounds to the lens size it sees on its first update after a switch, and keeps that fit.
    // Pixel Perfect only corrects the lens size once the camera is live, which it isn't yet on the first update of
    // a freshly loaded scene, and corrects it again when the window size changes. So when the final lens size
    // moves away from the one the bounds were fitted to, refit them and snap the camera into place.
    private void OnCameraUpdated(CinemachineBrain brain)
    {
        if (Current != this || confiner == null || virtualCamera == null) return;

        float lensSize = virtualCamera.State.Lens.OrthographicSize;
        bool changed = fittedLensSize > 0f && Mathf.Abs(lensSize - fittedLensSize) > 0.0001f;
        fittedLensSize = lensSize;
        if (!changed) return;

        confiner.InvalidateLensCache();
        virtualCamera.PreviousStateIsValid = false;
    }

    private void OnDrawGizmos()
    {
        if (cameraBounds == null) return;

        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.6f);
        Bounds bounds = cameraBounds.bounds;
        Gizmos.DrawWireCube(bounds.center, bounds.size);
    }
}
