using UnityEngine;
using UnityEngine.SceneManagement;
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
    private const string GenerateParamKey = "MainModule.GameSettings.GenerateParam";
    private const string MaxEnemyGenerateCountKey = "MainModule.GameSettings.MaxEnemyGenerateCount";
    private const string MaxEnemyCountKey = "MainModule.GameSettings.MaxEnemyCount";
    private const string HpAddParamKey = "MainModule.GameSettings.HpAddParam";
    private const float DefaultGenerateParam = 1.3f;
    private const float DefaultHpAddParam = 0.02f;
    private static readonly string[] StartPrefabs = { nameof(StartPanel) };
    private static readonly string[] SettingsPrefabs = { nameof(GameSettingPanel) };
    private static readonly string[] ArenaPrefabs = { "Snake", nameof(GamePanel) };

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
        if (_finishedRunSeconds.HasValue) return;

        EndReason = reason;
        SetGameState(GameState.GameOver);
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
        SetMaxEnemyGenerateCount(PlayerPrefs.GetInt(MaxEnemyGenerateCountKey, 180));
        SetMaxEnemyCount(PlayerPrefs.GetInt(MaxEnemyCountKey, 200));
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
    /// <summary>
    /// 设置游戏状态
    /// </summary>
    /// <param name="state">游戏状态</param>
    public void SetGameState(GameState state)
    {
        if (state == GameState.GameOver)
        {
            _finishedRunSeconds ??= RunElapsedSeconds;
            ActivateState(state);
            return;
        }

        var (scene, prefabs) = state switch
        {
            GameState.Start => ("Start", StartPrefabs),
            GameState.GameSetting => ("Setting", SettingsPrefabs),
            GameState.Game => ("Game", ArenaPrefabs),
            _ => throw new System.ArgumentOutOfRangeException(nameof(state))
        };
        var controller = FSMController.GetFSM("GameState");
        if (controller && controller.GetInt("State") == (int)state && SceneManager.GetActiveScene().name == scene)
            return;

        Module.LoadController<SceneController>().LoadScene(scene, prefabs, () => ActivateState(state));
    }

    private void ActivateState(GameState state)
    {
        FSMController controller = FSMController.GetFSM("GameState");
        if (controller == null)
        {
            //还没有启动状态机，查询为空
            //启动一个状态机，其不会销毁，全局存在
            var gameState = AssetBundleManager.LoadAsset<RuntimeFSMController>(Module.ProjectName, "GameStateManager");
            //第三个参数把模块传递给状态机
            controller = FSMController.StartupFSM("GameState", gameState, Module);
        }

        //设置状态
        controller.SetInt("State", (int)state);
    }
    
    public void Restart() => SetGameState(GameState.Game);
}
    
