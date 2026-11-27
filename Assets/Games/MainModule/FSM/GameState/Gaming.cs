using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using XFABManager;
using XFFSM;
using XFGameFramework;
using Random = UnityEngine.Random;

public class Gaming : FSMState
{
    private const int EquipmentDropPercent = 30;
    private const int FoodDropPercent = 10;
    private const float SpawnClearance = 2.5f;
    private const float SpawnDistanceSpread = 4f;
    private const float MaxSpawnDistance = 30f;
    private const int SpawnPositionAttempts = 24;

    private static readonly string[] EnemyPrefabs =
    {
        nameof(Enemy_MachineGun), nameof(Enemy_ShotGun), nameof(Enemy_RocketGun), nameof(Enemy_Shield)
    };

    private Module _module;
    private CinemachineVirtualCamera _cinemachineVirtualCamera;
    private Collider2D _playArea;
    private SnakeHead _shakeHead;
    private double _nextWaveAt;
    private int _waves;
    private int _sceneLoadVersion;
    private Coroutine _coroutine;
    private GamePanel _gamePanel;
    private AudioPlayer _audioPlayer;
    private SceneController SceneController => _module.LoadController<SceneController>();
    private GameController GameController => _module.LoadController<GameController>();
    private bool IsMax { get; set; }
    private ContactFilter2D _spawnFilter;
    private readonly WaitForSeconds _waitForSeconds = new(.2f);
    private readonly Queue<EnemyInfo> _enemyQueue = new();
    private readonly Collider2D[] _spawnObstacle = new Collider2D[1];
    
    private struct EnemyInfo
    {
        public EnemyDrop Drop;
        public int Type;
    }
    
    public override void OnEnter()
    {
        base.OnEnter();
        _module = userData as Module;
        if (_module == null)
        {
            throw new Exception("参数传递异常!");
        }
        _waves = 0;
        IsMax = false;
        GameController.SetEnemyCount(0);
        var loadVersion = ++_sceneLoadVersion;
        SceneController.LoadScene("Game", () =>
        {
            if (_sceneLoadVersion == loadVersion) OnLoaded();
        });
    }

    public override void OnUpdate()
    {
        base.OnUpdate();
        if (!_gamePanel || !_cinemachineVirtualCamera || Time.timeScale == 0f) return;

        //随时间生成敌人
        if (Time.timeAsDouble >= _nextWaveAt)
        {
            GenerateEnemy();
        }
        UpdateWaveHud();
        var scroll = Input.GetAxis("Mouse ScrollWheel");
        if (scroll == 0f) return;

        var targetSize = _cinemachineVirtualCamera.m_Lens.OrthographicSize
            - Mathf.Sign(scroll) * SettingConst.CameraLensSizeChangedSpeed * Time.deltaTime;
        _cinemachineVirtualCamera.m_Lens.OrthographicSize = Mathf.Clamp(targetSize,
            SettingConst.CameraLensMinSize, SettingConst.CameraLensMaxSize);
    }

    public override void OnExit()
    {
        base.OnExit();
        _sceneLoadVersion++;
        CoroutineStarter.Stop(_coroutine);
        _coroutine = null;
        _enemyQueue.Clear();
        _spawnObstacle[0] = null;
        if (_gamePanel) _gamePanel.Close();
        _gamePanel = null;
        if (_audioPlayer) _audioPlayer.Stop(StopType.Play);
        _audioPlayer = null;
        _cinemachineVirtualCamera = null;
        _playArea = null;
        _shakeHead = null;
    }

