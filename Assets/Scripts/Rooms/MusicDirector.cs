using System.Collections.Generic;
using UnityEngine;

// Swaps the scene's music for a room's own track and back, fading between them. The scene's music is its
// looping Play On Awake AudioSource. Created on demand by the first room with music, and lives with the scene.
public class MusicDirector : MonoBehaviour
{
    private const float DefaultFadeTime = 1.5f;
    private const double ScheduleLead = 0.05;
    private const float MinimumMusicLength = 30f;

    private class Track
    {
        public AudioSource source;
        public float fullVolume;
        public float target;
        public bool playing;

        // Tracks with loop points play the intro once, then repeat their loop forever (see SeamlessLoop).
        public SeamlessLoop loop;

        public bool HasLoopPoints => loop != null;
        public int LoopStart => loop != null ? loop.LoopStart : 0;
        public int LoopEnd => loop != null ? loop.LoopEnd : 0;

        public float Volume
        {
            get => source.volume;
            set
            {
                if (loop != null) loop.Volume = value;
                else source.volume = value;
            }
        }
    }

    private static MusicDirector instance;

    private Track level;
    private readonly List<Track> roomTracks = new List<Track>();
    private AudioClip current;
    private bool silenced;
    private float fadeTime = DefaultFadeTime;

    private bool levelPaused;

    // What was playing when Interrupt took over, for Resume to put back.
    private bool interrupted;
    private bool savedSilenced;
    private AudioClip savedClip;
    private float savedVolume;
    private int savedLoopStart;
    private int savedLoopEnd;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetInstance()
    {
        instance = null;
    }

    // A null clip goes back to the scene's music. A negative fade time reuses the last one, so leaving a room
    // fades back over that room's own fade time. Cutting the level music silences it at once, for when the
    // scene starts inside a room with its own music. Loop points are in samples; leave them at 0 to loop the
    // whole clip.
    public static void Play(AudioClip clip, float volume, float fade, bool cutLevelMusic, int loopStart = 0, int loopEnd = 0)
    {
        if (clip == null && instance == null) return;
        if (instance == null) instance = new GameObject("Music Director").AddComponent<MusicDirector>();

        instance.Switch(clip, volume, fade, cutLevelMusic, loopStart, loopEnd);
    }

    // Plays a track over whatever is playing now, e.g. a shop's music while its menu is open, until Resume puts
    // back what was playing before: the scene's music carries on from where it was paused, a room's track comes
    // back, or the silence stays.
    public static void Interrupt(AudioClip clip, float volume, float fade)
    {
        if (clip == null) return;
        if (instance == null) instance = new GameObject("Music Director").AddComponent<MusicDirector>();

        if (!instance.interrupted) instance.SaveBeforeInterrupt();
        instance.interrupted = true;
        instance.Switch(clip, volume, fade, false, 0, 0);
    }

    public static void Resume(float fade)
    {
        if (instance == null || !instance.interrupted) return;

        instance.interrupted = false;
        if (instance.savedSilenced)
            instance.FadeToSilence(fade, false);
        else
            instance.Switch(instance.savedClip, instance.savedVolume, fade, false, instance.savedLoopStart, instance.savedLoopEnd);
    }

    private void SaveBeforeInterrupt()
    {
        savedSilenced = silenced;
        savedClip = current;
        Track playing = current != null ? roomTracks.Find(t => t.source.clip == current) : null;
        savedVolume = playing != null ? playing.fullVolume : 0f;
        savedLoopStart = playing != null ? playing.LoopStart : 0;
        savedLoopEnd = playing != null ? playing.LoopEnd : 0;
    }

    // Fades every track out and keeps quiet until something asks for music again, e.g. a boss room waiting
    // for the hero to reach its boss music trigger. Cutting silences the level music at once instead.
    public static void Silence(float fade, bool cutLevelMusic)
    {
        if (instance == null) instance = new GameObject("Music Director").AddComponent<MusicDirector>();
        instance.FadeToSilence(fade, cutLevelMusic);
    }

