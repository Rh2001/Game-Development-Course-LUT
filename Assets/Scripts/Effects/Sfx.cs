using UnityEngine;

// Small helpers shared by everything that plays sound effects.
public static class Sfx
{
    // One clip picked at random from the list, or null when it's empty.
    public static AudioClip Pick(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;
        return clips[Random.Range(0, clips.Length)];
    }

    // Plays a clip from a short-lived object of its own, so it isn't cut off when whatever played it is destroyed.
    // keepAcrossScenes lets it finish through a scene change, e.g. a teleport.
    public static void PlayDetached(AudioClip clip, Vector3 position, float volume = 1f, string label = "Sound", bool keepAcrossScenes = false)
    {
        if (clip == null) return;

        var player = new GameObject(label).AddComponent<AudioSource>();
        player.transform.position = position;
        player.outputAudioMixerGroup = VolumeSettings.SfxGroup;
        player.PlayOneShot(clip, volume);
        if (keepAcrossScenes) Object.DontDestroyOnLoad(player.gameObject);
        Object.Destroy(player.gameObject, clip.length);
    }

    // One clip picked at random from the list, played the same way.
    public static void PlayDetached(AudioClip[] clips, Vector3 position, float volume = 1f, string label = "Sound", bool keepAcrossScenes = false)
    {
        PlayDetached(Pick(clips), position, volume, label, keepAcrossScenes);
    }
}
