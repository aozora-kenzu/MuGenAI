using System.Collections.Specialized;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MuGenAI.App.Browser;
using MuGenAI.App.Services;
using MuGenAI.App.ViewModels;
using MuGenAI.Core.Models;

namespace MuGenAI.App.Views;

// Main multi-account dashboard window ("MuGenAI Launcher") for creating, editing, reordering,
// launching, splitting, clearing, and deleting isolated Muse and Gemini account profiles.
public sealed partial class LauncherWindow : Window
{
    private const double DragThresholdPx = 6.0;

    private readonly LauncherViewModel _vm;
    private readonly AppShellCoordinator _coordinator;
    private bool _disposed;

    // Drag-to-reorder state for account cards
    private ProfileCardViewModel? _dragCard;
    private Border? _dragCardBorder;
    private Control? _dragCardContainer;
    private IPointer? _activeDragPointer;
    private Point _dragStartInPanel;
    private bool _isDraggingCard;
    private ProfileCardViewModel? _activeDropTargetCard;
    private bool _activeDropInsertAfter;
    private Border? _activeDropIndicator;

    public LauncherWindow(LauncherViewModel viewModel, AppShellCoordinator coordinator)
    {
        _vm = viewModel;
        _coordinator = coordinator;

        DataContext = viewModel;
        InitializeComponent();

        _vm.Shell.LiveLogs.CollectionChanged += OnLiveLogsCollectionChanged;
        LiveLogsToggleButton.Classes.Set("active", _vm.Shell.IsLiveLogsVisible);
        UpdateFilterButtonVisuals();

        TaskbarIdentityService.ApplyLauncherIdentity(this, _vm.Shell.LogHub);
        Opened += (_, _) => TaskbarIdentityService.ApplyLauncherIdentity(this, _vm.Shell.LogHub);
        KeyDown += OnWindowKeyDown;
        Closing += OnWindowClosing;
        Closed += OnWindowClosed;
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_coordinator.IsShuttingDown)
            return;

        if (_coordinator.ShouldHideLauncherOnClose())
        {
            e.Cancel = true;
            Hide();
            _vm.Shell.LogHub.Info("Launcher window hidden to background/tray.");
            return;
        }

        e.Cancel = true;
        _coordinator.RequestExit();
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        if (_disposed)
            return;

