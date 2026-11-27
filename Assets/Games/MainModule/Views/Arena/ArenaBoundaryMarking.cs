using UnityEngine;

internal sealed class ArenaBoundaryMarking : MonoBehaviour
{
    private const int PixelsPerUnit = 32;
    private const int PatternWidth = 40;
    private const int PatternHeight = 16;
    private const float MarkingWidth = (float)PatternHeight / PixelsPerUnit;

    private Texture2D _texture;
    private Sprite _sprite;

    internal static void Draw(Collider2D playArea)
    {
        if (playArea is not PolygonCollider2D polygon) return;

        var root = new GameObject("Arena Boundary Marking");
        root.transform.SetParent(polygon.transform, false);
        root.AddComponent<ArenaBoundaryMarking>().Build(polygon);
    }

    private void Build(PolygonCollider2D polygon)
    {
        CreateStripeSprite();
        for (int pathIndex = 0; pathIndex < polygon.pathCount; pathIndex++)
        {
            var path = polygon.GetPath(pathIndex);
            for (int pointIndex = 0; pointIndex < path.Length; pointIndex++)
            {
                AddEdge(polygon, path[pointIndex], path[(pointIndex + 1) % path.Length]);
            }
        }
    }

    private void AddEdge(PolygonCollider2D polygon, Vector2 start, Vector2 end)
    {
        var edge = end - start;
        var length = edge.magnitude;
        if (length <= Mathf.Epsilon) return;

        var midpoint = (start + end) * .5f + polygon.offset;
        var inset = Vector2.Perpendicular(edge) * (MarkingWidth * .5f / length);
        // Place the full warning stripe inside the camera boundary, with its outside rim on the limit.
        if (!polygon.OverlapPoint(transform.TransformPoint(midpoint + inset))) inset = -inset;

        var marking = new GameObject("Boundary Strip");
        marking.transform.SetParent(transform, false);
        marking.transform.localPosition = midpoint + inset;
        marking.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(edge.y, edge.x) * Mathf.Rad2Deg);

        var renderer = marking.AddComponent<SpriteRenderer>();
        renderer.sprite = _sprite;
        renderer.drawMode = SpriteDrawMode.Tiled;
        renderer.size = new Vector2(length, MarkingWidth);
        renderer.sortingLayerName = "Map";
    }

    private void CreateStripeSprite()
    {
        var dark = new Color32(46, 33, 24, 255);
        var amber = new Color32(250, 192, 76, 255);
        var pixels = new Color32[PatternWidth * PatternHeight];
        for (int y = 0; y < PatternHeight; y++)
        {
            for (int x = 0; x < PatternWidth; x++)
            {
                var isDash = y >= 2 && y < PatternHeight - 2 && (x + 2 * y) % PatternWidth < PatternWidth / 2;
                pixels[y * PatternWidth + x] = isDash ? amber : dark;
            }
        }

        _texture = new Texture2D(PatternWidth, PatternHeight, TextureFormat.RGBA32, false);
        _texture.name = "Arena Boundary Stripes";
        _texture.wrapMode = TextureWrapMode.Clamp;
        _texture.filterMode = FilterMode.Bilinear;
        _texture.SetPixels32(pixels);
        _texture.Apply();
        _sprite = Sprite.Create(_texture, new Rect(0f, 0f, PatternWidth, PatternHeight), new Vector2(.5f, .5f),
            PixelsPerUnit, 0, SpriteMeshType.FullRect);
    }

    private void OnDestroy()
    {
        Destroy(_sprite);
        Destroy(_texture);
    }
}
