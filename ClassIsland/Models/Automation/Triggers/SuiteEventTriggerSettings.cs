using CommunityToolkit.Mvvm.ComponentModel;

namespace ClassIsland.Models.Automation.Triggers;

public class SuiteEventTriggerSettings : ObservableRecipient
{
    private string _appId = "inkglide";
    private string _eventId = "inkglide.ppt.slideshow.entered";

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

    public string EventId
    {
        get => _eventId;
        set
        {
            if (value == _eventId) return;
            _eventId = value;
            OnPropertyChanged();
        }
    }
}
