using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

public class Room : MonoBehaviour
{
    [Tooltip("Collider covering this room's area. The camera is kept inside it while the hero is in this room.")]
    [SerializeField] private Collider2D cameraBounds;

    [Tooltip("Reset this room's enemies when the hero leaves: killed enemies come back and living ones return to where they started.")]
    [SerializeField] private bool respawnEnemies = true;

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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Current = null;
        Left = null;
    }

    private void Awake()
    {
        if (respawnEnemies) RecordEnemies();
    }

    private void Start()
    {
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
        var confiner = FindFirstObjectByType<CinemachineConfiner2D>();
        if (confiner != null && cameraBounds != null)
        {
            confiner.BoundingShape2D = cameraBounds;
            confiner.InvalidateBoundingShapeCache();
        }

        var virtualCamera = FindFirstObjectByType<CinemachineCamera>();
        if (virtualCamera != null) virtualCamera.PreviousStateIsValid = false;
    }

    private void OnDrawGizmos()
    {
        if (cameraBounds == null) return;

        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.6f);
        Bounds bounds = cameraBounds.bounds;
        Gizmos.DrawWireCube(bounds.center, bounds.size);
    }
}
