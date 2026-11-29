using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using XFGameFramework;

public enum SegmentType
{
    Head,
    Normal,
    Functional
}
/// <summary>
/// 蛇部位基类
/// </summary>
public abstract class SnakeBase : View
{
    public Rigidbody2D rigidBody;
    public Transform sprite;
    public float hp;

    public List<SpriteRenderer> sprites;
    //该部分的血量
    public virtual float Hp { get; protected set; }
    //该部分在蛇所有部分中的序号
    public virtual int Index { get; set; }
    public virtual SegmentType Type { get; protected set; }
    public Vector2 Direction { get; private set; }
    public SnakeHead HeadSegment { get; set; }
    internal float FollowDistance { get; set; }

    private const float JoinDuration = .24f;
    private const float JoinStartScale = .25f;
    private const float JoinHitboxProgress = .75f;
    private static readonly WaitForSeconds FallOffDelay = new(.5f);
    private float _joinProgress = 1f;
    private float _previousJoinProgress = 1f;
    private Vector2 _previousDirection;
    private Vector3 _fullSpriteScale;
    private Collider2D _bodyCollider;
    private bool _detached;

    private void Awake()
    {
        _fullSpriteScale = sprite.localScale;
        _bodyCollider = GetComponent<Collider2D>();
    }

    public override void OnLoaded(params object[] param)
    {
        base.OnLoaded(param);
        Hp = hp;
        IsHurting = false;
        Index = 0;
        HeadSegment = null;
        _detached = false;
        FollowDistance = 0f;
        _joinProgress = _previousJoinProgress = 1f;
        sprite.localScale = _fullSpriteScale;
        _bodyCollider.enabled = true;
        rigidBody.linearVelocity = Vector2.zero;
        SetDirection(Vector2.up);
    }

    public Vector2 Position2D => transform.position;
    internal Collider2D CombatCollider => _bodyCollider;
    protected Bounds BodyColliderBounds => _bodyCollider.bounds;

    internal void BeginJoin(Vector2 position, Vector2 direction)
    {
        _joinProgress = _previousJoinProgress = 0f;
        transform.position = new Vector3(position.x, position.y, transform.position.z);
        rigidBody.position = position;
        SetDirection(direction);
        sprite.localScale = _fullSpriteScale * JoinStartScale;
        _bodyCollider.enabled = false;
    }

    internal void FollowPath(Vector2 position, Vector2 direction)
    {
        _previousJoinProgress = _joinProgress;
        if (_joinProgress < 1f)
        {
            _joinProgress = Mathf.MoveTowards(_joinProgress, 1f, Time.fixedDeltaTime / JoinDuration);
            if (_previousJoinProgress < JoinHitboxProgress && _joinProgress >= JoinHitboxProgress)
            {
                _bodyCollider.enabled = true;
            }
        }
        SetMovementDirection(direction);
        rigidBody.linearVelocity = (position - rigidBody.position) / Time.fixedDeltaTime;
    }

    protected void SetMovementDirection(Vector2 direction)
    {
        _previousDirection = Direction;
        Direction = direction;
    }

    private void LateUpdate()
    {
        var blend = Mathf.Clamp01((float)((Time.timeAsDouble - Time.fixedTimeAsDouble) / Time.fixedDeltaTime));
        sprite.up = Vector2.Lerp(_previousDirection, Direction, blend);

        var joinProgress = Mathf.Lerp(_previousJoinProgress, _joinProgress, blend);
        var scale = _fullSpriteScale * Mathf.SmoothStep(JoinStartScale, 1f, joinProgress);
        if (sprite.localScale != scale)
        {
            sprite.localScale = scale;
        }
    }

    internal void TakeEnemyBlast(float damage)
    {
        OnDamage(HeadSegment ? damage * HeadSegment.CarriageBlastDamageScale : damage);
    }

    public virtual void OnDamage(float damage)
    {
        if (_detached || Hp <= 0f) return;
        Hp -= damage;
        if (Hp <= 0)
        {
            Hp = 0;
            //该部分死亡了
            Module.LoadController<EffectController>().ShowEffect("AABomb", transform.position);
            OnDead();
        }
        if (!IsHurting)
        {
            IsHurting = true;
            sprites.ForEach(s =>
            {
                if (s != null)
                {
                    s.color = Color.red;
                }
            });
            TimerManager.DelayInvoke(gameObject, ClearHurtFlash, 0.2f, onAbort: ClearHurtFlash);
        }
    }

    private void ClearHurtFlash()
    {
        IsHurting = false;
        foreach (var renderer in sprites)
        {
            if (renderer) renderer.color = Color.white;
        }
    }

    public bool IsHurting { get; set; }

    protected abstract void OnDead();

    internal virtual void Detach()
    {
        _detached = true;
        Index = 0;
        HeadSegment = null;
        rigidBody.linearVelocity = Vector2.zero;
        _bodyCollider.enabled = false;
        StartCoroutine(FallOffAfterDelay());
    }

    private IEnumerator FallOffAfterDelay()
    {
        yield return FallOffDelay;
        OnFallOff();
    }

    public virtual void OnFallOff()
    {
        Module.LoadController<AudioController>().PlaySound("机体爆炸1", AudioController.SoundPriority.Important, AudioController.SoundGroup.Feedback);
        Module.LoadController<EffectController>().ShowEffect("AABomb", transform.position);
        Close();
    }

    public void SetDirection(Vector2 direction)
    {
        _previousDirection = direction;
        Direction = direction;
        sprite.up = Direction;
    }
}
