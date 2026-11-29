using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using XFABManager;
using XFFSM;
using XFGameFramework;
using Object = UnityEngine.Object;

public class GameRunFlowPlayModeTests
{
    private const string ControlsHintSeenKey = "MainModule.ControlsHintSeen";
    private bool _ownsSession;
    private int? _savedHintPreference;
    private float _savedTimeScale;
    private int _savedFrameRate;

    [UnityTest]
    public IEnumerator FirstRunShowsControlsAndWavesThenSettlesAtBoundaryAndResetsOnRetry()
    {
        SaveSession();
        PlayerPrefs.DeleteKey(ControlsHintSeenKey);

        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Single);
        yield return WaitFor(() =>
        {
            var loading = Find<LoadingPanel>();
            if (loading)
            {
                var fade = loading.transform.Find("Scene Fade").GetComponent<RawImage>();
                var opacity = fade.material.HasProperty("_Opacity") ? fade.material.GetFloat("_Opacity") : fade.color.a;
                Assert.That(opacity, Is.Zero, "The sand sweep is reserved for scene transitions.");
            }
            return Find<StartPanel>() && !loading;
        }, "main menu");
        var fsm = FSMController.GetFSM("GameState");
        var game = ModuleManager.GetModule<MainModule>().LoadController<GameController>();
        Assert.That(fsm.GetCurrentStateInfo(0).data.name, Is.EqualTo("Menu"));
        game.SetGameState(GameState.Game);
        Assert.That(fsm.GetCurrentStateInfo("Scene Travel").data.name, Is.EqualTo("Idle"),
            "A run request from the menu must not arm a later scene transition.");

        Find<StartPanel>().OnBtnStartClicked();
        yield return WaitFor(() => Find<GameSettingPanel>() && !Find<LoadingPanel>(), "game settings");
        Assert.That(fsm.GetCurrentStateInfo(0).data.name, Is.EqualTo("Settings"));
        Assert.IsNull(Find<GamePanel>());
        game.SetGenerateParam(1.3f);
        game.SetHpAddParam(.02f);
        game.SetMaxEnemyGenerateCount(180);
        game.SetMaxEnemyCount(200);
        game.SetGameState(GameState.Game);
        yield return WaitFor(() => Find<GamePanel>() && Find<SnakeHead>() && !Find<LoadingPanel>(), "first run");

        var hud = Find<GamePanel>();
        var head = Find<SnakeHead>();
        var wave = Label(hud, "WaveStatus");
        var hint = hud.transform.Find("FirstRunControls").gameObject;
        var warning = hud.transform.Find("BoundaryWarning").gameObject;
        Assert.AreEqual("00:00", hud.timeText.text);
        Assert.AreEqual("第 1 波  ·  下波 00:18", wave.text);
        Assert.IsTrue(hint.activeInHierarchy);
        Assert.IsFalse(warning.activeInHierarchy);

        var sceneHandle = SceneManager.GetActiveScene().handle;
        Assert.That(fsm.GetCurrentStateInfo(0, "Arena").data.name, Is.EqualTo("Playing"));
        hud.OnBtnPauseClicked();
        yield return WaitFor(() => Find<PausePanel>(), "pause");
        Assert.That(fsm.GetCurrentStateInfo(0).data.name, Is.EqualTo("Arena"));
        Assert.That(fsm.GetCurrentStateInfo(0, "Arena").data.name, Is.EqualTo("Paused"));
        var pausedTime = hud.timeText.text;
        var pausedWave = wave.text;
        yield return new WaitForSecondsRealtime(1.15f);
        Assert.AreEqual(0f, Time.timeScale);
        Assert.AreEqual(pausedTime, hud.timeText.text);
        Assert.AreEqual(pausedWave, wave.text);
        Assert.IsTrue(hint.activeInHierarchy);
        Find<PausePanel>().OnBtnBackClick();
        Assert.AreEqual(1f, Time.timeScale);
        Assert.That(fsm.GetCurrentStateInfo(0, "Arena").data.name, Is.EqualTo("Playing"));
        Assert.AreEqual(sceneHandle, SceneManager.GetActiveScene().handle);
        Assert.AreSame(hud, Find<GamePanel>());
        Assert.AreSame(head, Find<SnakeHead>());

