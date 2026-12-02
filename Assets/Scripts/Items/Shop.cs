using System;
using System.Collections.Generic;
using UnityEngine;

// A shopkeeper the hero talks to with Interact. Opens the shop menu: Buy lists the goods below, paid for in
// euros; Sell lists every item the hero carries that's worth something (the gems), for euros.
[RequireComponent(typeof(BoxCollider2D), typeof(InteractionPrompt))]
public class Shop : MonoBehaviour, IInteractable
{
    public enum Effect
    {
        MaxHealth,
        MaxHearts,
        RefillHearts,
        // Bought once, then equipped for free from the shop whenever the hero likes.
        SubWeapon,
        // Unlocks an ability for good, e.g. the hero's power attack.
        Ability,
    }

    public enum MenuSound
    {
        Open,
        Move,
        Select,
        Back,
        Close,
    }

    [Serializable]
    public class Good
    {
        [Tooltip("Unique name the save file remembers bought levels under.")]
        public string id = "";

        [Tooltip("Name shown in the shop.")]
        public string displayName = "New Item";

        [Tooltip("Shown at the bottom of the shop while this is selected. {0} is replaced by how much that level raises the stat.")]
        public string description = "";

        [Tooltip("Picture shown next to the name.")]
        public Sprite icon;

        [Tooltip("Cost in euros.")]
        [Min(0)] public int price = 100;

        [Tooltip("Extra euros each level costs over the one before it.")]
        [Min(0)] public int pricePerLevel;

        [Tooltip("What buying it does.")]
        public Effect effect;

        [Tooltip("Sub Weapon only: which one.")]
        public SubWeapon subWeapon;

        [Tooltip("Ability only: the abilities it unlocks, all at once.")]
        public HeroAbility[] abilities = { HeroAbility.SpecialAttack };

        [Tooltip("Only sold while the player is this character.")]
        public string onlyForCharacter = "";

        public bool HasAllAbilities(HeroStats stats)
        {
            if (abilities == null || abilities.Length == 0) return false;
            foreach (HeroAbility each in abilities)
            {
                if (!stats.HasAbility(each)) return false;
            }
            return true;
        }

        [Tooltip("How many levels the item is sold in; each is bought once, in order.")]
        [Min(1)] public int levels = 1;

        [Tooltip("Max Health / Max Hearts: how much level 1 raises it.")]
        [Min(1)] public int amount = 1;

        [Tooltip("Max Health / Max Hearts: how much more each level raises it than the one before.")]
        [Min(0)] public int amountPerLevel;

        public bool Leveled => levels > 1;
    }

    // One row of the Buy list: a good, and which of its levels (1 for goods sold as a single item).
    public struct Offer
    {
        public Good good;
        public int level;
    }

    [Tooltip("Shown at the top of the shop.")]
    [SerializeField] private string title = "Beatrice's Wares";

    [Header("Talking")]
    [Tooltip("Played the first time the hero talks to the shopkeeper, then the shop opens.")]
    [SerializeField] private Dialogue firstMeeting;

    [Tooltip("Played on every later visit before the shop opens.")]
    [SerializeField] private Dialogue greeting;

    [Tooltip("Played when the hero leaves the shop menu.")]
    [SerializeField] private Dialogue farewell;

    [Tooltip("Name the first meeting is saved under.")]
    [SerializeField] private string metSaveId = "met:beatrice";

    [SerializeField] private List<Good> goods = new List<Good>();

    [Tooltip("Share of an item's value paid when the hero sells it, in percent.")]
    [SerializeField, Range(0f, 100f)] private float sellPercent = 100f;

    [Header("Music")]
    [Tooltip("Played while the shop menu is open.")]
    [SerializeField] private AudioClip music;

    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.5f;

    [Tooltip("Seconds the music takes to fade from one track to the other, both ways.")]
    [SerializeField, Min(0f)] private float musicFadeTime = 1f;

    [Header("Menu Sounds")]
    [Tooltip("Played when the shop menu opens.")]
    [SerializeField] private AudioClip[] openSounds;

    [Tooltip("Played when the selection moves to another row.")]
    [SerializeField] private AudioClip[] moveSounds;

    [Tooltip("Played when Buy or Sell is chosen and the list is entered.")]
    [SerializeField] private AudioClip[] selectSounds;

    [Tooltip("Played when going back from the list to Buy / Sell / Leave.")]
    [SerializeField] private AudioClip[] backSounds;

    [Tooltip("Played when the shop menu closes.")]
    [SerializeField] private AudioClip[] closeSounds;

    [Tooltip("Volume of the menu sounds above.")]
    [SerializeField, Range(0f, 1f)] private float menuVolume = 0.6f;

    [Header("Trade Sounds")]
    [Tooltip("Played when something is bought.")]
    [SerializeField] private AudioClip[] buySounds;

    [Tooltip("Played when something is sold.")]
    [SerializeField] private AudioClip[] sellSounds;

