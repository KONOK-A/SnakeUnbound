using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
public sealed class StartupIntro : MonoBehaviour, IPointerDownHandler
{
    private const float DisplayDuration = 1.08f;
    private const float FadeDuration = .26f;
    private static readonly int AgeId = Shader.PropertyToID("_Age");
    private static readonly int VisibilityId = Shader.PropertyToID("_Visibility");

    [SerializeField] private Shader introShader;

    private Material _material;
    private double _startedAt;
    private double _fadeAt;

    internal void Play()
    {
        if (!introShader || !introShader.isSupported) return;

        if (!_material)
        {
            _material = new Material(introShader);
            GetComponent<RawImage>().material = _material;
        }
        _startedAt = Time.realtimeSinceStartupAsDouble;
        _fadeAt = _startedAt + DisplayDuration;
        _material.SetFloat(AgeId, 0f);
        _material.SetFloat(VisibilityId, 1f);
        gameObject.SetActive(true);
    }

    internal void Stop() => gameObject.SetActive(false);

    public void OnPointerDown(PointerEventData eventData) => BeginFade(Time.realtimeSinceStartupAsDouble);

    private void Update()
    {
        var now = Time.realtimeSinceStartupAsDouble;
        if (Input.anyKeyDown) BeginFade(now);

        var fade = (float)((now - _fadeAt) / FadeDuration);
        if (fade >= 1f)
        {
            Stop();
            return;
        }
        _material.SetFloat(AgeId, (float)(Math.Min(now, _fadeAt) - _startedAt));
        _material.SetFloat(VisibilityId, Mathf.SmoothStep(1f, 0f, fade));
    }

    private void BeginFade(double now) => _fadeAt = Math.Min(_fadeAt, now);

    private void OnDestroy()
    {
        if (_material) Destroy(_material);
    }
}
