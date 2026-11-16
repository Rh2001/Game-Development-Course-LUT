using System.Collections.Generic;
using UnityEngine;

// Swaps the scene's music for a room's own track and back, fading between them. The scene's music is its
// looping Play On Awake AudioSource. Created on demand by the first room with music, and lives with the scene.
public class MusicDirector : MonoBehaviour
{
    private const float DefaultFadeTime = 1.5f;
    private const double ScheduleLead = 0.05;

    private class Track
    {
        public AudioSource source;
        public float fullVolume;
        public float target;
        public bool playing;

        // Tracks with loop points play the intro once, then repeat loopStart..loopEnd (in samples) forever.
        // Two sources take turns on the audio clock, each scheduled to start exactly as the other ends.
        public AudioSource second;
        public int loopStart;
        public int loopEnd;
        public AudioSource segmentPlayer;
        public double segmentStart;

        public bool HasLoopPoints => second != null;

        public float Volume
        {
            get => source.volume;
            set
            {
                source.volume = value;
                if (second != null) second.volume = value;
            }
        }
    }

    private static MusicDirector instance;

    private Track level;
    private readonly List<Track> roomTracks = new List<Track>();
    private AudioClip current;
    private bool silenced;
    private float fadeTime = DefaultFadeTime;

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

    private static AudioSource FindLevelMusic()
    {
        foreach (AudioSource source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
        {
            if (source.loop && source.playOnAwake) return source;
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
            if (level != null) level.source.UnPause();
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
        }
    }

    private Track AddRoomTrack(AudioClip clip, int loopStart, int loopEnd)
    {
        var track = new Track { source = CreateSource(clip) };

        bool validLoop = loopEnd > loopStart && loopStart >= 0 && loopEnd <= clip.samples;
        if (loopEnd > 0 && !validLoop)
            Debug.LogWarning($"Loop points {loopStart}-{loopEnd} don't fit '{clip.name}' ({clip.samples} samples), so it loops whole instead.");

        if (validLoop)
        {
            track.source.loop = false;
            track.second = CreateSource(clip);
            track.second.loop = false;
            track.loopStart = loopStart;
            track.loopEnd = loopEnd;
        }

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
        if (!track.HasLoopPoints)
        {
            track.source.Play();
            return;
        }

        // The first source plays from the very start (intro included) up to the loop end;
        // from then on the two sources alternate playing just the loop.
        double rate = track.source.clip.frequency;
        double start = AudioSettings.dspTime + ScheduleLead;
        double firstLoop = start + track.loopEnd / rate;

        track.source.timeSamples = 0;
        track.source.PlayScheduled(start);
        track.source.SetScheduledEndTime(firstLoop);
        ScheduleLoop(track, track.second, firstLoop);
    }

    private static void ScheduleLoop(Track track, AudioSource player, double at)
    {
        double length = (track.loopEnd - track.loopStart) / (double)track.source.clip.frequency;
        player.timeSamples = track.loopStart;
        player.PlayScheduled(at);
        player.SetScheduledEndTime(at + length);
        track.segmentPlayer = player;
        track.segmentStart = at;
    }

    // Once the scheduled loop has started, the other source is free again: queue it for the following pass.
    private static void KeepLooping(Track track)
    {
        if (!track.HasLoopPoints || !track.playing || AudioSettings.dspTime < track.segmentStart) return;

        double length = (track.loopEnd - track.loopStart) / (double)track.source.clip.frequency;
        AudioSource next = track.segmentPlayer == track.source ? track.second : track.source;
        ScheduleLoop(track, next, track.segmentStart + length);
    }

    private static void StopTrack(Track track)
    {
        track.playing = false;
        track.source.Stop();
        if (track.second != null) track.second.Stop();
    }

    // Unscaled time, so the music keeps fading while the game is paused.
    private void Update()
    {
        float step = Time.unscaledDeltaTime / Mathf.Max(fadeTime, 0.01f);

        if (level != null && Fade(level, step) && level.source.isPlaying)
            level.source.Pause();

        foreach (Track track in roomTracks)
        {
            KeepLooping(track);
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
