using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class GameSaveData
{
    public int version;
    public string savedAt;
    public string scene;
    public string room;
    public string character;
    public Vector2 position;
    public int facing = 1;
    public HeroSaveData hero = new HeroSaveData();
    public InventorySaveData inventory = new InventorySaveData();
    public WorldSaveData world = new WorldSaveData();
}

[Serializable]
public class WorldSaveData
{
    public List<string> flags = new List<string>();
}

[Serializable]
public class InventorySaveData
{
    public List<ItemStack> items = new List<ItemStack>();
    public int money;
}

[Serializable]
public class ItemStack
{
    public string id;
    public int count;
}

[Serializable]
public class HeroSaveData
{
    public int level = 1;
    public int experience;
    public int health;
    public int mana;
    public int hearts;
    public int bonusMaxHealth;
    public int bonusMaxHearts;
    public List<string> abilities = new List<string>();
    public List<string> subWeapons = new List<string>();
    public string subWeapon = "";
}

[Serializable]
public class SettingsData
{
    public float masterVolume = 0.5f;
    public float sfxVolume = 1f;
    public int resolutionWidth;
    public int resolutionHeight;
    public bool fullscreen = true;
    public string bindingOverrides = "";
}
