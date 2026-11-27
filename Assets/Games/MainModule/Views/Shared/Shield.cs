using UnityEngine;
using XFGameFramework;

public abstract class Shield : EquipBase
{
    [Tooltip("完全充能完毕时可吸收伤害的最大值")]
    public float maxAbsorbDamage;
    public float duration;
    public float resumeValue;
    public LayerMask layerMask;
    public SpriteRenderer spriteRenderer;
    public Collider2D collider2d;
    private float _currentAbsorbDamage;
    private float _timer;

    public override void OnLoaded(params object[] param)
    {
        base.OnLoaded(param);
        RestoreFullCharge();
    }

    internal void RestoreFullCharge()
    {
        _timer = 0;
        _currentAbsorbDamage = maxAbsorbDamage;
        SetShieldAvailable(_currentAbsorbDamage > 0f);
    }

    protected virtual void Update()
    {
        if (_currentAbsorbDamage >= maxAbsorbDamage)
        {
            _currentAbsorbDamage = maxAbsorbDamage;
            _timer = 0;
            return;
        }

        _timer += Time.deltaTime;
        if (_timer >= duration)
        {
            _currentAbsorbDamage += resumeValue;
            _currentAbsorbDamage = Mathf.Min(maxAbsorbDamage, _currentAbsorbDamage);
            _timer = 0;
        }

        SetShieldAvailable(_currentAbsorbDamage > 0f);
    }

    protected void OnCollisionEnter2D(Collision2D other)
    {
        if (layerMask.Contains(other.collider.gameObject.layer))
        {
            OnCollision(other);
        }
    }

    protected abstract void OnCollision(Collision2D other);

    public virtual void OnResumeDamage(float damage)
    {
        if (!isActiveAndEnabled) return;
        _currentAbsorbDamage -= damage;
        if (_currentAbsorbDamage <= 0)
        {
            _currentAbsorbDamage = 0;
            SetShieldAvailable(false);
        }
    }

    private void SetShieldAvailable(bool available)
    {
        spriteRenderer.enabled = available;
        collider2d.enabled = available;
    }
}
