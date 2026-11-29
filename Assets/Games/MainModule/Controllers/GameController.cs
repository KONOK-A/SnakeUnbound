using UnityEngine;
using XFABManager;
using XFFSM;
using XFGameFramework;

public enum GameState
{
    Start,
    GameSetting,
    Game,
    GameOver
}

internal enum GameEndReason
{
    Unspecified,
    ObstacleCollision,
    ArenaBoundary,
    HeadHealthDepleted
}

public class GameController : Controller
{
    internal const string StateMachineName = "GameState";
    internal const string SceneTravelLayer = "Scene Travel";
    private const string SceneFlowAssetName = "GameSceneFlow";
    internal const string StateMachineAssetName = "GameStateManager";
    private const string DifficultyKey = "MainModule.GameSettings.Difficulty";
    private const string GenerateParamKey = "MainModule.GameSettings.GenerateParam";
    private const string MaxEnemyGenerateCountKey = "MainModule.GameSettings.MaxEnemyGenerateCount";
    private const string MaxEnemyCountKey = "MainModule.GameSettings.MaxEnemyCount";
    private const string HpAddParamKey = "MainModule.GameSettings.HpAddParam";
    private static readonly string[] StartPrefabs = { nameof(StartPanel) };
    private static readonly string[] SettingsPrefabs = { nameof(GameSettingPanel) };
    private static readonly string[] ArenaPrefabs = { "Snake", nameof(GamePanel) };

    private FSMController _fsm;
    private GameState? _pendingScene;
    private double? _runStartedAt;
    private int? _finishedRunSeconds;

    internal int RunElapsedSeconds => _finishedRunSeconds ?? (_runStartedAt is double start
        ? (int)System.Math.Max(0d, Time.timeAsDouble - start)
        : 0);
    internal GameEndReason EndReason { get; private set; }

    internal void BeginRun()
    {
        _runStartedAt = Time.timeAsDouble;
        _finishedRunSeconds = null;
        EndReason = GameEndReason.Unspecified;
    }

    internal void FinishRun(GameEndReason reason)
    {
        if (Phase != "Arena" || _finishedRunSeconds.HasValue || _pendingScene == GameState.Start) return;

        _finishedRunSeconds = RunElapsedSeconds;
        EndReason = reason;
        if (_pendingScene == GameState.Game)
            Module.LoadController<SceneController>().HandOffGameplayFreeze();
        _fsm.SetTrigger("RunEnded");
    }

    private GameModel GetGameModel()
    {
        GameModel model = Module.LoadModel<GameModel>();
        if (model == null)
        {
            model = new GameModel();
            Module.AddModel(model);
        }
        return model;
    }
    public bool IsEnemyFull => CurrentEnemyCount >= MaxEnemyCount;
    public int CurrentEnemyCount => GetGameModel().CurrentEnemies;
    public int MaxEnemyCount => GetGameModel().Settings.MaxEnemyCount;
    public int MaxEnemyGenerateCount => GetGameModel().Settings.MaxEnemyGenerateCount;
    public float GenerateParam => GetGameModel().Settings.GenerateParam;
    public float HpAddParam => GetGameModel().Settings.HpAddParam;
    internal GameDifficulty SelectedDifficulty => GetGameModel().Difficulty;
    internal DifficultySettings CustomSettings => GetGameModel().CustomSettings;
    internal bool UsesStandardSettings => GetGameModel().Settings.IsStandard;
    internal bool UsesTunedOpening => SelectedDifficulty is GameDifficulty.Easy or GameDifficulty.Hard || UsesStandardSettings;

    public void AddEnemyCount()
    {
        GetGameModel().CurrentEnemies += 1;
    }

    public void ReduceEnemyCount()
    {
        GetGameModel().CurrentEnemies -= 1;
    }

    public void SetMaxEnemyCount(int count)
    {
        var settings = GetGameModel().Settings;
        settings.MaxEnemyCount = count;
        ApplyDifficulty(GameDifficulty.Custom, settings);
    }

    public void SetMaxEnemyGenerateCount(int count)
    {
        var settings = GetGameModel().Settings;
        settings.MaxEnemyGenerateCount = count;
        ApplyDifficulty(GameDifficulty.Custom, settings);
    }

    public void SetGenerateParam(float value)
    {
        var settings = GetGameModel().Settings;
        settings.GenerateParam = value;
        ApplyDifficulty(GameDifficulty.Custom, settings);
    }

    public void SetHpAddParam(float value)
    {
        var settings = GetGameModel().Settings;
        settings.HpAddParam = value;
        ApplyDifficulty(GameDifficulty.Custom, settings);
    }

    internal void ApplyDifficulty(GameDifficulty difficulty, DifficultySettings customSettings)
    {
        var model = GetGameModel();
        model.Difficulty = difficulty;
        if (difficulty == GameDifficulty.Custom)
        {
            model.CustomSettings = customSettings.Normalized();
            model.Settings = model.CustomSettings;
        }
        else
        {
            model.Settings = DifficultySettings.ForPreset(difficulty);
        }
    }

