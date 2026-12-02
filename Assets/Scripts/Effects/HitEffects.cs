using UnityEngine;

// The hit sparks played where blows land, in the style of Symphony of the Night: a white spark when a hero
// hits an enemy, a gold burst when an enemy hits a hero, and bigger ones for heavy hits and killing blows.
// Lives in Resources as "HitEffects", made by Tools > Effects > Build Hit Effects. Plays for every hit that
// does damage; blocked hits and hits during invincibility don't count.
[CreateAssetMenu(fileName = "HitEffects", menuName = "Effects/Hit Effects")]
public class HitEffects : ScriptableObject
{
    public const string ResourcePath = "HitEffects";

    [Tooltip("Played where a hero's attack lands on an enemy.")]
    [SerializeField] private Sprite[] enemyHit = new Sprite[0];

    [Tooltip("Played instead for a heavy hit on an enemy, or the blow that kills it.")]
    [SerializeField] private Sprite[] enemyHeavyHit = new Sprite[0];

    [Tooltip("Played where an enemy's attack lands on a hero.")]
    [SerializeField] private Sprite[] heroHit = new Sprite[0];

    [Tooltip("Played instead for a heavy hit on a hero, or the blow that kills them.")]
    [SerializeField] private Sprite[] heroHeavyHit = new Sprite[0];

    [Tooltip("Frames per second the effects play at.")]
    [SerializeField, Min(1f)] private float framesPerSecond = 20f;

    [Tooltip("Share of the victim's max health a hit has to take to count as heavy.")]
    [SerializeField, Range(0f, 1f)] private float heavyHitShare = 0.25f;

    [Tooltip("Draw order of the effects.")]
    [SerializeField] private int sortingOrder = 50;

    [Header("Sounds")]
    [Tooltip("Played when a hero's attack lands on an enemy.")]
    [SerializeField] private AudioClip[] enemyHitSounds = new AudioClip[0];

    [Tooltip("Played when an enemy's attack lands on a hero, on top of the hero's own hurt sound.")]
    [SerializeField] private AudioClip[] heroHitSounds = new AudioClip[0];

    [Tooltip("Volume of the hit sounds.")]
    [SerializeField, Range(0f, 1f)] private float soundVolume = 0.8f;

    [Tooltip("How much the pitch varies from hit to hit.")]
    [SerializeField, Range(0f, 0.5f)] private float pitchVariation = 0.08f;

    [Tooltip("Heavy hits and killing blows play this much lower.")]
    [SerializeField, Range(0.5f, 1f)] private float heavyPitch = 0.85f;

    private const int SoundVoices = 4;

    private static HitEffects loaded;
    private static bool searched;
    private static AudioSource[] voices;
    private static int nextVoice;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Listen()
    {
        loaded = null;
        searched = false;
        voices = null;
        nextVoice = 0;
        Health.AnyHit -= OnHit;
        Health.AnyHit += OnHit;
    }

    private static void OnHit(Health victim, Vector2 point)
    {
        if (Load() != null) loaded.Play(victim, point);
    }

    private static HitEffects Load()
    {
        if (!searched)
        {
            loaded = Resources.Load<HitEffects>(ResourcePath);
            searched = true;
        }
        return loaded;
    }

    // The spark a hero's blow makes on an enemy, at any point and without a sound, for things that have no
    // Health but still get hit, e.g. breakable walls (which play their own hit sound).
    public static void PlaySpark(Vector2 point, bool heavy)
    {
        HitEffects effects = Load();
        if (effects == null) return;

        Sprite[] frames = heavy ? effects.enemyHeavyHit : effects.enemyHit;
        if (frames == null || frames.Length == 0) return;
        SpriteBurst.Spawn(frames, effects.framesPerSecond, new Vector3(point.x, point.y, 0f), 1f, Random.value < 0.5f, "Default", effects.sortingOrder);
    }

    private void Play(Health victim, Vector2 point)
    {
        bool heroHurt = victim.GetComponent<HeroController>() != null;
        bool heavy = victim.IsDead || victim.LastDamage >= heavyHitShare * victim.Max;
        PlaySound(heroHurt ? heroHitSounds : enemyHitSounds, heavy);

        Sprite[] frames = heroHurt ? (heavy ? heroHeavyHit : heroHit) : (heavy ? enemyHeavyHit : enemyHit);
        if (frames == null || frames.Length == 0) return;

        SpriteBurst.Spawn(frames, framesPerSecond, new Vector3(point.x, point.y, 0f), 1f, Random.value < 0.5f, "Default", sortingOrder);
    }

    // A few sources take turns, so hits close together each get their own pitch and don't cut each other off.
    // They're made in the current scene and go with it.
    private void PlaySound(AudioClip[] clips, bool heavy)
    {
        AudioClip clip = Sfx.Pick(clips);
        if (clip == null) return;

        if (voices == null || voices[0] == null)
        {
            var host = new GameObject("Hit Sounds");
            voices = new AudioSource[SoundVoices];
            for (int i = 0; i < voices.Length; i++)
            {
                voices[i] = host.AddComponent<AudioSource>();
                voices[i].playOnAwake = false;
                voices[i].outputAudioMixerGroup = VolumeSettings.SfxGroup;
            }
        }

        AudioSource voice = voices[nextVoice];
        nextVoice = (nextVoice + 1) % voices.Length;
        voice.pitch = (heavy ? heavyPitch : 1f) * (1f + Random.Range(-pitchVariation, pitchVariation));
        voice.PlayOneShot(clip, heavy ? Mathf.Min(1f, soundVolume * 1.2f) : soundVolume);
    }
}
