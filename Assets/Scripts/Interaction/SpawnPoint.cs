using UnityEngine;

public class SpawnPoint : MonoBehaviour
{
    [SerializeField] private string id = "Default";
    [SerializeField] private bool faceLeft;

    public string Id => id;
    public int Facing => faceLeft ? -1 : 1;

    public static SpawnPoint Find(string id)
    {
        SpawnPoint found = null;
        foreach (SpawnPoint spawn in FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None))
        {
            if (spawn.id != id) continue;

            if (found != null)
            {
                Debug.LogWarning($"Two spawn points share the id '{id}': '{found.name}' and '{spawn.name}'. Using '{found.name}'. Give each spawn point a unique id.", spawn);
                continue;
            }
            found = spawn;
        }
        return found;
    }

    private void OnDrawGizmos()
    {
        Vector3 center = transform.position + Vector3.up * 1.3f;
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(center, new Vector3(1.2f, 2.6f, 0f));
        Gizmos.DrawLine(center, center + Vector3.right * Facing);
    }
}
