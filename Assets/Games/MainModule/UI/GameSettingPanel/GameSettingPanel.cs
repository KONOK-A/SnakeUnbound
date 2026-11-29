using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using XFGameFramework;

public class GameSettingPanel : Panel
{
    private const float KnobTurnSeconds = .18f;
    private static readonly Color32 SelectedPresetTint = new(74, 104, 133, 255);
    private static readonly Color32 SelectedLabelColor = new(249, 238, 214, 255);
    private static readonly Color32 PresetLabelColor = new(42, 54, 65, 255);

    [SerializeField] private GameObject presetPage;
    [SerializeField] private GameObject customPage;
    [SerializeField] private Button easyButton;
    [SerializeField] private Button normalButton;
    [SerializeField] private Button hardButton;
    [SerializeField] private Button backToPresetsButton;
    [SerializeField] private GameObject easyIndicator;
    [SerializeField] private GameObject normalIndicator;
    [SerializeField] private GameObject hardIndicator;
    [SerializeField] private RectTransform difficultyKnob;
    [SerializeField] private Text presetSummary;

    public Button btnEnterGame;
    public InputField generateParamInputField;
    public InputField maxEnemyGenerateCountInputField;
    public InputField maxEnemyCountInputField;
    public InputField hpAddParamInputField;

    private GameDifficulty _selectedDifficulty;
    private GameDifficulty _lastPreset;
    private DifficultySettings _customDraft;
    private Coroutine _knobMotion;

    private GameController GameController => Module.LoadController<GameController>();
    private Button LastPresetButton => _lastPreset switch
    {
        GameDifficulty.Easy => easyButton,
        GameDifficulty.Hard => hardButton,
        _ => normalButton
    };

    public override void OnLoaded(params object[] param)
    {
        base.OnLoaded(param);
        var controller = GameController;
        controller.LoadGameSettings();
        _selectedDifficulty = controller.SelectedDifficulty;
        _lastPreset = _selectedDifficulty == GameDifficulty.Custom ? GameDifficulty.Normal : _selectedDifficulty;
        _customDraft = controller.CustomSettings;
        generateParamInputField.SetTextWithoutNotify(_customDraft.GenerateParam.ToString(CultureInfo.InvariantCulture));
        maxEnemyGenerateCountInputField.SetTextWithoutNotify(_customDraft.MaxEnemyGenerateCount.ToString(CultureInfo.InvariantCulture));
        maxEnemyCountInputField.SetTextWithoutNotify(_customDraft.MaxEnemyCount.ToString(CultureInfo.InvariantCulture));
        hpAddParamInputField.SetTextWithoutNotify(_customDraft.HpAddParam.ToString(CultureInfo.InvariantCulture));
        btnEnterGame.interactable = true;
        RefreshDifficultyView(snapKnob: true);
        Focus(_selectedDifficulty == GameDifficulty.Custom ? backToPresetsButton : LastPresetButton);
    }

    public void OnSelectEasy() => SelectPreset(GameDifficulty.Easy);
    public void OnSelectNormal() => SelectPreset(GameDifficulty.Normal);
    public void OnSelectHard() => SelectPreset(GameDifficulty.Hard);

    public void OnSelectCustom()
    {
        _selectedDifficulty = GameDifficulty.Custom;
        RefreshDifficultyView();
        Focus(backToPresetsButton);
    }

    public void OnBackToPresets()
    {
        SelectPreset(_lastPreset);
        Focus(LastPresetButton);
    }

    private void SelectPreset(GameDifficulty difficulty)
    {
        _lastPreset = difficulty;
        _selectedDifficulty = difficulty;
        RefreshDifficultyView();
    }

    private void RefreshDifficultyView(bool snapKnob = false)
    {
        bool custom = _selectedDifficulty == GameDifficulty.Custom;
        if (_knobMotion != null)
        {
            StopCoroutine(_knobMotion);
            _knobMotion = null;
        }
        presetPage.SetActive(!custom);
        customPage.SetActive(custom);
        if (custom) return;

        SetPresetAppearance(easyButton, easyIndicator, _selectedDifficulty == GameDifficulty.Easy);
        SetPresetAppearance(normalButton, normalIndicator, _selectedDifficulty == GameDifficulty.Normal);
        SetPresetAppearance(hardButton, hardIndicator, _selectedDifficulty == GameDifficulty.Hard);

        var (angle, summary) = _selectedDifficulty switch
        {
            GameDifficulty.Easy => (60f, "敌群较疏，敌车生命成长较慢"),
            GameDifficulty.Hard => (-60f, "敌人更多，敌车更耐打"),
            _ => (0f, "标准刷怪节奏")
        };
        presetSummary.text = summary;
        var target = Quaternion.Euler(0f, 0f, angle);
        if (snapKnob || Quaternion.Angle(difficultyKnob.localRotation, target) < .1f)
            difficultyKnob.localRotation = target;
        else
            _knobMotion = StartCoroutine(TurnKnob(target));
    }

