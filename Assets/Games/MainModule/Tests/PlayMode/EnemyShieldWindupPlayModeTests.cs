using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using XFGameFramework;

public class EnemyShieldWindupPlayModeTests
{
    private MainModule _module;
    private Enemy_Shield _enemy;
    private Enemy_Shield _reused;
    private NormalSegment _car;
    private float _timeScale;

    [UnitySetUp]
    public IEnumerator ReadyResources() => GameTestResources.Ready();

    [SetUp]
    public void SetUp()
    {
        _module = new MainModule();
        _timeScale = Time.timeScale;
        Time.timeScale = 1f;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = _timeScale;
        if (_car) Object.Destroy(_car.gameObject);
        if (_reused && _reused != _enemy) Object.Destroy(_reused.gameObject);
        if (_enemy) Object.Destroy(_enemy.gameObject);
        yield return null;
        _module.RemoveController<AudioController>();
    }

    [UnityTest]
    public IEnumerator APassingCarriageDoesNotPushTheChargingEnemyOrItsWarning()
    {
        using var audioPreferences = new GameAudioPreferences();
        var center = new Vector2(1234f, 5678f);
        _car = _module.LoadView<NormalSegment>();
        var start = center + Vector2.up * 2.9f;
        _car.transform.position = start;
        _car.rigidBody.position = start;
        _enemy = _module.LoadView<Enemy_Shield>(nameof(Enemy_Shield), null, 1f, null, EnemyDrop.None, center);
        _enemy.fsmController.enabled = false;
        _module.LoadController<GameController>().AddEnemyCount();
        Physics2D.SyncTransforms();

        var attack = new EnemyShieldAttack { controller = _enemy.fsmController };
        attack.OnEnter();
        var step = new WaitForFixedUpdate();
        var warning = _enemy.transform.Find("Blast Warning");
        Assert.IsNotNull(warning);
        var warningRenderer = warning.GetComponent<SpriteRenderer>();
        var anchor = _enemy.rigidBody.position;
        var angle = _enemy.rigidBody.rotation;
        var hp = _car.Hp;
        var drift = 0f;
        _car.rigidBody.linearVelocity = Vector2.down * 4.8f;
        var crossUntil = Time.fixedTime + .62f;
        while (Time.fixedTime < crossUntil)
        {
            attack.OnFixedUpdate();
            yield return step;
            drift = Mathf.Max(drift, Vector2.Distance(anchor, _enemy.rigidBody.position));
        }
        _car.rigidBody.linearVelocity = Vector2.zero;

        Assert.That(drift, Is.LessThan(.03f), "Contact with a moving carriage should not move the self-destruct vehicle.");
        Assert.That(Vector2.Distance(anchor, warningRenderer.bounds.center), Is.LessThan(.03f));
        Assert.That(Mathf.Abs(Mathf.DeltaAngle(angle, _enemy.rigidBody.rotation)), Is.LessThan(1f));
        var deadline = Time.timeAsDouble + 1.2d;
        while (_enemy.gameObject.activeSelf && Time.timeAsDouble < deadline)
        {
            yield return null;
            attack.OnUpdate();
        }
        Assert.IsFalse(_enemy.gameObject.activeSelf);
        Assert.AreEqual(hp - 35f, _car.Hp);
    }