        // Hold the snake in place while allowing the real wave clock to advance.
        head.InputDisable = true;
        head.enabled = false;
        head.rigidBody.simulated = false;
        Time.timeScale = 4f;
        yield return WaitFor(() => !hint.activeSelf, "first-run hint to expire");
        Assert.AreEqual(1, PlayerPrefs.GetInt(ControlsHintSeenKey));
        yield return WaitFor(() => wave.text.StartsWith("第 2 波", StringComparison.Ordinal), "second wave");
        Assert.AreEqual("第 2 波  ·  下波 00:23", wave.text);
        Time.timeScale = 1f;

        var arena = GameObject.Find("Border").GetComponent<PolygonCollider2D>();
        var marking = arena.transform.Find("Arena Boundary Marking");
        Assert.IsNotNull(marking);
        var strips = marking.GetComponentsInChildren<SpriteRenderer>();
        Assert.AreEqual(arena.GetPath(0).Length, strips.Length);
        Assert.IsTrue(strips.Any(strip => strip.bounds.size.x > strip.bounds.size.y
            && Mathf.Abs(strip.bounds.max.y - arena.bounds.max.y) < .01f));

        var headCollider = head.GetComponent<Collider2D>();
        head.rigidBody.simulated = true;
        Physics2D.SyncTransforms();
        var frontOffset = headCollider.bounds.max.y - head.rigidBody.position.y;
        Assert.Greater(frontOffset, 0f);
        var northEdge = arena.bounds.max.y - frontOffset;
        MoveTo(head, new Vector2(-3f, northEdge - 5f));
        head.enabled = true;
        yield return WaitFor(() => warning.activeInHierarchy, "boundary warning to appear before contact");
        Assert.IsNull(Find<GameOverPanel>());
        MoveTo(head, Vector2.zero);
        yield return WaitFor(() => !warning.activeInHierarchy, "boundary warning to clear in the interior");

        var timeBeforeBoundary = hud.timeText.text;
        MoveTo(head, new Vector2(-3f, northEdge - .03f));
        yield return WaitFor(() => Find<GameOverPanel>(), "arena boundary game over");

        var result = Find<GameOverPanel>();
        Assert.That(headCollider.bounds.max.y, Is.LessThanOrEqualTo(arena.bounds.max.y));
        Assert.AreEqual("驶出作战区域", Label(result, "ReasonText").text);
        Assert.AreEqual($"存活时间  {timeBeforeBoundary}", Label(result, "TimeText").text);
        Assert.AreEqual(0f, Time.timeScale);
        result.OnBtnRestartClick();
        yield return WaitFor(() => Find<GamePanel>() && Find<GamePanel>() != hud && !Find<LoadingPanel>(), "retry");

        var retryHud = Find<GamePanel>();
        Assert.AreEqual(1000f, Find<SnakeHead>().Hp);
        Assert.AreEqual("00:00", retryHud.timeText.text);
        Assert.AreEqual("第 1 波  ·  下波 00:18", Label(retryHud, "WaveStatus").text);
        Assert.IsFalse(retryHud.transform.Find("FirstRunControls").gameObject.activeSelf);
        Assert.AreEqual(1f, Time.timeScale);

        var retryHead = Find<SnakeHead>();
        retryHead.OnDamage(retryHead.Hp);
        yield return WaitFor(() => Find<GameOverPanel>(), "head health game over");
        result = Find<GameOverPanel>();
        Assert.AreEqual("车头生命耗尽", Label(result, "ReasonText").text);
        Assert.AreEqual("存活时间  00:00", Label(result, "TimeText").text);
        result.OnBtnMainMenuClick();
        yield return WaitFor(() => Find<StartPanel>() && !Find<LoadingPanel>()
            && SceneManager.GetActiveScene().name == "Start", "return to menu");
        Assert.AreEqual(1f, Time.timeScale);
#if !UNITY_EDITOR
        var projectName = ModuleManager.GetModule<MainModule>().ProjectName;
        var retainedAssets = AssetBundleManager.BundleLoadedAssets[projectName].Values
            .SelectMany(bundle => bundle.Values).ToArray();
        Assert.IsTrue(retainedAssets.OfType<RuntimeFSMController>().Any(asset => asset && asset.name == "GameStateManager"),
            "Returning to the menu must preserve the shared game state machine.");
        Assert.IsFalse(Resources.FindObjectsOfTypeAll<AudioClip>().Any(clip => clip && clip.name == "02"),
            "The old arena's background music must be released after returning to the menu.");
#endif
    }