    private IEnumerator TurnKnob(Quaternion target)
    {
        var origin = difficultyKnob.localRotation;
        for (var elapsed = 0f; elapsed < KnobTurnSeconds; elapsed += Time.unscaledDeltaTime)
        {
            var progress = elapsed / KnobTurnSeconds;
            var eased = 1f - (1f - progress) * (1f - progress);
            difficultyKnob.localRotation = Quaternion.SlerpUnclamped(origin, target, eased);
            yield return null;
        }
        difficultyKnob.localRotation = target;
        _knobMotion = null;
    }

    private static void SetPresetAppearance(Button button, GameObject indicator, bool selected)
    {
        button.image.color = selected ? SelectedPresetTint : Color.white;
        button.GetComponentInChildren<Text>(true).color = selected ? SelectedLabelColor : PresetLabelColor;
        indicator.SetActive(selected);
    }

    private static void Focus(Selectable target)
    {
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(target.gameObject);
    }

    public void OnGenerateParamInputFieldSubmit(string text) => OnGenerateParamInputFieldEndEdit(text);

    public void OnGenerateParamInputFieldEndEdit(string text)
    {
        if (TryParseDecimal(text, out var value))
        {
            _customDraft.GenerateParam = value;
            _customDraft = _customDraft.Normalized();
        }
        generateParamInputField.SetTextWithoutNotify(_customDraft.GenerateParam.ToString(CultureInfo.InvariantCulture));
    }

    public void OnMaxEnemyGenerateCountInputFieldSubmit(string text) => OnMaxEnemyGenerateCountInputFieldEndEdit(text);

    public void OnMaxEnemyGenerateCountInputFieldEndEdit(string text)
    {
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            _customDraft.MaxEnemyGenerateCount = value;
            _customDraft = _customDraft.Normalized();
        }
        maxEnemyGenerateCountInputField.SetTextWithoutNotify(_customDraft.MaxEnemyGenerateCount.ToString(CultureInfo.InvariantCulture));
    }

    public void OnMaxEnemyCountInputFieldSubmit(string text) => OnMaxEnemyCountInputFieldEndEdit(text);

    public void OnMaxEnemyCountInputFieldEndEdit(string text)
    {
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            _customDraft.MaxEnemyCount = value;
            _customDraft = _customDraft.Normalized();
        }
        maxEnemyCountInputField.SetTextWithoutNotify(_customDraft.MaxEnemyCount.ToString(CultureInfo.InvariantCulture));
    }

    public void OnHpAddParamInputFieldSubmit(string text) => OnHpAddParamInputFieldEndEdit(text);

    public void OnHpAddParamInputFieldEndEdit(string text)
    {
        if (TryParseDecimal(text, out var value))
        {
            _customDraft.HpAddParam = value;
            _customDraft = _customDraft.Normalized();
        }
        hpAddParamInputField.SetTextWithoutNotify(_customDraft.HpAddParam.ToString(CultureInfo.InvariantCulture));
    }

    private static bool TryParseDecimal(string text, out float value)
    {
        return float.TryParse(text?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && !float.IsNaN(value) && !float.IsInfinity(value);
    }

    public void OnBtnBackToMenu()
    {
        GameController.SetGameState(GameState.Start);
    }

    public void OnBtnEnterGame()
    {
        if (_selectedDifficulty == GameDifficulty.Custom)
        {
            OnGenerateParamInputFieldEndEdit(generateParamInputField.text);
            OnMaxEnemyGenerateCountInputFieldEndEdit(maxEnemyGenerateCountInputField.text);
            OnMaxEnemyCountInputFieldEndEdit(maxEnemyCountInputField.text);
            OnHpAddParamInputFieldEndEdit(hpAddParamInputField.text);
        }

        var controller = GameController;
        controller.ApplyDifficulty(_selectedDifficulty, _customDraft);
        controller.SaveGameSettings();
        controller.SetGameState(GameState.Game);
    }
}
