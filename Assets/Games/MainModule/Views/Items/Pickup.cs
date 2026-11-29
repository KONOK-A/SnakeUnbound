using UnityEngine;
using XFGameFramework;

public abstract class Pickup : View
{
    internal double SpawnedAt { get; private set; }
    internal double LastAwakeAt { get; set; }

    public override void OnLoaded(params object[] param)
    {
        base.OnLoaded(param);
        SpawnedAt = Time.timeAsDouble;
        LastAwakeAt = SpawnedAt;
    }
}
