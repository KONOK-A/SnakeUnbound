using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using XFABManager;
using XFFSM;
using XFGameFramework;

internal sealed class ArenaResources
{
    private const double ReleaseBudgetSeconds = .002d;
    private readonly HashSet<int> _exitedSceneHandles = new();
    private readonly Dictionary<string, LoadAssetRequest> _prefabLoads = new();

    internal LoadAssetRequest LoadPrefab(string projectName, string assetName)
    {
        if (_prefabLoads.TryGetValue(assetName, out var previous)
            && (!previous.isDone || (previous.asset && string.IsNullOrEmpty(previous.error)))) return previous;

        var request = AssetBundleManager.LoadAssetAsync<GameObject>(projectName, assetName);
        _prefabLoads[assetName] = request;
        return request;
    }

    internal void RecordSceneExit(int handle) => _exitedSceneHandles.Add(handle);

    internal IEnumerator Release(string projectName)
    {
        // A settings preload or a spawn request can outlive the scene it started in.
        foreach (var request in _prefabLoads.Values)
        {
            if (!request.isDone) yield return request;
        }
        _prefabLoads.Clear();

        if (!AssetBundleManager.BundleLoadedAssets.TryGetValue(projectName, out var bundles))
        {
            _exitedSceneHandles.Clear();
            yield break;
        }

        var menuHandle = SceneManager.GetActiveScene().GetHashCode();
        // Enemy prefabs share the FSM bundle. Keep the application's state machine
        // as a direct XFAB reference when those dependent prefabs are released.
        AssetBundleManager.LoadAsset<RuntimeFSMController>(projectName, GameController.StateMachineAssetName);
        var assetsToRelease = new List<object>();
        foreach (var bundle in bundles.Values)
        {
            foreach (var entry in bundle)
            {
                if (entry.Value is GameObject prefab)
                {
                    if (prefab && IsArenaPrefab(prefab)) assetsToRelease.Add(prefab);
                }
                // XFAB stores its scene record as a boxed value keyed by Scene.GetHashCode().
                else if (entry.Value is not Object && entry.Key != menuHandle && _exitedSceneHandles.Contains(entry.Key))
                {
                    assetsToRelease.Add(entry.Value);
                }
            }
        }
        _exitedSceneHandles.Clear();

        var frameDeadline = Time.realtimeSinceStartupAsDouble + ReleaseBudgetSeconds;
        for (var i = 0; i < assetsToRelease.Count; i++)
        {
            var asset = assetsToRelease[i];
            if (asset is not Object unityAsset || unityAsset) AssetBundleManager.UnloadAsset(asset);
            if (i + 1 == assetsToRelease.Count || Time.realtimeSinceStartupAsDouble < frameDeadline) continue;

            yield return null;
            frameDeadline = Time.realtimeSinceStartupAsDouble + ReleaseBudgetSeconds;
        }
    }

    private static bool IsArenaPrefab(GameObject prefab)
    {
        if (prefab.name is "Hit" or "AABomb") return true;
        return prefab.TryGetComponent<View>(out var view) &&
            view is EnemyBase or SnakeBase or Pickup or Bullet or WeaponBase or Shield
                or GamePanel or PausePanel or GameOverPanel or GameSettingPanel;
    }
}
