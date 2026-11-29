using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using XFABManager;
using XFGameFramework;
using Random = UnityEngine.Random;

public sealed class ArenaController : Controller
{
    private const int EquipmentDropPercent = 30;
    private const int FoodDropPercent = 10;
    private const int MachineGunType = 0;
    private const int ShieldType = 3;
    private const float SpawnClearance = 2.5f;
    private const float SpawnDistanceSpread = 4f;
    private const float MaxSpawnDistance = 30f;
    private const int SpawnPositionAttempts = 24;
    private const float SpawnInterval = .2f;
    private const float MaxOpeningSpawnInterval = .9f;

    private static readonly string[] EnemyPrefabs =
    {
        nameof(Enemy_MachineGun), nameof(Enemy_ShotGun), nameof(Enemy_RocketGun), nameof(Enemy_Shield)
    };

    private CinemachineVirtualCamera _virtualCamera;
    private Camera _arenaCamera;
    private Collider2D _playArea;
    private SnakeHead _head;
    private double _nextWaveAt;
    private double _nextSpawnAt;
    private float _opening;
    private float _spawnSpacing;
    private float _enemyHullMultiplier = 1f;
    private int _waves;
    private int _firstCappedWave;
    private Coroutine _spawnRoutine;
    private GamePanel _gamePanel;
    private AudioPlayer _audioPlayer;
    private ContactFilter2D _spawnFilter;
    private readonly WaitForSeconds _spawnInterval = new(SpawnInterval);
    private readonly Queue<EnemyInfo> _pendingEnemies = new();
    private readonly Collider2D[] _spawnObstacle = new Collider2D[1];
    private readonly PickupRetention _pickupRetention = new();

    private struct EnemyInfo
    {
        public EnemyDrop Drop;
        public int Type;
    }

    private GameController _game;
    private SceneController _scenes;

    internal void BeginRun()
    {
        _game = Module.LoadController<GameController>();
        _scenes = Module.LoadController<SceneController>();
        _waves = 0;
        _firstCappedWave = 0;
        _game.SetEnemyCount(0);
        InitializeArena();
    }

    internal void Tick()
    {
        if (!_gamePanel || !_virtualCamera || Time.timeScale == 0f) return;

        var now = Time.timeAsDouble;
        if (_head) _pickupRetention.Update(Module, _arenaCamera, _head.rigidBody.position, now);

        if (now >= _nextWaveAt)
        {
            QueueNextWave();
        }
        UpdateWaveHud();
        var scroll = Input.GetAxis("Mouse ScrollWheel");
        if (scroll == 0f) return;

        var targetSize = _virtualCamera.m_Lens.OrthographicSize
            - Mathf.Sign(scroll) * SettingConst.CameraLensSizeChangedSpeed * Time.deltaTime;
        _virtualCamera.m_Lens.OrthographicSize = Mathf.Clamp(targetSize,
            SettingConst.CameraLensMinSize, SettingConst.CameraLensMaxSize);
    }

    internal void EndRun()
    {
        CoroutineStarter.Stop(_spawnRoutine);
        _spawnRoutine = null;
        _pendingEnemies.Clear();
        _spawnObstacle[0] = null;
        _pickupRetention.Reset();
        if (_gamePanel)
        {
            _gamePanel.ClearOpeningCarrier();
            _gamePanel.Close();
        }
        _gamePanel = null;
        if (_audioPlayer) _audioPlayer.Stop(StopType.Play);
        _audioPlayer = null;
        _virtualCamera = null;
        _arenaCamera = null;
        _playArea = null;
        _head = null;
        _game = null;
        _scenes = null;
    }

    public override void OnExit() => EndRun();

