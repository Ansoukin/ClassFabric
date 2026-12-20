using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using ClassIsland.ViewModels;

namespace ClassIsland.Views.WelcomePages;

public partial class FinishPage : UserControl, IWelcomePage
{
    public WelcomeViewModel ViewModel { get; set; } = null!;

    private CancellationTokenSource? _animCts;

    private static readonly Easing EaseFluent = new SplineEasing(0.16, 1, 0.3, 1);
    private static readonly Easing EaseSoft = new SplineEasing(0.22, 1, 0.36, 1);
    private static readonly Easing EaseLaunch = new SplineEasing(0.55, 0, 0.1, 1);

    public FinishPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private async void OnLoaded(object? sender, RoutedEventArgs e)
    {
        _animCts?.Cancel();
        var cts = new CancellationTokenSource();
        _animCts = cts;
        await PlayFinishChoreographyAsync(cts.Token);
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        _animCts?.Cancel();
        ResetInitialState();
    }

    private void ResetInitialState()
    {
        RepriseBlocks.Opacity = 1;
        foreach (var block in RepriseBlocks.Children.OfType<Border>())
        {
            block.Opacity = 0;
        }

        MergedAccentBar.Opacity = 0;
        RingCircle.StrokeDashOffset = 74;
        RingCheck.StrokeDashOffset = 14;
        ReadyTitle.Opacity = 0;
        TileProfile.Opacity = 0;
        TileSettings.Opacity = 0;
        TileDocs.Opacity = 0;
        FinishButton.Opacity = 0;
    }

