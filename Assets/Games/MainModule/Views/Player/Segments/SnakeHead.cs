using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using XFGameFramework;

/// <summary>
/// 蛇头
/// </summary>
public class SnakeHead : SnakeBase
{
    #region 字段

    [SerializeField] private float speed = 5;
    [SerializeField] private float rotateSpeed = 5;
    [SerializeField] private float maxSpeedMultiplier;
    [SerializeField] private float minSpeedMultiplier;
    [SerializeField] private float multiplierChangeSpeed = 1;

    private const float SteeringRampSeconds = .075f;
    private const float SteeringReleaseSeconds = .05f;
    private const float MinimumTurnRadius = SettingConst.Interval * 1.15f;
    private const float TailHistoryReserve = 4f * SettingConst.Interval;
    private const float SpacingResponseDistance = .4f * SettingConst.Interval;
    private const float MaxSpacingAdjustmentFraction = .4f;
    private const float SpacingTolerance = .001f;

    private readonly SnakePath _path = new();
    private float _angle;
    private float _multiplier = 1;
    private float _inputX;
    private float _inputY;
    private float _steering;
    public List<SnakeBase> Segments { get; private set; }
    private bool _isTouchWall;
    private float _timer;

    public List<Transform> SegmentsTrans => Segments.Select(seg => seg.transform).ToList();
    public Transform MidSegment => Segments[Segments.Count / 2].transform;
    
    
    #endregion

    #region 属性

    public bool InputDisable { get; set; }
    public float Speed => speed * _multiplier;
    private GameController GameController => Module.LoadController<GameController>();

    #endregion

    #region 生命周期

    public override void OnLoaded(params object[] param)
    {
        base.OnLoaded(param);
        Type = SegmentType.Head;
        InputDisable = false;
        _angle = 0;
        _multiplier = 1;
        _inputX = _inputY = _steering = 0;
        _isTouchWall = false;
        _timer = 0;
        _path.Clear();
        Segments ??= new List<SnakeBase>();
        Segments.Clear();
        Segments.Add(this);
        sprites.Clear();
        sprites.AddRange(GetComponentsInChildren<SpriteRenderer>());
        sprites.ForEach(s =>
        {
            if (s != null)
            {
                s.color = Color.white;
            }
        });
    }

    private void Update()
    {
        PlayerInput();

        _timer += Time.deltaTime;
        if (_timer >= 10)
        {
            _timer = 0;
            TryHeal(15f);
        }
    }

    internal bool TryHeal(float amount)
    {
        if (Hp <= 0f || Hp >= hp || !(amount > 0f))
        {
            return false;
        }

        Hp = Mathf.Min(Hp + amount, hp);
        return true;
    }

    private void FixedUpdate()
    {
        if (_isTouchWall)
        {
            rigidBody.linearVelocity = Vector2.zero;
            return;
        }

        var position = rigidBody.position;
        var direction = Direction;
        _path.Record(position, direction);
        MoveHead(Time.fixedDeltaTime);

        // All cars and the head advance in the same physics step.
        // Predict just that step for alignment and record only the actual position next tick.
        var step = rigidBody.linearVelocity * Time.fixedDeltaTime;
        FollowBody(position, direction, step);
    }

    private void OnCollisionEnter2D(Collision2D other)
    {
        if (other.collider.gameObject.CompareTag("CanNotTouch"))
        {
            _isTouchWall = true;
            foreach (var segment in Segments)
            {
                segment.rigidBody.linearVelocity = Vector2.zero;
            }
            //游戏结束
            GameController.SetGameState(GameState.GameOver);
        }
    }

    private void OnCollisionExit2D(Collision2D other)
    {
        _isTouchWall = false;
    }

    #endregion
    
    private void PlayerInput()
    {
        if (InputDisable)
        {
            _inputX = 0;
            _inputY = 0;
            return;
        }

        _inputX = Input.GetAxisRaw("Horizontal");
        _inputY = Input.GetAxisRaw("Vertical");
    }

