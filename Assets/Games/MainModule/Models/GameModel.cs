using UnityEngine;
using XFGameFramework;

internal enum GameDifficulty
{
    Normal = 0,
    Easy = 1,
    Hard = 2,
    Custom = 3
}

internal struct DifficultySettings
{
    internal static readonly DifficultySettings Standard = new(1.3f, 180, 200, .02f);

    internal float GenerateParam;
    internal int MaxEnemyGenerateCount;
    internal int MaxEnemyCount;
    internal float HpAddParam;

    internal DifficultySettings(float generateParam, int maxEnemyGenerateCount, int maxEnemyCount, float hpAddParam)
    {
        GenerateParam = generateParam;
        MaxEnemyGenerateCount = maxEnemyGenerateCount;
        MaxEnemyCount = maxEnemyCount;
        HpAddParam = hpAddParam;
    }

    internal static DifficultySettings ForPreset(GameDifficulty difficulty) => difficulty switch
    {
        GameDifficulty.Easy => new(1.15f, 150, 160, .01f),
        GameDifficulty.Hard => new(1.5f, 220, 260, .03f),
        _ => Standard
    };

    internal bool IsStandard => GenerateParam == Standard.GenerateParam && HpAddParam == Standard.HpAddParam
        && MaxEnemyGenerateCount == Standard.MaxEnemyGenerateCount && MaxEnemyCount == Standard.MaxEnemyCount;

    internal DifficultySettings Normalized()
    {
        var exponent = float.IsNaN(GenerateParam) || float.IsInfinity(GenerateParam)
            ? Standard.GenerateParam : Mathf.Clamp(GenerateParam, 1f, 2f);
        var healthGrowth = float.IsNaN(HpAddParam) || float.IsInfinity(HpAddParam)
            ? Standard.HpAddParam : Mathf.Clamp(HpAddParam, .01f, .05f);

        return new DifficultySettings(exponent, Mathf.Clamp(MaxEnemyGenerateCount, 150, 240),
            Mathf.Clamp(MaxEnemyCount, 150, 300), healthGrowth);
    }
}

public class GameModel : Model
{
    public int CurrentEnemies = 0;
    internal GameDifficulty Difficulty;
    internal DifficultySettings Settings = DifficultySettings.Standard;
    internal DifficultySettings CustomSettings = DifficultySettings.Standard;
}
