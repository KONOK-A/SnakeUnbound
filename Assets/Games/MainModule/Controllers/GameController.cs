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
    private const string GenerateParamKey = "MainModule.GameSettings.GenerateParam";
    private const string MaxEnemyGenerateCountKey = "MainModule.GameSettings.MaxEnemyGenerateCount";
    private const string MaxEnemyCountKey = "MainModule.GameSettings.MaxEnemyCount";
    private const string HpAddParamKey = "MainModule.GameSettings.HpAddParam";
    private const float DefaultGenerateParam = 1.3f;
    private const float DefaultHpAddParam = 0.02f;
    private const int DefaultWaveLimit = 180;
    private const int DefaultEnemyLimit = 200;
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
    public int MaxEnemyCount => GetGameModel().MaxEnemyCount;
    public int MaxEnemyGenerateCount => GetGameModel().MaxEnemyGenerateCount;
    public float GenerateParam => GetGameModel().GenerateParam;
    public float HpAddParam => GetGameModel().HpAddParam;
    internal bool UsesStandardSettings
    {
        get
        {
            var settings = GetGameModel();
            return settings.GenerateParam == DefaultGenerateParam && settings.HpAddParam == DefaultHpAddParam
                && settings.MaxEnemyGenerateCount == DefaultWaveLimit && settings.MaxEnemyCount == DefaultEnemyLimit;
        }
    }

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
        GetGameModel().MaxEnemyCount = Mathf.Clamp(count, 150, 300);
    }

    public void SetMaxEnemyGenerateCount(int count)
    {
        GetGameModel().MaxEnemyGenerateCount = Mathf.Clamp(count, 150, 240);
    }
    public void SetGenerateParam(float value)
    {
        GetGameModel().GenerateParam = float.IsNaN(value) || float.IsInfinity(value)
            ? DefaultGenerateParam
            : Mathf.Clamp(value, 1f, 2f);
    }
    public void SetHpAddParam(float value)
    {
        GetGameModel().HpAddParam = float.IsNaN(value) || float.IsInfinity(value)
            ? DefaultHpAddParam
            : Mathf.Clamp(value, 0.01f, 0.05f);
    }

    public void LoadGameSettings()
    {
        SetGenerateParam(PlayerPrefs.GetFloat(GenerateParamKey, DefaultGenerateParam));
        SetMaxEnemyGenerateCount(PlayerPrefs.GetInt(MaxEnemyGenerateCountKey, DefaultWaveLimit));
        SetMaxEnemyCount(PlayerPrefs.GetInt(MaxEnemyCountKey, DefaultEnemyLimit));
        SetHpAddParam(PlayerPrefs.GetFloat(HpAddParamKey, DefaultHpAddParam));
    }

    public void SaveGameSettings()
    {
        var model = GetGameModel();
        PlayerPrefs.SetFloat(GenerateParamKey, model.GenerateParam);
        PlayerPrefs.SetInt(MaxEnemyGenerateCountKey, model.MaxEnemyGenerateCount);
        PlayerPrefs.SetInt(MaxEnemyCountKey, model.MaxEnemyCount);
        PlayerPrefs.SetFloat(HpAddParamKey, model.HpAddParam);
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
