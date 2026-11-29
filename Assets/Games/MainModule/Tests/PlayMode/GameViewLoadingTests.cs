#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using XFGameFramework;
using XFGameFramework.Overlap;

public class GameViewLoadingTests
{
    [UnitySetUp]
    public IEnumerator ReadyResources() => GameTestResources.Ready();

    private MainModule module;
    private readonly List<GameObject> instances = new List<GameObject>();

    [SetUp]
    public void SetUp()
    {
        module = new MainModule();
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        foreach (var instance in instances)
            if (instance) Object.Destroy(instance);
        instances.Clear();
        yield return null;
        module.RemoveController<AudioController>();
    }

    [TestCase(3, 1, 0)]
    [TestCase(6, 2, 1)]
    [TestCase(180, 54, 18)]
    [TestCase(240, 72, 24)]
    public void WavesRandomizeSeparateEquipmentAndFoodBudgets(int count, int equipment, int food)
    {
        var arena = module.LoadController<ArenaController>();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var randomState = Random.state;
        try
        {
            Random.InitState(53);
            typeof(ArenaController).GetMethod("QueueWave", flags).Invoke(arena, new object[] { count });
            var queue = (IEnumerable)typeof(ArenaController).GetField("_pendingEnemies", flags).GetValue(arena);
            var drops = queue.Cast<object>().Select(entry => (EnemyDrop)entry.GetType().GetField("Drop").GetValue(entry)).ToArray();
            Assert.That(drops.Length, Is.EqualTo(count));
            Assert.That(drops.Count(drop => drop == EnemyDrop.Equipment), Is.EqualTo(equipment));
            Assert.That(drops.Count(drop => drop == EnemyDrop.Food), Is.EqualTo(food));
            if (count >= 180)
            {
                Assert.That(drops.Take(count / 2), Has.Member(EnemyDrop.None));
                Assert.That(drops.Skip(count / 2), Has.Member(EnemyDrop.Equipment).And.Member(EnemyDrop.Food));
            }
        }
        finally
        {
            Random.state = randomState;
        }
    }

