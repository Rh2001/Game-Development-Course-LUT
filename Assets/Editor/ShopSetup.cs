using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Builds what Beatrice's shop needs: the ornate menu panel (cut from the Dark Ages UI sheet), two small pixel
// icons for the upgrades, and the Shop on her prefab with its trigger and interaction prompt.
public static class ShopSetup
{
    private const string UiFolder = "Assets/Items/UI";
    private const string IconFolder = UiFolder + "/Shop Icons";
    private const string PanelPath = UiFolder + "/Shop Panel.png";
    private const string PanelSource = "Assets/Art/DarkAgesUi_v1.0/DarkAgesUi_v1.0/32x32-Tilesheet.png";
    private const string HealthIconPath = IconFolder + "/Health Upgrade.png";
    private const string HeartsIconPath = IconFolder + "/Hearts Upgrade.png";
    private const string PowerIconPath = IconFolder + "/Power Attack.png";
    private const string HeartIconPath = "Assets/Art/DarkAgesUi_v1.0/DarkAgesUi_v1.0/BUuy9t.png";
    private const string DaggerSource = "Assets/Art/Terrible Knight/Projectiles/dagger.png";
    private const string DaggerIconPath = IconFolder + "/Dagger.png";
    private const string BeatricePrefab = "Assets/Characters/NPCs/Beatrice.prefab";

    // The dark panel in the sheet's top left corner, in pixels from the top, and how much of each side is corner.
    private const int PanelSize = 96;
    private const int PanelBorder = 16;

    private static readonly Dictionary<char, Color32> Palette = new Dictionary<char, Color32>
    {
        { 'k', new Color32(42, 22, 26, 255) },
        { 'c', new Color32(120, 76, 40, 255) },
        { 'C', new Color32(176, 122, 69, 255) },
        { 'g', new Color32(196, 210, 220, 255) },
        { 'w', new Color32(255, 236, 236, 255) },
        { 'R', new Color32(226, 52, 60, 255) },
        { 'r', new Color32(176, 30, 40, 255) },
        { 'd', new Color32(112, 16, 26, 255) },
        { 'y', new Color32(242, 193, 78, 255) },
        { 'v', new Color32(106, 52, 160, 255) },
        { 'V', new Color32(168, 108, 232, 255) },
        { 'L', new Color32(236, 222, 255, 255) },
    };

    // A red flask: health for good.
    private static readonly string[] HealthIcon =
    {
        ".....kkkkkk.....",
        ".....kCCcck.....",
        ".....kcccck.....",
        "......kggk......",
        "......kgwk......",
        ".....kkggkk.....",
        "....kgRRRRgk....",
        "...kgRwRRRRdk...",
        "...kRwRRRRRdk...",
        "..kRRRRRRRRRdk..",
        "..krRRRRRRRRdk..",
        "..krrRRRRRRddk..",
        "..kdrrrrrrrddk..",
        "...kddrrrrddk...",
        "....kkddddkk....",
        "......kkkk......",
    };

    // A heart with a gold plus: more hearts to carry.
    private static readonly string[] HeartsIcon =
    {
        "................",
        "..kkk..kkk......",
        ".kRRRkkRRRk.....",
        "kRwwRRRRRRRk....",
        "kRwRRRRRRRRk....",
        "kRRRRRRRRRRk....",
        "kRRRRRRRRRrk....",
        ".kRRRRRRRrk.....",
        "..kRRRRRrk......",
        "...kRRRrk.kkk...",
        "....kRrk..kyk...",
        ".....kk.kkkykkk.",
        "........kyyyyyk.",
        "........kkkykkk.",
        "..........kyk...",
        "..........kkk...",
    };

