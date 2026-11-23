using UnityEngine;

// Something that only exists while a boss is alive, like the wall that keeps the hero in the arena. It switches
// itself off the moment the boss is beaten. The defeat is in the save file, so loading a save made after the
// fight leaves it off from the start.
public class RemovedOnBossDefeat : MonoBehaviour
{
    [Tooltip("The boss whose defeat removes this object.")]
    [SerializeField] private GameObject boss;

    private string bossKey;

    // Loading a save restores the world state before the scene loads, so a beaten boss is already known here.
    private void Awake()
    {
        var enemy = boss != null ? boss.GetComponent<Enemy>() : null;
        if (enemy == null)
        {
            Debug.LogWarning($"{name}: no boss with an Enemy component set, so it's never removed.", this);
            enabled = false;
            return;
        }

        bossKey = enemy.DefeatKey;
        if (WorldState.IsSet(bossKey)) gameObject.SetActive(false);
    }

    private void Update()
    {
        if (WorldState.IsSet(bossKey)) gameObject.SetActive(false);
    }
}
