using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class OpeningCarrierMarker : MonoBehaviour
{
    private const float GapAboveVehicle = 8f;
    private const float WeaponHeight = 42f;

    [Serializable]
    private struct WeaponIcon
    {
        public Texture2D texture;
        public Rect uvRect;
        public Image legendSwatch;
    }

    [SerializeField] private Image plate;
    [SerializeField] private Image accent;
    [SerializeField] private RawImage weapon;
    [SerializeField] private WeaponIcon[] weapons;

    private EnemyBase _enemy;
    private Collider2D _hitbox;
    private Camera _battleCamera;
    private Canvas _canvas;
    private RectTransform _panel;

    internal void Show(EnemyBase enemy, int enemyType)
    {
        Clear();
        if (!enemy || !enemy.isActiveAndEnabled || (uint)enemyType >= (uint)weapons.Length) return;

        _battleCamera = Camera.main;
        var canvas = GetComponentInParent<Canvas>();
        if (!_battleCamera || !canvas || !enemy.TryGetComponent(out _hitbox)) return;
        _canvas = canvas.rootCanvas;
        _panel = (RectTransform)transform.parent;

        SetIcon(enemyType);
        _enemy = enemy;
        _enemy.onViewRemove += Clear;
        enabled = true;
    }

    internal void Clear() => enabled = false;

    private void SetIcon(int enemyType)
    {
        var icon = weapons[enemyType];
        var aspect = icon.uvRect.width * icon.texture.width / (icon.uvRect.height * icon.texture.height);
        weapon.texture = icon.texture;
        weapon.uvRect = icon.uvRect;
        weapon.rectTransform.sizeDelta = new Vector2(WeaponHeight * aspect, WeaponHeight);
        accent.color = icon.legendSwatch.color;
    }

    private void OnDisable()
    {
        if (_enemy) _enemy.onViewRemove -= Clear;
        _enemy = null;
        _hitbox = null;
        _battleCamera = null;
        _canvas = null;
        _panel = null;
        SetVisible(false);
    }

    private void LateUpdate()
    {
        if (!_enemy || !_enemy.isActiveAndEnabled || _enemy.Hp <= 0f || !_hitbox)
        {
            Clear();
            return;
        }

        if (!_battleCamera || !_battleCamera.isActiveAndEnabled)
        {
            SetVisible(false);
            return;
        }

        var bounds = _hitbox.bounds;
        var center = _battleCamera.WorldToScreenPoint(bounds.center);
        if (center.z <= 0f || !_battleCamera.pixelRect.Contains(center))
        {
            SetVisible(false);
            return;
        }

        var top = bounds.center;
        top.y = bounds.max.y;
        var screenPoint = _battleCamera.WorldToScreenPoint(top);
        var uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_panel, screenPoint, uiCamera, out var position))
        {
            SetVisible(false);
            return;
        }

        var halfWidth = plate.rectTransform.rect.width * .5f;
        var panelRect = _panel.rect;
        position.x = Mathf.Clamp(position.x, panelRect.xMin + halfWidth, panelRect.xMax - halfWidth);
        position.y = Mathf.Min(position.y + GapAboveVehicle, panelRect.yMax - plate.rectTransform.rect.height);
        plate.rectTransform.localPosition = position;
        SetVisible(true);
    }

    private void SetVisible(bool visible)
    {
        plate.enabled = visible;
        weapon.enabled = visible;
        accent.enabled = visible;
    }
}
