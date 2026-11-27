using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using XFABManager;
using XFGameFramework;

public class SceneController : Controller
{
    private Coroutine _transition;
    private float? _gameplayTimeScale;
    private LoadAssetRequest[] _prefabRequests;

    private bool IsTransitioning => _transition != null;

    internal void LoadScene(string sceneName, string[] prefabs, Action onReady)
    {
        if (IsTransitioning) return;
        _transition = CoroutineStarter.Start(LoadSceneExecute(sceneName, prefabs, onReady));
    }

    private IEnumerator LoadSceneExecute(string sceneName, string[] prefabs, Action onReady)
    {
        var overlay = LoadingPanel.Current;
        var previousScene = SceneManager.GetActiveScene().name;
        // Startup already shows the menu illustration. A new run cuts directly to the arena.
        var useSweep = previousScene != "Main" && (sceneName != "Game" || previousScene == "Game");
        try
        {
            LoadDestinationPrefabs(prefabs);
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
                    yield return prefabRequest;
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
                if (!overlay) yield break;
                yield return overlay.WaitForRetry("场景加载失败");
                overlay.BeginWait(useSweep);
                LoadDestinationPrefabs(prefabs);
            }

            onReady();
            // The FSM creates the new UI in Update and the camera settles in LateUpdate.
            yield return null;
            if (overlay && useSweep) yield return overlay.Reveal();
        }
        finally
        {
            FinishTransition();
        }
    }

    private void LoadDestinationPrefabs(string[] prefabs)
    {
        // Keep the requests alive until the scene has constructed its views.
        _prefabRequests = new LoadAssetRequest[prefabs.Length];
        for (var i = 0; i < prefabs.Length; i++)
            _prefabRequests[i] = AssetBundleManager.LoadAssetAsync<GameObject>(Module.ProjectName, prefabs[i]);
    }

    internal void HoldGameplayUntilReveal()
    {
        var overlay = LoadingPanel.Current;
        if (!IsTransitioning || _gameplayTimeScale.HasValue || !overlay || !overlay.IsCoveringScene) return;
        _gameplayTimeScale = Time.timeScale;
        Time.timeScale = 0f;
    }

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
