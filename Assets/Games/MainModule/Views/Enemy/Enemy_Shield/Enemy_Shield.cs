using UnityEngine;

public class Enemy_Shield : EnemyBase
{
    public string effectName;
    public ContactFilter2D ContactFilter2D;
    private EnemyShield _shield;
    private EnemyBlastWarning _blastWarning;
    internal override float AttackEntryRatio => 1f;

    public override void OnLoaded(params object[] param)
    {
        fsmController.SetBool("AttackEnd",true);
        fsmController.SetBool("CanAttack",false);
        HideBlastWarning();
        if (!_shield) _shield = GetComponentInChildren<EnemyShield>(true);
        if (_shield) _shield.RestoreFullCharge();
        base.OnLoaded(param);
    }

    protected override float GetSteeringRadius(float bodyRadius)
    {
        if (!_shield || !_shield.collider2d) return bodyRadius;
        var extents = _shield.collider2d.bounds.extents;
        return Mathf.Max(bodyRadius, Mathf.Max(extents.x, extents.y));
    }

    internal void ShowBlastWarning(float radius, float progress)
    {
        if (!_blastWarning) _blastWarning = EnemyBlastWarning.Create(transform, radius);
        _blastWarning.Show(progress);
    }

    internal void HideBlastWarning()
    {
        if (_blastWarning) _blastWarning.Hide();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        HideBlastWarning();
    }

    public override void OnDead()
    {
        HideBlastWarning();
        base.OnDead();
        if (IsDropItem)
        {
            var item = Module.LoadView<ShieldItem>();
            item.transform.position = transform.position;
        }
        Close();
    }
    
}
