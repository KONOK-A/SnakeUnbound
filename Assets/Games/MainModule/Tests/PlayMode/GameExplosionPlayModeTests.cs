using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using XFGameFramework;

public class GameExplosionPlayModeTests
{
    private const int TargetCount = 14;
    private const float TargetRadius = 2f;
    private static readonly Vector2 BlastCenter = new(1234f, 5678f);

    private readonly List<GameObject> _instances = new();
    private MainModule _module;
    private SimulationMode2D _simulationMode;

    [UnitySetUp]
    public IEnumerator ReadyResources() => GameTestResources.Ready();

    [SetUp]
    public void SetUp()
    {
        _module = new MainModule();
        _simulationMode = Physics2D.simulationMode;
        Physics2D.simulationMode = SimulationMode2D.Script;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        foreach (var instance in _instances)
            if (instance) Object.Destroy(instance);

        _instances.Clear();
        Physics2D.simulationMode = _simulationMode;
        yield return null;
        _module.RemoveController<AudioController>();
    }

    [TestCase(nameof(PlayerRocketShell), 15f)]
    [TestCase(nameof(EnemyRocketShell), 5f)]
    public void RocketImpactDamagesEveryTargetInRangeOnce(string assetName, float damage)
    {
        using var audioPreferences = new GameAudioPreferences();
        var isPlayerRocket = assetName == nameof(PlayerRocketShell);
        var inRange = new GameObject[TargetCount];
        for (var index = 0; index < inRange.Length; index++)
        {
            var position = TargetPosition(index);
            inRange[index] = isPlayerRocket ? SpawnEnemy(position).gameObject : SpawnCar(position).gameObject;
        }

        var outsidePosition = BlastCenter + Vector2.right * 8f;
        var outside = isPlayerRocket ? SpawnEnemy(outsidePosition).gameObject : SpawnCar(outsidePosition).gameObject;
        var outsideHealth = Health(outside);
        var startingHealth = inRange.Select(Health).ToArray();
        inRange[0].AddComponent<CircleCollider2D>().radius = .2f;

        var wall = new GameObject("Rocket impact obstacle");
        _instances.Add(wall);
        wall.layer = LayerMask.NameToLayer("Wall");
        wall.tag = "CanNotTouch";
        wall.transform.position = BlastCenter;
        var wallBody = wall.AddComponent<Rigidbody2D>();
        wallBody.constraints = RigidbodyConstraints2D.FreezeAll;
        wall.AddComponent<BoxCollider2D>().size = new Vector2(.2f, .2f);

        var rocket = _module.LoadView<Bullet>(assetName);
        _instances.Add(rocket.gameObject);
        rocket.transform.position = BlastCenter;
        rocket.selfCollider.enabled = true;
        rocket.InitWithData(Vector2.up, 0f, damage, 1f);
        Physics2D.SyncTransforms();
        Assert.That(Physics2D.Simulate(Time.fixedDeltaTime), Is.True);

        Assert.That(rocket.gameObject.activeSelf, Is.False, "The obstacle should detonate the rocket.");
        Assert.That(inRange.Select(Health), Is.EqualTo(startingHealth.Select(hp => hp - damage)));
        Assert.That(Health(outside), Is.EqualTo(outsideHealth));
        LogAssert.NoUnexpectedReceived();
    }

