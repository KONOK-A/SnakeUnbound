using System.Globalization;
using UnityEngine.UI;
using XFGameFramework;

public class GameSettingPanel : Panel
{
    public Button btnEnterGame;
    public InputField generateParamInputField;
    public InputField maxEnemyGenerateCountInputField;
    public InputField maxEnemyCountInputField;
    public InputField hpAddParamInputField;

    private GameController GameController => Module.LoadController<GameController>();

    public override void OnLoaded(params object[] param)
    {
        base.OnLoaded(param);
        var controller = GameController;
        controller.LoadGameSettings();
        generateParamInputField.SetTextWithoutNotify(controller.GenerateParam.ToString(CultureInfo.InvariantCulture));
        maxEnemyGenerateCountInputField.SetTextWithoutNotify(controller.MaxEnemyGenerateCount.ToString(CultureInfo.InvariantCulture));
        maxEnemyCountInputField.SetTextWithoutNotify(controller.MaxEnemyCount.ToString(CultureInfo.InvariantCulture));
        hpAddParamInputField.SetTextWithoutNotify(controller.HpAddParam.ToString(CultureInfo.InvariantCulture));
        btnEnterGame.interactable = true;
    }

    public void OnGenerateParamInputFieldSubmit(string text) => OnGenerateParamInputFieldEndEdit(text);

    public void OnGenerateParamInputFieldEndEdit(string text)
    {
        var controller = GameController;
        if (TryParseDecimal(text, out var value))
            controller.SetGenerateParam(value);
        generateParamInputField.SetTextWithoutNotify(controller.GenerateParam.ToString(CultureInfo.InvariantCulture));
    }

    public void OnMaxEnemyGenerateCountInputFieldSubmit(string text) => OnMaxEnemyGenerateCountInputFieldEndEdit(text);

    public void OnMaxEnemyGenerateCountInputFieldEndEdit(string text)
    {
        var controller = GameController;
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            controller.SetMaxEnemyGenerateCount(value);
        maxEnemyGenerateCountInputField.SetTextWithoutNotify(controller.MaxEnemyGenerateCount.ToString(CultureInfo.InvariantCulture));
    }

    public void OnMaxEnemyCountInputFieldSubmit(string text) => OnMaxEnemyCountInputFieldEndEdit(text);

    public void OnMaxEnemyCountInputFieldEndEdit(string text)
    {
        var controller = GameController;
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            controller.SetMaxEnemyCount(value);
        maxEnemyCountInputField.SetTextWithoutNotify(controller.MaxEnemyCount.ToString(CultureInfo.InvariantCulture));
    }

    public void OnHpAddParamInputFieldSubmit(string text) => OnHpAddParamInputFieldEndEdit(text);

    public void OnHpAddParamInputFieldEndEdit(string text)
    {
        var controller = GameController;
        if (TryParseDecimal(text, out var value))
            controller.SetHpAddParam(value);
        hpAddParamInputField.SetTextWithoutNotify(controller.HpAddParam.ToString(CultureInfo.InvariantCulture));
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
        OnGenerateParamInputFieldEndEdit(generateParamInputField.text);
        OnMaxEnemyGenerateCountInputFieldEndEdit(maxEnemyGenerateCountInputField.text);
        OnMaxEnemyCountInputFieldEndEdit(maxEnemyCountInputField.text);
        OnHpAddParamInputFieldEndEdit(hpAddParamInputField.text);

        var controller = GameController;
        controller.SaveGameSettings();
        controller.SetGameState(GameState.Game);
    }
}
