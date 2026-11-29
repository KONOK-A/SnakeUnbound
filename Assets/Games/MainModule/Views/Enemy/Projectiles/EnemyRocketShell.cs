using UnityEngine;
using XFGameFramework;
#if UNITY_EDITOR
using UnityEditor;
#endif
public class EnemyRocketShell : Bullet
{
    public float explodeRange;
    [Tooltip("爆炸特效")]
    public string effect;
    private readonly ExplosionDamage<SnakeBase> _blast = new(static (segment, damage) => segment.TakeEnemyBlast(damage));

    public override void Close()
    {
        base.Close();
        Direction = Vector2.zero;
        IsFlying = false;
        Speed = 0;
        Damage = 0;
        Timer = 0;
        ExistTime = 0;
    }

    private void Update()
    {
        if (IsFlying)
        {
            Timer += Time.deltaTime;
            if (Timer >= ExistTime)
            {
                //存在时间到了，销毁
                Close();
            }
        }
    }
    

    protected override void OnCollisionEnter2D(Collision2D other)
    {
        var collider = other.collider;
        if (!IsFlying || !collider || !collider.isActiveAndEnabled) return;

        if (collider.CompareTag("CanNotTouch"))
        {
            OnExplode();
            return;
        }
        if (!collider.CompareTag("Player")) return;

        if (collider.TryGetComponent<PlayerShield>(out var shield))
        {
            IsFlying = false;
            shield.OnResumeDamage(Damage);
            PlayExplosionEffects();
            Close();
        }
        else if (collider.TryGetComponent<SnakeBase>(out _))
        {
            OnExplode();
        }
    }

    public override Bullet InitWithData(Vector2 direction,float speed,float damage,float existTime)
    {
        Speed = speed;
        Direction = direction.normalized;
        IsFlying = true;
        Damage = damage;
        ExistTime = existTime;
        return this;
    }
    private void OnExplode()
    {
        IsFlying = false;
        PlayExplosionEffects();
        var filter = new ContactFilter2D { useLayerMask = true };
        filter.layerMask.Physics2DSetting(gameObject.layer);
        _blast.Apply(transform.position, explodeRange, filter, Damage);
        Close();
    }

    private void PlayExplosionEffects()
    {
        Module.LoadController<EffectController>().ShowEffect(effect, transform.position);
        Module.LoadController<AudioController>().PlaySound("火箭爆炸1", AudioController.SoundPriority.Important);
    }
#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Handles.color = Color.red;
        Handles.DrawWireDisc(transform.position,Vector3.forward,explodeRange);
    }
#endif
}
