using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

public sealed class ArenaBalanceTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private const int Shield = 3;
    private const int MachineGun = 0;
    private static readonly Type Arena = typeof(ArenaController);
    private static readonly Type Slot = Arena.GetNestedType("EnemyInfo", BindingFlags.NonPublic);
    private static readonly FieldInfo SlotType = Slot.GetField("Type");
    private static readonly FieldInfo SlotDrop = Slot.GetField("Drop");
    private static readonly FieldInfo Waves = Arena.GetField("_waves", PrivateInstance);
    private static readonly FieldInfo Pending = Arena.GetField("_pendingEnemies", PrivateInstance);
    private static readonly MethodInfo QueueWave = Arena.GetMethod("QueueWave", PrivateInstance);

    [TestCase("敌人数增长指数")]
    [TestCase("新敌车体生命加成")]
    public void SettingsExplanationsFitTheirLabelRectangles(string heading)
    {
        const string assetPath = "Assets/Games/MainModule/UI/GameSettingPanel/GameSettingPanel.prefab";
        var panel = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        var canvas = new GameObject("Settings label QA", typeof(Canvas));
        try
        {
            var instance = UnityEngine.Object.Instantiate(panel, canvas.transform);
            Canvas.ForceUpdateCanvases();
            var text = instance.GetComponentsInChildren<Text>(true)
                .Single(label => label.text.StartsWith(heading, StringComparison.Ordinal));
            var preferred = text.preferredHeight;
            var available = text.rectTransform.rect.height;
            Assert.That(preferred, Is.GreaterThan(0f), heading);
            Assert.That(preferred, Is.LessThanOrEqualTo(available + .01f),
                $"{heading} needs {preferred:0.##} but has {available:0.##}.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(canvas);
        }
    }

    [TestCase(1.3f, .02f, 180, 200, true)]
    [TestCase(1.3000002f, .02f, 180, 200, false)]
    [TestCase(1.3f, .020000005f, 180, 200, false)]
    [TestCase(1.3f, .02f, 181, 200, false)]
    [TestCase(1.3f, .02f, 180, 201, false)]
    public void OpeningAdjustmentsRequireAllFourStandardSettings(
        float exponent, float growth, int waveLimit, int enemyLimit, bool expected)
    {
        var game = Settings(exponent, growth, waveLimit, enemyLimit);
        var usesStandard = typeof(GameController).GetProperty("UsesStandardSettings", PrivateInstance);
        Assert.That(usesStandard.GetValue(game), Is.EqualTo(expected));
    }

    [TestCase(4, 1.3f, 1f)]
    [TestCase(8, 1.3f, 5f / 9f)]
    [TestCase(12, 1.3f, 1f / 9f)]
    [TestCase(13, 1.3f, 0f)]
    [TestCase(4, 1.5f, 0f)]
    public void StandardOpeningProtectionEasesOutAndLeavesCustomRunsAlone(
        int wave, float exponent, float expectedOpening)
    {
        var randomState = Random.state;
        try
        {
            var arena = new ArenaController();
            AdvanceTo(arena, Settings(exponent, .02f, 180, 200), wave);
            var opening = (float)Arena.GetField("_opening", PrivateInstance).GetValue(arena);
            Assert.That(opening, Is.EqualTo(expectedOpening).Within(.000001f));
        }
        finally
        {
            Random.state = randomState;
        }
    }

    [TestCase(1, 1.3f, 18d)]
    [TestCase(3, 1.3f, 28d)]
    [TestCase(4, 1.3f, 32d)]
    [TestCase(1, 1.5f, 23d)]
    [TestCase(3, 1.5f, 29d)]
    public void OnlyStandardRunsShortenTheFirstWaves(int wave, float exponent, double duration)
    {
        var randomState = Random.state;
        try
        {
            var arena = new ArenaController();
            var now = Time.timeAsDouble;
            AdvanceTo(arena, Settings(exponent, .02f, 180, 200), wave);
            var deadline = (double)Arena.GetField("_nextWaveAt", PrivateInstance).GetValue(arena);
            Assert.That(deadline - now, Is.EqualTo(duration).Within(.00001d));
        }
        finally
        {
            Random.state = randomState;
        }
    }

    [Test]
    public void CustomWaveKeepsItsOriginalBudgetAndRandomDrawOrder()
    {
        var randomState = Random.state;
        try
        {
            var arena = new ArenaController();
            Random.InitState(271);
            var expected = BuildWave(arena, 4, 24);
            var expectedState = Random.state;
            Random.InitState(271);
            AdvanceTo(arena, Settings(1.5f, .02f, 180, 200), 4);
            var actual = ReadQueue(arena);
            Assert.That(actual, Is.EqualTo(expected));
            Assert.That(actual.Count(slot => slot.Drop == EnemyDrop.Equipment), Is.EqualTo(7));
            Assert.That(actual.Count(slot => slot.Drop == EnemyDrop.Food), Is.EqualTo(2));
            Assert.That(Random.state, Is.EqualTo(expectedState));
            Assert.That(SpawnSpacing(arena), Is.EqualTo(.2f));
        }
        finally
        {
            Random.state = randomState;
        }
    }

    [Test]
    public void StandardFourthWaveThinsOnlyEmptySlotsWithoutChangingRewardCarriers()
    {
        var randomState = Random.state;
        try
        {
            var arena = new ArenaController();
            Random.InitState(271);
            var expected = BuildWave(arena, 4, 18);
            var expectedState = Random.state;

            Random.InitState(271);
            AdvanceTo(arena, Settings(1.3f, .02f, 180, 200), 4);
            var actual = ReadQueue(arena);
            Assert.That(actual, Has.Length.EqualTo(13));
            Assert.That(actual.Count(slot => slot.Drop == EnemyDrop.None), Is.EqualTo(6));
            Assert.That(actual.Count(slot => slot.Drop == EnemyDrop.Equipment), Is.EqualTo(5));
            Assert.That(actual.Count(slot => slot.Drop == EnemyDrop.Food), Is.EqualTo(2));
            Assert.That(actual.Where(slot => slot.Drop != EnemyDrop.None),
                Is.EqualTo(expected.Where(slot => slot.Drop != EnemyDrop.None)));
            Assert.That(Random.state, Is.EqualTo(expectedState));
            Assert.That(SpawnSpacing(arena), Is.EqualTo(.9f).Within(.00001f));
        }
        finally
        {
            Random.state = randomState;
        }
    }

    [TestCase(1, 3)]
    [TestCase(13, 84)]
    public void FirstAndRestoredWavesKeepTheOriginalSlotsAndArrivalSpacing(int wave, int slots)
    {
        var randomState = Random.state;
        try
        {
            var arena = new ArenaController();
            Random.InitState(271);
            var expected = BuildWave(arena, wave, slots);
            var expectedState = Random.state;
            Random.InitState(271);
            AdvanceTo(arena, Settings(1.3f, .02f, 180, 200), wave);
            Assert.That(ReadQueue(arena), Is.EqualTo(expected));
            Assert.That(Random.state, Is.EqualTo(expectedState));
            Assert.That(SpawnSpacing(arena), Is.EqualTo(.2f));
        }
        finally
        {
            Random.state = randomState;
        }
    }

    private static float SpawnSpacing(ArenaController arena) =>
        (float)Arena.GetField("_spawnSpacing", PrivateInstance).GetValue(arena);

    [Test]
    public void StandardSixthWaveKeepsTwoThirdsOfEmptySlots()
    {
        var randomState = Random.state;
        try
        {
            var arena = new ArenaController();
            AdvanceTo(arena, Settings(1.3f, .02f, 180, 200), 6);
            var slots = ReadQueue(arena);
            Assert.That(slots, Has.Length.EqualTo(24));
            Assert.That(slots.Count(slot => slot.Drop == EnemyDrop.None), Is.EqualTo(12));
            Assert.That(slots.Count(slot => slot.Drop == EnemyDrop.Equipment), Is.EqualTo(9));
            Assert.That(slots.Count(slot => slot.Drop == EnemyDrop.Food), Is.EqualTo(3));
        }
        finally
        {
            Random.state = randomState;
        }
    }

    [TestCase(1, 1.3f, .6f)]
    [TestCase(8, 1.3f, .6f)]
    [TestCase(12, 1.3f, .6f + .4f * 4f / 9f)]
    [TestCase(17, 1.3f, 1f)]
    [TestCase(4, 1.5f, 1f)]
    public void StandardEarlyHullReductionRestoresToFullStrength(int wave, float exponent, float expected)
    {
        var randomState = Random.state;
        try
        {
            var arena = new ArenaController();
            AdvanceTo(arena, Settings(exponent, .02f, 180, 200), wave);
            var multiplier = (float)Arena.GetField("_enemyHullMultiplier", PrivateInstance).GetValue(arena);
            Assert.That(multiplier, Is.EqualTo(expected).Within(.000001f));
        }
        finally
        {
            Random.state = randomState;
        }
    }

    [TestCase(1, 1.3f, 180, 3)]
    [TestCase(23, 1.3f, 180, 176)]
    [TestCase(24, 1.3f, 180, 180)]
    [TestCase(30, 1.3f, 180, 180)]
    [TestCase(49, 1f, 150, 147)]
    [TestCase(50, 1f, 150, 150)]
    [TestCase(8, 2f, 240, 192)]
    [TestCase(9, 2f, 240, 240)]
    public void WaveBudgetUsesTheConfiguredExponentAndCap(int wave, float exponent, int cap, int expected)
    {
        var getWaveCount = Arena.GetMethod("GetWaveCount", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That(getWaveCount, Is.Not.Null);
        Assert.That(getWaveCount.Invoke(null, new object[] { wave, exponent, cap }), Is.EqualTo(expected));
    }

    [TestCase(1, 20, .02f, 1.38f)]
    [TestCase(20, 20, .02f, 1.5605f)]
    [TestCase(23, 20, .02f, 1.57f)]
    [TestCase(24, 20, .02f, 1.57f)]
    [TestCase(24, 10, .02f, 1.27f)]
    [TestCase(30, 1, .05f, 1f)]
    [TestCase(30, 20, .01f, 1.285f)]
    [TestCase(30, 20, .05f, 2.425f)]
    public void NewEnemyHealthScalesWithCurrentCarriagesAndSmoothlyCapsItsWaveBonus(
        int wave, int length, float growth, float expected)
    {
        var scale = Arena.GetMethod("GetEnemyHealthScale", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That(scale, Is.Not.Null);
        Assert.That((float)scale.Invoke(null, new object[] { wave, length, growth }), Is.EqualTo(expected).Within(.00001f));
    }

    [Test]
    public void EveryOpeningRollPlansExactlyOneOffensiveDrop()
    {
        var fixOpening = Arena.GetMethod("EnsureOpeningEquipment", PrivateInstance);
        Assert.That(fixOpening, Is.Not.Null);
        var arena = new ArenaController();
        var queue = Pending.GetValue(arena);
        var enqueue = queue.GetType().GetMethod("Enqueue");
        var clear = queue.GetType().GetMethod("Clear");
        var combinations = 0;
        var preservedOrders = 0;
        var randomState = Random.state;

        try
        {
            for (var pattern = 0; pattern < 64; pattern++)
            {
                var types = new[] { pattern / 16, pattern / 4 % 4, pattern % 4 };
                for (var carrier = 0; carrier < types.Length; carrier++)
                {
                    clear.Invoke(queue, null);
                    for (var index = 0; index < types.Length; index++)
                    {
                        var slot = Activator.CreateInstance(Slot);
                        SlotType.SetValue(slot, types[index]);
                        SlotDrop.SetValue(slot, index == carrier ? EnemyDrop.Equipment : EnemyDrop.None);
                        enqueue.Invoke(queue, new[] { slot });
                    }

                    fixOpening.Invoke(arena, null);
                    var result = ReadQueue(arena);
                    var description = $"Opening [{string.Join(", ", types)}], carrier slot {carrier}";
                    Assert.That(result, Has.Length.EqualTo(3), description);
                    Assert.That(result.Count(slot => slot.Drop == EnemyDrop.Equipment), Is.EqualTo(1), description);
                    Assert.That(result.Any(slot => slot.Drop == EnemyDrop.Food), Is.False, description);

                    var offensiveCarrier = Array.FindIndex(result, slot => slot.Drop == EnemyDrop.Equipment);
                    Assert.That(result[offensiveCarrier].Type, Is.Not.EqualTo(Shield), description);
                    var firstOffensive = Array.FindIndex(types, type => type != Shield);
                    var resultTypes = result.Select(slot => slot.Type).ToArray();
                    if (firstOffensive < 0)
                    {
                        Assert.That(offensiveCarrier, Is.EqualTo(carrier), description);
                        var expectedTypes = (int[])types.Clone();
                        expectedTypes[carrier] = MachineGun;
                        Assert.That(resultTypes, Is.EqualTo(expectedTypes), description);
                    }
                    else
                    {
                        Assert.That(resultTypes, Is.EqualTo(types), description);
                        Assert.That(offensiveCarrier, Is.EqualTo(types[carrier] == Shield ? firstOffensive : carrier), description);
                    }

                    if (resultTypes.SequenceEqual(types)) preservedOrders++;
                    combinations++;
                }
            }

            Assert.That(combinations, Is.EqualTo(192));
            Assert.That(preservedOrders, Is.EqualTo(189));
            Assert.That(Random.state, Is.EqualTo(randomState), "Opening correction must not advance the random stream.");
        }
        finally
        {
            Random.state = randomState;
        }
    }

    [Test]
    public void FirstWaveUsesTheOriginalRollsAndDoesNotChangeTheSecondWave()
    {
        var randomState = Random.state;
        try
        {
            var arena = new ArenaController();
            Random.InitState(271);
            // Queue the same budget outside wave one to observe the uncorrected draw.
            var original = BuildWave(arena, 2, 3);
            var originalState = Random.state;
            var expectedSecond = BuildWave(arena, 2, 7);

            Random.InitState(271);
            var opening = BuildWave(arena, 1, 3);
            Assert.That(Random.state, Is.EqualTo(originalState));
            var newCarrier = opening.Single(slot => slot.Drop == EnemyDrop.Equipment);
            Assert.That(newCarrier.Type, Is.Not.EqualTo(Shield));
            if (original.Any(slot => slot.Type != Shield))
                Assert.That(opening.Select(slot => slot.Type), Is.EqualTo(original.Select(slot => slot.Type)));

            var second = BuildWave(arena, 2, 7);
            Assert.That(second, Is.EqualTo(expectedSecond), "A later wave replaces pending slots and uses the original drop stream.");
            Assert.That(second.Count(slot => slot.Drop == EnemyDrop.Equipment), Is.EqualTo(2));
            Assert.That(second.Count(slot => slot.Drop == EnemyDrop.Food), Is.EqualTo(1));
        }
        finally
        {
            Random.state = randomState;
        }
    }

    private static GameController Settings(float exponent, float growth, int waveLimit, int enemyLimit)
    {
        var game = new MainModule().LoadController<GameController>(false);
        game.SetGenerateParam(exponent);
        game.SetHpAddParam(growth);
        game.SetMaxEnemyGenerateCount(waveLimit);
        game.SetMaxEnemyCount(enemyLimit);
        return game;
    }

    private static void AdvanceTo(ArenaController arena, GameController game, int wave)
    {
        Arena.GetField("_game", PrivateInstance).SetValue(arena, game);
        Waves.SetValue(arena, wave - 1);
        Arena.GetMethod("QueueNextWave", PrivateInstance).Invoke(arena, null);
    }

    private static (int Type, EnemyDrop Drop)[] BuildWave(ArenaController arena, int wave, int count)
    {
        Waves.SetValue(arena, wave);
        QueueWave.Invoke(arena, new object[] { count });
        return ReadQueue(arena);
    }

    private static (int Type, EnemyDrop Drop)[] ReadQueue(ArenaController arena) =>
        ((IEnumerable)Pending.GetValue(arena)).Cast<object>()
            .Select(slot => ((int)SlotType.GetValue(slot), (EnemyDrop)SlotDrop.GetValue(slot))).ToArray();
}
