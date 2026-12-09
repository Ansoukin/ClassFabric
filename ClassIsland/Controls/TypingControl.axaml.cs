using System;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;

namespace ClassIsland.Controls;

/// <summary>
/// TypingControl.xaml 的交互逻辑
/// </summary>
public partial class TypingControl : UserControl
{
    private string _displayingText;

    public static readonly DirectProperty<TypingControl, string> DisplayingTextProperty = AvaloniaProperty.RegisterDirect<TypingControl, string>(
        nameof(DisplayingText), o => o.DisplayingText, (o, v) => o.DisplayingText = v);

    public string DisplayingText
    {
        get => _displayingText;
        set
        {
            SetAndRaise(DisplayingTextProperty, ref _displayingText, value);
            if (TextRun != null) TextRun.Text = value;
        }
    }

    private string _text;

    public static readonly DirectProperty<TypingControl, string> TextProperty = AvaloniaProperty.RegisterDirect<TypingControl, string>(
        nameof(Text), o => o.Text, (o, v) => o.Text = v);

    public string Text
    {
        get => _text;
        set => SetAndRaise(TextProperty, ref _text, value);
    }

    private bool _isBusy;

    public static readonly DirectProperty<TypingControl, bool> IsBusyProperty = AvaloniaProperty.RegisterDirect<TypingControl, bool>(
        nameof(IsBusy), o => o.IsBusy, (o, v) => o.IsBusy = v);

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            SetAndRaise(IsBusyProperty, ref _isBusy, value);
            if (Caret != null) { Caret.Height = textBlock.FontSize; }
            if (Caret != null) { Caret.IsVisible = value; }
        }
    }

    private int _displayingIndex;

    public static readonly DirectProperty<TypingControl, int> DisplayingIndexProperty = AvaloniaProperty.RegisterDirect<TypingControl, int>(
        nameof(DisplayingIndex), o => o.DisplayingIndex, (o, v) => o.DisplayingIndex = v);

    public int DisplayingIndex
    {
        get => _displayingIndex;
        set => SetAndRaise(DisplayingIndexProperty, ref _displayingIndex, value);
    }

    private bool _isTextVisible;

    public static readonly DirectProperty<TypingControl, bool> IsTextVisibleProperty = AvaloniaProperty.RegisterDirect<TypingControl, bool>(
        nameof(IsTextVisible), o => o.IsTextVisible, (o, v) => o.IsTextVisible = v);

    public bool IsTextVisible
    {
        get => _isTextVisible;
        set => SetAndRaise(IsTextVisibleProperty, ref _isTextVisible, value);
    }

    private bool _isFirstUpdate = true;
    private CancellationTokenSource? _typingCts;

    // 短句保持原来的逐字节奏；长句把总时长压在 2.2 秒内，按时钟节拍一次多出几个字。
    private const int CharDelayMs = 40;
    private const int MaxTypingMs = 2200;
    private const int LongTickMs = 30;

    public TypingControl()
    {
        this.GetObservable(TextProperty).Skip(1).Subscribe(_ => UpdateText());
        InitializeComponent();
    }

    /// <summary>
    /// 立即显示完整文本并结束打字动画（用户在打字过程中再次点击时调用）。
    /// </summary>
    public void Complete()
    {
        _typingCts?.Cancel();
    }

    private async void UpdateText()
    {
        _typingCts?.Cancel();
        var cts = _typingCts = new CancellationTokenSource();
        var text = Text ?? "";
        IsBusy = true;
        if (!_isFirstUpdate)
        {
            try
            {
                DisplayingText = "";
                await Task.Delay(TimeSpan.FromMilliseconds(150), cts.Token);
                var fast = text.Length * CharDelayMs > MaxTypingMs;
                var tick = fast ? LongTickMs : CharDelayMs;
                var step = fast ? (int)Math.Ceiling(text.Length / (MaxTypingMs / (double)LongTickMs)) : 1;
                for (var i = 0; i < text.Length; i += step)
                {
                    DisplayingText = text[..i];
                    await Task.Delay(TimeSpan.FromMilliseconds(tick), cts.Token);
                }
            }
            catch (OperationCanceledException)
            {
                // 被跳过：直接落到下面显示完整文本
            }
        }

        if (_typingCts != cts)
        {
            // 期间文本又换了，由新的那次负责收尾
            return;
        }

        _isFirstUpdate = false;
        DisplayingText = text;
        IsBusy = false;
    }
}