    [UnityTest]
    public IEnumerator ChargeGraphCommitsToTheBlastAfterTheTargetLeaves()
    {
        using var audioPreferences = new GameAudioPreferences();
        var center = new Vector2(1234f, 5678f);
        _car = _module.LoadView<NormalSegment>();
        _car.rigidBody.position = center + Vector2.up * 2.35f;
        _car.transform.position = _car.rigidBody.position;
        _car.rigidBody.constraints = RigidbodyConstraints2D.FreezeAll;
        _enemy = _module.LoadView<Enemy_Shield>(nameof(Enemy_Shield), null, 1f, _car.transform, EnemyDrop.None, center);
        _module.LoadController<GameController>().AddEnemyCount();
        Physics2D.SyncTransforms();

        var deadline = Time.realtimeSinceStartupAsDouble + 2d;
        while (!Charging() && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
        Assert.IsTrue(Charging(), "The real shield graph must enter Charge when the target approaches.");

        var warning = _enemy.transform.Find("Blast Warning").GetComponent<SpriteRenderer>();
        var hp = _car.Hp;
        _car.rigidBody.position = center + Vector2.up * 18f;
        _car.transform.position = _car.rigidBody.position;
        Physics2D.SyncTransforms();
        yield return new WaitForSeconds(.25f);
        Assert.IsTrue(Charging(), "Losing the target during the fuse must not cancel the charge.");
        Assert.IsTrue(warning.enabled);

        deadline = Time.realtimeSinceStartupAsDouble + 2d;
        while (_enemy.gameObject.activeSelf && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
        Assert.IsFalse(_enemy.gameObject.activeSelf, "A committed charge must detonate and recycle the enemy.");
        Assert.IsFalse(warning.enabled);
        Assert.AreEqual(hp, _car.Hp);

        bool Charging() => _enemy.fsmController.GetCurrentStateInfo(0)?.data.name == "Charge";
    }

    [UnityTest]
    public IEnumerator WarningMatchesBlastRadiusAndClearsOnDeathAndReuse()
    {
        using var audioPreferences = new GameAudioPreferences();
        var position = new Vector2(1234f, 5678f);
        _enemy = _module.LoadView<Enemy_Shield>(nameof(Enemy_Shield), null, 1f, null, EnemyDrop.None, position);
        _enemy.fsmController.enabled = false;
        _module.LoadController<GameController>().AddEnemyCount();
        _enemy.rigidBody.linearVelocity = Vector2.right * 5f;

        var attack = new EnemyShieldAttack { controller = _enemy.fsmController };
        attack.OnEnter();

        var warningObject = _enemy.transform.Find("Blast Warning");
        Assert.IsNotNull(warningObject, "Charging must display a visible warning.");
        var warning = warningObject.GetComponent<SpriteRenderer>();
        Assert.IsNotNull(warning);
        Assert.That(_enemy.rigidBody.linearVelocity, Is.EqualTo(Vector2.zero));
        Assert.That(warning.enabled, Is.True);
        Assert.That(warning.bounds.extents.x, Is.EqualTo(3.8f).Within(.001f));
        Assert.That(warning.bounds.extents.y, Is.EqualTo(3.8f).Within(.001f));
        var startColor = warning.color;

        Time.timeScale = 0f;
        var resumeAt = Time.realtimeSinceStartup + 1.1f;
        while (Time.realtimeSinceStartup < resumeAt)
        {
            yield return null;
            attack.OnUpdate();
        }
        Assert.That(_enemy.gameObject.activeSelf, Is.True);
        Assert.That(warning.enabled, Is.True);
        Assert.That(warning.color, Is.EqualTo(startColor));

        Time.timeScale = 1f;
        yield return null;
        attack.OnUpdate();
        Assert.That(warning.color.g, Is.LessThan(startColor.g));
        attack.OnExit();
        Assert.That(warning.enabled, Is.False);

        attack.OnEnter();
        _enemy.OnDamage(_enemy.Hp);
        attack.OnUpdate();
        Assert.That(_enemy.gameObject.activeSelf, Is.False);
        Assert.That(warning.enabled, Is.False);

        _reused = _module.LoadView<Enemy_Shield>(nameof(Enemy_Shield), null, 1f, null, EnemyDrop.None, position);
        var pooledWarning = _reused.transform.Find("Blast Warning");
        Assert.That(!pooledWarning || !pooledWarning.GetComponent<SpriteRenderer>().enabled, Is.True);
        LogAssert.NoUnexpectedReceived();
    }
}