    private void OnLoaded()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.name != "Game") return;

        var cameraRoot = scene.FindRootGameObject("Virtual Camera");
        if (!cameraRoot || !cameraRoot.TryGetComponent(out _cinemachineVirtualCamera))
        {
            Debug.LogError("Game scene is missing the gameplay camera.");
            return;
        }
        _audioPlayer = _cinemachineVirtualCamera.GetComponent<AudioPlayer>();
        //加载主角
        _shakeHead = _module.LoadView<SnakeHead>("Snake");
        _shakeHead.transform.position = Vector3.zero;
        var confiner = _cinemachineVirtualCamera.GetComponent<CinemachineConfiner2D>();
        _playArea = confiner ? confiner.BoundingShape2D : null;
        _shakeHead.SetPlayArea(_playArea);
        ArenaBoundaryMarking.Draw(_playArea);
        _spawnFilter = new ContactFilter2D { useTriggers = false };
        _spawnFilter.SetLayerMask(LayerMask.GetMask("Player", "Enemy", "Wall", "Item"));
        //设置相机追随
        _cinemachineVirtualCamera.m_Lens.OrthographicSize = SettingConst.CameraLensDefaultSize;
        if (confiner) confiner.InvalidateLensCache();
        _cinemachineVirtualCamera.Follow = _shakeHead.transform;
        GameController.BeginRun();
        //初始生成一波敌人
        GenerateEnemy();
        //生成GameUI
        _gamePanel = _module.LoadPanel<GamePanel>().SetPlayer(_shakeHead);
        UpdateWaveHud();
        if (_audioPlayer) _audioPlayer.Play();
        _coroutine = CoroutineStarter.Start(GlobalGenerateCoroutine());
    }

    private void UpdateWaveHud()
    {
        var remaining = (float)(_nextWaveAt - Time.timeAsDouble);
        var seconds = Mathf.CeilToInt(Mathf.Max(0f, remaining));
        _gamePanel.SetWaveStatus(_waves, seconds);
    }

    private void GenerateEnemy()
    {
        _waves++;
        _nextWaveAt = Time.timeAsDouble + SettingConst.GenerateEnemyTime + 3d * _waves;
        //实际生成逻辑
        int count;
        if (!IsMax)
        {
            float t = Mathf.Pow(_waves, GameController.GenerateParam);
            count = (int)(3 * t);
            if (count >= GameController.MaxEnemyGenerateCount)
            {
                count = Mathf.Clamp(count, 3, GameController.MaxEnemyGenerateCount);
                IsMax = true;
            }
        }
        else
        {
            count = GameController.MaxEnemyGenerateCount;
        }
        GenerateCalculate(count);
    }
    
    private void GenerateCalculate(int count)
    {
        // Delayed slots expire when a new wave starts.
        _enemyQueue.Clear();
        var equipmentRemaining = (count * EquipmentDropPercent + 50) / 100;
        var foodRemaining = (count * FoodDropPercent + 50) / 100;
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
            _enemyQueue.Enqueue(new EnemyInfo
            {
                Drop = drop,
                Type = type
            });
        }
    }

    private IEnumerator GlobalGenerateCoroutine()
    {
        var prefabs = new GameObject[EnemyPrefabs.Length];
        while (_gamePanel && _shakeHead)
        {
            if (Time.timeScale == 0f || GameController.IsEnemyFull || !_enemyQueue.TryPeek(out var info))
            {
                yield return _waitForSeconds;
                continue;
            }

            var prefab = prefabs[info.Type];
            if (!prefab)
            {
                var requestedWave = _waves;
                var assetName = EnemyPrefabs[info.Type];
                var request = AssetBundleManager.LoadAssetAsync<GameObject>(_module.ProjectName, assetName);
                yield return request;
                if (string.IsNullOrEmpty(request.error) && request.asset is GameObject loaded
                    && loaded && loaded.TryGetComponent<EnemyBase>(out _))
                {
                    prefabs[info.Type] = loaded;
                    continue;
                }

                if (requestedWave == _waves) _enemyQueue.Dequeue();
                Debug.LogError($"Could not load enemy prefab '{assetName}': {request.error}");
            }
            else if (TryFindSpawnPosition(out var position))
            {
                _enemyQueue.Dequeue();
                var healthScale = 1f + GameController.HpAddParam * _shakeHead.Segments.Count * (IsMax ? 2f : 1f);
                var enemy = _module.LoadView<EnemyBase>(prefab, null, healthScale, _shakeHead.transform, info.Drop, position, _playArea);
                if (enemy) GameController.AddEnemyCount();
            }

            yield return _waitForSeconds;
        }
    }

    private bool TryFindSpawnPosition(out Vector2 position)
    {
        var center = _shakeHead.rigidBody.position;
        var nearDistance = Mathf.Min((_shakeHead.Segments.Count + 25f) * SettingConst.Interval * .5f,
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
