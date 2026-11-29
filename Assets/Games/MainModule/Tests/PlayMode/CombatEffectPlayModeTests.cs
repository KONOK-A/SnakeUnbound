using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using XFABManager;

public class CombatEffectPlayModeTests
{
    [UnityTest]
    public IEnumerator ReusingATimedEffectReplacesItsPreviousDeadlineWhilePaused()
    {
        var originalTimeScale = Time.timeScale;
        var module = new MainModule();
        var effects = module.LoadController<EffectController>();
        var prefab = new GameObject("Timed combat effect test");
        GameObject instance = null;

        try
        {
            Time.timeScale = 0f;
            effects.ShowEffect(prefab, Vector3.zero, .10f);
            instance = GameObject.Find(prefab.name + "(Clone)");
            Assert.IsNotNull(instance);

            GameObjectLoader.UnLoad(instance);
            effects.ShowEffect(prefab, Vector3.right, .80f);
            Assert.IsTrue(instance.activeSelf);
            Assert.AreEqual(Vector3.right, instance.transform.position);

            yield return new WaitForSecondsRealtime(.25f);
            Assert.IsTrue(instance.activeSelf, "The previous lease must not recycle the reused effect.");

            var deadline = Time.unscaledTimeAsDouble + 2d;
            while (instance.activeSelf && Time.unscaledTimeAsDouble < deadline) yield return null;
            Assert.IsFalse(instance.activeSelf, "The new deadline must recycle the effect even while paused.");
        }
        finally
        {
            Time.timeScale = originalTimeScale;
            if (instance) Object.Destroy(instance);
            Object.Destroy(prefab);
            module.RemoveController<EffectController>();
        }
    }
}
