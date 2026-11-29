using UnityEngine;

internal sealed class EnemySteering
{
    private const float SampleInterval = .10f;
    private const float DetourSampleInterval = .18f;
    private const float MinLookAhead = 1.5f;
    private const float LookAheadTime = .55f;
    private const float NeighborRange = 2.6f;
    private const float MaxSeparation = .45f;
    private const float StopMargin = .04f;
    private static readonly float[] DetourAngles = { 35f, 65f, 90f, 120f, 150f };
    private static int _obstacleLayers;

    private readonly RaycastHit2D[] _wallHits = new RaycastHit2D[6];
    private readonly Collider2D[] _neighbors = new Collider2D[12];
    private Collider2D _arena;
    private ContactFilter2D _walls;
    private ContactFilter2D _enemyBodies;
    private float _radius;
    private int _preferredSide;
    private int _detourSide;
    private int _clearSamples;
    private uint? _pendingSamplePhase;
    private float _timeUntilSample;
    private Vector2 _lastDesiredDirection;
    private Vector2 _cachedSteering;
    private bool _separating;

    internal bool IsAvoidingObstacle { get; private set; }

    internal void Reset(Collider2D arena, int enemyLayer, float bodyRadius, int side, uint phase)
    {
        if (_obstacleLayers == 0)
            _obstacleLayers = LayerMask.GetMask("Wall", "Item");

        _arena = arena;
        _walls = new ContactFilter2D { useTriggers = false };
        _walls.SetLayerMask(_obstacleLayers);
        _enemyBodies = new ContactFilter2D { useTriggers = false };
        _enemyBodies.SetLayerMask(1 << enemyLayer);
        _radius = Mathf.Max(.05f, bodyRadius);
        _preferredSide = side < 0 ? -1 : 1;
        _detourSide = 0;
        _clearSamples = 0;
        _pendingSamplePhase = phase;
        _timeUntilSample = 0f;
        _lastDesiredDirection = Vector2.zero;
        _cachedSteering = Vector2.zero;
        _separating = false;
        IsAvoidingObstacle = false;
    }

    internal bool HasLineOfSight(Vector2 from, Vector2 to) =>
        Physics2D.Linecast(from, to, _walls, _wallHits) == 0;

    internal Vector2 Steer(Vector2 position, Vector2 acceleratedVelocity, Vector2 desiredVelocity, float fixedDeltaTime)
    {
        var speed = acceleratedVelocity.magnitude;
        if (speed <= .01f)
        {
            _timeUntilSample = 0f;
            IsAvoidingObstacle = false;
            return Vector2.zero;
        }

        var intent = desiredVelocity.sqrMagnitude > .0001f ? desiredVelocity : acceleratedVelocity;
        var probeDirection = IsAvoidingObstacle ? intent.normalized : acceleratedVelocity / speed;
        _timeUntilSample -= fixedDeltaTime;
        var suddenTurn = !IsAvoidingObstacle && Vector2.Dot(probeDirection, _lastDesiredDirection) < .7f;
        if (_timeUntilSample <= 0f || suddenTurn)
        {
            SampleSteering(position, acceleratedVelocity, intent);
            _timeUntilSample = IsAvoidingObstacle ? DetourSampleInterval : NextRoutineSampleDelay(fixedDeltaTime);
        }

        if (IsAvoidingObstacle) return _cachedSteering * intent.magnitude;
        // A clear path can follow the current target on every physics step.
        return _separating ? _cachedSteering * speed : acceleratedVelocity;
    }

    private float NextRoutineSampleDelay(float fixedDeltaTime)
    {
        if (_pendingSamplePhase is not uint phase) return SampleInterval;
        _pendingSamplePhase = null;

        // Stagger a cohort's first routine check without resetting its cadence on every urgent probe.
        var steps = Mathf.Max(1, Mathf.CeilToInt(SampleInterval / fixedDeltaTime));
        var currentStep = (long)System.Math.Round(Time.fixedTimeAsDouble / fixedDeltaTime);
        var slot = (int)(phase % (uint)steps);
        var stepsUntilSlot = (slot - currentStep % steps + steps - 1) % steps + 1;
        return stepsUntilSlot * fixedDeltaTime;
    }