    [UnityTest]
    public IEnumerator SnakeInitializesEventsAndCanBeDisabledAndReused()
    {
        var snake = module.LoadView<SnakeHead>("Snake");
        Assert.NotNull(snake);
        instances.Add(snake.gameObject);
        var events = typeof(View).GetField("_events", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(events.GetValue(snake), "Unity must run the component's base field initializers.");
        Assert.IsFalse(snake.InputDisable);
        snake.InputDisable = true;
        Assert.IsTrue(snake.InputDisable);
        snake.InputDisable = false;
        Assert.IsFalse(snake.InputDisable);
        snake.Close();
        Assert.IsFalse(snake.gameObject.activeSelf);
        var reused = module.LoadView<SnakeHead>("Snake");
        Assert.AreSame(snake, reused);
        Assert.AreEqual(1, reused.Segments.Count);
        Assert.AreSame(module, reused.Module);
        yield return null;
        reused.Close();
        LogAssert.NoUnexpectedReceived();
    }

    [TestCase("HeadGun")]
    [TestCase("MachineGun")]
    [TestCase("ShotGun")]
    [TestCase("RocketGun")]
    public void WeaponsLoadByNameThroughEquipBase(string assetName)
    {
        var equip = module.LoadView<EquipBase>(assetName);
        Assert.NotNull(equip, "FunctionalSegment loads its equipment through EquipBase.");
        instances.Add(equip.gameObject);
        Assert.IsInstanceOf<WeaponBase>(equip);
        Assert.AreEqual(assetName, equip.GetType().Name);
        Assert.AreSame(module, equip.Module);
        equip.Close();
        LogAssert.NoUnexpectedReceived();
    }

    [UnityTest]
    public IEnumerator GrowingFunctionalSegmentsLoadsAllThreePickupWeapons()
    {
        var snake = module.LoadView<SnakeHead>("Snake");
        Assert.NotNull(snake);
        instances.Add(snake.gameObject);
        snake.SetDirection(Vector2.up);
        foreach (var assetName in new[] { "ShotGun", "MachineGun", "RocketGun" })
        {
            var before = snake.Segments.Count;
            snake.Grow(SegmentType.Functional, assetName);
            var segment = snake.Segments[1];
            instances.Add(segment.gameObject);
            Assert.AreEqual(before + 1, snake.Segments.Count);
            Assert.That(segment.Hp, Is.EqualTo(segment.hp));
            var equip = segment.GetComponentInChildren<EquipBase>();
            Assert.NotNull(equip);
            Assert.AreEqual(assetName, equip.GetType().Name);
            Assert.AreSame(snake, segment.HeadSegment);
            Assert.AreSame(module, equip.Module);
            Assert.IsFalse(equip.GetComponent<OverlapCircle2D>().enabled, "A joined weapon must keep its scheduled query.");
        }
        yield return null;
        LogAssert.NoUnexpectedReceived();
    }

    [UnityTest]
    public IEnumerator PlayerWeaponKeepsItsLockAndDropsDisabledAndOutOfRangeTargets()
    {
        var gun = module.LoadView<MachineGun>("MachineGun");
        Assert.IsNotNull(gun);
        instances.Add(gun.gameObject);
        var firingRate = gun.firingRate;
        var timeScale = Time.timeScale;
        var previousRandomState = Random.state;
        gun.firingRate = .01f;
        gun.transform.position = new Vector3(-8000f, -8000f, 0f);
        var first = CreateTarget("Retained target", Vector3.right);
        var second = CreateTarget("Replacement target", Vector3.left);
        second.enabled = false;
        Time.timeScale = 1f;
        try
        {
            Physics2D.SyncTransforms();
            yield return WaitForTarget(first.transform);

            second.enabled = true;
            Physics2D.SyncTransforms();
            yield return new WaitForSeconds(.3f);
            Assert.AreEqual(first.transform, gun.currentEnemy, "An in-range lock must survive another candidate appearing.");

            first.enabled = false;
            Physics2D.SyncTransforms();
            yield return WaitForTarget(second.transform);

            var circle = gun.GetComponent<OverlapCircle2D>();
            var scale = circle.transform.lossyScale;
            var radius = circle.Radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
            second.transform.position = gun.transform.position + Vector3.left * (radius + 2f);
            Physics2D.SyncTransforms();
            yield return WaitForTarget(null);
        }
        finally
        {
            gun.firingRate = firingRate;
            gun.Close();
            Time.timeScale = timeScale;
            Random.state = previousRandomState;
        }

        Collider2D CreateTarget(string name, Vector3 offset)
        {
            var target = new GameObject(name) { layer = LayerMask.NameToLayer("Enemy") };
            instances.Add(target);
            target.transform.position = gun.transform.position + offset;
            return target.AddComponent<BoxCollider2D>();
        }

        IEnumerator WaitForTarget(Transform expected)
        {
            var deadline = Time.realtimeSinceStartup + 1f;
            while (gun.currentEnemy != expected && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(expected, gun.currentEnemy);
        }
    }

    [UnityTest]
    public IEnumerator RapidFrontPickupsOpenGapsGraduallyAndSurviveAnOlderCarBreaking()
    {
        var snake = LoadMovementSnake();
        var oldCars = new SnakeBase[4];
        var simulationMode = Physics2D.simulationMode;
        Physics2D.simulationMode = SimulationMode2D.Script;
        try
        {
            for (var index = oldCars.Length - 1; index >= 0; index--)
            {
                snake.Grow(SegmentType.Normal);
                oldCars[index] = snake.Segments[1];
                instances.Add(oldCars[index].gameObject);
            }
            for (var step = 0; step < 290; step++) SimulateSnake(snake, 0, step < 260 ? 0f : -1f);

            oldCars[0].OnDamage(1f);
            SnakeLateUpdate.Invoke(oldCars[0], null);
            var oldFrontPosition = oldCars[0].rigidBody.position;
            var oldFrontRenderPosition = oldCars[0].transform.position;
            var newCars = new SnakeBase[3];
            for (var pickup = 0; pickup < 3; pickup++)
            {
                snake.Grow(SegmentType.Normal);
                var newest = snake.Segments[1];
                newCars[pickup] = newest;
                instances.Add(newest.gameObject);
                Assert.That(newest.Hp, Is.EqualTo(newest.hp));
                Assert.That(newest.sprite.localScale.x, Is.InRange(.15f, .5f));
                Assert.That(newest.rigidBody.position.y,
                    Is.InRange(snake.Segments[2].rigidBody.position.y, snake.rigidBody.position.y));
            }

            Assert.That(oldCars[0].transform.position, Is.EqualTo(oldFrontRenderPosition));
            Assert.That(oldCars[0].rigidBody.position, Is.EqualTo(oldFrontPosition));
            Assert.That(snake.Segments[4], Is.SameAs(oldCars[0]));
            Assert.That(oldCars[0].Hp, Is.EqualTo(oldCars[0].hp - 1f));

            var deadlineSteps = Mathf.CeilToInt(.24f / Time.fixedDeltaTime) + 2;
            var previousTailY = oldCars[^1].rigidBody.position.y;
            for (var step = 0; step < deadlineSteps; step++)
            {
                var previousHeadPosition = snake.rigidBody.position;
                SimulateSnake(snake, 0, 0);
                var headTravel = snake.rigidBody.position.y - previousHeadPosition.y;
                var frontTravel = oldCars[0].rigidBody.position.y - oldFrontPosition.y;
                var tailTravel = oldCars[^1].rigidBody.position.y - previousTailY;
                Assert.That(frontTravel, Is.InRange(headTravel * .59f, headTravel + .001f));
                Assert.That(tailTravel, Is.GreaterThan(headTravel * .9f), "The rear must keep its pace as the front opens up.");
                oldFrontPosition = oldCars[0].rigidBody.position;
                previousTailY = oldCars[^1].rigidBody.position.y;
            }

            foreach (var newest in newCars)
            {
                Assert.That(newest.GetComponent<Collider2D>().enabled, Is.True);
                SnakeLateUpdate.Invoke(newest, null);
                Assert.That(newest.sprite.localScale.x, Is.EqualTo(oldCars[0].sprite.localScale.x).Within(.001f));
            }

            for (var step = 0; step < 450; step++) SimulateSnake(snake, 0, 0);
            for (var index = 1; index < snake.Segments.Count; index++)
            {
                Assert.That(snake.Segments[index].Index, Is.EqualTo(index));
                Assert.That(Vector2.Distance(snake.Segments[index].rigidBody.position, snake.Segments[index - 1].rigidBody.position),
                    Is.EqualTo(SettingConst.Interval).Within(.01f));
            }

            var shotCar = oldCars[1];
            var bullet = module.LoadView<Bullet>("EnemyBullet");
            instances.Add(bullet.gameObject);
            bullet.transform.position = shotCar.rigidBody.position;
            bullet.selfCollider.enabled = true;
            bullet.InitWithData(Vector2.right, 10f, shotCar.Hp, 1f);
            SimulateSnake(snake, 0, 0);
            Assert.That(shotCar.Hp, Is.Zero);
            Assert.That(bullet.gameObject.activeSelf, Is.False);
            Assert.That(snake.Segments.Count, Is.EqualTo(5));
            Assert.That(snake.Segments[4], Is.SameAs(oldCars[0]));
            for (var index = 0; index < newCars.Length; index++)
            {
                Assert.That(snake.Segments[newCars.Length - index], Is.SameAs(newCars[index]));
                Assert.That(newCars[index].Hp, Is.EqualTo(newCars[index].hp));
            }
        }
        finally
        {
            Physics2D.simulationMode = simulationMode;
        }
        yield return new WaitForSecondsRealtime(.6f);
        for (var index = 1; index < oldCars.Length; index++)
        {
            Assert.That(oldCars[index].gameObject.activeSelf, Is.False);
        }
    }

    [UnityTest]
    public IEnumerator DetachedCarsStopFiringAndBlockingAndWaitForUnpausedTime()
    {
        var snake = LoadMovementSnake();
        snake.Grow(SegmentType.Functional, "PlayerShield");
        var shieldCar = snake.Segments[1];
        instances.Add(shieldCar.gameObject);
        snake.Grow(SegmentType.Functional, "MachineGun");
        var gunCar = snake.Segments[1];
        instances.Add(gunCar.gameObject);
        var shield = shieldCar.GetComponentInChildren<PlayerShield>();
        var gun = gunCar.GetComponentInChildren<MachineGun>();
        var enemy = module.LoadView<Enemy_MachineGun>(null, 1f, snake.transform, EnemyDrop.None,
            snake.rigidBody.position + Vector2.right * 3f);
        instances.Add(enemy.gameObject);
        enemy.fsmController.enabled = false;

        var savedSimulation = Physics2D.simulationMode;
        var savedTimeScale = Time.timeScale;
        try
        {
            Time.timeScale = 1f;
            Physics2D.simulationMode = SimulationMode2D.Script;
            for (var i = 0; i < 15; i++) SimulateSnake(snake, 0, 0);
            Assert.IsTrue(gunCar.GetComponent<Collider2D>().enabled);
            Assert.IsTrue(shield.collider2d.enabled);
            Assert.IsTrue(gun.isActiveAndEnabled);

            var enemyGun = enemy.weapon;
            var hits = enemyGun.GetComponent<OverlapBase2D>();
            hits.Running = false;
            hits.Results.Clear();
            hits.Results.Add(new OverlapHit<Collider2D> { collider = shield.collider2d });
            enemyGun.currentEnemy = shield.transform;
            enemyGun.enabled = true;
            enemyGun.SetCanAttack(true).Init();

            snake.CutOffBody(1);
            Assert.That(snake.Segments, Is.EqualTo(new[] { snake }));
            Assert.IsTrue(gunCar.gameObject.activeSelf && shieldCar.gameObject.activeSelf, "Keep the debris visible until its effect.");
            Assert.IsFalse(gunCar.GetComponent<Collider2D>().enabled);
            Assert.IsFalse(shieldCar.GetComponent<Collider2D>().enabled);
            Assert.IsFalse(shield.collider2d.enabled);
            Assert.IsFalse(gun.isActiveAndEnabled);
            var detachedHealth = shieldCar.Hp;
            shieldCar.OnDamage(10f);
            Assert.AreEqual(detachedHealth, shieldCar.Hp);

            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(.6f);
            Assert.IsTrue(gunCar.gameObject.activeSelf && shieldCar.gameObject.activeSelf, "The debris delay must freeze while paused.");

            Time.timeScale = 1f;
            yield return null;
            yield return null;
            Assert.IsTrue(enemyGun.currentEnemy == null, "A cached shield collider must not remain a valid target after detachment.");
            yield return new WaitForSeconds(.55f);
            Assert.IsFalse(gunCar.gameObject.activeSelf || shieldCar.gameObject.activeSelf);

            foreach (var asset in new[] { "PlayerShield", "MachineGun" })
            {
                snake.Grow(SegmentType.Functional, asset);
                var newCar = snake.Segments[1];
                if (!instances.Contains(newCar.gameObject)) instances.Add(newCar.gameObject);
                Assert.That(newCar.Hp, Is.EqualTo(newCar.hp));
                Assert.IsTrue(newCar.GetComponentInChildren<EquipBase>().isActiveAndEnabled);
            }
            Assert.IsTrue(snake.Segments[2].GetComponentInChildren<PlayerShield>().collider2d.enabled);
        }
        finally
        {
            Time.timeScale = savedTimeScale;
            Physics2D.simulationMode = savedSimulation;
        }
    }

    [UnityTest]
    public IEnumerator ReusedShieldEnemyReturnsWithFullChargeAndAnActiveHitbox()
    {
        var snake = LoadMovementSnake();
        var spawn = snake.rigidBody.position + Vector2.right * 10f;
        var enemy = module.LoadView<Enemy_Shield>(null, 1f, snake.transform, EnemyDrop.None, spawn);
        instances.Add(enemy.gameObject);
        var shield = enemy.GetComponentInChildren<EnemyShield>();
        yield return null;
        Assert.IsTrue(shield.collider2d.enabled);
        shield.OnResumeDamage(shield.maxAbsorbDamage);
        Assert.IsFalse(shield.collider2d.enabled);
        module.LoadController<GameController>().AddEnemyCount();
        enemy.OnDamage(enemy.Hp);
        Assert.IsFalse(enemy.gameObject.activeSelf);

        var reused = module.LoadView<Enemy_Shield>(null, 1f, snake.transform, EnemyDrop.None, spawn);
        if (reused != enemy) instances.Add(reused.gameObject);
        Assert.AreSame(enemy, reused);
        Assert.IsTrue(shield.spriteRenderer.enabled);
        Assert.IsTrue(shield.collider2d.enabled);
        shield.OnResumeDamage(shield.maxAbsorbDamage - 1f);
        Assert.IsTrue(shield.collider2d.enabled);
        shield.OnResumeDamage(1f);
        Assert.IsFalse(shield.collider2d.enabled);
    }

    [UnityTest]
    public IEnumerator FoodRestoresHeadHealthWithoutGrowingTheSnake()
    {
        using var audioPreferences = new GameAudioPreferences();
        var snake = LoadMovementSnake();
        var simulationMode = Physics2D.simulationMode;
        Physics2D.simulationMode = SimulationMode2D.Script;
        try
        {
            snake.Grow(SegmentType.Normal);
            var body = snake.Segments[1];
            instances.Add(body.gameObject);
            body.OnDamage(10f);
            var bodyHp = body.Hp;
            var food = DropFoodAt("Enemy_MachineGun", snake.rigidBody.position);
            SimulateSnake(snake, 0, 0);
            Assert.That(food.gameObject.activeSelf, Is.True, "Full health should leave the pickup available.");

            snake.OnDamage(40f);
            SimulateSnake(snake, 0, 0);
            Assert.That(snake.Hp, Is.EqualTo(snake.hp - 15f));
            Assert.That(food.gameObject.activeSelf, Is.False);

            var secondFood = DropFoodAt("Enemy_Shield", snake.rigidBody.position);
            SimulateSnake(snake, 0, 0);
            Assert.That(snake.Hp, Is.EqualTo(snake.hp));
            Assert.That(secondFood.gameObject.activeSelf, Is.False);
            Assert.That(snake.Segments.Count, Is.EqualTo(2));
            Assert.That(snake.Segments[1], Is.SameAs(body));
            Assert.That(body.Hp, Is.EqualTo(bodyHp));
        }
        finally
        {
            Physics2D.simulationMode = simulationMode;
        }
        yield return null;

        Food DropFoodAt(string assetName, Vector2 position)
        {
            var existing = Object.FindObjectsByType<Food>(FindObjectsSortMode.None);
            var enemy = module.LoadView<EnemyBase>(assetName, null, 1f, snake.transform, EnemyDrop.Food, position);
            instances.Add(enemy.gameObject);
            module.LoadController<GameController>().AddEnemyCount();
            enemy.OnDamage(enemy.Hp);
            Assert.That(enemy.gameObject.activeSelf, Is.False);
            var food = Object.FindObjectsByType<Food>(FindObjectsSortMode.None).Except(existing).Single();
            if (!instances.Contains(food.gameObject)) instances.Add(food.gameObject);
            Assert.That((Vector2)food.transform.position, Is.EqualTo(position));
            return food;
        }
    }

    [UnityTest]
    public IEnumerator LongSnakeFollowsTheHeadPathThroughReversalsAndSpeedChanges()
    {
        var snake = LoadMovementSnake();
        for (var index = 0; index < 23; index++)
        {
            snake.Grow(SegmentType.Normal);
            instances.Add(snake.Segments[1].gameObject);
        }

        var simulationMode = Physics2D.simulationMode;
        Physics2D.simulationMode = SimulationMode2D.Script;
        try
        {
            var path = new List<Vector2> { snake.rigidBody.position };
            for (var step = 0; step < 900; step++)
            {
                SimulateSnake(snake, 0, 1);
                path.Add(snake.rigidBody.position);
            }

            var previousDirection = snake.Direction;
            var reachedMinimum = false;
            for (var step = 0; step < 220; step++)
            {
                var steering = step % 80 < 40 ? 1f : -1f;
                SimulateSnake(snake, steering, step < 130 ? -1f : 1f);
                reachedMinimum |= snake.Speed < 1.68f;
                path.Add(snake.rigidBody.position);
                var turn = Vector2.SignedAngle(previousDirection, snake.Direction);
                Assert.That(Mathf.Abs(turn), Is.LessThan(2.4f));
                if (step == 0) Assert.That(turn, Is.InRange(-1.3f, -.1f));
                if (step % 40 == 8) Assert.That(steering * turn, Is.LessThan(-.8f));
                previousDirection = snake.Direction;

                var previousPos = path[path.Count - 1];
                var distanceToCar = SettingConst.Interval;
                var carIndex = 1;
                for (var sample = path.Count - 2; sample >= 0 && carIndex < snake.Segments.Count; sample--)
                {
                    var length = Vector2.Distance(previousPos, path[sample]);
                    if (distanceToCar <= length && length > 0)
                    {
                        var expected = Vector2.Lerp(previousPos, path[sample], distanceToCar / length);
                        var actual = snake.Segments[carIndex].rigidBody.position;
                        Assert.That(Vector2.Distance(actual, expected), Is.LessThan(.035f), $"Car {carIndex}, physics step {step}");
                        carIndex++;
                        distanceToCar += SettingConst.Interval;
                    }
                    distanceToCar -= length;
                    previousPos = path[sample];
                }
                Assert.That(carIndex, Is.EqualTo(snake.Segments.Count));
            }
            Assert.That(reachedMinimum, Is.True);

            var detached = snake.Segments[18];
            var detachedPosition = detached.rigidBody.position;
            snake.CutOffBody(18);
            snake.Grow(SegmentType.Normal);
            instances.Add(snake.Segments[1].gameObject);
            snake.CutOffBody(detached.Index);
            SimulateSnake(snake, 0, 0);
            Assert.That(snake.Segments.Count, Is.EqualTo(19));
            Assert.That(detached.rigidBody.position, Is.EqualTo(detachedPosition));
        }
        finally
        {
            Physics2D.simulationMode = simulationMode;
        }
        yield return null;
    }

    private SnakeHead LoadMovementSnake()
    {
        var snake = module.LoadView<SnakeHead>("Snake");
        instances.Add(snake.gameObject);
        snake.enabled = false;
        snake.transform.position = new Vector3(-250, -250);
        Physics2D.SyncTransforms();
        snake.SetDirection(Vector2.up);
        return snake;
    }

    private static readonly MethodInfo SnakeFixedUpdate = typeof(SnakeHead).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly MethodInfo SnakeLateUpdate = typeof(SnakeBase).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo Horizontal = typeof(SnakeHead).GetField("_inputX", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo Vertical = typeof(SnakeHead).GetField("_inputY", BindingFlags.Instance | BindingFlags.NonPublic);

    private static void SimulateSnake(SnakeHead snake, float steering, float throttle)
    {
        Horizontal.SetValue(snake, steering);
        Vertical.SetValue(snake, throttle);
        SnakeFixedUpdate.Invoke(snake, null);
        Assert.That(Physics2D.Simulate(Time.fixedDeltaTime), Is.True);
    }

}
#endif
