using CommunityToolkit.Mvvm.ComponentModel;

namespace ClassIsland.Models.Rules;

public class SuiteStateRuleSettings : ObservableRecipient
{
    private string _appId = "inkglide";
    private string _stateKey = "inkglide.mode";
    private string _expectedValue = "Whiteboard";
    private int _matchMode = 0;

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

    public string StateKey
    {
        get => _stateKey;
        set
        {
            if (value == _stateKey) return;
            _stateKey = value;
            OnPropertyChanged();
        }
    }

    public string ExpectedValue
    {
        get => _expectedValue;
        set
        {
            if (value == _expectedValue) return;
            _expectedValue = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 0 = 等于；1 = 不等于。
    /// </summary>
    public int MatchMode
    {
        get => _matchMode;
        set
        {
            var clamped = value == 1 ? 1 : 0;
            if (clamped == _matchMode) return;
            _matchMode = clamped;
            OnPropertyChanged();
        }
    }
}
