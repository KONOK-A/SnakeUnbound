using UnityEngine;
using XFGameFramework;

/// <summary>
/// 恢复车头生命的拾取物。
/// </summary>
public class Food : View
{
    public const int HealAmount = 25;

    private void OnTriggerEnter2D(Collider2D other) => TryCollect(other);

    private void OnTriggerStay2D(Collider2D other) => TryCollect(other);

    private void TryCollect(Collider2D other)
    {
        if (isActiveAndEnabled && other.TryGetComponent<SnakeHead>(out var player) && player.TryHeal(HealAmount))
        {
            Close();
        }
    }
}
