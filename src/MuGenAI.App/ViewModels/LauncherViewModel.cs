using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MuGenAI.Core.Models;

namespace MuGenAI.App.ViewModels;

public enum ProfileFilterMode
{
    All,
    Muse,
    Gemini,
    ChatGpt,
    Grok
}

// ViewModel for MuGenAI Launcher: manages multi-account profile cards, service filters,
// and free-form Split View profile pairing (e.g., Muse + Gemini, ChatGPT + Grok, Grok A + Grok B).
public sealed partial class LauncherViewModel : ObservableObject
{
    private List<ProfileCardViewModel> _snapshot = [];

    public LauncherViewModel(MainViewModel shell)
    {
        Shell = shell;
    }

    public MainViewModel Shell { get; }

    public ObservableCollection<ProfileCardViewModel> AllProfiles { get; } = [];
    public ObservableCollection<ProfileCardViewModel> FilteredProfiles { get; } = [];

    [ObservableProperty] private ProfileFilterMode _filterMode = ProfileFilterMode.All;
    [ObservableProperty] private ProfileCardViewModel? _selectedSplitLeft;
    [ObservableProperty] private ProfileCardViewModel? _selectedSplitRight;
    [ObservableProperty] private int _totalAccountCount;
    [ObservableProperty] private int _museAccountCount;
    [ObservableProperty] private int _geminiAccountCount;
    [ObservableProperty] private int _chatGptAccountCount;
    [ObservableProperty] private int _grokAccountCount;
    [ObservableProperty] private int _runningAccountCount;

    public bool IsFilterAll => FilterMode == ProfileFilterMode.All;
    public bool IsFilterMuse => FilterMode == ProfileFilterMode.Muse;
    public bool IsFilterGemini => FilterMode == ProfileFilterMode.Gemini;
    public bool IsFilterChatGpt => FilterMode == ProfileFilterMode.ChatGpt;
    public bool IsFilterGrok => FilterMode == ProfileFilterMode.Grok;
    public bool HasRunningWorkspaces => RunningAccountCount > 0;
    public bool HasNoFilteredProfiles => FilteredProfiles.Count == 0;

    public string AllFilterLabel => $"All ({TotalAccountCount})";
    public string MuseFilterLabel => $"Muse ({MuseAccountCount})";
    public string GeminiFilterLabel => $"Gemini ({GeminiAccountCount})";
    public string ChatGptFilterLabel => $"ChatGPT ({ChatGptAccountCount})";
    public string GrokFilterLabel => $"Grok ({GrokAccountCount})";

    public string SummaryDisplay => RunningAccountCount > 0
        ? $"{TotalAccountCount} accounts · {RunningAccountCount} running"
        : $"{TotalAccountCount} accounts · Ready";

    public bool CanLaunchSplit =>
        !Shell.IsWebView2Missing &&
        SelectedSplitLeft is not null &&
        SelectedSplitRight is not null &&
        !SelectedSplitLeft.Id.Equals(SelectedSplitRight.Id, StringComparison.OrdinalIgnoreCase);

    partial void OnFilterModeChanged(ProfileFilterMode value)
    {
        ApplyFilter();
        OnPropertyChanged(nameof(IsFilterAll));
        OnPropertyChanged(nameof(IsFilterMuse));
        OnPropertyChanged(nameof(IsFilterGemini));
        OnPropertyChanged(nameof(IsFilterChatGpt));
        OnPropertyChanged(nameof(IsFilterGrok));
    }

    partial void OnSelectedSplitLeftChanged(ProfileCardViewModel? value) =>
        OnPropertyChanged(nameof(CanLaunchSplit));

    partial void OnSelectedSplitRightChanged(ProfileCardViewModel? value) =>
        OnPropertyChanged(nameof(CanLaunchSplit));

    public void NotifyWebView2AvailabilityChanged() =>
        OnPropertyChanged(nameof(CanLaunchSplit));

    public void Reload(IReadOnlyList<AccountProfile> profiles, IReadOnlySet<string> runningProfileIds)
    {
        var previousLeftId = SelectedSplitLeft?.Id;
        var previousRightId = SelectedSplitRight?.Id;

        var cards = profiles
            .Select(p => new ProfileCardViewModel(p, runningProfileIds.Contains(p.Id), profiles.Count))
            .ToList();

        _snapshot = cards;

        AllProfiles.Clear();
        foreach (var card in cards)
            AllProfiles.Add(card);

        TotalAccountCount = cards.Count;
        MuseAccountCount = cards.Count(c => c.ServiceId == ServiceId.Muse);
        GeminiAccountCount = cards.Count(c => c.ServiceId == ServiceId.Gemini);
        ChatGptAccountCount = cards.Count(c => c.ServiceId == ServiceId.ChatGpt);
        GrokAccountCount = cards.Count(c => c.ServiceId == ServiceId.Grok);
        RunningAccountCount = cards.Count(c => c.IsRunning);

        ApplyFilter();

        // Preserve user's Split pair selection if still valid, otherwise default to first Muse + first Gemini (or ChatGPT/Grok).
        var left = cards.FirstOrDefault(c => c.Id.Equals(previousLeftId, StringComparison.OrdinalIgnoreCase))
            ?? cards.FirstOrDefault(c => c.ServiceId == ServiceId.Muse)
            ?? cards.FirstOrDefault();

        var right = cards.FirstOrDefault(c => c.Id.Equals(previousRightId, StringComparison.OrdinalIgnoreCase) &&
                                              (left is null || !c.Id.Equals(left.Id, StringComparison.OrdinalIgnoreCase)))
            ?? cards.FirstOrDefault(c => c.ServiceId == ServiceId.Gemini &&
                                         (left is null || !c.Id.Equals(left.Id, StringComparison.OrdinalIgnoreCase)))
            ?? cards.FirstOrDefault(c => c.ServiceId == ServiceId.ChatGpt &&
                                         (left is null || !c.Id.Equals(left.Id, StringComparison.OrdinalIgnoreCase)))
            ?? cards.FirstOrDefault(c => c.ServiceId == ServiceId.Grok &&
                                         (left is null || !c.Id.Equals(left.Id, StringComparison.OrdinalIgnoreCase)))
            ?? cards.FirstOrDefault(c => left is null || !c.Id.Equals(left.Id, StringComparison.OrdinalIgnoreCase));

        SelectedSplitLeft = left;
        SelectedSplitRight = right;

        OnPropertyChanged(nameof(AllFilterLabel));
        OnPropertyChanged(nameof(MuseFilterLabel));
        OnPropertyChanged(nameof(GeminiFilterLabel));
        OnPropertyChanged(nameof(ChatGptFilterLabel));
        OnPropertyChanged(nameof(GrokFilterLabel));
        OnPropertyChanged(nameof(SummaryDisplay));
        OnPropertyChanged(nameof(HasRunningWorkspaces));
        OnPropertyChanged(nameof(CanLaunchSplit));
    }

    private void ApplyFilter()
    {
        FilteredProfiles.Clear();
        foreach (var card in _snapshot)
        {
            var include = FilterMode switch
            {
                ProfileFilterMode.Muse => card.ServiceId == ServiceId.Muse,
                ProfileFilterMode.Gemini => card.ServiceId == ServiceId.Gemini,
                ProfileFilterMode.ChatGpt => card.ServiceId == ServiceId.ChatGpt,
                ProfileFilterMode.Grok => card.ServiceId == ServiceId.Grok,
                _ => true
            };

            if (include)
                FilteredProfiles.Add(card);
        }

        OnPropertyChanged(nameof(HasNoFilteredProfiles));
    }
}
