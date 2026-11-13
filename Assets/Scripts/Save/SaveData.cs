using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class GameSaveData
{
    public int version;
    public string savedAt;
    public string scene;
    public Vector2 position;
    public int facing = 1;
    public HeroSaveData hero = new HeroSaveData();
}

[Serializable]
public class HeroSaveData
{
    public int level = 1;
    public int experience;
    public int health;
    public int mana;
    public int hearts;
    public List<string> abilities = new List<string>();
}

[Serializable]
public class SettingsData
{
    public float masterVolume = 1f;
    public float sfxVolume = 1f;
    public int resolutionWidth;
    public int resolutionHeight;
    public bool fullscreen = true;
    public string bindingOverrides = "";
}
