using UnityEngine;

public class MachineGunItem : Pickup
{
    public string equipName;
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.TryGetComponent<SnakeHead>(out var player))
        {
            player.Grow(SegmentType.Functional,equipName);
            Close();
        }
    }
}