    private async Task PlayFinishChoreographyAsync(CancellationToken ct)
    {
        ResetInitialState();

        try
        {
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Render);
            await Task.Delay(90, ct);
            if (ct.IsCancellationRequested || !IsLoaded)
            {
                return;
            }

            var blocks = RepriseBlocks.Children.OfType<Border>().ToList();
            var centerIndex = (blocks.Count - 1) / 2.0;

            var popTasks = new List<Task>(blocks.Count);
            for (var i = 0; i < blocks.Count; i++)
            {
                var pop = new Animation
                {
                    Delay = TimeSpan.FromMilliseconds(i * 22),
                    Duration = TimeSpan.FromMilliseconds(280),
                    Easing = EaseFluent,
                    FillMode = FillMode.Both,
                    Children =
                    {
                        new KeyFrame
                        {
                            Cue = new Cue(0),
                            Setters =
                            {
                                new Setter(OpacityProperty, 0.0),
                                new Setter(ScaleTransform.ScaleXProperty, 0.0),
                                new Setter(ScaleTransform.ScaleYProperty, 0.0),
                                new Setter(TranslateTransform.XProperty, 0.0)
                            }
                        },
                        new KeyFrame
                        {
                            Cue = new Cue(1),
                            Setters =
                            {
                                new Setter(OpacityProperty, 1.0),
                                new Setter(ScaleTransform.ScaleXProperty, 1.0),
                                new Setter(ScaleTransform.ScaleYProperty, 1.0),
                                new Setter(TranslateTransform.XProperty, 0.0)
                            }
                        }
                    }
                };
                popTasks.Add(pop.RunAsync(blocks[i], ct));
            }

            await Task.WhenAll(popTasks);
            if (ct.IsCancellationRequested)
            {
                return;
            }

            var convergeTasks = new List<Task>(blocks.Count + 2);
            for (var i = 0; i < blocks.Count; i++)
            {
                var targetOffsetX = -(i - centerIndex) * 4.0;
                var converge = new Animation
                {
                    Duration = TimeSpan.FromMilliseconds(280),
                    Easing = EaseSoft,
                    FillMode = FillMode.Both,
                    Children =
                    {
                        new KeyFrame
                        {
                            Cue = new Cue(0),
                            Setters =
                            {
                                new Setter(TranslateTransform.XProperty, 0.0)
                            }
                        },
                        new KeyFrame
                        {
                            Cue = new Cue(1),
                            Setters =
                            {
                                new Setter(TranslateTransform.XProperty, targetOffsetX)
                            }
                        }
                    }
                };
                convergeTasks.Add(converge.RunAsync(blocks[i], ct));
            }

            var barFadeIn = new Animation
            {
                Delay = TimeSpan.FromMilliseconds(120),
                Duration = TimeSpan.FromMilliseconds(180),
                Easing = EaseSoft,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0),
                        Setters =
                        {
                            new Setter(OpacityProperty, 0.0),
                            new Setter(ScaleTransform.ScaleXProperty, 1.18),
                            new Setter(TranslateTransform.YProperty, 0.0)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1),
                        Setters =
                        {
                            new Setter(OpacityProperty, 1.0),
                            new Setter(ScaleTransform.ScaleXProperty, 1.0),
                            new Setter(TranslateTransform.YProperty, 0.0)
                        }
                    }
                }
            };
            convergeTasks.Add(barFadeIn.RunAsync(MergedAccentBar, ct));

            var blocksFadeOut = new Animation
            {
                Delay = TimeSpan.FromMilliseconds(160),
                Duration = TimeSpan.FromMilliseconds(140),
                Easing = EaseSoft,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, 1.0) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, 0.0) } }
                }
            };
            convergeTasks.Add(blocksFadeOut.RunAsync(RepriseBlocks, ct));

            await Task.WhenAll(convergeTasks);
            if (ct.IsCancellationRequested)
            {
                return;
            }

            var finalTasks = new List<Task>();

            var launchBar = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(520),
                Easing = EaseLaunch,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0),
                        Setters =
                        {
                            new Setter(OpacityProperty, 1.0),
                            new Setter(TranslateTransform.YProperty, 0.0),
                            new Setter(ScaleTransform.ScaleXProperty, 1.0)
                        }
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1),
                        Setters =
                        {
                            new Setter(OpacityProperty, 0.0),
                            new Setter(TranslateTransform.YProperty, -240.0),
                            new Setter(ScaleTransform.ScaleXProperty, 0.52)
                        }
                    }
                }
            };
            finalTasks.Add(launchBar.RunAsync(MergedAccentBar, ct));

            var drawCircle = new Animation
            {
                Delay = TimeSpan.FromMilliseconds(180),
                Duration = TimeSpan.FromMilliseconds(560),
                Easing = EaseSoft,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(Shape.StrokeDashOffsetProperty, 74.0) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Shape.StrokeDashOffsetProperty, 0.0) } }
                }
            };
            finalTasks.Add(drawCircle.RunAsync(RingCircle, ct));

            var drawCheck = new Animation
            {
                Delay = TimeSpan.FromMilliseconds(480),
                Duration = TimeSpan.FromMilliseconds(380),
                Easing = EaseSoft,
                FillMode = FillMode.Both,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(Shape.StrokeDashOffsetProperty, 14.0) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Shape.StrokeDashOffsetProperty, 0.0) } }
                }
            };
            finalTasks.Add(drawCheck.RunAsync(RingCheck, ct));

            Control[] reveals = [ReadyTitle, TileProfile, TileSettings, TileDocs, FinishButton];
            for (var i = 0; i < reveals.Length; i++)
            {
                var revealAnim = new Animation
                {
                    Delay = TimeSpan.FromMilliseconds(340 + i * 70),
                    Duration = TimeSpan.FromMilliseconds(420),
                    Easing = EaseFluent,
                    FillMode = FillMode.Both,
                    Children =
                    {
                        new KeyFrame
                        {
                            Cue = new Cue(0),
                            Setters =
                            {
                                new Setter(OpacityProperty, 0.0),
                                new Setter(TranslateTransform.YProperty, 14.0)
                            }
                        },
                        new KeyFrame
                        {
                            Cue = new Cue(1),
                            Setters =
                            {
                                new Setter(OpacityProperty, 1.0),
                                new Setter(TranslateTransform.YProperty, 0.0)
                            }
                        }
                    }
                };
                finalTasks.Add(revealAnim.RunAsync(reveals[i], ct));
            }

            await Task.WhenAll(finalTasks);
        }
        catch (TaskCanceledException)
        {
        }
    }
}