    private void FadeToSilence(float fade, bool cutLevelMusic)
    {
        if (fade >= 0f) fadeTime = fade;
        if (silenced) return;

        silenced = true;
        current = null;
        foreach (Track track in roomTracks) track.target = 0f;
        if (level == null) return;

        level.target = 0f;
        if (cutLevelMusic)
        {
            level.source.volume = 0f;
            level.source.Pause();
            levelPaused = true;
        }
    }

    private void Awake()
    {
        AudioSource source = FindLevelMusic();
        if (source != null)
            level = new Track { source = source, fullVolume = source.volume, target = source.volume, playing = true };
        else
            Debug.LogWarning("A room has its own music, but the scene has no looping Play On Awake AudioSource to fade out.");
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // A looping Play On Awake source. Failing that, a Play On Awake source playing a music-length clip, e.g. a
    // scene whose track was left to play once (the Hub's).
    private static AudioSource FindLevelMusic()
    {
        AudioSource[] sources = FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
        foreach (AudioSource source in sources)
        {
            if (source.loop && source.playOnAwake) return source;
        }
        foreach (AudioSource source in sources)
        {
            if (source.playOnAwake && source.clip != null && source.clip.length >= MinimumMusicLength) return source;
        }
        return null;
    }

    private void Switch(AudioClip clip, float volume, float fade, bool cutLevelMusic, int loopStart, int loopEnd)
    {
        if (fade >= 0f) fadeTime = fade;
        if (clip == current && !silenced) return;
        current = clip;
        silenced = false;

        foreach (Track track in roomTracks) track.target = 0f;
        if (level != null) level.target = clip == null ? level.fullVolume : 0f;

        if (clip == null)
        {
            if (level != null)
            {
                level.source.UnPause();
                levelPaused = false;
            }
            return;
        }

        Track roomTrack = roomTracks.Find(t => t.source.clip == clip) ?? AddRoomTrack(clip, loopStart, loopEnd);
        roomTrack.fullVolume = volume;
        roomTrack.target = volume;
        if (!roomTrack.playing) StartTrack(roomTrack);

        if (cutLevelMusic && level != null)
        {
            level.source.volume = 0f;
            level.source.Pause();
            levelPaused = true;
        }
    }

    private Track AddRoomTrack(AudioClip clip, int loopStart, int loopEnd)
    {
        var track = new Track { source = CreateSource(clip) };

        bool validLoop = loopEnd > loopStart && loopStart >= 0 && loopEnd <= clip.samples;
        if (loopEnd > 0 && !validLoop)
            Debug.LogWarning($"Loop points {loopStart}-{loopEnd} don't fit '{clip.name}' ({clip.samples} samples), so it loops whole instead.");

        if (validLoop) track.loop = new SeamlessLoop(track.source, CreateSource(clip), loopStart, loopEnd);

        roomTracks.Add(track);
        return track;
    }

    private AudioSource CreateSource(AudioClip clip)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.volume = 0f;
        source.outputAudioMixerGroup = level != null ? level.source.outputAudioMixerGroup : VolumeSettings.MasterGroup;
        return source;
    }

    private static void StartTrack(Track track)
    {
        track.playing = true;
        if (track.HasLoopPoints) track.loop.Play(ScheduleLead);
        else track.source.Play();
    }

    private static void StopTrack(Track track)
    {
        track.playing = false;
        track.source.Stop();
        if (track.loop != null) track.loop.Stop();
    }

    // Unscaled time, so the music keeps fading while the game is paused.
    private void Update()
    {
        float step = Time.unscaledDeltaTime / Mathf.Max(fadeTime, 0.01f);

        // Paused once it's silent, so it carries on from the same spot when it comes back. Not checked with
        // isPlaying, which reads false whenever the editor is paused, and would leave it running on silently.
        if (level != null && Fade(level, step) && !levelPaused)
        {
            level.source.Pause();
            levelPaused = true;
        }

        foreach (Track track in roomTracks)
        {
            if (track.playing && track.loop != null) track.loop.Update();
            if (Fade(track, step) && track.playing)
                StopTrack(track);
        }
    }

    // Returns true once the track has faded all the way out.
    private static bool Fade(Track track, float step)
    {
        if (track.source == null) return false;

        track.Volume = Mathf.MoveTowards(track.Volume, track.target, step * Mathf.Max(track.fullVolume, 0.01f));
        return track.target <= 0f && track.Volume <= 0f;
    }
}