    private void SampleSteering(Vector2 position, Vector2 acceleratedVelocity, Vector2 intent)
    {
        var separation = SeparateFromNeighbors(position);
        var directDirection = acceleratedVelocity.normalized;
        var direct = directDirection + separation;
        var directLookAhead = Mathf.Max(MinLookAhead, acceleratedVelocity.magnitude * LookAheadTime);
        var blocked = GetClearance(position, direct.normalized, directLookAhead) < directLookAhead;
        if (blocked || IsAvoidingObstacle)
        {
            // While skirting cover, probe the intended route independently of the current detour.
            var speed = intent.magnitude;
            var intendedDirection = intent / speed;
            var biasedIntent = intendedDirection + separation;
            var heading = biasedIntent.normalized;
            var lookAhead = Mathf.Max(MinLookAhead, speed * LookAheadTime);
            var clearance = GetClearance(position, heading, lookAhead);
            if (blocked || clearance < lookAhead)
            {
                IsAvoidingObstacle = true;
                _lastDesiredDirection = intendedDirection;
                _clearSamples = 0;
                var direction = clearance < lookAhead
                    ? ChooseDetour(position, heading, lookAhead, speed, clearance)
                    : heading;
                _cachedSteering = direction * Mathf.Min(1f, biasedIntent.magnitude);
                return;
            }
        }

        IsAvoidingObstacle = false;
        _lastDesiredDirection = directDirection;
        _separating = separation.sqrMagnitude > 0f;
        _cachedSteering = Vector2.ClampMagnitude(direct, 1f);
        if (++_clearSamples >= 2) _detourSide = 0;
    }

    private Vector2 SeparateFromNeighbors(Vector2 position)
    {
        var count = Physics2D.OverlapCircle(position, NeighborRange, _enemyBodies, _neighbors);
        var separation = Vector2.zero;
        for (var i = 0; i < count; i++)
        {
            var collider = _neighbors[i];
            var body = collider.attachedRigidbody;
            // Shield hitboxes share the unit's rigidbody and should not double its influence.
            if (!body || collider.gameObject != body.gameObject) continue;

            var offset = position - body.position;
            var distance = offset.magnitude;
            if (distance > .01f && distance < NeighborRange)
                separation += offset / distance * (1f - distance / NeighborRange);
        }
        return Vector2.ClampMagnitude(separation * MaxSeparation, MaxSeparation);
    }

    private Vector2 ChooseDetour(Vector2 position, Vector2 heading, float lookAhead, float speed, float directClearance)
    {
        var bestDirection = heading;
        var bestClearance = directClearance;
        var firstSide = _detourSide == 0 ? _preferredSide : _detourSide;
        if (TryDetour(position, heading, lookAhead, firstSide, ref bestDirection, ref bestClearance, out var detour)
            || TryDetour(position, heading, lookAhead, -firstSide, ref bestDirection, ref bestClearance, out detour))
        {
            return detour;
        }

        // A narrow pocket can have no heading clear for the full lookahead.
        // A shorter safe step can move a unit far enough to find the way out next sample.
        var reverseClearance = GetClearance(position, -heading, lookAhead);
        if (reverseClearance > bestClearance)
        {
            bestDirection = -heading;
            bestClearance = reverseClearance;
        }
        var safeFraction = Mathf.Clamp01((bestClearance - StopMargin) / (speed * (2f * SampleInterval)));
        return bestDirection * safeFraction;
    }

    private bool TryDetour(Vector2 position, Vector2 heading, float lookAhead, int side,
        ref Vector2 bestDirection, ref float bestClearance, out Vector2 detour)
    {
        var tangent = Vector2.Perpendicular(heading) * side;
        foreach (var angle in DetourAngles)
        {
            var radians = angle * Mathf.Deg2Rad;
            var direction = heading * Mathf.Cos(radians) + tangent * Mathf.Sin(radians);
            var clearance = GetClearance(position, direction, lookAhead);
            if (clearance >= lookAhead)
            {
                _detourSide = side;
                detour = direction;
                return true;
            }
            if (clearance > bestClearance)
            {
                bestClearance = clearance;
                bestDirection = direction;
            }
        }
        detour = Vector2.zero;
        return false;
    }

    private float GetClearance(Vector2 position, Vector2 direction, float distance)
    {
        if (_arena && !ContainsBody(position + direction * distance))
        {
            if (!ContainsBody(position)) return 0f;
            var inside = 0f;
            var outside = distance;
            for (var i = 0; i < 4; i++)
            {
                var midpoint = (inside + outside) * .5f;
                if (ContainsBody(position + direction * midpoint)) inside = midpoint;
                else outside = midpoint;
            }
            distance = inside;
        }

        var count = Physics2D.CircleCast(position, _radius, direction, _walls, _wallHits, distance);
        for (var i = 0; i < count; i++)
        {
            var hit = _wallHits[i];
            if (hit.distance <= .001f)
            {
                // Casts that start overlapped report the inverse cast heading as their normal.
                // Use the actual nearby surface so an enemy can still slide or back out.
                var outwards = position - hit.collider.ClosestPoint(position);
                if (outwards.sqrMagnitude <= .000001f)
                    outwards = position - (Vector2)hit.collider.bounds.center;
                if (outwards.sqrMagnitude > .000001f && Vector2.Dot(direction, outwards.normalized) >= -.01f)
                    continue;
            }
            distance = Mathf.Min(distance, hit.distance);
        }
        return distance;
    }

    private bool ContainsBody(Vector2 position)
    {
        var extent = Vector2.one * _radius;
        return _arena.ContainsCorners(position - extent, position + extent);
    }
}
