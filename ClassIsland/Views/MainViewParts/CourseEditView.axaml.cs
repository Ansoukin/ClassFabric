using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ClassIsland.Assets.Localization.Views.MainView;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Controls;
using ClassIsland.Core.Extensions.UI;
using ClassIsland.Core.Helpers.UI;
using ClassIsland.Core.Models.UI;
using ClassIsland.Extensions;
using ClassIsland.Shared;
using ClassIsland.Shared.Helpers;
using ClassIsland.ViewModels.MainViewParts;
using FluentAvalonia.UI.Controls;

namespace ClassIsland.Views.MainViewParts;

public partial class CourseEditView : ViewBase
{
    private readonly IProfileService _profileService = IAppHost.GetService<IProfileService>();
    private readonly CourseEditViewModel _viewModel;
    private bool _isLeaving;
    private int _scrollResetAttempts;

    public CourseEditView(Guid itemId, DateOnly date)
    {
        _viewModel = new CourseEditViewModel(_profileService, itemId, date);
        InitializeComponent();
        DataContext = _viewModel;
        Closing += CourseEditView_OnClosing;
        Closed += CourseEditView_OnClosed;
        Loaded += CourseEditView_OnLoaded;
    }

    private void CourseEditView_OnClosed(object? sender, RoutedEventArgs e)
    {
        CourseTimeRuleEditControl.ReleaseResources();
        _viewModel.Dispose();
        Closed -= CourseEditView_OnClosed;
    }

    private void CourseEditView_OnLoaded(object? sender, RoutedEventArgs e)
    {
        _scrollResetAttempts = 0;
        CourseEditScrollViewer.LayoutUpdated -= CourseEditScrollViewer_OnLayoutUpdated;
        CourseEditScrollViewer.LayoutUpdated += CourseEditScrollViewer_OnLayoutUpdated;
        ResetScrollToTop();
        Dispatcher.UIThread.Post(ResetScrollToTop, DispatcherPriority.Loaded);
        Dispatcher.UIThread.Post(ResetScrollToTop, DispatcherPriority.Background);
        DispatcherTimer.RunOnce(ResetScrollToTop, TimeSpan.FromMilliseconds(150));
    }

    private void CourseEditScrollViewer_OnLayoutUpdated(object? sender, EventArgs e)
    {
        ResetScrollToTop();
        if (++_scrollResetAttempts >= 4)
        {
            CourseEditScrollViewer.LayoutUpdated -= CourseEditScrollViewer_OnLayoutUpdated;
        }
    }

    private void ResetScrollToTop()
    {
        if (TopLevel != null)
        {
            CourseEditScrollViewer.Offset = default;
        }
    }

    private void CourseEditView_OnClosing(object? sender, ViewClosingEventArgs e)
    {
        if (_isLeaving)
        {
            return;
        }

        try
        {
            if (!_viewModel.Commit() && e.IsCancelable)
            {
                e.Cancel = true;
                ToastsHelper.ShowWarningToast(this, Localization.EndTimeMustBeAfterStartToast);
            }
        }
        catch (Exception exception)
        {
            if (e.IsCancelable)
            {
                e.Cancel = true;
            }
            ToastsHelper.ShowErrorToast(this, Localization.SaveCourseChangesFailedToast, exception);
        }
    }

    private void CommitField_OnLostFocus(object? sender, RoutedEventArgs e)
    {
        try
        {
            _viewModel.Commit();
        }
        catch (Exception exception)
        {
            ToastsHelper.ShowErrorToast(this, Localization.SaveCourseChangesFailedToast, exception);
        }
    }

    private void EnabledCheckBox_OnClick(object? sender, RoutedEventArgs e)
    {
        CommitField_OnLostFocus(sender, e);
    }

