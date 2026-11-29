using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class ExplosionDamage<T> where T : Component
{
    private readonly List<Collider2D> _overlaps = new(10);
    private readonly HashSet<T> _damaged = new();
    private readonly Action<T, float> _applyDamage;

    internal ExplosionDamage(Action<T, float> applyDamage)
    {
        _applyDamage = applyDamage;
    }

    internal void Apply(Vector2 center, float radius, ContactFilter2D filter, float damage)
    {
        Physics2D.OverlapCircle(center, radius, filter, _overlaps);
        try
        {
            foreach (var collider in _overlaps)
            {
                if (collider && collider.isActiveAndEnabled
                    && collider.TryGetComponent<T>(out var target) && _damaged.Add(target))
                {
                    _applyDamage(target, damage);
                }
            }
        }
        finally
        {
            _damaged.Clear();
            _overlaps.Clear();
        }
    }
}
