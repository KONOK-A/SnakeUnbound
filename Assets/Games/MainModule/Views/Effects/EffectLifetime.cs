using System;
using UnityEngine;
using XFABManager;
using XFGameFramework;

internal sealed class EffectLifetime : MonoBehaviour
{
    private readonly Timer _timer = new();
    private Action _recycle;

    internal void RecycleAfter(float seconds)
    {
        _recycle ??= Recycle;
        TimerManager.DelayInvokeNonAlloc(_timer, _recycle, seconds);
    }

    private void OnDisable() => _timer.Abort();

    private void Recycle() => GameObjectLoader.UnLoad(gameObject);
}
