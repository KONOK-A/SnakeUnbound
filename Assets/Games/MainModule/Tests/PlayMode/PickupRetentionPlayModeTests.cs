using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class PickupRetentionPlayModeTests
{
    private readonly HashSet<Pickup> _created = new();
    private readonly List<Pickup> _retained = new();
    private MainModule _module;
    private object _retention;
    private MethodInfo _sweep;
    private Camera _camera;

    [UnitySetUp]
    public IEnumerator ReadyResources()
    {
        yield return GameTestResources.Ready();
        _module = new MainModule();
        var retentionType = typeof(Gaming).Assembly.GetType("PickupRetention", throwOnError: true);
        _retention = Activator.CreateInstance(retentionType, nonPublic: true);
        _sweep = retentionType.GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
    }

    [UnityTearDown]
    public IEnumerator ReleaseViews()
    {
        foreach (var pickup in _created)
        {
            if (!pickup) continue;
            pickup.Close();
            Object.Destroy(pickup.gameObject);
        }
        if (_camera) Object.Destroy(_camera.gameObject);
        _created.Clear();
        _retained.Clear();
        yield return null;
    }

    [Test]
    public void SleepingPickupWakesForTheHeadAndForThePaddedViewport()
    {
        _camera = new GameObject("Pickup retention test camera").AddComponent<Camera>();
        _camera.enabled = false;
        _camera.orthographic = true;
        _camera.orthographicSize = 5f;
        _camera.aspect = 1f;
        _camera.transform.position = new Vector3(0f, 0f, -10f);

        var pickupPosition = new Vector2(30f, 0f);
        var pickup = Spawn<MachineGunItem>(pickupPosition);
        var collider = pickup.GetComponentInChildren<Collider2D>(true);
        var now = Time.timeAsDouble;
        Sweep(Vector2.zero, now);
        Assert.That(pickup.gameObject.activeSelf, Is.False);
        Assert.That(collider.gameObject.activeInHierarchy, Is.False);
        Assert.That(Retained(), Is.EqualTo(new[] { pickup }));

        Sweep(new Vector2(24f, 0f), now + .25d);
        Assert.That(pickup.gameObject.activeSelf, Is.True);
        Assert.That(collider.isActiveAndEnabled, Is.True);
        Assert.That((Vector2)pickup.transform.position, Is.EqualTo(pickupPosition));

        Sweep(Vector2.zero, now + .5d);
        Assert.That(pickup.gameObject.activeSelf, Is.False);

        _camera.transform.position = new Vector3(22f, 0f, -10f);
        Sweep(Vector2.zero, now + .75d);
        Assert.That(pickup.gameObject.activeSelf, Is.True, "The viewport margin wakes the pickup before it comes on screen.");
    }

    [Test]
    public void RevisitingADropRestartsItsNinetySecondAbsence()
    {
        var first = Spawn<Food>(new Vector2(30f, 0f));
        var revisitedPosition = new Vector2(60f, 0f);
        var revisited = Spawn<Food>(revisitedPosition);
        var now = Time.timeAsDouble;

        Sweep(Vector2.zero, now);
        Assert.That(first.gameObject.activeSelf, Is.False);
        Assert.That(revisited.gameObject.activeSelf, Is.False);

        Sweep(revisitedPosition, now + 89.75d);
        Assert.That(Retained(), Has.Count.EqualTo(2));
        Assert.That(revisited.gameObject.activeSelf, Is.True);

        Sweep(Vector2.zero, now + 90.25d);
        Assert.That(Retained(), Is.EqualTo(new[] { revisited }));
        Assert.That(revisited.gameObject.activeSelf, Is.False);

        Sweep(Vector2.zero, now + 180d);
        Assert.That(Retained(), Is.Empty);
    }

    [Test]
    public void CapacityFavorsAwakeAndCloserPickups()
    {
        var farAwake = Spawn<Food>(new Vector2(8f, 0f));
        for (int i = 0; i < 127; i++) Spawn<Food>(Vector2.right);
        var farDormant = Spawn<MachineGunItem>(new Vector2(30f, 0f));
        var now = Time.timeAsDouble;

        Sweep(Vector2.zero, now);
        Assert.That(Retained(), Has.Count.EqualTo(128));
        Assert.That(_retained.Contains(farDormant), Is.False);
        Assert.That(farAwake.gameObject.activeSelf, Is.True);

        var newestNearby = Spawn<Food>(Vector2.up);
        Sweep(Vector2.zero, now + .25d);
        Assert.That(Retained(), Has.Count.EqualTo(128));
        Assert.That(_retained.Contains(farAwake), Is.False);
        Assert.That(newestNearby.gameObject.activeSelf, Is.True);
    }

    private T Spawn<T>(Vector2 position) where T : Pickup
    {
        var pickup = _module.LoadView<T>(loadViewArgs: null);
        Assert.That(pickup, Is.Not.Null);
        pickup.transform.position = position;
        _created.Add(pickup);
        return pickup;
    }

    private void Sweep(Vector2 headPosition, double now) => _sweep.Invoke(_retention, new object[] { _module, _camera, headPosition, now });

    private List<Pickup> Retained()
    {
        _module.GetViewsNonAlloc(_retained);
        return _retained;
    }
}
