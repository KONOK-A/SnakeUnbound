using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class LoadingPanel : MonoBehaviour
{
    private const float CoverDuration = .21f;
    private const float RevealDuration = .24f;
    private const float FeedbackDelay = .85f;
    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    private static readonly int ArtworkId = Shader.PropertyToID("_Artwork");
    private static readonly int UncoverId = Shader.PropertyToID("_Uncover");
    private static readonly int TracksId = Shader.PropertyToID("_Tracks");
    private static readonly int TrackPhaseId = Shader.PropertyToID("_TrackPhase");
    private static readonly int WindTimeId = Shader.PropertyToID("_WindTime");
    private static readonly Color Sand = new Color32(160, 112, 67, 255);

    [SerializeField] private RawImage sceneFade;
    [SerializeField] private Shader fadeShader;
    [SerializeField] private RawImage tracks;
    [SerializeField] private StartupIntro startupIntro;
    [SerializeField] private GameObject errorPrompt;
    [SerializeField] private Text errorText;
    [SerializeField] private Button retryButton;

    private Material _material;
    private Material _trackMaterial;
    private Canvas _startupBackground;
    private float _opacity;
    private float _artwork;
    private float _trackOpacity;
    private double _waitStartedAt;
    private double _windStartedAt;
    private bool _waiting;
    private bool _showArtwork;
    private bool _retryRequested;

    internal static LoadingPanel Current { get; private set; }
    internal bool IsCoveringScene => _opacity > 0f;

    private void Awake()
    {
        Current = this;
        DontDestroyOnLoad(gameObject);
        if (fadeShader && fadeShader.isSupported)
        {
            _material = new Material(fadeShader);
            sceneFade.material = _material;
            _trackMaterial = new Material(fadeShader);
            _trackMaterial.SetFloat(TracksId, 1f);
            tracks.material = _trackMaterial;
        }
        else
        {
            sceneFade.texture = null;
            SetOpacity(0f);
        }
        retryButton.onClick.AddListener(RequestRetry);
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
        ReleaseStartupBackground();
        if (_material) Destroy(_material);
        if (_trackMaterial) Destroy(_trackMaterial);
    }

    internal void BeginStartup(Canvas background)
    {
        ReleaseStartupBackground();
        if (background)
        {
            _startupBackground = background;
            // Keep the illustration below the new menu during the handoff.
            _startupBackground.sortingOrder = -1000;
            DontDestroyOnLoad(_startupBackground.gameObject);
        }
        if (startupIntro) startupIntro.Play();
    }

    internal IEnumerator WaitForStartupIntro()
    {
        while (startupIntro && startupIntro.isActiveAndEnabled) yield return null;
    }

    internal void BeginSceneWait(bool showArtwork)
    {
        if (_waiting && _startupBackground) return;
        BeginWait(showArtwork);
    }

    internal void BeginWait(bool showArtwork = false)
    {
        gameObject.SetActive(true);
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        _waiting = true;
        _showArtwork = showArtwork;
        _waitStartedAt = Time.realtimeSinceStartupAsDouble;
        SetTrackOpacity(0f);
        tracks.enabled = false;
        errorPrompt.SetActive(false);
    }

    internal IEnumerator Cover()
    {
        _windStartedAt = Time.unscaledTimeAsDouble;
        if (_material)
        {
            _material.SetFloat(UncoverId, 0f);
            _material.SetFloat(WindTimeId, 0f);
        }
        return AnimateSweep(1f, CoverDuration);
    }

    internal IEnumerator Reveal()
    {
        _waiting = false;
        if (_material) _material.SetFloat(UncoverId, 1f);
        return AnimateSweep(0f, RevealDuration);
    }

    internal void Hide()
    {
        if (startupIntro) startupIntro.Stop();
        _waiting = false;
        SetOpacity(0f);
        SetArtwork(0f);
        ReleaseStartupBackground();
        gameObject.SetActive(false);
    }

    internal IEnumerator WaitForRetry(string message)
    {
        if (startupIntro) startupIntro.Stop();
        _waiting = false;
        _retryRequested = false;
        tracks.enabled = false;
        errorText.text = message;
        errorPrompt.SetActive(true);
        if (_showArtwork) SetArtwork(1f);
        if (EventSystem.current) retryButton.Select();
        while (!_retryRequested) yield return null;
    }

    private void RequestRetry() => _retryRequested = true;

    private void Update()
    {
        if (!_waiting) return;
        var elapsed = (float)(Time.realtimeSinceStartupAsDouble - _waitStartedAt);
        var feedbackElapsed = elapsed - FeedbackDelay;
        if (feedbackElapsed <= 0f) return;

        if (_showArtwork)
            SetArtwork(Mathf.Max(_artwork, Mathf.Clamp01(feedbackElapsed / .24f)));

        tracks.enabled = true;
        var trackOpacity = Mathf.SmoothStep(0f, 1f, feedbackElapsed / .20f);
        if (_trackMaterial)
        {
            _trackMaterial.SetFloat(TrackPhaseId, Mathf.Repeat(feedbackElapsed / 1.4f, 1f));
        }
        else
        {
            trackOpacity *= .55f + .25f * Mathf.Sin(elapsed * 4f);
        }
        SetTrackOpacity(trackOpacity);
    }

    private void LateUpdate()
    {
        if (_material && IsCoveringScene)
            _material.SetFloat(WindTimeId, (float)(Time.unscaledTimeAsDouble - _windStartedAt));
    }

    private IEnumerator AnimateSweep(float target, float duration)
    {
        var startOpacity = _opacity;
        var startTracks = tracks.enabled ? _trackOpacity : 0f;
        var elapsed = 0f;
        while (elapsed < duration)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            var progress = Mathf.Clamp01(elapsed / duration);
            SetOpacity(Mathf.SmoothStep(startOpacity, target, progress));
            if (target == 0f && startTracks > 0f)
                SetTrackOpacity(Mathf.SmoothStep(startTracks, 0f, progress * 1.7f));
        }
    }

    private void SetOpacity(float opacity)
    {
        _opacity = opacity;
        if (_material) _material.SetFloat(OpacityId, opacity);
        else sceneFade.color = new Color(Sand.r, Sand.g, Sand.b, opacity);
    }

    private void SetArtwork(float artwork)
    {
        if (_artwork == artwork) return;
        _artwork = artwork;
        if (_material) _material.SetFloat(ArtworkId, artwork);
    }

    private void SetTrackOpacity(float opacity)
    {
        if (_trackOpacity == opacity) return;
        _trackOpacity = opacity;
        if (_trackMaterial) _trackMaterial.SetFloat(OpacityId, opacity);
        else tracks.color = new Color(Sand.r, Sand.g, Sand.b, opacity);
    }

    private void ReleaseStartupBackground()
    {
        if (!_startupBackground) return;
        _startupBackground.enabled = false;
        Destroy(_startupBackground.gameObject);
        _startupBackground = null;
    }
}
