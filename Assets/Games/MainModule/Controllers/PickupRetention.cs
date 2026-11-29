using System;
using System.Collections.Generic;
using UnityEngine;
using XFGameFramework;

internal sealed class PickupRetention
{
    private const double SweepInterval = .25d;
    private const double DormantLifetime = 90d;
    private const float ViewportMargin = 4f;
    private const float NearHeadDistance = 10f;
    private const int MaxPickups = 128;

    private readonly List<Pickup> _pickups = new(MaxPickups);
    private readonly List<Candidate> _candidates = new(MaxPickups);
    private static readonly Comparison<Candidate> RecyclingOrder = CompareForRecycling;
    private double _nextSweepAt;

    private readonly struct Candidate
    {
        public readonly Pickup Pickup;
        public readonly float DistanceSquared;
        public readonly bool Awake;

        public Candidate(Pickup pickup, float distanceSquared, bool awake)
        {
            Pickup = pickup;
            DistanceSquared = distanceSquared;
            Awake = awake;
        }
    }

    internal void Update(Module module, Camera camera, Vector2 headPosition, double now)
    {
        if (now < _nextSweepAt) return;
        _nextSweepAt = now + SweepInterval;
        module.GetViewsNonAlloc(_pickups);

        float marginY = camera ? ViewportMargin / (2f * camera.orthographicSize) : 0f;
        float marginX = camera ? marginY / camera.aspect : 0f;
        bool checkCapacity = _pickups.Count > MaxPickups;
        foreach (var pickup in _pickups)
        {
            var position = pickup.transform.position;
            float distanceSquared = ((Vector2)position - headPosition).sqrMagnitude;
            bool awake = distanceSquared <= NearHeadDistance * NearHeadDistance ||
                (camera && IsInViewport(camera.WorldToViewportPoint(position), marginX, marginY));

            if (awake)
            {
                pickup.LastAwakeAt = now;
            }
            else if (now - pickup.LastAwakeAt >= DormantLifetime)
            {
                pickup.Close();
                continue;
            }

            // Keep the View leased while dormant so it can return at the same position.
            if (pickup.gameObject.activeSelf != awake) pickup.gameObject.SetActive(awake);
            if (checkCapacity) _candidates.Add(new Candidate(pickup, distanceSquared, awake));
        }

        int extra = _candidates.Count - MaxPickups;
        if (extra > 0)
        {
            _candidates.Sort(RecyclingOrder);
            for (int i = 0; i < extra; i++) _candidates[i].Pickup.Close();
        }
        _pickups.Clear();
        _candidates.Clear();
    }

    internal void Reset()
    {
        _nextSweepAt = 0d;
        _pickups.Clear();
        _candidates.Clear();
    }

    private static bool IsInViewport(Vector3 position, float marginX, float marginY) =>
        position.z > 0f &&
        position.x >= -marginX && position.x <= 1f + marginX &&
        position.y >= -marginY && position.y <= 1f + marginY;

    private static int CompareForRecycling(Candidate a, Candidate b)
    {
        int awake = a.Awake.CompareTo(b.Awake);
        if (awake != 0) return awake;

        int age = a.Pickup.SpawnedAt.CompareTo(b.Pickup.SpawnedAt);
        int distance = b.DistanceSquared.CompareTo(a.DistanceSquared);
        int priority = a.Awake ? distance : age;
        if (priority != 0) return priority;

        int tie = a.Awake ? age : distance;
        return tie != 0 ? tie : a.Pickup.Id.CompareTo(b.Pickup.Id);
    }
}