    [TestCase("PlayerBullet")]
    [TestCase("PlayerShot")]
    [TestCase(nameof(PlayerRocketShell))]
    public void PlayerProjectileDamageDoesNotPushTheTargetOrNearbyEnemies(string assetName)
    {
        using var audioPreferences = new GameAudioPreferences();
        const float damage = 5f;
        var target = SpawnEnemy(BlastCenter);
        var hull = target.GetComponent<Collider2D>();
        var neighbor = SpawnEnemy(BlastCenter + Vector2.right * (hull.bounds.size.x + .035f));
        var targetHealth = target.Hp;
        var neighborHealth = neighbor.Hp;
        var initialVelocity = Vector2.up * 3f;
        foreach (var enemy in new[] { target, neighbor })
        {
            enemy.fsmController.enabled = false;
            enemy.rigidBody.constraints = RigidbodyConstraints2D.FreezeRotation;
            enemy.rigidBody.linearDamping = 0f;
            enemy.rigidBody.linearVelocity = initialVelocity;
        }

        var bullet = _module.LoadView<Bullet>(assetName);
        _instances.Add(bullet.gameObject);
        bullet.transform.position = BlastCenter;
        bullet.transform.up = Vector2.right;
        bullet.selfCollider.enabled = true;
        bullet.InitWithData(Vector2.right, 0f, damage, 1f);
        Physics2D.SyncTransforms();

        var contact = new Vector2(hull.bounds.min.x + .12f, hull.bounds.center.y);
        var bulletEdge = new Vector2(bullet.selfCollider.bounds.max.x, bullet.selfCollider.bounds.center.y);
        bullet.transform.position += (Vector3)(contact - bulletEdge);
        Physics2D.SyncTransforms();
        Assert.IsTrue(hull.Distance(bullet.selfCollider).isOverlapped, "The test must start from a real side impact.");

        var targetStart = target.rigidBody.position;
        var neighborStart = neighbor.rigidBody.position;
        const int steps = 3;
        for (var i = 0; i < steps; i++)
            Assert.IsTrue(Physics2D.Simulate(Time.fixedDeltaTime));

        Assert.IsFalse(bullet.gameObject.activeSelf);
        Assert.AreEqual(targetHealth - damage, target.Hp);
        var areaDamage = assetName == nameof(PlayerRocketShell) ? damage : 0f;
        Assert.AreEqual(neighborHealth - areaDamage, neighbor.Hp);
        var targetDeflection = Mathf.Abs(target.rigidBody.position.x - targetStart.x);
        var neighborDeflection = Mathf.Abs(neighbor.rigidBody.position.x - neighborStart.x);
        Assert.That(Mathf.Max(targetDeflection, neighborDeflection), Is.LessThan(.005f),
            $"A projectile pushed a vehicle sideways. Target: {targetDeflection:F4}, neighbor: {neighborDeflection:F4}.");
        Assert.That(target.rigidBody.linearVelocity.y, Is.InRange(initialVelocity.y * .3f, initialVelocity.y * .6f));
        var expectedNeighborSpeed = areaDamage > 0f ? target.rigidBody.linearVelocity.y : initialVelocity.y;
        Assert.That(neighbor.rigidBody.linearVelocity.y, Is.EqualTo(expectedNeighborSpeed).Within(.01f));
    }

    [Test]
    public void ShieldSelfDestructDamagesEveryCarInRangeOnce()
    {
        using var audioPreferences = new GameAudioPreferences();
        var cars = Enumerable.Range(0, TargetCount).Select(index => SpawnCar(TargetPosition(index))).ToArray();
        var outside = SpawnCar(BlastCenter + Vector2.right * 8f);
        cars[0].gameObject.AddComponent<CircleCollider2D>().radius = .2f;
        var enemy = _module.LoadView<Enemy_Shield>(nameof(Enemy_Shield), null, 1f, cars[0].transform, EnemyDrop.None, BlastCenter);
        _instances.Add(enemy.gameObject);
        _module.LoadController<GameController>().AddEnemyCount();

        var attack = new EnemyShieldAttack { controller = enemy.fsmController };
        attack.OnEnter();
        typeof(EnemyShieldAttack).GetField("_timer", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(attack, 1f);
        Physics2D.SyncTransforms();
        attack.OnUpdate();

        Assert.That(enemy.gameObject.activeSelf, Is.False, "The self-destruct should retire the shield enemy.");
        Assert.That(cars.Select(car => car.Hp), Is.EqualTo(cars.Select(car => car.hp - 35f)));
        Assert.That(outside.Hp, Is.EqualTo(outside.hp));
        LogAssert.NoUnexpectedReceived();
    }

    private Enemy_MachineGun SpawnEnemy(Vector2 position)
    {
        var enemy = _module.LoadView<Enemy_MachineGun>(nameof(Enemy_MachineGun), null, 1f, null, EnemyDrop.None, position);
        _instances.Add(enemy.gameObject);
        enemy.rigidBody.position = position;
        enemy.rigidBody.constraints = RigidbodyConstraints2D.FreezeAll;
        return enemy;
    }

    private NormalSegment SpawnCar(Vector2 position)
    {
        var car = _module.LoadView<NormalSegment>(nameof(NormalSegment));
        _instances.Add(car.gameObject);
        car.transform.position = position;
        car.rigidBody.position = position;
        return car;
    }

    private static Vector2 TargetPosition(int index)
    {
        var angle = 2f * Mathf.PI * index / TargetCount;
        return BlastCenter + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * TargetRadius;
    }

    private static float Health(GameObject target)
    {
        return target.TryGetComponent<EnemyBase>(out var enemy) ? enemy.Hp : target.GetComponent<SnakeBase>().Hp;
    }
}