    private void InitializeArena()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.name != "Game") return;

        var cameraRoot = scene.FindRootGameObject("Virtual Camera");
        if (!cameraRoot || !cameraRoot.TryGetComponent(out _virtualCamera))
        {
            Debug.LogError("Game scene is missing the gameplay camera.");
            return;
        }
        _arenaCamera = Camera.main;
        _scenes.HoldGameplayUntilReveal();
        _audioPlayer = _virtualCamera.GetComponent<AudioPlayer>();
        _head = Module.LoadView<SnakeHead>("Snake");
        _head.transform.position = Vector3.zero;
        var confiner = _virtualCamera.GetComponent<CinemachineConfiner2D>();
        _playArea = confiner ? confiner.BoundingShape2D : null;
        _head.SetPlayArea(_playArea);
        ArenaBoundaryMarking.Draw(_playArea);
        _spawnFilter = new ContactFilter2D { useTriggers = false };
        _spawnFilter.SetLayerMask(LayerMask.GetMask("Player", "Enemy", "Wall", "Item"));
        _virtualCamera.m_Lens.OrthographicSize = SettingConst.CameraLensDefaultSize;
        if (confiner) confiner.InvalidateLensCache();
        _virtualCamera.Follow = _head.transform;
        _game.BeginRun();
        QueueNextWave();
        _gamePanel = Module.LoadPanel<GamePanel>().SetPlayer(_head);
        UpdateWaveHud();
        if (_audioPlayer) _audioPlayer.Play();
        _spawnRoutine = CoroutineStarter.Start(SpawnPendingEnemies());
    }

    private void UpdateWaveHud()
    {
        var remaining = (float)(_nextWaveAt - Time.timeAsDouble);
        var seconds = Mathf.CeilToInt(Mathf.Max(0f, remaining));
        _gamePanel.SetWaveStatus(_waves, seconds);
    }

    private void QueueNextWave()
    {
        _waves++;
        if (_waves == 2) _gamePanel.ClearOpeningCarrier();
        var count = GetWaveCount(_waves, _game.GenerateParam, _game.MaxEnemyGenerateCount);
        if (_firstCappedWave == 0 && count == _game.MaxEnemyGenerateCount) _firstCappedWave = _waves;
        var intervalWave = _firstCappedWave == 0 ? _waves : _firstCappedWave;
        var waveDuration = SettingConst.GenerateEnemyTime + 3f * intervalWave;
        var useTunedOpening = _game.UsesTunedOpening;
        if (useTunedOpening) waveDuration -= Mathf.Max(0f, 7f - 2f * _waves);
        _nextWaveAt = Time.timeAsDouble + waveDuration;
        _opening = useTunedOpening ? Mathf.Clamp01((13 - _waves) / 9f) : 0f;
        var combatProgress = useTunedOpening ? Mathf.InverseLerp(8f, 17f, _waves) : 1f;
        _enemyHullMultiplier = Mathf.Lerp(.6f, 1f, combatProgress);
        if (_head) _head.CarriageBlastDamageScale = Mathf.Lerp(.4f, 1f, combatProgress);
        _nextSpawnAt = 0d;
        QueueWave(count);
        var actualCount = _pendingEnemies.Count;
        _spawnSpacing = _waves == 1 || _opening <= 0f || actualCount < 2
            ? SpawnInterval
            : Mathf.Lerp(SpawnInterval, Mathf.Clamp(.4f * waveDuration / (actualCount - 1),
                SpawnInterval, MaxOpeningSpawnInterval), _opening);
    }

    private static int GetWaveCount(int wave, float exponent, int cap) =>
        (int)Mathf.Min(cap, 3f * Mathf.Pow(wave, exponent));

    private static float GetEnemyHealthScale(int wave, int length, float growth)
    {
        var bonusPerCar = growth * (1f + .5f * Mathf.Clamp01((wave - 1) / 20f));
        return 1f + (length - 1) * bonusPerCar;
    }

    private void QueueWave(int count)
    {
        // Delayed slots expire when a new wave starts.
        _pendingEnemies.Clear();
        var equipmentRemaining = (count * EquipmentDropPercent + 50) / 100;
        var foodRemaining = (count * FoodDropPercent + 50) / 100;
        var emptySlots = count - equipmentRemaining - foodRemaining;
        // Keep half through wave four, then restore one twelfth per wave. Round exact halves up.
        var emptySlotsToKeep = _waves > 1 && _opening > 0f
            ? (emptySlots * Mathf.Clamp(_waves + 2, 6, 12) + 6) / 12
            : emptySlots;
        var emptySlotAccumulator = emptySlots / 2;
        for (int i = 0; i < count; i++)
        {
            var type = Random.Range(0, EnemyPrefabs.Length);
            // Draw from the remaining wave slots so drops can appear anywhere in the queue.
            int roll = Random.Range(0, count - i);
            var drop = EnemyDrop.None;
            if (roll < equipmentRemaining)
            {
                drop = EnemyDrop.Equipment;
                equipmentRemaining--;
            }
            else if (roll < equipmentRemaining + foodRemaining)
            {
                drop = EnemyDrop.Food;
                foodRemaining--;
            }
            else if (emptySlotsToKeep < emptySlots)
            {
                // Evenly thin the empty slots after the original rolls. Every reward keeps its carrier and queue order.
                emptySlotAccumulator += emptySlotsToKeep;
                if (emptySlotAccumulator < emptySlots) continue;
                emptySlotAccumulator -= emptySlots;
            }
            _pendingEnemies.Enqueue(new EnemyInfo
            {
                Drop = drop,
                Type = type
            });
        }
        if (_waves == 1) EnsureOpeningEquipment();
    }

    private void EnsureOpeningEquipment()
    {
        var wave = _pendingEnemies.ToArray();
        var carrier = Array.FindIndex(wave, enemy => enemy.Drop == EnemyDrop.Equipment);
        if (carrier < 0 || wave[carrier].Type != ShieldType) return;

        var gunner = Array.FindIndex(wave, enemy => enemy.Type != ShieldType && enemy.Drop == EnemyDrop.None);
        if (gunner >= 0)
        {
            wave[carrier].Drop = EnemyDrop.None;
            wave[gunner].Drop = EnemyDrop.Equipment;
        }
        else
        {
            wave[carrier].Type = MachineGunType;
        }

        _pendingEnemies.Clear();
        foreach (var enemy in wave) _pendingEnemies.Enqueue(enemy);
    }

    private IEnumerator SpawnPendingEnemies()
    {
        var prefabs = new GameObject[EnemyPrefabs.Length];
        while (_gamePanel && _head)
        {
            if (Time.timeAsDouble < _nextSpawnAt)
            {
                yield return null;
                continue;
            }
            if (!_pendingEnemies.TryPeek(out var info))
            {
                yield return _opening > 0f ? null : _spawnInterval;
                continue;
            }
            if (Time.timeScale == 0f || _game.IsEnemyFull)
            {
                yield return _spawnInterval;
                continue;
            }

            var prefab = prefabs[info.Type];
            if (!prefab)
            {
                var requestedWave = _waves;
                var assetName = EnemyPrefabs[info.Type];
                var request = _scenes.LoadArenaPrefab(assetName);
                yield return request;
                if (string.IsNullOrEmpty(request.error) && request.asset is GameObject loaded
                    && loaded && loaded.TryGetComponent<EnemyBase>(out _))
                {
                    prefabs[info.Type] = loaded;
                    continue;
                }

                if (requestedWave == _waves) _pendingEnemies.Dequeue();
                Debug.LogError($"Could not load enemy prefab '{assetName}': {request.error}");
            }
            else if (TryFindSpawnPosition(out var position))
            {
                _pendingEnemies.Dequeue();
                var healthScale = _enemyHullMultiplier * GetEnemyHealthScale(_waves, _head.Segments.Count, _game.HpAddParam);
                var enemy = Module.LoadView<EnemyBase>(prefab, null, healthScale, _head.transform, info.Drop, position, _playArea);
                if (enemy)
                {
                    _nextSpawnAt = _spawnSpacing > SpawnInterval ? Time.timeAsDouble + _spawnSpacing : 0d;
                    if (_opening > 0f && enemy is Enemy_ShotGun shotgun) shotgun.SetOpeningPattern(_opening);
                    else if (_opening > 0f && enemy.weapon) enemy.weapon.ProjectileDamageScale = 1f + .2f * _opening;
                    _game.AddEnemyCount();
                    if (_waves == 1 && info.Drop == EnemyDrop.Equipment)
                        _gamePanel.ShowOpeningCarrier(enemy, info.Type);
                }
            }

            yield return _spawnInterval;
        }
    }

    private bool TryFindSpawnPosition(out Vector2 position)
    {
        var center = _head.rigidBody.position;
        var nearDistance = Mathf.Min((_head.Segments.Count + 25f) * SettingConst.Interval * .5f,
            MaxSpawnDistance - SpawnDistanceSpread);
        var margin = Vector2.one * SpawnClearance;
        for (int attempt = 0; attempt < SpawnPositionAttempts; attempt++)
        {
            var angle = Random.Range(0f, 2f * Mathf.PI);
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var candidate = center + direction * Random.Range(nearDistance, nearDistance + SpawnDistanceSpread);
            if (_playArea && !_playArea.ContainsCorners(candidate - margin, candidate + margin)) continue;
            if (Physics2D.OverlapCircle(candidate, SpawnClearance, _spawnFilter, _spawnObstacle) > 0) continue;

            position = candidate;
            return true;
        }

        position = default;
        return false;
    }
}
