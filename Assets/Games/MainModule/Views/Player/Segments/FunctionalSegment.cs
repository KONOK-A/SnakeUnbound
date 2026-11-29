using UnityEngine;
using XFGameFramework.Overlap;

/// <summary>
/// 功能性躯体
/// </summary>
public class FunctionalSegment : SnakeBase
{
    private EquipBase _equip;

    public override void OnLoaded(params object[] param)
    {
        base.OnLoaded(param);
        string equipName = (string)param[0];
        _equip = Module.LoadView<EquipBase>(equipName, sprite);
        SetEquipmentEnabled(true);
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

    protected override void OnDead()
    {
        //从此处往后中断
        HeadSegment.CutOffBody(Index);
    }

    internal override void Detach()
    {
        base.Detach();
        SetEquipmentEnabled(false);
    }

    private void SetEquipmentEnabled(bool enable)
    {
        if (!_equip) return;
        _equip.enabled = enable;
        if (_equip.TryGetComponent<OverlapBase2D>(out var detector))
        {
            detector.enabled = enable && _equip is not WeaponBase { UsesScheduledTargetScan: true };
            detector.Results.Clear();
        }
        if (!enable && _equip is Shield shield) shield.collider2d.enabled = false;
    }

    public override void Close()
    {
        if (_equip)
        {
            _equip.Close();
            _equip.transform.SetParent(null);
        }
        _equip = null;
        base.Close();
    }

}