    public void LoadGameSettings()
    {
        var defaults = DifficultySettings.Standard;
        var customSettings = new DifficultySettings(
            PlayerPrefs.GetFloat(GenerateParamKey, defaults.GenerateParam),
            PlayerPrefs.GetInt(MaxEnemyGenerateCountKey, defaults.MaxEnemyGenerateCount),
            PlayerPrefs.GetInt(MaxEnemyCountKey, defaults.MaxEnemyCount),
            PlayerPrefs.GetFloat(HpAddParamKey, defaults.HpAddParam)).Normalized();
        GetGameModel().CustomSettings = customSettings;

        // Older saves only recorded the four numbers. Retain non-default settings as Custom.
        var fallback = customSettings.IsStandard ? GameDifficulty.Normal : GameDifficulty.Custom;
        var stored = (GameDifficulty)PlayerPrefs.GetInt(DifficultyKey, (int)fallback);
        ApplyDifficulty(System.Enum.IsDefined(typeof(GameDifficulty), stored) ? stored : fallback, customSettings);
    }

    public void SaveGameSettings()
    {
        var model = GetGameModel();
        PlayerPrefs.SetInt(DifficultyKey, (int)model.Difficulty);
        if (model.Difficulty == GameDifficulty.Custom)
        {
            var settings = model.CustomSettings;
            PlayerPrefs.SetFloat(GenerateParamKey, settings.GenerateParam);
            PlayerPrefs.SetInt(MaxEnemyGenerateCountKey, settings.MaxEnemyGenerateCount);
            PlayerPrefs.SetInt(MaxEnemyCountKey, settings.MaxEnemyCount);
            PlayerPrefs.SetFloat(HpAddParamKey, settings.HpAddParam);
        }
        PlayerPrefs.Save();
    }

    public void SetEnemyCount(int count)
    {
        GetGameModel().CurrentEnemies = count;
    }

    internal void PrepareArena()
    {
        var scenes = Module.LoadController<SceneController>();
        foreach (var prefab in ArenaPrefabs) scenes.LoadArenaPrefab(prefab);
    }

    internal void StartFlow()
    {
        if (_fsm) return;

        var gameplay = AssetBundleManager.LoadAsset<RuntimeFSMController>(Module.ProjectName, StateMachineAssetName);
        var travel = AssetBundleManager.LoadAsset<RuntimeFSMController>(Module.ProjectName, SceneFlowAssetName);
        if (!gameplay || !travel)
            throw new System.InvalidOperationException("MainModule is missing a game flow state machine.");

        _fsm = FSMController.StartupFSM(StateMachineName, gameplay, Module);
        _fsm.AddRuntimeFSMController(travel, SceneTravelLayer);
        RequestScene(GameState.Start);
    }

    // Preserve the module's public game-state entry point. The graph owns the legal edges.
    public void SetGameState(GameState state)
    {
        if (state == GameState.GameOver)
        {
            FinishRun(GameEndReason.Unspecified);
            return;
        }

        var allowed = state switch
        {
            GameState.Start => Phase is "Boot" or "Settings" or "Arena" or "Results",
            GameState.GameSetting => Phase == "Menu",
            GameState.Game => Phase is "Settings" or "Results",
            _ => throw new System.ArgumentOutOfRangeException(nameof(state))
        };
        if (allowed && !_pendingScene.HasValue) RequestScene(state);
    }

    public void Restart() => SetGameState(GameState.Game);

    internal void Pause()
    {
        if (!_pendingScene.HasValue && ArenaPhase == "Playing") _fsm.SetTrigger("PauseRequested");
    }

    internal void Resume()
    {
        if (!_pendingScene.HasValue && ArenaPhase == "Paused") _fsm.SetTrigger("ResumeRequested");
    }

    private string Phase => _fsm ? _fsm.GetCurrentStateInfo(0)?.data.name : null;
    private string ArenaPhase => _fsm ? _fsm.GetCurrentStateInfo(0, "Arena")?.data.name : null;

    private void RequestScene(GameState destination)
    {
        _pendingScene = destination;
        _fsm.SetTrigger("TravelRequested");
    }

    internal void LoadPendingScene()
    {
        var (scene, prefabs, ready) = _pendingScene switch
        {
            GameState.Start => ("Start", StartPrefabs, "MenuReady"),
            GameState.GameSetting => ("Setting", SettingsPrefabs, "SettingsReady"),
            GameState.Game => ("Game", ArenaPrefabs, "ArenaReady"),
            _ => throw new System.InvalidOperationException("Scene travel has no destination.")
        };

        Module.LoadController<SceneController>().LoadScene(scene, prefabs, () =>
        {
            if (_fsm) _fsm.SetTrigger(ready);
        }, FinishSceneTravel);
    }

    private void FinishSceneTravel()
    {
        _pendingScene = null;
        if (_fsm && _fsm.isActiveAndEnabled) _fsm.SetTrigger("TravelFinished");
    }

    public override void OnExit()
    {
        var fsm = _fsm;
        _fsm = null;
        _pendingScene = null;
        if (!fsm) return;

        // Close active states before the module can be reused by XF.
        fsm.enabled = false;
        if (FSMController.GetFSM(StateMachineName) == fsm) FSMController.RemoveFSM(StateMachineName);
    }
}
