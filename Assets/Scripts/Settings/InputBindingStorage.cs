using System;
using UnityEngine;
using UnityEngine.InputSystem;

public static class InputBindingStorage
{
    public static event Action BindingsChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Load()
    {
        if (InputSystem.actions == null) return;

        string json = GameSettings.Data.bindingOverrides;
        if (!string.IsNullOrEmpty(json))
            InputSystem.actions.LoadBindingOverridesFromJson(json);
    }

    public static void Save()
    {
        if (InputSystem.actions == null) return;

        GameSettings.Data.bindingOverrides = InputSystem.actions.SaveBindingOverridesAsJson();
        GameSettings.Save();
        BindingsChanged?.Invoke();
    }

    public static void ResetAll()
    {
        if (InputSystem.actions == null) return;

        InputSystem.actions.RemoveAllBindingOverrides();
        GameSettings.Data.bindingOverrides = "";
        GameSettings.Save();
        BindingsChanged?.Invoke();
    }
}
