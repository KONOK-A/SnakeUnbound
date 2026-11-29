using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using XFABManager;
using XFGameFramework;

public class SceneController : Controller
{
    private readonly ArenaResources _arenaResources = new();
    private Coroutine _transition;
    private float? _gameplayTimeScale;
    private LoadAssetRequest[] _prefabRequests;

    private bool IsTransitioning => _transition != null;

    internal void LoadScene(string sceneName, string[] prefabs, Action onReady, Action onFinished)
    {
        if (IsTransitioning) return;
        _transition = CoroutineStarter.Start(LoadSceneExecute(sceneName, prefabs, onReady, onFinished));
    }

    internal LoadAssetRequest LoadArenaPrefab(string assetName) =>
        _arenaResources.LoadPrefab(Module.ProjectName, assetName);

    private IEnumerator LoadSceneExecute(string sceneName, string[] prefabs, Action onReady, Action onFinished)
    {
        var overlay = LoadingPanel.Current;
        var currentScene = SceneManager.GetActiveScene();
        var previousScene = currentScene.name;
        var previousHandle = currentScene.GetHashCode();
        var enteringArena = sceneName == "Game";
        var returningToMenu = sceneName == "Start" && (previousScene is "Game" or "Setting");
        // Startup uses the studio intro. A new run cuts directly to the arena.
        var useSweep = previousScene != "Main" && (!enteringArena || previousScene == "Game");
        try
        {
            LoadDestinationPrefabs(prefabs, enteringArena);
            if (overlay)
            {
                overlay.BeginSceneWait(useSweep);
                if (useSweep)
                {
                    yield return overlay.Cover();
                    // XFAB activates the scene as soon as it loads.
                    yield return null;
                }
            }

            while (true)
            {
                string error = null;
                for (var i = 0; i < _prefabRequests.Length; i++)
                {
                    var prefabRequest = _prefabRequests[i];
                    if (!prefabRequest.isDone) yield return prefabRequest;
                    if (!prefabRequest.asset || !string.IsNullOrEmpty(prefabRequest.error))
                        error ??= $"Could not prepare '{prefabs[i]}': {prefabRequest.error}";
                }

                if (error == null)
                {
                    var request = AssetBundleManager.LoadSceneAsynchrony(Module.ProjectName, sceneName, LoadSceneMode.Single);
                    yield return request;
                    if (string.IsNullOrEmpty(request.error)) break;
                    error = request.error;
                }

                Debug.LogError($"Could not load scene '{sceneName}': {error}");
                if (!overlay)
                {
                    yield return null;
                    yield break;
                }
                yield return overlay.WaitForRetry("场景加载失败");
                overlay.BeginWait(useSweep);
                LoadDestinationPrefabs(prefabs, enteringArena);
            }

            if (previousScene is "Start" or "Setting" or "Game") _arenaResources.RecordSceneExit(previousHandle);
            // Finish any old music entries before the menu starts its own track.
            if (returningToMenu && previousScene == "Game") AudioPlayer.Stop(AudioController.MusicName);
            onReady();
            // The destination state enters synchronously; let its camera settle before revealing.
            yield return null;
            if (returningToMenu) yield return _arenaResources.Release(Module.ProjectName);
            if (overlay && useSweep) yield return overlay.Reveal();
            else if (overlay && previousScene == "Main") yield return overlay.WaitForStartupIntro();
        }
        finally
        {
            FinishTransition();
            onFinished();
        }
    }

    private void LoadDestinationPrefabs(string[] prefabs, bool enteringArena)
    {
        // Keep the requests alive until the scene has constructed its views.
        _prefabRequests = new LoadAssetRequest[prefabs.Length];
        for (var i = 0; i < prefabs.Length; i++)
        {
            _prefabRequests[i] = enteringArena
                ? LoadArenaPrefab(prefabs[i])
                : AssetBundleManager.LoadAssetAsync<GameObject>(Module.ProjectName, prefabs[i]);
        }
    }

    internal void HoldGameplayUntilReveal()
    {
        var overlay = LoadingPanel.Current;
        if (!IsTransitioning || _gameplayTimeScale.HasValue || !overlay || !overlay.IsCoveringScene) return;
        _gameplayTimeScale = Time.timeScale;
        Time.timeScale = 0f;
    }

    // Results now owns the freeze, including after the scene is uncovered.
    internal void HandOffGameplayFreeze() => _gameplayTimeScale = null;

    public override void OnExit()
    {
        if (!IsTransitioning) return;
        CoroutineStarter.Stop(_transition);
        FinishTransition();
    }

    private void FinishTransition()
    {
        _transition = null;
        _prefabRequests = null;
        if (_gameplayTimeScale is float timeScale)
        {
            Time.timeScale = timeScale;
            _gameplayTimeScale = null;
        }
        if (LoadingPanel.Current) LoadingPanel.Current.Hide();
    }
}
