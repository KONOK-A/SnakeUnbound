using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using XFGameFramework;
using XFGameFramework.Overlap;
using Object = UnityEngine.Object;

public class EnemyAiPlayModeTests
{
    private delegate bool TryGetShotDirection(out Vector2 direction);

    private static readonly Vector2 Origin = new(1200f, 2400f);
    private readonly List<GameObject> _instances = new();
    private MainModule _module;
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
        foreach (var instance in _instances)
            if (instance) Object.Destroy(instance);
        _instances.Clear();
        foreach (var bullet in Object.FindObjectsByType<EnemyBullet>(FindObjectsSortMode.None))
            if (((Vector2)bullet.transform.position - Origin).sqrMagnitude < 40000f) bullet.Close();
        Time.timeScale = _timeScale;
        yield return null;
        _module.RemoveController<AudioController>();
    }

    [UnityTest]
    public IEnumerator OpeningEnemyShotgunChangesRealPelletsAndReturnsToItsAuthoredPatternOnReuse()
    {
        var snake = LoadSnake(Origin + Vector2.right * 3f);
        var enemy = LoadEnemy<Enemy_ShotGun>(snake, Origin);
        var pattern = typeof(Enemy_ShotGun).GetMethod("SetOpeningPattern", BindingFlags.Instance | BindingFlags.NonPublic);
        var simulationMode = Physics2D.simulationMode;
        enemy.fsmController.enabled = false;
        enemy.weapon.canAttack = false;
        try
        {
            yield return null; // XF initializes the weapon on the nested object at Start.
            Physics2D.simulationMode = SimulationMode2D.Script;
            var player = Track(_module.LoadView<ShotGun>("ShotGun"));
            pattern.Invoke(enemy, new object[] { 1f });
            AssertEnemyPelletHit((ShotGun)enemy.weapon, snake, 15f, 2f);
            foreach (var pellet in FireAndVerifyVolley(player, "PlayerShot", 6.5f, 4f))
                pellet.Close();

            enemy.Close();
            var reused = LoadEnemy<Enemy_ShotGun>(snake, Origin);
            Assert.AreSame(enemy, reused, "The spawn must exercise the same pooled enemy and weapon.");
            AssertEnemyPelletHit((ShotGun)reused.weapon, snake, 5f, 2f);
        }
        finally
        {
            Physics2D.simulationMode = simulationMode;
        }
    }

    [UnityTest]
    public IEnumerator OpeningProjectileBoostIsResetWhenEnemyReentersTheArenaFromThePool()
    {
        var snake = LoadSnake(Origin + Vector2.right * 4f);
        var enemy = LoadEnemy<Enemy_MachineGun>(snake, Origin);
        enemy.fsmController.enabled = false;
        yield return null; // Let XF initialize the nested weapon.
        var scale = typeof(WeaponBase).GetProperty("ProjectileDamageScale", BindingFlags.Instance | BindingFlags.NonPublic);
        scale.SetValue(enemy.weapon, 1.2f);
        AssertMachineGunProjectileDamage(enemy.weapon, 1.2f);

        enemy.Close();
        var reused = LoadEnemy<Enemy_MachineGun>(snake, Origin);
        Assert.AreSame(enemy, reused);
        AssertMachineGunProjectileDamage(reused.weapon, 1f);
    }

    private void AssertMachineGunProjectileDamage(WeaponBase gun, float damage)
    {
        var shoot = typeof(MachineGun).GetMethod("Shoot", BindingFlags.Instance | BindingFlags.NonPublic);
        shoot.Invoke(gun, new object[] { Vector2.right });
        var projectile = Object.FindObjectsByType<EnemyBullet>(FindObjectsSortMode.None)
            .Single(candidate => candidate.Module == _module);
        Track(projectile);
        var projectileDamage = typeof(Bullet).GetField("Damage", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That((float)projectileDamage.GetValue(projectile), Is.EqualTo(damage).Within(.001f));
        projectile.Close();
    }

    private void AssertEnemyPelletHit(ShotGun gun, SnakeHead target, float spacing, float damage)
    {
        var pellets = FireAndVerifyVolley(gun, "EnemyShot", spacing, damage);
        var center = pellets[3];
        foreach (var pellet in pellets)
            if (pellet != center) pellet.Close();

        var hull = target.GetComponent<Collider2D>();
        center.transform.position = hull.bounds.center;
        center.selfCollider.enabled = true;
        Physics2D.SyncTransforms();
        Assert.IsTrue(hull.Distance(center.selfCollider).isOverlapped);
        var before = target.Hp;
        Assert.IsTrue(Physics2D.Simulate(Time.fixedDeltaTime));
        Assert.IsFalse(center.gameObject.activeSelf, "The emitted EnemyShot should make real contact.");
        Assert.That(target.Hp, Is.EqualTo(before - damage).Within(.001f));
    }

    private Bullet[] FireAndVerifyVolley(ShotGun gun, string assetName, float spacing, float damage)
    {
        var shoot = typeof(ShotGun).GetMethod("Shoot", BindingFlags.Instance | BindingFlags.NonPublic);
        var pelletDamage = typeof(Bullet).GetField("Damage", BindingFlags.Instance | BindingFlags.NonPublic);
        shoot.Invoke(gun, new object[] { gun.bulletCount, Vector2.right });
        var pellets = Object.FindObjectsByType<Bullet>(FindObjectsSortMode.None)
            .Where(pellet => pellet.Module == _module)
            .OrderBy(pellet => Vector2.SignedAngle(Vector2.right, pellet.transform.up)).ToArray();
        foreach (var pellet in pellets)
            if (!_instances.Contains(pellet.gameObject)) Track(pellet);

        Assert.That(pellets, Has.Length.EqualTo(7));
        for (var index = 0; index < pellets.Length; index++)
        {
            var pellet = pellets[index];
            Assert.That(pellet.name, Does.StartWith(assetName));
            Assert.That(Vector2.SignedAngle(Vector2.right, pellet.transform.up),
                Is.EqualTo((index - 3) * spacing).Within(.01f));
            Assert.That((float)pelletDamage.GetValue(pellet), Is.EqualTo(damage).Within(.001f));
        }
        return pellets;
    }

    [UnityTest]
    public IEnumerator EnemyRocketReducesEarlyCarriageBlastDamageWithoutProtectingTheHead()
    {
        var snake = LoadSnake(Origin);
        var car = Track(_module.LoadView<NormalSegment>());
        car.HeadSegment = snake;
        car.Index = 1;
        snake.Segments.Add(car);
        MoveTo(car.rigidBody, Origin + 1.25f * Vector2.right);
        car.rigidBody.constraints = RigidbodyConstraints2D.FreezeAll;
        var scale = typeof(SnakeHead).GetProperty("CarriageBlastDamageScale", BindingFlags.Instance | BindingFlags.NonPublic);
        var simulationMode = Physics2D.simulationMode;
        try
        {
            Physics2D.simulationMode = SimulationMode2D.Script;
            CheckImpact(.4f);
            Assert.IsTrue(Physics2D.Simulate(Time.fixedDeltaTime));
            CheckImpact(1f);
        }
        finally
        {
            Physics2D.simulationMode = simulationMode;
        }
        yield return null;

        void CheckImpact(float carriageScale)
        {
            const float damage = 5f;
            scale.SetValue(snake, carriageScale);
            var rocket = Track(_module.LoadView<EnemyRocketShell>());
            rocket.transform.position = snake.GetComponent<Collider2D>().bounds.center;
            rocket.selfCollider.enabled = true;
            rocket.InitWithData(Vector2.up, 0f, damage, 2f);
            Physics2D.SyncTransforms();
            var headHealth = snake.Hp;
            var bodyHealth = car.Hp;

            Assert.IsTrue(Physics2D.Simulate(Time.fixedDeltaTime));
            Assert.IsFalse(rocket.gameObject.activeSelf, "The rocket must hit the head and explode.");
            Assert.That(snake.Hp, Is.EqualTo(headHealth - damage).Within(.001f));
            Assert.That(car.Hp, Is.EqualTo(bodyHealth - damage * carriageScale).Within(.001f));
        }
    }

    [UnityTest]
    public IEnumerator AWallBlocksTheHeadAndTheGunSwitchesToAnExposedCar()
    {
        var snake = LoadSnake(Origin + new Vector2(4.8f, 0f));
        var enemy = LoadEnemy<Enemy_MachineGun>(snake, Origin);
        enemy.rigidBody.constraints = RigidbodyConstraints2D.FreezeAll;
        var cover = CreateWall(Origin + new Vector2(2.4f, 0f), new Vector2(.6f, 2f), "Item");
        Physics2D.SyncTransforms();
        yield return new WaitForSeconds(.55f);
        Assert.IsFalse(enemy.weapon.canAttack, "The enemy must hold fire when its only target is behind cover.");
        Assert.IsFalse(HasShotNear(Origin));

        var car = Track(_module.LoadView<NormalSegment>());
        MoveTo(car.rigidBody, Origin + new Vector2(3.3f, 3.5f));
        car.rigidBody.constraints = RigidbodyConstraints2D.FreezeAll;
        car.HeadSegment = snake;
        car.Index = 1;
        snake.Segments.Add(car);
        Physics2D.SyncTransforms();
        yield return WaitFor(() => enemy.weapon.canAttack && enemy.weapon.currentEnemy == car.transform
            && HasShotNear(Origin), "the exposed car to draw real fire");

        snake.CutOffBody(1);
        yield return WaitFor(() => !enemy.weapon.canAttack, "the gun to stop firing at the detached car");
        cover.enabled = false;
        yield return WaitFor(() => enemy.weapon.canAttack && enemy.weapon.currentEnemy == snake.transform,
            "the gun to aim at the head once the cover is gone");
    }

    [UnityTest]
    public IEnumerator GunGraphReacquiresOrChasesAfterItsAuthoredWaitAndResetsOnReuse()
    {
        var far = Origin + Vector2.right * 18f;
        var near = Origin + Vector2.right * 3.4f;
        var snake = LoadSnake(far);
        var enemy = LoadEnemy<Enemy_MachineGun>(snake, Origin);
        enemy.rigidBody.constraints = RigidbodyConstraints2D.FreezeAll;
        Physics2D.SyncTransforms();

        yield return WaitFor(() => InState(enemy, "Chase"), "the gun graph to start in Chase");
        MoveTo(snake.rigidBody, near);
        Physics2D.SyncTransforms();
        yield return WaitFor(() => InState(enemy, "Attack"), "the gun graph to engage a reachable target");
        Assert.IsTrue(enemy.weapon.canAttack);

        MoveTo(snake.rigidBody, far);
        Physics2D.SyncTransforms();
        yield return WaitFor(() => InState(enemy, "Reacquire"), "the gun graph to enter Reacquire after losing its target");
        Assert.IsFalse(enemy.weapon.canAttack);

        MoveTo(snake.rigidBody, near);
        Physics2D.SyncTransforms();
        yield return new WaitForSeconds(enemy.waitTime * .5f);
        Assert.IsTrue(InState(enemy, "Reacquire"), "A new opening must respect the recovery delay.");
        Assert.IsFalse(enemy.weapon.canAttack);
        yield return WaitFor(() => InState(enemy, "Attack"), "an available target to be attacked after recovery");

        MoveTo(snake.rigidBody, far);
        Physics2D.SyncTransforms();
        yield return WaitFor(() => InState(enemy, "Reacquire"), "the gun graph to recover after losing the target again");
        yield return WaitFor(() => InState(enemy, "Chase"), "the gun graph to pursue when recovery ends without a target");

        MoveTo(snake.rigidBody, near);
        Physics2D.SyncTransforms();
        yield return WaitFor(() => InState(enemy, "Attack"), "the gun graph to engage again before recycling");
        enemy.Close();
        MoveTo(snake.rigidBody, far);
        var reused = LoadEnemy<Enemy_MachineGun>(snake, Origin);
        reused.rigidBody.constraints = RigidbodyConstraints2D.FreezeAll;
        Physics2D.SyncTransforms();
        Assert.AreSame(enemy, reused);
        yield return WaitFor(() => InState(reused, "Chase"), "the reused gun enemy to return to Chase");
        Assert.IsFalse(reused.weapon.canAttack);
    }

    [UnityTest]
    public IEnumerator BriefCoverKeepsTheGunAimedWithoutAllowingShotsThroughStone()
    {
        var exposed = Origin + new Vector2(3.4f, 2.4f);
        var hidden = Origin + new Vector2(3.4f, .1f);
        var snake = LoadSnake(exposed);
        var enemy = LoadEnemy<Enemy_MachineGun>(snake, Origin);
        enemy.rigidBody.constraints = RigidbodyConstraints2D.FreezeAll;
        enemy.weapon.firingRate = 8f;
        var rock = Track(new GameObject("AI line of sight rock").AddComponent<CircleCollider2D>());
        rock.gameObject.layer = LayerMask.NameToLayer("Wall");
        rock.transform.position = Origin + Vector2.right * 1.85f;
        rock.radius = .8f;
        Physics2D.SyncTransforms();
        yield return WaitFor(() => enemy.weapon.canAttack && HasShotNear(Origin), "a first shot in clear sight");

        MoveTo(snake.rigidBody, hidden);
        Physics2D.SyncTransforms();
        foreach (var shot in Object.FindObjectsByType<EnemyBullet>(FindObjectsSortMode.None))
            if (((Vector2)shot.transform.position - Origin).sqrMagnitude < 100f) shot.Close();
        var step = new WaitForFixedUpdate();
        var until = Time.timeAsDouble + .21d;
        while (Time.timeAsDouble < until)
        {
            yield return step;
            Assert.IsFalse(HasShotNear(Origin), "A recently tracked target still needs a clear muzzle line.");
            Assert.IsTrue(enemy.weapon.canAttack, "Momentary cover should not make the enemy leave its attack stance.");
        }

        MoveTo(snake.rigidBody, exposed);
        Physics2D.SyncTransforms();
        yield return WaitFor(() => HasShotNear(Origin), "a new shot after the target reappears");
        MoveTo(snake.rigidBody, hidden);
        Physics2D.SyncTransforms();
        yield return new WaitForSeconds(.62f);
        Assert.IsFalse(enemy.weapon.canAttack, "Persistent cover should send the enemy back to pursuit.");
    }

    [UnityTest]
    public IEnumerator TakingDamageBrakesPursuitAndRecoversDespiteASecondPellet()
    {
        var snake = LoadSnake(Origin + Vector2.right * 18f);
        var enemy = LoadEnemy<Enemy_RocketGun>(snake, Origin);
        Physics2D.SyncTransforms();
        yield return WaitFor(() => enemy.rigidBody.linearVelocity.x > enemy.Speed * .9f, "normal pursuit speed");

        var approach = enemy.rigidBody.linearVelocity;
        enemy.OnDamage(2.5f);
        var slowed = enemy.rigidBody.linearVelocity;
        Assert.That(slowed.magnitude, Is.InRange(approach.magnitude * .28f, approach.magnitude * .6f));
        Assert.That(Vector2.Angle(approach, slowed), Is.LessThan(1f));
        enemy.OnDamage(2.5f);
        Assert.AreEqual(slowed, enemy.rigidBody.linearVelocity, "Pellets in one hit window should not multiply the brake.");

        yield return new WaitForSeconds(.08f);
        Assert.Less(enemy.rigidBody.linearVelocity.x, approach.x * .9f, "Braking should be perceptible beyond a single physics step.");
        yield return new WaitForSeconds(.18f);
        Assert.Greater(enemy.rigidBody.linearVelocity.x, approach.x * .9f, "The enemy should resume its normal pursuit speed.");
    }

    [UnityTest]
    public IEnumerator ImpactFlashBrightensAndFadesWithoutLosingTheOriginalTint()
    {
        var snake = LoadSnake(Origin + Vector2.right * 18f);
        var enemy = LoadEnemy<Enemy_ShotGun>(snake, Origin);
        enemy.fsmController.enabled = false;
        var sprite = enemy.sprites[0];
        var original = new Color(.58f, .71f, .77f, .62f);
        sprite.color = original;

        enemy.OnDamage(2.5f);
        var peak = sprite.color;
        Assert.That(peak.r, Is.GreaterThan(original.r));
        Assert.That(peak.g, Is.GreaterThan(original.g));
        Assert.That(peak.b, Is.GreaterThan(original.b));
        Assert.AreEqual(original.a, peak.a);

        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(.12f);
        Assert.AreEqual(peak, sprite.color, "The effect should pause with gameplay.");
        Time.timeScale = 1f;

        yield return new WaitForSeconds(.045f);
        var fading = sprite.color;
        Assert.That(fading.r, Is.GreaterThan(original.r).And.LessThan(peak.r));
        enemy.OnDamage(2.5f);
        Assert.AreEqual(fading, sprite.color, "A second pellet should not reset an active flash.");

        yield return new WaitForSeconds(.16f);
        Assert.AreEqual(original, sprite.color);
        enemy.OnDamage(2.5f);
        Assert.That(sprite.color.r, Is.GreaterThan(original.r));
        enemy.Close();
        Assert.AreEqual(original, sprite.color, "Returning to the pool should restore the tint immediately.");
        var reused = LoadEnemy<Enemy_ShotGun>(snake, Origin + Vector2.up * 3f);
        Assert.AreSame(enemy, reused);
        Assert.AreEqual(original, reused.sprites[0].color);
    }

    [UnityTest]
    public IEnumerator AChasingEnemyGoesAroundASolidWall()
    {
        var snake = LoadSnake(Origin + new Vector2(8f, 0f));
        var enemy = LoadEnemy<Enemy_ShotGun>(snake, Origin);
        var wall = CreateWall(Origin + new Vector2(3f, 0f), new Vector2(.7f, 5.5f), "Wall");
        Physics2D.SyncTransforms();
        var maxLateralMovement = 0f;
        var deadline = Time.timeAsDouble + 6d;
        while (!enemy.weapon.canAttack && Time.timeAsDouble < deadline)
        {
            Assert.IsFalse(wall.OverlapPoint(enemy.rigidBody.position));
            maxLateralMovement = Mathf.Max(maxLateralMovement, Mathf.Abs(enemy.rigidBody.position.y - Origin.y));
            yield return new WaitForFixedUpdate();
        }
        Assert.IsTrue(enemy.weapon.canAttack, "The pursuer should get a clear shot after going around the wall.");
        Assert.Greater(maxLateralMovement, 2.75f);
    }

    [UnityTest]
    public IEnumerator RocketRoundsACloseRockWithoutSteeringBackAndForth()
    {
        var rock = Track(new GameObject("AI test rock").AddComponent<CircleCollider2D>());
        rock.transform.position = Origin;
        rock.gameObject.layer = LayerMask.NameToLayer("Wall");
        rock.radius = 2.05f;
        var snake = LoadSnake(Origin + new Vector2(2.85f, -.05f));
        var enemy = LoadEnemy<Enemy_RocketGun>(snake, Origin + new Vector2(-2.85f, .05f));
        Physics2D.SyncTransforms();

        var lastRotation = enemy.rigidBody.rotation;
        var turnDirection = 0;
        var turnReversals = 0;
        var deadline = Time.fixedTime + 5f;
        while (!enemy.weapon.canAttack && Time.fixedTime < deadline)
        {
            yield return new WaitForFixedUpdate();
            var rotation = enemy.rigidBody.rotation;
            var turn = Mathf.DeltaAngle(lastRotation, rotation);
            lastRotation = rotation;
            if (Mathf.Abs(turn) < 2f) continue;

            var direction = turn > 0f ? 1 : -1;
            if (turnDirection != 0 && direction != turnDirection) turnReversals++;
            turnDirection = direction;
        }

        Assert.LessOrEqual(turnReversals, 4, "The chassis repeatedly steered left and right while rounding the rock.");
        Assert.IsTrue(enemy.weapon.canAttack, "The rocket tank should find a clear shot on the far side of the rock.");
    }

    [UnityTest]
    public IEnumerator AMovingTargetBehindALongRockDoesNotStallThePursuer()
    {
        var targetPosition = Origin + new Vector2(2.3f, -.2f);
        var snake = LoadSnake(targetPosition);
        var enemy = LoadEnemy<Enemy_RocketGun>(snake, Origin + new Vector2(-2.2f, .2f));
        var rock = CreateWall(Origin, new Vector2(1.76f, 8.3f), "Item");
        Physics2D.SyncTransforms();

        var start = Time.fixedTime;
        while (!enemy.weapon.canAttack && Time.fixedTime - start < 5.5f)
        {
            var elapsed = Time.fixedTime - start;
            MoveTo(snake.rigidBody, targetPosition + Vector2.up * (Mathf.Sin(elapsed * 3.3f) * .72f));
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(rock.OverlapPoint(enemy.rigidBody.position));
        }

        Assert.IsTrue(enemy.weapon.canAttack, "The tank should round the end of the rock while tracking the moving target.");
        Assert.Greater(Mathf.Abs(enemy.rigidBody.position.y - Origin.y), 3.8f);
    }

    [UnityTest]
    public IEnumerator AnUnobstructedPursuerKeepsTurningWithAMovingTarget()
    {
        var snake = LoadSnake(Origin);
        var enemy = LoadEnemy<Enemy_ShotGun>(snake, Origin + new Vector2(-9f, -2f));
        Physics2D.SyncTransforms();

        var start = Time.fixedTime;
        var step = new WaitForFixedUpdate();
        var previousVelocity = Vector2.zero;
        var samples = 0;
        var unchangedHeadings = 0;
        while (Time.fixedTime - start < 1.8f)
        {
            var elapsed = Time.fixedTime - start;
            MoveTo(snake.rigidBody, Origin + new Vector2(3f, 1.8f) * elapsed);
            yield return step;
            var velocity = enemy.rigidBody.linearVelocity;
            if (elapsed > .55f)
            {
                samples++;
                if (Mathf.Abs(Vector2.SignedAngle(previousVelocity, velocity)) < .015f) unchangedHeadings++;
            }
            previousVelocity = velocity;
        }

        Assert.IsFalse(enemy.weapon.canAttack, "The target must stay outside attack range during this chase.");
        Assert.Greater(enemy.rigidBody.position.x - Origin.x, -2f);
        Assert.Greater(samples, 45);
        Assert.Less(unchangedHeadings, samples / 4, "Open-ground pursuit should track the moving target every physics step.");
    }

    [UnityTest]
    public IEnumerator ShotgunKeepsPaceWithTheLongSnakeTailWhileAiming()
    {
        const int length = 18;
        const float travelSpeed = 3.33f;
        var snake = LoadSnake(Origin + Vector2.right * (length * SettingConst.Interval));
        for (var index = 1; index < length; index++)
        {
            var car = Track(_module.LoadView<NormalSegment>());
            MoveTo(car.rigidBody, Origin + Vector2.right * ((length - 1 - index) * SettingConst.Interval));
            car.HeadSegment = snake;
            car.Index = index;
            snake.Segments.Add(car);
            car.rigidBody.linearVelocity = Vector2.right * travelSpeed;
        }

        var enemy = LoadEnemy<Enemy_ShotGun>(snake, Origin + new Vector2(-.8f, 1.6f));
        enemy.weapon.firingRate = 0f;
        Physics2D.SyncTransforms();
        yield return WaitFor(() => enemy.weapon.canAttack, "the shotgun to acquire a passing tail");

        var start = enemy.rigidBody.position.x;
        var deadline = Time.fixedTime + 2.1f;
        var step = new WaitForFixedUpdate();
        while (Time.fixedTime < deadline)
        {
            yield return step;
            Assert.IsTrue(enemy.weapon.canAttack, "A moving tail should not cause alternating stops and full-speed chases.");
        }

        Assert.Greater(enemy.rigidBody.position.x - start, travelSpeed * 1.5f);
        var tail = snake.Segments[^1].rigidBody.position;
        Assert.That(Vector2.Distance(tail, enemy.rigidBody.position), Is.InRange(1.4f, 3.05f));
    }

    [UnityTest]
    public IEnumerator EnemiesPassingOneAnotherInOpenGroundDoNotRepeatedlyReverseTheirTurn()
    {
        var snake = LoadSnake(Origin);
        LoadEnemy<Enemy_ShotGun>(snake, Origin + new Vector2(-9f, .83f));
        LoadEnemy<Enemy_ShotGun>(snake, Origin + new Vector2(-9f, -.83f));
        LoadEnemy<Enemy_MachineGun>(snake, Origin + new Vector2(-10.7f, .73f));
        LoadEnemy<Enemy_RocketGun>(snake, Origin + new Vector2(-11.2f, -.95f));
        var shield = LoadEnemy<Enemy_Shield>(snake, Origin + new Vector2(-12.8f, .5f));
        Physics2D.SyncTransforms();

        var start = Time.fixedTime;
        var step = new WaitForFixedUpdate();
        var previousRotation = shield.rigidBody.rotation;
        var previousTurn = 0;
        var reversals = 0;
        while (Time.fixedTime - start < 3.4f)
        {
            var elapsed = Time.fixedTime - start;
            MoveTo(snake.rigidBody, Origin + new Vector2(elapsed * 2.95f, Mathf.Sin(elapsed * .85f) * 1.7f));
            yield return step;
            var rotation = shield.rigidBody.rotation;
            var turn = Mathf.DeltaAngle(previousRotation, rotation);
            previousRotation = rotation;
            if (elapsed < .55f || Mathf.Abs(turn) < .6f) continue;

            var direction = turn > 0f ? 1 : -1;
            if (previousTurn != 0 && direction != previousTurn) reversals++;
            previousTurn = direction;
        }

        Assert.Greater(shield.rigidBody.position.x - Origin.x, -3f, "The shield tank should advance with the group.");
        Assert.LessOrEqual(reversals, 10, "Passing teammates should not make the shield chassis repeatedly steer left and right.");
    }

    [UnityTest]
    public IEnumerator AnEnemyShieldLetsAlliesPassAndStillAbsorbsPlayerFire()
    {
        var snake = LoadSnake(Origin + Vector2.right * 18f);
        var enemy = LoadEnemy<Enemy_Shield>(snake, Origin);
        enemy.fsmController.enabled = false;
        enemy.rigidBody.constraints = RigidbodyConstraints2D.FreezeAll;
        var shield = enemy.GetComponentInChildren<EnemyShield>();
        var ally = LoadEnemy<Enemy_ShotGun>(snake, new Vector2(Origin.x - 3f, shield.collider2d.bounds.max.y + .08f));
        ally.fsmController.enabled = false;
        ally.rigidBody.constraints = RigidbodyConstraints2D.FreezePositionY | RigidbodyConstraints2D.FreezeRotation;
        ally.rigidBody.linearDamping = 0f;
        ally.rigidBody.linearVelocity = Vector2.right * 6f;
        Physics2D.SyncTransforms();
        var start = Time.fixedTime;
        var step = new WaitForFixedUpdate();
        while (ally.rigidBody.position.x < Origin.x + 1.5f && Time.fixedTime - start < 1.2f)
            yield return step;
        Assert.GreaterOrEqual(ally.rigidBody.position.x, Origin.x + 1.5f, "The shield should not block friendly hulls.");
        ally.rigidBody.simulated = false;

        var hp = enemy.Hp;
        enemy.rigidBody.constraints = RigidbodyConstraints2D.FreezePositionX | RigidbodyConstraints2D.FreezeRotation;
        enemy.rigidBody.linearDamping = 0f;
        enemy.rigidBody.linearVelocity = Vector2.down;
        var bullet = Track(_module.LoadView<Bullet>("PlayerBullet"));
        bullet.transform.SetPositionAndRotation(Origin + Vector2.up * 4f, Quaternion.Euler(0f, 0f, 180f));
        bullet.InitWithData(Vector2.down, 12f, shield.maxAbsorbDamage, 2f);
        Physics2D.SyncTransforms();
        yield return WaitFor(() => !bullet.gameObject.activeSelf, "the player shot to strike the shield");
        Assert.IsFalse(shield.collider2d.enabled);
        Assert.AreEqual(hp, enemy.Hp, "The intercepted shot should be absorbed by the shield.");
        Assert.That(enemy.rigidBody.linearVelocity.y, Is.InRange(-.6f, -.3f), "The shield hit should brake along the current direction.");
    }

    [UnityTest]
    public IEnumerator MachineGunStrafesShotgunClosesAndRocketBacksAway()
    {
        var shotgunTarget = LoadSnake(Origin);
        var machineTarget = LoadSnake(Origin + Vector2.up * 36f);
        var rocketTarget = LoadSnake(Origin + Vector2.up * 72f);
        var shotgun = LoadEnemy<Enemy_ShotGun>(shotgunTarget, Origin + Vector2.left * 3.4f);
        var machineGun = LoadEnemy<Enemy_MachineGun>(machineTarget, machineTarget.rigidBody.position + Vector2.left * 4.4f);
        var rocket = LoadEnemy<Enemy_RocketGun>(rocketTarget, rocketTarget.rigidBody.position + Vector2.left * 3.5f);
        Physics2D.SyncTransforms();

        yield return WaitFor(() => machineGun.weapon.canAttack
            && Mathf.Abs(machineGun.rigidBody.linearVelocity.y) > .6f, "the machine gun to move laterally while engaging");
        yield return WaitFor(() => rocket.weapon.canAttack && rocket.rigidBody.linearVelocity.x < -.5f,
            "the rocket tank to increase distance while engaging");
        yield return WaitFor(() => shotgun.weapon.canAttack, "the shotgun to reach close range");
        var shotgunRange = Vector2.Distance(shotgun.rigidBody.position, shotgunTarget.rigidBody.position);
        Assert.Less(shotgunRange, 2.9f);
    }

    [Test]
    public void ReenteringAttackPreservesTheShotCooldown()
    {
        var snake = LoadSnake(Origin);
        var rocket = LoadEnemy<Enemy_RocketGun>(snake, Origin + Vector2.left * 5f);
        var shotClock = typeof(WeaponBase).GetField("CurrentSeconds", BindingFlags.Instance | BindingFlags.NonPublic);
        shotClock.SetValue(rocket.weapon, .4d);
        var state = new EnemyAttack { controller = rocket.fsmController };

        state.OnEnter();
        Assert.IsTrue(rocket.weapon.canAttack);
        state.OnExit();
        Assert.IsFalse(rocket.weapon.canAttack);
        state.OnEnter();
        Assert.AreEqual(.4d, (double)shotClock.GetValue(rocket.weapon), "Leaving cover must not grant a free shot.");
    }

    [Test]
    public void PooledSnakeResetsItsNestedHeadGunCooldown()
    {
        var snake = Track(_module.LoadView<SnakeHead>("Snake"));
        var gun = snake.GetComponentInChildren<HeadGun>();
        var shotClock = typeof(WeaponBase).GetField("CurrentSeconds", BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.AreEqual(10f, gun.firingRate);
        Assert.AreEqual(3f, gun.damage);
        Assert.AreEqual(2, gun.gunPos.Length);
        shotClock.SetValue(gun, .09d);

        snake.Close();
        var reused = _module.LoadView<SnakeHead>("Snake");
        if (reused != snake) Track(reused);
        Assert.AreSame(snake, reused);
        Assert.AreEqual(0d, (double)shotClock.GetValue(gun));
    }

    [UnityTest]
    public IEnumerator HeadGunKeepsTenVolleysPerSecondAtFiftyFiveFramesPerSecond()
    {
        var snake = LoadSnake(Origin);
        var gun = snake.GetComponentInChildren<HeadGun>();
        var target = Track(new GameObject("Cadence Target").AddComponent<BoxCollider2D>());
        target.transform.position = gun.transform.position + Vector3.right * 4f;
        var overlap = gun.GetComponent<OverlapBase2D>();
        overlap.Running = false;
        overlap.Results.Clear();
        overlap.Results.Add(new OverlapHit<Collider2D> { collider = target });
        gun.currentEnemy = target.transform;
        var tryShot = (TryGetShotDirection)typeof(WeaponBase)
            .GetMethod("TryGetShotDirection", BindingFlags.Instance | BindingFlags.NonPublic)
            .CreateDelegate(typeof(TryGetShotDirection), gun);

        var previousCaptureStep = Time.captureDeltaTime;
        const int frames = 55;
        var volleys = 0;
        try
        {
            Time.captureDeltaTime = 1f / frames;
            for (var i = 0; i < frames; i++)
            {
                yield return null;
                if (tryShot(out _)) volleys++;
            }
        }
        finally
        {
            Time.captureDeltaTime = previousCaptureStep;
        }

        Assert.AreEqual(10, volleys);
    }

    private SnakeHead LoadSnake(Vector2 position)
    {
        var snake = Track(_module.LoadView<SnakeHead>("Snake"));
        snake.enabled = false;
        snake.GetComponentInChildren<HeadGun>().enabled = false;
        MoveTo(snake.rigidBody, position);
        snake.rigidBody.constraints = RigidbodyConstraints2D.FreezeAll;
        return snake;
    }

    private T LoadEnemy<T>(SnakeHead target, Vector2 position) where T : EnemyBase =>
        Track(_module.LoadView<T>(null, 1f, target.transform, EnemyDrop.None, position));

    private Collider2D CreateWall(Vector2 position, Vector2 size, string layer)
    {
        var wall = new GameObject("AI test wall");
        _instances.Add(wall);
        wall.tag = "CanNotTouch";
        wall.layer = LayerMask.NameToLayer(layer);
        wall.transform.position = position;
        var collider = wall.AddComponent<BoxCollider2D>();
        collider.size = size;
        return collider;
    }

    private T Track<T>(T component) where T : Component
    {
        Assert.IsNotNull(component);
        _instances.Add(component.gameObject);
        return component;
    }

    private static void MoveTo(Rigidbody2D body, Vector2 position)
    {
        body.transform.position = position;
        body.position = position;
    }

    private static bool HasShotNear(Vector2 position)
    {
        foreach (var shot in Object.FindObjectsByType<EnemyBullet>(FindObjectsSortMode.None))
            if (((Vector2)shot.transform.position - position).sqrMagnitude < 100f) return true;
        return false;
    }

    private static bool InState(EnemyBase enemy, string state) =>
        enemy.fsmController.GetCurrentStateInfo(0)?.data.name == state;

    private static IEnumerator WaitFor(Func<bool> ready, string stage)
    {
        var deadline = Time.timeAsDouble + 4d;
        while (!ready() && Time.timeAsDouble < deadline) yield return null;
        Assert.IsTrue(ready(), $"Timed out waiting for {stage}.");
    }
}