    [MenuItem("Tools/Shop/Build Shop Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(IconFolder);

        Sprite panel = BuildPanel();
        Sprite health = BuildIcon(HealthIconPath, HealthIcon);
        Sprite hearts = BuildIcon(HeartsIconPath, HeartsIcon);
        Sprite power = BuildIcon(PowerIconPath, PowerIcon);
        Sprite heart = SpriteSheetTools.LoadFirstSprite(HeartIconPath);
        Sprite dagger = BuildDaggerIcon();

        UiTheme theme = UiThemeSetup.Ensure();
        var themeData = new SerializedObject(theme);
        themeData.FindProperty("panel").objectReferenceValue = panel;
        themeData.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(theme);

        SetUpBeatrice(health, hearts, heart, dagger);
        AddPowerAttack(power);

        AssetDatabase.SaveAssets();
        Debug.Log("Shop built: panel and icons in " + UiFolder + ", the panel set on the UI Theme, and a Shop on Beatrice.");
    }

    private static Sprite BuildPanel()
    {
        var source = new Texture2D(2, 2);
        source.LoadImage(File.ReadAllBytes(PanelSource));

        var panel = new Texture2D(PanelSize, PanelSize, TextureFormat.RGBA32, false);
        panel.SetPixels(source.GetPixels(0, source.height - PanelSize, PanelSize, PanelSize));
        panel.Apply();
        Object.DestroyImmediate(source);

        return WriteSprite(panel, PanelPath, new Vector4(PanelBorder, PanelBorder, PanelBorder, PanelBorder));
    }

    // The knight's thrown dagger, cut down to the pixels it uses so it fills an icon instead of a 32x32 frame.
    private static Sprite BuildDaggerIcon()
    {
        var source = new Texture2D(2, 2);
        source.LoadImage(File.ReadAllBytes(DaggerSource));

        int minX = source.width, minY = source.height, maxX = -1, maxY = -1;
        for (int y = 0; y < source.height; y++)
        {
            for (int x = 0; x < source.width; x++)
            {
                if (source.GetPixel(x, y).a <= 0f) continue;
                minX = Mathf.Min(minX, x);
                maxX = Mathf.Max(maxX, x);
                minY = Mathf.Min(minY, y);
                maxY = Mathf.Max(maxY, y);
            }
        }

        int width = maxX - minX + 1;
        int height = maxY - minY + 1;
        var icon = new Texture2D(width, height, TextureFormat.RGBA32, false);
        icon.SetPixels(source.GetPixels(minX, minY, width, height));
        icon.Apply();
        Object.DestroyImmediate(source);
        return WriteSprite(icon, DaggerIconPath, Vector4.zero);
    }

    private static Sprite BuildIcon(string path, string[] rows)
    {
        int size = rows.Length;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int row = 0; row < size; row++)
        {
            for (int x = 0; x < size; x++)
            {
                Color32 color = Palette.TryGetValue(rows[row][x], out Color32 found) ? found : new Color32(0, 0, 0, 0);
                texture.SetPixel(x, size - 1 - row, color);
            }
        }
        texture.Apply();
        return WriteSprite(texture, path, Vector4.zero);
    }

