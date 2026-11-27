using UnityEngine;

internal sealed class EnemyBlastWarning : MonoBehaviour
{
    private const int TextureSize = 128;
    private static readonly Color InitialColor = new Color32(255, 204, 92, 235);
    private static readonly Color FinalColor = new Color32(255, 88, 48, 255);
    private static Sprite _sharedSprite;
    private static int _spriteUsers;
    private SpriteRenderer _renderer;

    internal static EnemyBlastWarning Create(Transform enemy, float radius)
    {
        var warning = new GameObject("Blast Warning");
        warning.transform.SetParent(enemy, false);
        var diameter = radius * 2f;
        var scale = enemy.lossyScale;
        warning.transform.localScale = new Vector3(diameter / Mathf.Abs(scale.x), diameter / Mathf.Abs(scale.y), 1f);

        var visual = warning.AddComponent<EnemyBlastWarning>();
        visual._renderer = warning.AddComponent<SpriteRenderer>();
        if (!_sharedSprite) _sharedSprite = CreateSprite();
        _spriteUsers++;
        visual._renderer.sprite = _sharedSprite;
        visual._renderer.sortingLayerName = "Map";
        visual._renderer.sortingOrder = 1;
        return visual;
    }

    internal void Show(float progress)
    {
        transform.rotation = Quaternion.identity;
        _renderer.color = Color.Lerp(InitialColor, FinalColor, progress);
        _renderer.enabled = true;
    }

    internal void Hide() => _renderer.enabled = false;

    private static Sprite CreateSprite()
    {
        var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
        {
            name = "Shield Blast Warning",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[TextureSize * TextureSize];
        for (var y = 0; y < TextureSize; y++)
        for (var x = 0; x < TextureSize; x++)
        {
            var offset = new Vector2(x + .5f, y + .5f) * (2f / TextureSize) - Vector2.one;
            var distance = offset.magnitude;
            var coverage = Mathf.InverseLerp(1f, .975f, distance);
            var rim = Mathf.InverseLerp(.87f, .91f, distance);
            var highlight = Mathf.InverseLerp(.897f, .918f, distance) * Mathf.InverseLerp(.971f, .951f, distance);
            var value = (byte)Mathf.RoundToInt(Mathf.Lerp(54f, 255f, Mathf.Max(highlight, 1f - rim)));
            var alpha = (byte)Mathf.RoundToInt(Mathf.Lerp(27f, 235f, rim) * coverage);
            pixels[x + y * TextureSize] = new Color32(value, value, value, alpha);
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0f, 0f, TextureSize, TextureSize), new Vector2(.5f, .5f),
            TextureSize, 0, SpriteMeshType.FullRect);
    }

    private void OnDestroy()
    {
        if (--_spriteUsers != 0 || !_sharedSprite) return;
        Destroy(_sharedSprite.texture);
        Destroy(_sharedSprite);
        _sharedSprite = null;
    }
}