#if !UNITY_EDITOR
    [UnityTest]
    public IEnumerator SettingsPreparesArenaPrefabsAndReturningToMenuReleasesThem()
    {
        SaveSession();
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Single);
        yield return WaitFor(() => Find<StartPanel>() && !Find<LoadingPanel>(), "main menu");

        var projectName = ModuleManager.GetModule<MainModule>().ProjectName;
        Find<StartPanel>().OnBtnStartClicked();
        yield return WaitFor(() => Find<GameSettingPanel>() && !Find<LoadingPanel>(), "game settings");
        yield return WaitFor(() => IsPrefabLoaded(projectName, "Snake") && IsPrefabLoaded(projectName, nameof(GamePanel)),
            "arena prefabs to preload while settings is open");
        Assert.AreEqual("Setting", SceneManager.GetActiveScene().name);
        Assert.IsNull(Find<SnakeHead>());
        Assert.IsNull(Find<GamePanel>());

        Find<GameSettingPanel>().OnBtnBackToMenu();
        yield return WaitFor(() => Find<StartPanel>() && !Find<LoadingPanel>(), "return from settings to menu");
        Assert.IsFalse(IsPrefabLoaded(projectName, "Snake"));
        Assert.IsFalse(IsPrefabLoaded(projectName, nameof(GamePanel)));
    }

    private static bool IsPrefabLoaded(string projectName, string prefabName) =>
        AssetBundleManager.BundleLoadedAssets[projectName].Values.SelectMany(bundle => bundle.Values)
            .OfType<GameObject>().Any(prefab => prefab && prefab.name == prefabName);
#endif

    private void SaveSession()
    {
        Assert.IsNull(ModuleManager.GetModule<MainModule>());
        Assert.IsNull(FSMController.GetFSM("GameState"));
        _savedHintPreference = PlayerPrefs.HasKey(ControlsHintSeenKey) ? PlayerPrefs.GetInt(ControlsHintSeenKey) : null;
        _savedTimeScale = Time.timeScale;
        _savedFrameRate = Application.targetFrameRate;
        _ownsSession = true;
    }

    [UnityTearDown]
    public IEnumerator ReleaseSession()
    {
        if (!_ownsSession) yield break;
        FSMController.RemoveFSM("GameState");
        yield return null;
        if (ModuleManager.GetModule<MainModule>() != null) ModuleManager.CloseModule<MainModule>();
        if (_savedHintPreference.HasValue) PlayerPrefs.SetInt(ControlsHintSeenKey, _savedHintPreference.Value);
        else PlayerPrefs.DeleteKey(ControlsHintSeenKey);
        PlayerPrefs.Save();
        Time.timeScale = _savedTimeScale;
        Application.targetFrameRate = _savedFrameRate;
        _ownsSession = false;
        yield return null;
    }

    private static T Find<T>() where T : Component => Object.FindFirstObjectByType<T>();

    private static void MoveTo(SnakeHead head, Vector2 position)
    {
        head.transform.position = position;
        head.rigidBody.position = position;
        Physics2D.SyncTransforms();
    }

    private static Text Label(Component panel, string name) =>
        panel.GetComponentsInChildren<Text>(true).Single(text => text.name == name);

    private static IEnumerator WaitFor(Func<bool> ready, string stage)
    {
        var deadline = Time.realtimeSinceStartup + 15f;
        while (!ready() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsTrue(ready(), $"Timed out waiting for {stage}.");
    }
}