    private static Sprite WriteSprite(Texture2D texture, string path, Vector4 border)
    {
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = SpriteSheetTools.PixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.spriteBorder = border;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // A violet burst of energy: the hero's power attack.
    private static readonly string[] PowerIcon =
    {
        "................",
        ".......k........",
        "......kVk.......",
        ".k....kVk....k..",
        "..kk..kLk..kk...",
        "...kVkkLkkVk....",
        "....kVLLLVk.....",
        ".kkkVLLLLLVkkk..",
        "....kVLLLVk.....",
        "...kVkkLkkVk....",
        "..kk..kLk..kk...",
        ".k....kVk....k..",
        "......kVk.......",
        ".......k........",
        "................",
        "................",
    };

    // Each character's special attack, sold separately and only to that character: Adrian's needs the Special
    // Attack ability, Munshena's the Water Special.
    private static readonly (string id, string character, HeroAbility ability)[] PowerAttacks =
    {
        ("power_attack", "hero", HeroAbility.SpecialAttack),
        ("water_power_attack", "water_priestess", HeroAbility.WaterSpecial),
    };

    // Adds each character's power attack to Beatrice's goods if it isn't there yet, before the dagger. An
    // existing entry keeps its price and text; its ability and character are set, and a missing icon filled in.
    private static void AddPowerAttack(Sprite icon)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(BeatricePrefab);
        try
        {
            var data = new SerializedObject(root.GetComponent<Shop>());
            SerializedProperty goods = data.FindProperty("goods");

            foreach (var power in PowerAttacks)
            {
                SerializedProperty good = null;
                int insertAt = goods.arraySize;
                for (int i = 0; i < goods.arraySize; i++)
                {
                    string id = goods.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue;
                    if (id == power.id) good = goods.GetArrayElementAtIndex(i);
                    if (id == "dagger") insertAt = i;
                }

                if (good == null)
                {
                    AddGood(goods, power.id, "Power Attack", "Unlock your character's special ability, dealing massive damage but consuming mana instead.", icon, 400, 0, Shop.Effect.Ability, 1, 1, 0);
                    goods.MoveArrayElement(goods.arraySize - 1, insertAt);
                    good = goods.GetArrayElementAtIndex(insertAt);
                }

                SerializedProperty abilities = good.FindPropertyRelative("abilities");
                abilities.arraySize = 1;
                abilities.GetArrayElementAtIndex(0).enumValueIndex = (int)power.ability;
                good.FindPropertyRelative("onlyForCharacter").stringValue = power.character;
                SerializedProperty goodIcon = good.FindPropertyRelative("icon");
                if (goodIcon.objectReferenceValue == null) goodIcon.objectReferenceValue = icon;
            }

            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, BeatricePrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // Safe to run again: an existing Shop keeps its goods and prices; only missing icons are filled in.
    private static void SetUpBeatrice(Sprite health, Sprite hearts, Sprite heart, Sprite dagger)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(BeatricePrefab);
        try
        {
            if (!root.TryGetComponent(out BoxCollider2D area))
            {
                area = root.AddComponent<BoxCollider2D>();
                Bounds bounds = root.GetComponent<SpriteRenderer>().sprite.bounds;
                area.offset = bounds.center;
                area.size = new Vector2(bounds.size.x + 0.75f, bounds.size.y);
            }
            area.isTrigger = true;

            if (!root.TryGetComponent(out InteractionPrompt _)) root.AddComponent<InteractionPrompt>();

            bool fresh = !root.TryGetComponent(out Shop shop);
            if (fresh) shop = root.AddComponent<Shop>();

            var data = new SerializedObject(shop);
            SerializedProperty goods = data.FindProperty("goods");
            if (fresh || goods.arraySize == 0)
            {
                goods.arraySize = 0;
                AddGood(goods, "health_upgrade", "Health Upgrade", "Raises your max health by {0} for good.", health, 200, 100, Shop.Effect.MaxHealth, 3, 5, 2);
                AddGood(goods, "hearts_upgrade", "Hearts Upgrade", "Lets you carry {0} more hearts.", hearts, 150, 75, Shop.Effect.MaxHearts, 3, 15, 5);
                AddGood(goods, "heart_refill", "Heart Refill", "Currency for your sub-weapons! Fill your hearts to the brim.", heart, 50, 0, Shop.Effect.RefillHearts, 1, 1, 0);
                AddGood(goods, "dagger", "Dagger", "A throwing dagger.", dagger, 250, 0, Shop.Effect.SubWeapon, 1, 1, 0);
                goods.GetArrayElementAtIndex(goods.arraySize - 1).FindPropertyRelative("subWeapon").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<SubWeapon>("Assets/Resources/SubWeapons/Dagger.asset");
            }
            else
            {
                for (int i = 0; i < goods.arraySize; i++)
                {
                    SerializedProperty good = goods.GetArrayElementAtIndex(i);
                    SerializedProperty icon = good.FindPropertyRelative("icon");
                    // An icon still pointing at the uncropped dagger art is replaced by the cropped one.
                    Object current = icon.objectReferenceValue;
                    if (current != null && AssetDatabase.GetAssetPath(current) != DaggerSource) continue;

                    var effect = (Shop.Effect)good.FindPropertyRelative("effect").enumValueIndex;
                    icon.objectReferenceValue = effect switch
                    {
                        Shop.Effect.MaxHealth => health,
                        Shop.Effect.MaxHearts => hearts,
                        Shop.Effect.RefillHearts => heart,
                        _ => dagger,
                    };
                }
            }
            data.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, BeatricePrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void AddGood(SerializedProperty goods, string id, string name, string description, Sprite icon,
        int price, int pricePerLevel, Shop.Effect effect, int levels, int amount, int amountPerLevel)
    {
        goods.arraySize++;
        SerializedProperty good = goods.GetArrayElementAtIndex(goods.arraySize - 1);
        good.FindPropertyRelative("id").stringValue = id;
        good.FindPropertyRelative("displayName").stringValue = name;
        good.FindPropertyRelative("description").stringValue = description;
        good.FindPropertyRelative("icon").objectReferenceValue = icon;
        good.FindPropertyRelative("price").intValue = price;
        good.FindPropertyRelative("pricePerLevel").intValue = pricePerLevel;
        good.FindPropertyRelative("effect").enumValueIndex = (int)effect;
        good.FindPropertyRelative("levels").intValue = levels;
        good.FindPropertyRelative("amount").intValue = amount;
        good.FindPropertyRelative("amountPerLevel").intValue = amountPerLevel;
    }
}
