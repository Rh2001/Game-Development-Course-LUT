using UnityEngine;

// Keeps something switched off until a breakable wall is broken, e.g. the enemies in a secret chamber, so they
// don't wake, wander out or make a sound before the wall is open. If the wall was already broken (it stays broken
// in the save), the thing is switched on straight away.
public class RevealOnBreak : MonoBehaviour
{
    [Tooltip("The wall that has to break first.")]
    [SerializeField] private BreakableWall wall;

    [Tooltip("What to switch on once it does.")]
    [SerializeField] private GameObject reveal;

    private void Update()
    {
        if (wall == null || reveal == null || reveal.activeSelf || !wall.IsBroken) return;
        reveal.SetActive(true);
    }
}