        _disposed = true;
        _vm.Shell.LiveLogs.CollectionChanged -= OnLiveLogsCollectionChanged;
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _dragCard is not null)
        {
            e.Handled = true;
            _activeDragPointer?.Capture(null);
            ResetCardDragState();
            return;
        }

        if (e.KeyModifiers != KeyModifiers.Control)
            return;

        if (e.Key == Key.L)
        {
            e.Handled = true;
            ToggleLiveLogs();
        }
        else if (e.Key == Key.Q)
        {
            e.Handled = true;
            _coordinator.RequestExit();
        }
    }

    private void OnHeaderPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is Visual visual && visual.FindAncestorOfType<Button>() is not null)
            return;

        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            BeginMoveDrag(e);
    }

    private void OnLiveLogsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!_vm.Shell.IsLiveLogsVisible)
            return;

        Dispatcher.UIThread.Post(() => LiveLogsScrollViewer.ScrollToEnd(), DispatcherPriority.Background);
    }

    private void UpdateFilterButtonVisuals()
    {
        FilterAllButton.Classes.Set("active", _vm.IsFilterAll);
        FilterMuseButton.Classes.Set("active", _vm.IsFilterMuse);
        FilterGeminiButton.Classes.Set("active", _vm.IsFilterGemini);
        FilterChatGptButton.Classes.Set("active", _vm.IsFilterChatGpt);
        FilterGrokButton.Classes.Set("active", _vm.IsFilterGrok);
    }

    private void ToggleLiveLogs()
    {
        _vm.Shell.IsLiveLogsVisible = !_vm.Shell.IsLiveLogsVisible;
        LiveLogsToggleButton.Classes.Set("active", _vm.Shell.IsLiveLogsVisible);
    }

    private void OnFilterAllClick(object? sender, RoutedEventArgs e)
    {
        _vm.FilterMode = ProfileFilterMode.All;
        UpdateFilterButtonVisuals();
    }

    private void OnFilterMuseClick(object? sender, RoutedEventArgs e)
    {
        _vm.FilterMode = ProfileFilterMode.Muse;
        UpdateFilterButtonVisuals();
    }

    private void OnFilterGeminiClick(object? sender, RoutedEventArgs e)
    {
        _vm.FilterMode = ProfileFilterMode.Gemini;
        UpdateFilterButtonVisuals();
    }

    private void OnFilterChatGptClick(object? sender, RoutedEventArgs e)
    {
        _vm.FilterMode = ProfileFilterMode.ChatGpt;
        UpdateFilterButtonVisuals();
    }

    private void OnFilterGrokClick(object? sender, RoutedEventArgs e)
    {
        _vm.FilterMode = ProfileFilterMode.Grok;
        UpdateFilterButtonVisuals();
    }

    private async void OnAddProfileClick(object? sender, RoutedEventArgs e)
    {
        var defaultService = _vm.FilterMode switch
        {
            ProfileFilterMode.Muse => ServiceId.Muse,
            ProfileFilterMode.ChatGpt => ServiceId.ChatGpt,
            ProfileFilterMode.Grok => ServiceId.Grok,
            _ => ServiceId.Gemini
        };
        await ShowAddProfileDialogAsync(defaultService);
    }

    private async void OnQuickAddMuseClick(object? sender, RoutedEventArgs e) =>
        await ShowAddProfileDialogAsync(ServiceId.Muse);

    private async void OnQuickAddGeminiClick(object? sender, RoutedEventArgs e) =>
        await ShowAddProfileDialogAsync(ServiceId.Gemini);

    private async void OnQuickAddChatGptClick(object? sender, RoutedEventArgs e) =>
        await ShowAddProfileDialogAsync(ServiceId.ChatGpt);

    private async void OnQuickAddGrokClick(object? sender, RoutedEventArgs e) =>
        await ShowAddProfileDialogAsync(ServiceId.Grok);

    private async Task ShowAddProfileDialogAsync(ServiceId defaultService)
    {
        var dialog = new ProfileEditorWindow(existingProfile: null, defaultService: defaultService);
        var result = await dialog.ShowDialog<ProfileEditorResult?>(this);
        if (result is null)
            return;

        _coordinator.CreateProfile(result.ServiceId, result.Name, result.AccentColor);
    }

    private async void OnLaunchProfileClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string profileId })
            await _coordinator.LaunchProfileAsync(profileId);
    }

    private void OnProfileCardPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_vm.FilteredProfiles.Count <= 1)
            return;

        if (sender is not Border cardBorder || cardBorder.DataContext is not ProfileCardViewModel card)
            return;

        if (!e.GetCurrentPoint(cardBorder).Properties.IsLeftButtonPressed)
            return;

        if (e.Source is Visual sourceVisual && sourceVisual.FindAncestorOfType<Button>() is not null)
            return;

        if (ProfileCardsItemsControl.ItemsPanelRoot is not Panel itemsPanel)
            return;

        var container = FindDirectPanelChild(cardBorder, itemsPanel);
        if (container is null)
            return;

        ResetCardDragState();
        _dragCard = card;
        _dragCardBorder = cardBorder;
        _dragCardContainer = container;
        _activeDragPointer = e.Pointer;
        _dragStartInPanel = e.GetPosition(itemsPanel);
        _isDraggingCard = false;

        e.Pointer.Capture(cardBorder);
    }

    private void OnProfileCardPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragCard is null || _dragCardBorder is null || _dragCardContainer is null)
            return;

        if (ProfileCardsItemsControl.ItemsPanelRoot is not Panel itemsPanel)
            return;

        var currentInPanel = e.GetPosition(itemsPanel);
        var deltaX = currentInPanel.X - _dragStartInPanel.X;
        var deltaY = currentInPanel.Y - _dragStartInPanel.Y;

        if (!_isDraggingCard)
        {
            if (Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY)) < DragThresholdPx)
                return;

            _isDraggingCard = true;
            _dragCardBorder.Classes.Set("dragging", true);
            _dragCardContainer.ZIndex = 100;
        }

        var posInScroll = e.GetPosition(ProfileCardsScrollViewer);
        var viewportHeight = ProfileCardsScrollViewer.Bounds.Height;
        var maxOffsetY = Math.Max(0, ProfileCardsScrollViewer.Extent.Height - viewportHeight);
        if (maxOffsetY > 0)
        {
            var currentOffset = ProfileCardsScrollViewer.Offset;
            if (posInScroll.Y < 28 && currentOffset.Y > 0)
            {
                ProfileCardsScrollViewer.Offset = new Vector(currentOffset.X, Math.Max(0, currentOffset.Y - 12));
                currentInPanel = e.GetPosition(itemsPanel);
                deltaY = currentInPanel.Y - _dragStartInPanel.Y;
            }
            else if (posInScroll.Y > viewportHeight - 28 && currentOffset.Y < maxOffsetY)
            {
                ProfileCardsScrollViewer.Offset = new Vector(currentOffset.X, Math.Min(maxOffsetY, currentOffset.Y + 12));
                currentInPanel = e.GetPosition(itemsPanel);
                deltaY = currentInPanel.Y - _dragStartInPanel.Y;
            }
        }

        var minDelta = -_dragCardContainer.Bounds.Y;
        var maxDelta = Math.Max(0, itemsPanel.Bounds.Height - _dragCardContainer.Bounds.Bottom);
        var clampedDeltaY = Math.Clamp(deltaY, minDelta, maxDelta);
        _dragCardContainer.RenderTransform = new TranslateTransform(0, clampedDeltaY);

        UpdateDropTarget(itemsPanel, currentInPanel.Y);
        e.Handled = true;
    }

    private void OnProfileCardPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_dragCard is null)
            return;

        var wasDragging = _isDraggingCard;
        var sourceId = _dragCard.Id;
        var targetId = _activeDropTargetCard?.Id;
        var insertAfter = _activeDropInsertAfter;

        if (ReferenceEquals(e.Pointer.Captured, _dragCardBorder))
            e.Pointer.Capture(null);

        ResetCardDragState();

        if (wasDragging)
        {
            e.Handled = true;
            if (!string.IsNullOrEmpty(targetId))
                _coordinator.ReorderProfile(sourceId, targetId, insertAfter);
        }
    }

    private void OnProfileCardPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (_dragCard is not null)
            ResetCardDragState();
    }

    private void UpdateDropTarget(Panel itemsPanel, double pointerY)
    {
        if (_dragCard is null)
            return;

        var containers = itemsPanel.Children
            .OfType<Control>()
            .Where(static c => c.DataContext is ProfileCardViewModel)
            .OrderBy(static c => c.Bounds.Y)
            .ToList();

        if (containers.Count <= 1)
        {
            ClearDropIndicator();
            return;
        }

        Control targetContainer = containers[0];
        var insertAfter = false;

        var last = containers[^1];
        if (pointerY >= last.Bounds.Y + (last.Bounds.Height / 2.0))
        {
            targetContainer = last;
            insertAfter = true;
        }
        else
        {
            foreach (var container in containers)
            {
                if (pointerY <= container.Bounds.Bottom)
                {
                    targetContainer = container;
                    insertAfter = pointerY >= container.Bounds.Y + (container.Bounds.Height / 2.0);
                    break;
                }
            }
        }

        var targetCard = (ProfileCardViewModel)targetContainer.DataContext!;
        var dragIdx = _vm.FilteredProfiles.IndexOf(_dragCard);
        var targetIdx = _vm.FilteredProfiles.IndexOf(targetCard);
        var destIdx = insertAfter ? targetIdx + 1 : targetIdx;
        var finalIdx = dragIdx < destIdx ? destIdx - 1 : destIdx;

        if (dragIdx < 0 || targetIdx < 0 || finalIdx == dragIdx)
        {
            ClearDropIndicator();
            return;
        }

        var indicatorName = insertAfter ? "DropAfterIndicator" : "DropBeforeIndicator";
        var indicator = FindNamedBorder(targetContainer, indicatorName);
        if (!ReferenceEquals(_activeDropIndicator, indicator))
        {
            if (_activeDropIndicator is not null)
                _activeDropIndicator.IsVisible = false;

            _activeDropIndicator = indicator;
            if (_activeDropIndicator is not null)
                _activeDropIndicator.IsVisible = true;
        }

        _activeDropTargetCard = targetCard;
        _activeDropInsertAfter = insertAfter;
    }

    private void ClearDropIndicator()
    {
        if (_activeDropIndicator is not null)
        {
            _activeDropIndicator.IsVisible = false;
            _activeDropIndicator = null;
        }

        _activeDropTargetCard = null;
        _activeDropInsertAfter = false;
    }

    private void ResetCardDragState()
    {
        ClearDropIndicator();

        if (_dragCardBorder is not null)
            _dragCardBorder.Classes.Set("dragging", false);

        if (_dragCardContainer is not null)
        {
            _dragCardContainer.RenderTransform = null;
            _dragCardContainer.ZIndex = 0;
        }

        _dragCard = null;
        _dragCardBorder = null;
        _dragCardContainer = null;
        _activeDragPointer = null;
        _isDraggingCard = false;
    }

    private static Control? FindDirectPanelChild(Visual visual, Panel itemsPanel)
    {
        Visual? current = visual;
        while (current is not null)
        {
            var parent = current.GetVisualParent();
            if (ReferenceEquals(parent, itemsPanel))
                return current as Control;
            current = parent;
        }
        return null;
    }

    private static Border? FindNamedBorder(Visual root, string name) =>
        root.GetVisualDescendants().OfType<Border>()
            .FirstOrDefault(b => string.Equals(b.Name, name, StringComparison.Ordinal));

    private async void OnLaunchSplitClick(object? sender, RoutedEventArgs e)
    {
        if (_vm.SelectedSplitLeft is null || _vm.SelectedSplitRight is null)
            return;

        await _coordinator.LaunchSplitAsync(_vm.SelectedSplitLeft.Id, _vm.SelectedSplitRight.Id);
    }

    private async void OnEditProfileClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string profileId })
            return;

        var existing = _coordinator.FindProfile(profileId);
        if (existing is null)
            return;

        var dialog = new ProfileEditorWindow(existingProfile: existing);
        var result = await dialog.ShowDialog<ProfileEditorResult?>(this);
        if (result is null)
            return;

        _coordinator.RenameProfile(existing.Id, result.Name, result.AccentColor);
    }

    private async void OnClearProfileSessionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string profileId })
            return;

        var profile = _coordinator.FindProfile(profileId);
        if (profile is null)
            return;

        var dialog = new ConfirmDialogWindow(
            title: $"Clear {profile.DisplayTitle} Session?",
            message: $"This will clear cookies, cache, and sign-in data for {profile.DisplayTitle}. Other accounts will not be affected.",
            confirmLabel: "Clear Session");

        var confirmed = await dialog.ShowDialog<bool>(this);
        if (!confirmed)
            return;

        await _coordinator.ClearProfileSessionAsync(profile.Id);
    }

    private async void OnDeleteProfileClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string profileId })
            return;

        var profile = _coordinator.FindProfile(profileId);
        if (profile is null)
            return;

        var dialog = new ConfirmDialogWindow(
            title: $"Delete {profile.DisplayTitle}?",
            message: $"This permanently removes the '{profile.Name}' account and deletes its local browser profile folder (data\\profiles\\{profile.FolderName}).",
            confirmLabel: "Delete Account");

        var confirmed = await dialog.ShowDialog<bool>(this);
        if (!confirmed)
            return;

        await _coordinator.DeleteProfileAsync(profile.Id);
    }

    private void OnDownloadsClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_vm.Shell.Paths.DownloadsDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = _vm.Shell.Paths.DownloadsDirectory,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _vm.Shell.ShowToast($"Could not open downloads folder: {ex.Message}", ToastLevel.Error);
            _vm.Shell.LogHub.Error($"Failed to open downloads folder: {ex.Message}");
        }
    }

    private void OnToggleLiveLogsClick(object? sender, RoutedEventArgs e) => ToggleLiveLogs();
    private void OnAboutClick(object? sender, RoutedEventArgs e) => _coordinator.OpenAbout(this);
    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
    private void OnExitAllClick(object? sender, RoutedEventArgs e) => _coordinator.RequestExit();

    private void OnRetryWebView2Click(object? sender, RoutedEventArgs e)
    {
        if (_coordinator.CheckWebView2Runtime())
            _vm.Shell.ShowToast("WebView2 Runtime detected — ready to launch.", ToastLevel.Success);
    }

    private void OnDownloadWebView2Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(WebView2RuntimeHelper.EvergreenBootstrapperUrl)
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _vm.Shell.ShowToast($"Could not open WebView2 download link: {ex.Message}", ToastLevel.Error);
        }
    }

    private async void OnCopyLogsClick(object? sender, RoutedEventArgs e)
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
            return;

        var text = _vm.Shell.BuildLogsExportText();
        if (string.IsNullOrEmpty(text))
        {
            _vm.Shell.ShowToast("No logs to copy.", ToastLevel.Warning);
            return;
        }

        await clipboard.SetTextAsync(text);
        _vm.Shell.ShowToast("Copied live logs to clipboard.", ToastLevel.Success);
    }

    private void OnClearLogsClick(object? sender, RoutedEventArgs e)
    {
        _vm.Shell.ClearLogs();
        _vm.Shell.ShowToast("Live logs cleared.", ToastLevel.Info);
    }
}
