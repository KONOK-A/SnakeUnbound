using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using XFGameFramework;
using XFFSM;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

public class GameWaveSpawnPlayModeTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string HintPreference = "MainModule.ControlsHintSeen";

    private GameController _game;
    private bool _ownsSession;
    private float _timeScale;
    private int _frameRate;
    private int? _savedHint;
    private Random.State _randomState;

    [UnityTest]
    public IEnumerator AFullArenaKeepsOneWaveAndReleasesASpawnNearTheMovedPlayer()
    {
        yield return BeginArenaLoad();
        yield return WaitFor(() => Object.FindFirstObjectByType<GamePanel>(), "game HUD");

        var arenaController = ModuleManager.GetModule<MainModule>().LoadController<ArenaController>();
        var queue = (ICollection)typeof(ArenaController).GetField("_pendingEnemies", PrivateInstance).GetValue(arenaController);
        yield return WaitFor(() => queue.Count == 0 && _game.CurrentEnemyCount == 3, "first wave to finish spawning");
        var head = Object.FindFirstObjectByType<SnakeHead>();
        head.enabled = false;
        head.rigidBody.linearVelocity = Vector2.zero;
        head.rigidBody.simulated = false;
        var previousEnemies = Object.FindObjectsByType<EnemyBase>(FindObjectsSortMode.None);
        var generate = typeof(ArenaController).GetMethod("QueueWave", PrivateInstance);
        var limit = _game.MaxEnemyCount;

        _game.SetEnemyCount(limit);
        MoveTo(head, new Vector2(0f, -35f));
        Random.InitState(53);
        generate.Invoke(arenaController, new object[] { 180 });
        generate.Invoke(arenaController, new object[] { 6 });
        var pendingAtCap = queue.Count;

        var currentPosition = new Vector2(-3f, 91f);
        MoveTo(head, currentPosition);
        yield return new WaitForSeconds(.3f);
        Assert.That(queue.Count, Is.EqualTo(pendingAtCap), "A full arena must keep the current wave waiting.");
        Assert.That(Object.FindObjectsByType<EnemyBase>(FindObjectsSortMode.None), Is.EquivalentTo(previousEnemies));

        _game.SetEnemyCount(limit - 1);
        yield return WaitFor(() => _game.CurrentEnemyCount == limit, "one freed slot to fill");
        var spawned = Object.FindObjectsByType<EnemyBase>(FindObjectsSortMode.None).Except(previousEnemies).Single();
        var spawnPosition = (Vector2)spawned.transform.position;
        var arena = GameObject.Find("Border").GetComponent<PolygonCollider2D>();
        var obstacles = Physics2D.OverlapCircleAll(spawnPosition, 1.5f, LayerMask.GetMask("Wall", "Item"));

        Assert.That(Vector2.Distance(currentPosition, spawnPosition), Is.InRange(14f, 31f),
            "The delayed enemy should spawn near the player's current position.");
        Assert.That(arena.OverlapPoint(spawnPosition), Is.True, "The spawn must be inside the arena.");
        Assert.That(obstacles.All(collider => collider.isTrigger), Is.True, "A spawn must leave room around walls.");
        Assert.That(pendingAtCap, Is.EqualTo(6), "Only the latest wave should remain pending.");
        Assert.That(queue.Count, Is.EqualTo(5), "One freed slot must consume exactly one pending spawn.");
    }

    [UnityTest]
    public IEnumerator NewRunStartsDirectlyAndRetryWaitsForTheArenaToFadeIn()
    {
        yield return BeginArenaLoad();
        yield return WaitFor(() => Object.FindFirstObjectByType<LoadingPanel>()
            && !Object.FindFirstObjectByType<GamePanel>(), "arena loading panel");
        var fsm = FSMController.GetFSM("GameState");
        Assert.That(fsm.GetCurrentStateInfo(0).data.name, Is.EqualTo("Settings"), "The active presentation must survive while travel loads.");
        Assert.That(fsm.GetCurrentStateInfo("Scene Travel").data.name, Is.EqualTo("Loading"));
        var camera = typeof(ArenaController).GetField("_virtualCamera", PrivateInstance);

        yield return WaitFor(() => Object.FindFirstObjectByType<GamePanel>(), "game HUD");
        var arenaController = ModuleManager.GetModule<MainModule>().LoadController<ArenaController>();
        Assert.That(camera.GetValue(arenaController), Is.Not.Null);
        Assert.That(Time.timeScale, Is.EqualTo(1f), "A new run must start as soon as the arena is ready.");
        yield return WaitFor(() => !Object.FindFirstObjectByType<LoadingPanel>(), "arena ready");

        _game.SetGameState(GameState.GameOver);
        yield return WaitFor(() => Object.FindFirstObjectByType<GameOverPanel>(), "game over");
        Assert.That(camera.GetValue(arenaController), Is.Null, "Leaving gameplay must release its camera reference.");
        Assert.That(fsm.GetCurrentStateInfo(0).data.name, Is.EqualTo("Results"));
        Assert.DoesNotThrow(() => typeof(ArenaController).GetMethod("Tick", PrivateInstance).Invoke(arenaController, null));

        Object.FindFirstObjectByType<GameOverPanel>().OnBtnRestartClick();
        yield return WaitFor(() => Object.FindFirstObjectByType<LoadingPanel>()
            && !Object.FindFirstObjectByType<GamePanel>(), "arena retry loading panel");
        Assert.That(fsm.GetCurrentStateInfo(0).data.name, Is.EqualTo("Results"));
        Assert.That(fsm.GetCurrentStateInfo("Scene Travel").data.name, Is.EqualTo("Loading"));
        yield return WaitFor(() => Object.FindFirstObjectByType<GamePanel>(), "retry HUD");
        Assert.That(camera.GetValue(arenaController), Is.Not.Null);
        Assert.That(fsm.GetCurrentStateInfo(0).data.name, Is.EqualTo("Arena"));
        Assert.That(fsm.GetCurrentStateInfo("Scene Travel").data.name, Is.EqualTo("Loading"));
        Assert.That(Time.timeScale, Is.EqualTo(0f));
        yield return WaitFor(() => !Object.FindFirstObjectByType<LoadingPanel>(), "retry fade-in");
        Assert.That(fsm.GetCurrentStateInfo("Scene Travel").data.name, Is.EqualTo("Idle"));
        Assert.That(Time.timeScale, Is.EqualTo(1f));
    }

    [UnityTest]
    public IEnumerator EndingARetryDuringRevealKeepsTheResultsFrozen()
    {
        yield return BeginArenaLoad();
        yield return WaitFor(() => Object.FindFirstObjectByType<GamePanel>()
            && !Object.FindFirstObjectByType<LoadingPanel>(), "first arena ready");

        _game.SetGameState(GameState.GameOver);
        yield return WaitFor(() => Object.FindFirstObjectByType<GameOverPanel>(), "first results");
        Object.FindFirstObjectByType<GameOverPanel>().OnBtnRestartClick();
        yield return WaitFor(() => Object.FindFirstObjectByType<GamePanel>()
            && Object.FindFirstObjectByType<LoadingPanel>(), "retry under the reveal");
        Assert.That(Time.timeScale, Is.EqualTo(0f));

        var head = Object.FindFirstObjectByType<SnakeHead>();
        head.OnDamage(head.Hp);
        yield return WaitFor(() => Object.FindFirstObjectByType<GameOverPanel>()
            && !Object.FindFirstObjectByType<LoadingPanel>(), "results after the retry reveal");
        Assert.That(Time.timeScale, Is.EqualTo(0f), "The scene reveal must not release the results freeze.");

        Object.FindFirstObjectByType<GameOverPanel>().OnBtnMainMenuClick();
        yield return WaitFor(() => Object.FindFirstObjectByType<StartPanel>()
            && !Object.FindFirstObjectByType<LoadingPanel>(), "menu after results");
        Assert.That(Time.timeScale, Is.EqualTo(1f));
    }

    [UnityTearDown]
    public IEnumerator ReleaseSession()
    {
        if (!_ownsSession) yield break;
        FSMController.RemoveFSM("GameState");
        yield return null;
        if (ModuleManager.GetModule<MainModule>() != null) ModuleManager.CloseModule<MainModule>();
        if (_savedHint.HasValue) PlayerPrefs.SetInt(HintPreference, _savedHint.Value);
        else PlayerPrefs.DeleteKey(HintPreference);
        PlayerPrefs.Save();
        Time.timeScale = _timeScale;
        Application.targetFrameRate = _frameRate;
        Random.state = _randomState;
        _ownsSession = false;
        yield return null;
    }

    private IEnumerator BeginArenaLoad()
    {
        Assert.IsNull(ModuleManager.GetModule<MainModule>());
        Assert.IsNull(FSMController.GetFSM("GameState"));
        _timeScale = Time.timeScale;
        _frameRate = Application.targetFrameRate;
        _savedHint = PlayerPrefs.HasKey(HintPreference) ? PlayerPrefs.GetInt(HintPreference) : null;
        _randomState = Random.state;
        _ownsSession = true;
        PlayerPrefs.SetInt(HintPreference, 1);
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Single);
        yield return WaitFor(() => Object.FindFirstObjectByType<StartPanel>()
            && !Object.FindFirstObjectByType<LoadingPanel>(), "main menu");
        Object.FindFirstObjectByType<StartPanel>().OnBtnStartClicked();
        yield return WaitFor(() => Object.FindFirstObjectByType<GameSettingPanel>()
            && !Object.FindFirstObjectByType<LoadingPanel>(), "game settings");
        _game = ModuleManager.GetModule<MainModule>().LoadController<GameController>();
        _game.SetGameState(GameState.Game);
    }

    private static void MoveTo(SnakeHead head, Vector2 position)
    {
        head.transform.position = position;
        head.rigidBody.position = position;
        Physics2D.SyncTransforms();
    }

    private static IEnumerator WaitFor(Func<bool> ready, string stage)
    {
        var deadline = Time.realtimeSinceStartup + 15f;
        while (!ready() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsTrue(ready(), $"Timed out waiting for {stage}.");
    }
}