    [Tooltip("Played when the hero tries to buy something they can't.")]
    [SerializeField] private AudioClip[] deniedSounds;

    [Tooltip("Volume of the buy, sell and denied sounds.")]
    [SerializeField, Range(0f, 1f)] private float volume = 1f;

    private AudioSource audioSource;
    private bool talking;

    public string Title => title;
    public IReadOnlyList<Good> Goods => goods;

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void Awake()
    {
        if (!TryGetComponent(out InteractionPrompt _)) gameObject.AddComponent<InteractionPrompt>();
    }

    public void Interact(HeroController hero)
    {
        if (talking || ShopMenu.IsOpen || Dialogue.AnyPlaying || ScreenFader.IsBusy || hero.Inventory == null) return;

        bool firstTime = !WorldState.IsSet(metSaveId);
        Dialogue talk = firstTime ? firstMeeting : greeting;
        if (talk == null)
        {
            OpenMenu(hero);
            return;
        }

        if (firstTime) WorldState.Set(metSaveId);
        talking = true;
        talk.PlayCutscene(transform, () =>
        {
            talking = false;
            if (hero != null && !hero.Stats.Health.IsDead) OpenMenu(hero);
        });
    }

    private void OpenMenu(HeroController hero)
    {
        hero.SetInputEnabled(false);
        if (music != null) MusicDirector.Interrupt(music, musicVolume, musicFadeTime);
        ShopMenu.Show(this, hero, () =>
        {
            if (music != null) MusicDirector.Resume(musicFadeTime);
            if (hero != null && !hero.Stats.Health.IsDead) hero.SetInputEnabled(true);

            // The goodbye uses the same speech bubble as the talk prompt, so the prompt comes back after it.
            TryGetComponent(out InteractionPrompt prompt);
            if (farewell != null)
                farewell.Play(() => { if (prompt != null) prompt.ShowAgainIfHeroInside(); });
            else if (prompt != null)
                prompt.ShowAgainIfHeroInside();
        });
    }

    // Every row of the Buy list: a good sold in levels gets one row per level, in order.
    // With a hero, goods meant only for another character are left out.
    public List<Offer> Offers(HeroController hero = null)
    {
        var offers = new List<Offer>();
        foreach (Good good in goods)
        {
            if (good == null) continue;
            if (hero != null && !string.IsNullOrEmpty(good.onlyForCharacter) && good.onlyForCharacter != hero.CharacterId) continue;
            for (int level = 1; level <= good.levels; level++) offers.Add(new Offer { good = good, level = level });
        }
        return offers;
    }

    public string NameOf(Offer offer)
    {
        return offer.good.Leveled ? $"{offer.good.displayName} Lv{offer.level}" : offer.good.displayName;
    }

    public int PriceOf(Offer offer)
    {
        return offer.good.price + offer.good.pricePerLevel * (offer.level - 1);
    }

    public int AmountOf(Offer offer)
    {
        return offer.good.amount + offer.good.amountPerLevel * (offer.level - 1);
    }

    // Sub weapons add their damage and heart cost, e.g. "A throwing dagger. Damage 3.5, 2 hearts per throw."
    public string DescriptionOf(Offer offer)
    {
        string text = (offer.good.description ?? "").Replace("{0}", AmountOf(offer).ToString());
        SubWeapon weapon = SubWeaponOf(offer);
        if (weapon == null) return text;
        return AddSubWeaponStats(text, weapon);
    }

    private static string AddSubWeaponStats(string text, SubWeapon weapon)
    {
        string stats = $"Damage {weapon.DamageText}, {weapon.HeartCost} heart{(weapon.HeartCost == 1 ? "" : "s")} per throw.";
        return string.IsNullOrEmpty(text) ? stats : $"{text} {stats}";
    }

    private static SubWeapon SubWeaponOf(Offer offer) => offer.good.effect == Effect.SubWeapon ? offer.good.subWeapon : null;

    // A sub weapon the hero already has: picking it again equips it for free.
    public bool IsOwnedSubWeapon(HeroController hero, Offer offer)
    {
        SubWeapon weapon = SubWeaponOf(offer);
        return weapon != null && hero.Stats.OwnsSubWeapon(weapon);
    }

    // What the row shows in place of a price: why it can't be bought, "Equip" for an owned sub weapon, or the price.
    public string PriceLabel(HeroController hero, Offer offer)
    {
        string blocked = WhyNotBuyable(hero, offer);
        if (blocked != null) return blocked;
        return IsOwnedSubWeapon(hero, offer) ? "Equip" : $"{PriceOf(offer)} €";
    }

    // Whether this level of a leveled good has been bought. Kept with the world state, so it's in the save file.
    public bool IsOwned(Offer offer)
    {
        return offer.good.Leveled && WorldState.IsSet(LevelKey(offer.good, offer.level));
    }

