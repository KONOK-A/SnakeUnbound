using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class GameDifficultyTests
{
    private const string PreferencePrefix = "MainModule.GameSettings.";
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly Type Controller = typeof(GameController);
    private static readonly PropertyInfo Selected = Controller.GetProperty("SelectedDifficulty", Members);
    private static readonly PropertyInfo CustomSettings = Controller.GetProperty("CustomSettings", Members);
    private static readonly MethodInfo Apply = Controller.GetMethod("ApplyDifficulty", Members);
    private static readonly string[] FloatKeys = { "GenerateParam", "HpAddParam" };
    private static readonly string[] IntKeys = { "MaxEnemyGenerateCount", "MaxEnemyCount", "Difficulty" };
    private Dictionary<string, float?> _savedFloats;
    private Dictionary<string, int?> _savedInts;

    [SetUp]
    public void BackUpSettings()
    {
        _savedFloats = FloatKeys.Select(key => PreferencePrefix + key)
            .ToDictionary(key => key, key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetFloat(key) : (float?)null);
        _savedInts = IntKeys.Select(key => PreferencePrefix + key)
            .ToDictionary(key => key, key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : (int?)null);
        foreach (var key in _savedFloats.Keys.Concat(_savedInts.Keys)) PlayerPrefs.DeleteKey(key);
    }

    [TearDown]
    public void RestoreSettings()
    {
        foreach (var preference in _savedFloats)
        {
            if (preference.Value is float value) PlayerPrefs.SetFloat(preference.Key, value);
            else PlayerPrefs.DeleteKey(preference.Key);
        }

        foreach (var preference in _savedInts)
        {
            if (preference.Value is int value) PlayerPrefs.SetInt(preference.Key, value);
            else PlayerPrefs.DeleteKey(preference.Key);
        }

        PlayerPrefs.Save();
    }

    [TestCase("Easy", 1.15f, 150, 160, .01f)]
    [TestCase("Normal", 1.30f, 180, 200, .02f)]
    [TestCase("Hard", 1.50f, 220, 260, .03f)]
    public void PresetAppliesAllFourGameplayValues(string difficulty, float exponent, int waveLimit, int arenaLimit, float growth)
    {
        var game = LoadSettings();
        Assert.That(Selected.GetValue(game).ToString(), Is.EqualTo("Normal"));
        ApplySettings(game, difficulty, CustomSettings.GetValue(game));
        Assert.That(Selected.GetValue(game).ToString(), Is.EqualTo(difficulty));
        AssertGameplaySettings(game, exponent, waveLimit, arenaLimit, growth);
    }

    [TestCase(1.30f, 180, 200, .02f, "Normal")]
    [TestCase(1.45f, 205, 230, .025f, "Custom")]
    public void LegacySaveSelectsTheMatchingEntryWithoutLosingItsValues(
        float exponent, int waveLimit, int arenaLimit, float growth, string difficulty)
    {
        PlayerPrefs.SetFloat(PreferencePrefix + "GenerateParam", exponent);
        PlayerPrefs.SetInt(PreferencePrefix + "MaxEnemyGenerateCount", waveLimit);
        PlayerPrefs.SetInt(PreferencePrefix + "MaxEnemyCount", arenaLimit);
        PlayerPrefs.SetFloat(PreferencePrefix + "HpAddParam", growth);

        var game = LoadSettings();
        Assert.That(Selected.GetValue(game).ToString(), Is.EqualTo(difficulty));
        AssertGameplaySettings(game, exponent, waveLimit, arenaLimit, growth);
    }

    [Test]
    public void PersistingAPresetKeepsTheCustomSettingsForTheNextSession()
    {
        var game = LoadSettings();
        var draft = CustomSettings.GetValue(game);
        var settingsType = draft.GetType();
        settingsType.GetField("GenerateParam", Members).SetValue(draft, 1.42f);
        settingsType.GetField("MaxEnemyGenerateCount", Members).SetValue(draft, 195);
        settingsType.GetField("MaxEnemyCount", Members).SetValue(draft, 235);
        settingsType.GetField("HpAddParam", Members).SetValue(draft, .027f);
        ApplySettings(game, "Custom", draft);
        game.SaveGameSettings();

        ApplySettings(game, "Hard", CustomSettings.GetValue(game));
        game.SaveGameSettings();
        var nextSession = LoadSettings();
        Assert.That(Selected.GetValue(nextSession).ToString(), Is.EqualTo("Hard"));
        AssertGameplaySettings(nextSession, 1.5f, 220, 260, .03f);

        ApplySettings(nextSession, "Custom", CustomSettings.GetValue(nextSession));
        AssertGameplaySettings(nextSession, 1.42f, 195, 235, .027f);
    }

    private static GameController LoadSettings()
    {
        var game = new MainModule().LoadController<GameController>(false);
        game.LoadGameSettings();
        return game;
    }

    private static void ApplySettings(GameController game, string difficulty, object draft) =>
        Apply.Invoke(game, new[] { Enum.Parse(Selected.PropertyType, difficulty), draft });

    private static void AssertGameplaySettings(GameController game, float exponent, int waveLimit, int arenaLimit, float growth)
    {
        Assert.That(game.GenerateParam, Is.EqualTo(exponent));
        Assert.That(game.MaxEnemyGenerateCount, Is.EqualTo(waveLimit));
        Assert.That(game.MaxEnemyCount, Is.EqualTo(arenaLimit));
        Assert.That(game.HpAddParam, Is.EqualTo(growth));
    }
}