    private void MoveHead(float deltaTime)
    {
        var steerTarget = InputDisable ? 0f : _inputX;
        var throttle = InputDisable ? 0f : _inputY;
        var steeringTime = steerTarget == 0f ? SteeringReleaseSeconds : SteeringRampSeconds;
        _steering = InputDisable ? 0f : Mathf.MoveTowards(_steering, steerTarget, deltaTime / steeringTime);
        _multiplier = Mathf.Clamp(_multiplier + throttle * multiplierChangeSpeed * deltaTime, minSpeedMultiplier, maxSpeedMultiplier);

        var turnSpeed = Mathf.Min(rotateSpeed, Speed / MinimumTurnRadius);
        var turn = _steering * turnSpeed * deltaTime;
        rigidBody.linearVelocity = Heading(_angle + turn * .5f) * Speed;
        _angle = Mathf.Repeat(_angle + turn + Mathf.PI, 2f * Mathf.PI) - Mathf.PI;
        SetMovementDirection(Heading(_angle));
    }

    private static Vector2 Heading(float angle) => new(Mathf.Sin(angle), Mathf.Cos(angle));

    private void FollowBody(Vector2 headPosition, Vector2 headDirection, Vector2 headStep)
    {
        var sample = _path.LatestSample;
        var stepDistance = headStep.magnitude;
        var nextDistance = _path.Distance + stepDistance;
        var spacingBlend = 1f - Mathf.Exp(-stepDistance / SpacingResponseDistance);
        var maxAdjustment = stepDistance * MaxSpacingAdjustmentFraction;
        var previousFollowDistance = 0f;
        for (var i = 1; i < Segments.Count; i++)
        {
            var segment = Segments[i];
            // Reopen each compressed gap locally so one pickup doesn't pull every car back at once.
            var missingSpacing = previousFollowDistance + SettingConst.Interval - segment.FollowDistance;
            var adjustment = missingSpacing <= SpacingTolerance ? missingSpacing : missingSpacing * spacingBlend;
            segment.FollowDistance += Mathf.Clamp(adjustment, 0f, maxAdjustment);
            previousFollowDistance = segment.FollowDistance;

            var distance = nextDistance - segment.FollowDistance;
            Vector2 position;
            Vector2 direction;
            if (distance > _path.Distance)
            {
                var t = (float)((distance - _path.Distance) / (nextDistance - _path.Distance));
                position = headPosition + headStep * t;
                direction = Vector2.Lerp(headDirection, Direction, t);
            }
            else
            {
                _path.GetPose(distance, ref sample, out position, out direction);
            }
            segment.FollowPath(position, direction);
        }
        _path.TrimBefore(nextDistance - previousFollowDistance - TailHistoryReserve);
    }

    public void Grow(SegmentType segmentType,string equipName = "")
    {
        SnakeBase seg = null;
        switch (segmentType)
        {
            case SegmentType.Head:
                
                return;
            case SegmentType.Normal:
                seg = Module.LoadView<NormalSegment>();
                break;
            case SegmentType.Functional:
                seg = Module.LoadView<FunctionalSegment>(null,equipName);
                break;
        }
        if(seg == null )return;
        seg.HeadSegment = this;
        seg.FollowDistance = Segments.Count == 1 ? SettingConst.Interval : Segments[1].FollowDistance * .5f;
        _path.Record(rigidBody.position, Direction);
        var sample = _path.LatestSample;
        _path.GetPose(_path.Distance - seg.FollowDistance, ref sample, out var position, out var direction);
        seg.BeginJoin(position, direction);
        Segments.Insert(1, seg);
        for (var index = 1; index < Segments.Count; index++)
        {
            Segments[index].Index = index;
        }
    }

    public void CutOffBody(int index)
    {
        if (index <= 0 || Segments.Count <= index)
        {
            return;
        }
        //脱离死亡节点之后的所有节点
        for (int i = index; i < Segments.Count; i++)
        {
            var seg = Segments[i];
            seg.Index = 0;
            seg.rigidBody.linearVelocity = Vector2.zero;
            TimerManager.DelayInvoke(seg.gameObject, seg.OnFallOff, 0.5f);
        }
        
        Segments.RemoveRange(index, Segments.Count - index);
    }

    protected override void OnDead()
    {
        //头部死亡游戏结束
        GameController.SetGameState(GameState.GameOver);
    }
}
