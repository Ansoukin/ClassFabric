using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;

namespace ClassIsland.Controls;

public partial class OobeIntroAnimationControl : UserControl
{
    public event EventHandler? AnimationEnd;

    /// <summary>设为 true 时跳过开场动效，直接定格展示 ClassFabric 品牌字标（例如从后续步骤返回欢迎页时）。</summary>
    public bool SkipAnimation { get; set; }

    private bool _hasPlayed;
    private bool _endInvoked;

    public OobeIntroAnimationControl()
    {
        InitializeComponent();
    }

    public void ShowInstant()
    {
        SkipAnimation = true;
        _hasPlayed = true;
        Rects.IsVisible = false;
        Classes.Add("instant");
        Texts.Classes.Add("instant");
        Opacity = 1;
        Texts.Spacing = 0;
        foreach (var tb in Texts.Children.OfType<TextBlock>())
        {
            tb.MinWidth = 0;
            tb.Opacity = 1;
        }

        RaiseAnimationEndOnce();
    }

    private void RaiseAnimationEndOnce()
    {
        if (_endInvoked)
        {
            return;
        }

        _endInvoked = true;
        AnimationEnd?.Invoke(this, EventArgs.Empty);
    }

    private async Task PlayAnimationPhase1()
    {
        Classes.Add("anim");
        var children1 = Rects.Children.ToList();
        var children2 = Texts.Children.ToList();
        var durationMs = 380;
        var count = Math.Min(children1.Count, children2.Count);

        Task? last = null;
        for (var i = 0; i < count; i++)
        {
            var delay = Math.Sin((1.0 * (i + 2) / (count + 2)) * (Math.PI / 2)) * durationMs / count;
            var c1 = children1[i];
            var c2 = children2[i];
            var anim1 = BuildAnimation1(delay * 8.0, i == 6);
            var anim2 = BuildAnimation2(delay * 8.0);
            _ = anim1.RunAsync(c1);
            var t = anim2.RunAsync(c2);
            c1.Classes.Add("anim");
            c2.Classes.Add("anim");
            if (i == count - 3)
            {
                last = t;
            }
            await Task.Delay(TimeSpan.FromMilliseconds(delay));
        }

        if (last != null)
        {
            await last;
        }

        Texts.Classes.Add("anim");
        RaiseAnimationEndOnce();
        return;

        Animation BuildAnimation1(double timeMs, bool willHide)
        {
            return new Animation
            {
                FillMode = FillMode.Both,
                Duration = TimeSpan.FromMilliseconds(timeMs * 1.45 + 560),
                Children =
                {
                    new KeyFrame
                    {
                        Setters =
                        {
                            new Setter(OpacityProperty, 0.0),
                            new Setter(TranslateTransform.YProperty, 38.0),
                        },
                        KeyTime = TimeSpan.FromMilliseconds(0)
                    },
                    new KeyFrame
                    {
                        KeyTime = TimeSpan.FromMilliseconds(timeMs),
                        Setters =
                        {
                            new Setter(OpacityProperty, 1.0),
                            new Setter(TranslateTransform.YProperty, 0.0),
                        },
                        KeySpline = new KeySpline(0.25, 1, 0.5, 1)
                    },
                    new KeyFrame
                    {
                        KeyTime = TimeSpan.FromMilliseconds(timeMs + 1),
                        Setters =
                        {
                            new Setter(OpacityProperty, willHide ? 0.0 : 1.0)
                        }
                    },
                    new KeyFrame
                    {
                        KeyTime = TimeSpan.FromMilliseconds(timeMs + 560),
                        Setters =
                        {
                            new Setter(OpacityProperty, willHide ? 0.0 : 1.0),
                            new Setter(Rotate3DTransform.AngleXProperty, 0.0)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1.0),
                        Setters =
                        {
                            new Setter(OpacityProperty, 0.0),
                            new Setter(Rotate3DTransform.AngleXProperty, 90.0)
                        },
                        KeySpline = new KeySpline(0.32, 0, 0.67, 0)
                    }
                }
            };
        }

        Animation BuildAnimation2(double timeMs)
        {
            return new Animation
            {
                FillMode = FillMode.Both,
                Duration = TimeSpan.FromMilliseconds(timeMs * 1.9 + 560),
                Children =
                {
                    new KeyFrame
                    {
                        KeyTime = TimeSpan.FromMilliseconds(timeMs * 1.45 + 560),
                        Setters =
                        {
                            new Setter(Rotate3DTransform.AngleXProperty, -90.0),
                            new Setter(OpacityProperty, 0.0)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1.0),
                        Setters =
                        {
                            new Setter(Rotate3DTransform.AngleXProperty, 0.0),
                            new Setter(OpacityProperty, 1.0)
                        },
                        KeySpline = new KeySpline(0.33, 1, 0.68, 1)
                    }
                }
            };
        }
    }

    private async void Control_OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (_hasPlayed)
        {
            return;
        }
        _hasPlayed = true;

        if (SkipAnimation)
        {
            ShowInstant();
            return;
        }

        await PlayAnimationPhase1();
    }
}
