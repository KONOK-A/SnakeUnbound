using System.Collections.Generic;
using UnityEngine;
using XFABManager;
using XFGameFramework;

internal sealed class ProjectileController : Controller
{
    private readonly Dictionary<string, GameObject> _prefabs = new();

    internal void Spawn(string assetName, Vector3 position, Vector2 direction, float speed, float damage, float lifetime)
    {
        if (string.IsNullOrEmpty(assetName)) return;
        if (!_prefabs.TryGetValue(assetName, out var prefab) || !prefab)
        {
            prefab = AssetBundleManager.LoadAsset<GameObject>(Module.ProjectName, assetName);
            if (prefab) _prefabs[assetName] = prefab;
        }

        var projectile = prefab ? Module.LoadView<Bullet>(prefab) : Module.LoadView<Bullet>(assetName);
        if (!projectile) return;

        projectile.transform.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.up, direction));
        projectile.InitWithData(direction, speed, damage, lifetime);
    }
}