    private async void RemoveReplacementButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel.Item.ReplacementTarget == null || AssociatedViewHost == null)
        {
            return;
        }

        try
        {
            _isLeaving = true;
            _viewModel.Delete();
            ToastsHelper.ShowToast(this, Localization.CourseReplacementRemovedToast);
            await AssociatedViewHost.HideDrawer();
        }
        catch (Exception exception)
        {
            _isLeaving = false;
            ToastsHelper.ShowErrorToast(this, Localization.CourseRemoveReplacementFailedToast, exception);
        }
    }

    private void ConvertToNormalButton_OnClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            _viewModel.ConvertToNormal();
            ToastsHelper.ShowToast(this, Localization.CourseConvertedToNormalToast);
        }
        catch (Exception exception)
        {
            ToastsHelper.ShowErrorToast(this, Localization.CourseConvertToNormalFailedToast, exception);
        }
    }

    private async void SubjectButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (AssociatedViewHost == null)
        {
            return;
        }

        await AssociatedViewHost.PushDrawerView(new SubjectPickerView(id =>
        {
            _viewModel.Item.SubjectId = id;
            CommitField_OnLostFocus(this, new RoutedEventArgs());
        }));
    }

    private void MoreButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control anchor)
        {
            return;
        }

        var menu = new MenuFlyout();
        var copy = new MenuItem
        {
            Header = Localization.CommonCopy,
            Icon = new FluentIcon(ClassIsland.Core.Icons.FluentIcons.CopyRegular)
        };
        copy.Click += async (_, _) => await DuplicateAsync();
        var delete = new MenuItem
        {
            Header = Localization.CommonDelete,
            Icon = new FluentIcon(ClassIsland.Core.Icons.FluentIcons.DeleteRegular)
        };
        delete.Click += async (_, _) => await DeleteAsync();
        var fork = new MenuItem
        {
            Header = Localization.CourseForkAndReplace,
            Icon = new FluentIcon(ClassIsland.Core.Icons.FluentIcons.BranchForkRegular),
            IsEnabled = !_viewModel.Item.HasReplacementTarget
        };
        fork.Click += async (_, _) => await ForkAsync();
        menu.Items.Add(copy);
        menu.Items.Add(delete);
        menu.Items.Add(new Separator());
        menu.Items.Add(fork);
        menu.ShowAt(anchor);
    }

    private async Task DuplicateAsync()
    {
        var source = _viewModel.Item;
        var copy = ConfigureFileHelper.CopyObject(source);
        var id = Guid.NewGuid();
        _profileService.Profile.ScheduleItems.Add(id, copy);
        try
        {
            _profileService.SaveProfile(() => _profileService.Profile.ScheduleItems.Remove(id));
            ToastsHelper.ShowToast(this, Localization.CourseDuplicatedToast);
        }
        catch (Exception exception)
        {
            ToastsHelper.ShowErrorToast(this, Localization.DuplicateCourseFailedToast, exception);
        }
        await Task.CompletedTask;
    }

    private async Task DeleteAsync()
    {
        var result = await new FAContentDialog
        {
            Title = Localization.DeleteCourseTitle,
            Content = Localization.DeleteCourseConfirmContent,
            PrimaryButtonText = Localization.CommonDelete,
            SecondaryButtonText = Localization.CommonCancel,
            DefaultButton = FAContentDialogButton.Primary
        }.ShowAsyncAuto();
        if (result != FAContentDialogResult.Primary)
        {
            return;
        }

        try
        {
            _isLeaving = true;
            _viewModel.Delete();
            AssociatedViewHost?.HideDrawer();
        }
        catch (Exception exception)
        {
            _isLeaving = false;
            ToastsHelper.ShowErrorToast(this, Localization.DeleteCourseFailedToast, exception);
        }
    }

    private async Task ForkAsync()
    {
        var oldId = _viewModel.ItemId;
        var newId = _profileService.ForkAndReplaceScheduleItem(
            oldId, _viewModel.Date.ToDateTime(TimeOnly.MinValue));
        if (newId == null)
        {
            ToastsHelper.ShowWarningToast(this, Localization.CourseCreateDailyOverrideFailedWarning);
            return;
        }
        try
        {
            _profileService.SaveProfile(() => _profileService.Profile.ScheduleItems.Remove(newId.Value));
            ToastsHelper.ShowToast(this, Localization.CourseDailyOverrideCreatedToast);
            await AssociatedViewHost!.HideDrawer();
        }
        catch (Exception exception)
        {
            ToastsHelper.ShowErrorToast(this, Localization.CourseSaveOverrideFailedToast, exception);
        }
    }
}
