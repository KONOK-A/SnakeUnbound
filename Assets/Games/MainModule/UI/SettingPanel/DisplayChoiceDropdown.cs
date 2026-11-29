using UnityEngine;
using UnityEngine.UI;

public sealed class DisplayChoiceDropdown : Dropdown
{
    private bool _isOpen;

    public bool CloseOpenList()
    {
        if (!_isOpen) return false;

        // uGUI caches the rows when Show runs. Disabling immediately removes that list and its blocker.
        enabled = false;
        enabled = true;
        return true;
    }

    public void ShowUpdatedList()
    {
        var fade = alphaFadeSpeed;
        try
        {
            alphaFadeSpeed = 0f;
            Show();
        }
        finally
        {
            alphaFadeSpeed = fade;
        }
    }

    protected override GameObject CreateBlocker(Canvas rootCanvas)
    {
        var blocker = base.CreateBlocker(rootCanvas);
        _isOpen = true;
        return blocker;
    }

    protected override void DestroyBlocker(GameObject blocker)
    {
        _isOpen = false;
        blocker.SetActive(false);
        base.DestroyBlocker(blocker);
    }

    protected override void DestroyDropdownList(GameObject list)
    {
        list.SetActive(false);
        base.DestroyDropdownList(list);
    }
}
