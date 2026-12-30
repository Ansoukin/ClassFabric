using CommunityToolkit.Mvvm.ComponentModel;

namespace ClassIsland.Models.Actions;

public class SuiteInvokeActionSettings : ObservableRecipient
{
    private string _appId = "inkglide";
    private string _actionId = "inkglide.canvas.saveAndClear";
    private string _argsJson = string.Empty;
    private bool _allowColdLaunch = true;
    private int _timeoutMs = 3000;

    public string AppId
    {
        get => _appId;
        set
        {
            if (value == _appId) return;
            _appId = value;
            OnPropertyChanged();
        }
    }

    public string ActionId
    {
        get => _actionId;
        set
        {
            if (value == _actionId) return;
            _actionId = value;
            OnPropertyChanged();
        }
    }

    public string ArgsJson
    {
        get => _argsJson;
        set
        {
            if (value == _argsJson) return;
            _argsJson = value;
            OnPropertyChanged();
        }
    }

    public bool AllowColdLaunch
    {
        get => _allowColdLaunch;
        set
        {
            if (value == _allowColdLaunch) return;
            _allowColdLaunch = value;
            OnPropertyChanged();
        }
    }

    public int TimeoutMs
    {
        get => _timeoutMs;
        set
        {
            var clamped = System.Math.Clamp(value, 500, 10000);
            if (clamped == _timeoutMs) return;
            _timeoutMs = clamped;
            OnPropertyChanged();
        }
    }
}