    private static string LevelKey(Good good, int level)
    {
        string id = !string.IsNullOrEmpty(good.id) ? good.id : good.displayName;
        return $"shop:{id}:{level}";
    }

    // Null when the hero can buy it, otherwise why not, shown in place of the price.
    public string WhyNotBuyable(HeroController hero, Offer offer)
    {
        HeroStats stats = hero.Stats;
        if (offer.good.Leveled)
        {
            if (IsOwned(offer)) return "Owned";
            if (offer.level > 1 && !IsOwned(new Offer { good = offer.good, level = offer.level - 1 })) return "Locked";
        }
        SubWeapon weapon = SubWeaponOf(offer);
        if (offer.good.effect == Effect.SubWeapon && weapon == null) return "Missing";
        if (weapon != null && stats.IsEquipped(weapon)) return "Equipped";
        if (offer.good.effect == Effect.Ability && offer.good.HasAllAbilities(stats)) return "Owned";
        if (offer.good.effect == Effect.RefillHearts && stats.Hearts >= stats.MaxHearts) return "Full";
        return null;
    }

    public bool CanAfford(HeroController hero, Offer offer)
    {
        return IsOwnedSubWeapon(hero, offer) || hero.Inventory.Money >= PriceOf(offer);
    }

    // Returns the message to show: what happened, or why it didn't.
    public string Buy(HeroController hero, Offer offer)
    {
        Good good = offer.good;
        string blocked = WhyNotBuyable(hero, offer);
        if (blocked != null)
        {
            PlayOne(deniedSounds, volume);
            if (blocked == "Locked") return $"Buy {good.displayName} Lv{offer.level - 1} first.";
            if (blocked == "Full") return "Your hearts are already full.";
            if (blocked == "Equipped") return $"You already have the {good.displayName} equipped.";
            return "You already have that.";
        }

        if (IsOwnedSubWeapon(hero, offer))
        {
            hero.Stats.EquipSubWeapon(good.subWeapon);
            PlayMenuSound(MenuSound.Select);
            return $"Equipped the {good.displayName}.";
        }

        int price = PriceOf(offer);
        if (!hero.Inventory.TrySpendMoney(price))
        {
            PlayOne(deniedSounds, volume);
            return "You can't afford that.";
        }

        HeroStats stats = hero.Stats;
        int amount = AmountOf(offer);
        switch (good.effect)
        {
            case Effect.MaxHealth:
                stats.IncreaseMaxHealth(amount);
                break;
            case Effect.MaxHearts:
                stats.IncreaseMaxHearts(amount);
                break;
            case Effect.RefillHearts:
                stats.AddHearts(stats.MaxHearts);
                break;
            case Effect.SubWeapon:
                stats.GainSubWeapon(good.subWeapon);
                break;
            case Effect.Ability:
                if (good.abilities != null)
                {
                    foreach (HeroAbility each in good.abilities) stats.UnlockAbility(each);
                }
                break;
        }
        if (good.Leveled) WorldState.Set(LevelKey(good, offer.level));

        PlayOne(buySounds, volume);
        return good.effect == Effect.SubWeapon ? $"Bought and equipped the {NameOf(offer)}." : $"Bought {NameOf(offer)}.";
    }

    public void PlayMenuSound(MenuSound sound)
    {
        AudioClip[] clips = sound switch
        {
            MenuSound.Open => openSounds,
            MenuSound.Move => moveSounds,
            MenuSound.Select => selectSounds,
            MenuSound.Back => backSounds,
            _ => closeSounds,
        };
        PlayOne(clips, menuVolume);
    }

    public int SellPrice(ItemDefinition item)
    {
        return item == null ? 0 : Mathf.FloorToInt(item.Value * sellPercent / 100f);
    }

    // Everything the hero carries that sells for something, in the order the item database lists them.
    public List<(ItemDefinition item, int count)> Sellable(HeroController hero)
    {
        var list = new List<(ItemDefinition, int)>();
        ItemDatabase database = ItemDatabase.Instance;
        if (database == null) return list;

        foreach (ItemDefinition item in database.Items)
        {
            if (item == null || SellPrice(item) <= 0) continue;

            int count = hero.Inventory.Count(item);
            if (count > 0) list.Add((item, count));
        }
        return list;
    }

    public string Sell(HeroController hero, ItemDefinition item)
    {
        if (!hero.Inventory.Remove(item))
        {
            PlayOne(deniedSounds, volume);
            return "You don't have that.";
        }

        int price = SellPrice(item);
        hero.Inventory.AddMoney(price);
        PlayOne(sellSounds, volume);
        return $"Sold {item.DisplayName} for {price} €.";
    }

    private void PlayOne(AudioClip[] clips, float clipVolume)
    {
        if (clips == null || clips.Length == 0) return;

        AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
        if (clip == null) return;

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.outputAudioMixerGroup = VolumeSettings.SfxGroup;
        }
        audioSource.PlayOneShot(clip, clipVolume);
    }
}
