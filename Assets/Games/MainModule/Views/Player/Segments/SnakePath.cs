using System.Collections.Generic;
using UnityEngine;

internal sealed class SnakePath
{
    private readonly List<Sample> _samples = new();
    private int _firstSample;

    private readonly struct Sample
    {
        public readonly Vector2 Position;
        public readonly Vector2 Direction;
        public readonly double Distance;

        public Sample(Vector2 position, Vector2 direction, double distance)
        {
            Position = position;
            Direction = direction;
            Distance = distance;
        }
    }

    public int LatestSample => _samples.Count - 1;
    public double Distance => _samples[LatestSample].Distance;

    public void Clear()
    {
        _samples.Clear();
        _firstSample = 0;
    }

    public void Record(Vector2 position, Vector2 direction)
    {
        if (_samples.Count == 0)
        {
            _samples.Add(new Sample(position - direction * SettingConst.Interval, direction, -SettingConst.Interval));
            _samples.Add(new Sample(position, direction, 0));
            return;
        }

        var last = _samples[LatestSample];
        var travelled = Vector2.Distance(last.Position, position);
        if (travelled > .00001f)
        {
            _samples.Add(new Sample(position, direction, last.Distance + travelled));
        }
    }

    // The caller reuses the cursor for cars in front-to-back order.
    public void GetPose(double distance, ref int sample, out Vector2 position, out Vector2 direction)
    {
        while (sample > _firstSample + 1 && distance < _samples[sample - 1].Distance)
        {
            sample--;
        }

        var older = _samples[sample - 1];
        if (distance < older.Distance)
        {
            // A pickup burst can reach beyond the recorded trail, including at spawn.
            direction = older.Direction;
            position = older.Position - direction * (float)(older.Distance - distance);
            return;
        }

        var newer = _samples[sample];
        var t = Mathf.Clamp01((float)((distance - older.Distance) / (newer.Distance - older.Distance)));
        position = Vector2.Lerp(older.Position, newer.Position, t);
        direction = Vector2.Lerp(older.Direction, newer.Direction, t);
    }

    public void TrimBefore(double distance)
    {
        while (_firstSample + 1 < LatestSample && _samples[_firstSample + 1].Distance < distance)
        {
            _firstSample++;
        }

        if (_firstSample >= 128 && _firstSample >= _samples.Count / 2)
        {
            _samples.RemoveRange(0, _firstSample);
            _firstSample = 0;
        }
    }
}
