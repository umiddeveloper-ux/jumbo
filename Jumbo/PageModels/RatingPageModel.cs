using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Jumbo.ApiClient;
using Jumbo.Controls;
using Jumbo.Services;
using Jumbo.Shared.Dtos;
using Jumbo.Utilities;
using System.Collections.ObjectModel;

namespace Jumbo.PageModels;

/// <summary>
/// One player of the list: the place, the avatar (the frame of the book the player is in, the star of the version), the name (or "Hidden player"),
/// the team and the words of the period. The first three stand on the podium, the others are rows. The same data as the website's rating.
/// </summary>
public class RatingRow
{
    public int Rank { get; init; }
    public string PlaceText { get; init; } = string.Empty;
    public string? AvatarSvg { get; init; }
    public string Initial { get; init; } = string.Empty;
    public bool HasName { get; init; }                     // false: the player hides the name (an elephant instead of the avatar)
    public bool IsHidden => !HasName;
    public string Name { get; init; } = string.Empty;
    public string Team { get; init; } = string.Empty;
    public bool HasTeam => Team.Length > 0;
    public string PointsText { get; init; } = string.Empty;
    public string PointsNumber { get; init; } = string.Empty;
    public string WordsLabel { get; init; } = string.Empty;
    public bool IsMe { get; init; }
    public int Book { get; init; }
    public string? Plan { get; init; }
    public string? FrameKey { get; init; }
    public string? BadgeSvg { get; init; }
    public bool HasBadge => !string.IsNullOrEmpty(BadgeSvg);

    // the podium: the medal (1..3), the size of the avatar and the height of the step
    public int Medal => Rank is >= 1 and <= 3 ? Rank : 3;
    public bool IsFirst { get; init; }
    public double AvatarSize { get; init; } = 72;
    public double StepHeight { get; init; } = 44;
    public Color MedalColor => Medal switch { 1 => Color.FromArgb("#F2C94C"), 2 => Color.FromArgb("#C0C7D1"), _ => Color.FromArgb("#CD7F32") };
    // the number on the step: dark on gold and silver (white would melt into them), white on bronze
    public Color StepTextColor => Medal switch { 1 => Color.FromArgb("#5C4300"), 2 => Color.FromArgb("#39424F"), _ => Colors.White };
    public string HintText { get; init; } = string.Empty;
}

/// <summary>
/// The rating page of the app (the same list as the website's /rating): the period (week / all the time) and the scope (team, school,
/// region, the whole country); a podium for the first three, rows with framed avatars below, the own place pinned under the list when it is
/// outside the shown ones. Opened from the card at the end of the home page; "back" returns to the home page.
/// </summary>
public partial class RatingPageModel : ObservableObject
{
    private readonly LpApiClient _apiClient;
    private readonly ModalErrorHandler _errorHandler;
    private RatingDto? _data;
    private bool _started;

    [ObservableProperty] private string _scope = "all";
    [ObservableProperty] private string _period = "week";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _isRefreshing;
    [ObservableProperty] private string _meText = string.Empty;
    [ObservableProperty] private string _meSubText = string.Empty;
    [ObservableProperty] private string _emptyText = string.Empty;
    [ObservableProperty] private bool _showEmpty;
    [ObservableProperty] private bool _showMissing;
    [ObservableProperty] private bool _showList;
    [ObservableProperty] private bool _showPodium;
    [ObservableProperty] private bool _showPinned;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasPodiumLeft))] private RatingRow? _podiumLeft;           // the 2nd place
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasPodiumCenter))] private RatingRow? _podiumCenter;       // the 1st place
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasPodiumRight))] private RatingRow? _podiumRight;         // the 3rd place
    public bool HasPodiumLeft => PodiumLeft is not null;
    public bool HasPodiumCenter => PodiumCenter is not null;
    public bool HasPodiumRight => PodiumRight is not null;
    [ObservableProperty] private RatingRow? _pinned;           // the player's own place when it is below the shown ones

    public ObservableCollection<RatingRow> Rows { get; } = [];
    public IList<ChipItem> Scopes { get; private set; } = [];

    // the name of the chosen scope (shown in the list at the right of the period icons)
    public string ScopeText => Scopes.FirstOrDefault(s => s.Key == Scope)?.Text ?? string.Empty;

    public RatingPageModel(LpApiClient apiClient, ModalErrorHandler errorHandler)
    {
        _apiClient = apiClient;
        _errorHandler = errorHandler;
        BuildChips();
        LocalizationManager.Instance.PropertyChanged += (_, _) => MainThread.BeginInvokeOnMainThread(() => { BuildChips(); Rebuild(); });
    }

    private static string T(string key) => LocalizationManager.Get(key);

    private void BuildChips()
    {
        Scopes = [new ChipItem("team", T("Rating_ScopeTeam")), new ChipItem("school", T("Rating_ScopeSchool")),
                  new ChipItem("region", T("Rating_ScopeRegion")), new ChipItem("all", T("Rating_ScopeAll"))];
        OnPropertyChanged(nameof(Scopes));
        OnPropertyChanged(nameof(ScopeText));
    }

    // The scope is one list (the website's select box): a tap opens the names, the choice loads that ranking.
    [RelayCommand]
    private async Task ChooseScope()
    {
        string? picked = await Shell.Current.DisplayActionSheetAsync(T("Rating_ScopeLabel"), T("Common_Cancel"), null, Scopes.Select(s => s.Text).ToArray());
        var item = Scopes.FirstOrDefault(s => s.Text == picked);
        if (item is not null) Scope = item.Key;
    }

    partial void OnScopeChanged(string value) { OnPropertyChanged(nameof(ScopeText)); if (_started) _ = LoadAsync(); }
    partial void OnPeriodChanged(string value) { if (_started) _ = LoadAsync(); }

    [RelayCommand]
    private async Task Appearing()
    {
        if (_started) return;
        // Start from the most personal scope the learner filled in (the same order as the website).
        try
        {
            var me = await _apiClient.GetCurrentUserAsync();
            Scope = !string.IsNullOrWhiteSpace(me?.Team) ? "team"
                  : !string.IsNullOrWhiteSpace(me?.School) ? "school"
                  : !string.IsNullOrWhiteSpace(me?.Region) ? "region" : "all";
        }
        catch { Scope = "all"; }
#if DEBUG
        // Screenshots: JUMBO_RATING=all,region (period,scope) opens that list straight away.
        if (Environment.GetEnvironmentVariable("JUMBO_RATING") is { Length: > 0 } dbg && dbg.Split(',') is { Length: 2 } parts) { Period = parts[0]; Scope = parts[1]; }
#endif
        _started = true;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task Refresh()
    {
        await LoadAsync();
        IsRefreshing = false;
    }

    [RelayCommand]
    private async Task OpenProfile() => await Shell.Current.GoToAsync("//settings");

    private async Task LoadAsync()
    {
        IsBusy = true;
        try { _data = await _apiClient.GetRatingAsync(Scope, Period); }
        catch (Exception ex) { _data = null; _errorHandler.HandleError(ex); }
        finally { IsBusy = false; }
        Rebuild();
    }

    // "Book 3 · A1" for a screen reader (and the version where it is known)
    private static string Hint(RatingEntryDto e) =>
        e.CurrentBook > 0 ? LocalizationManager.Format("Common_BookLabel", e.CurrentBook) + " · " + Jumbo.Shared.LanguageLevels.ForBook(e.CurrentBook) : string.Empty;

    private RatingRow ToRow(RatingEntryDto e, bool podium = false, int position = 0)
    {
        var name = string.IsNullOrWhiteSpace(e.Name) ? T("Rating_Hidden") : e.Name!;
        return new RatingRow
        {
            Rank = e.Rank,
            PlaceText = e.Rank == 0 ? "–" : e.Rank.ToString(),
            AvatarSvg = e.AvatarSvg,
            Initial = string.IsNullOrWhiteSpace(e.Name) ? "?" : e.Name![..1].ToUpperInvariant(),
            HasName = !string.IsNullOrWhiteSpace(e.Name),
            Name = name,
            Team = e.Team ?? string.Empty,
            PointsText = LocalizationManager.Format("Rating_Points", e.Words),
            PointsNumber = e.Words.ToString("N0"),
            WordsLabel = T("Rating_Words"),
            IsMe = e.IsMe,
            Book = e.FrameBook,          // the frame of the avatar: the last book award earned (0 = none)
            Plan = e.Plan,
            FrameKey = e.FrameKey,
            BadgeSvg = e.BadgeSvg,
            IsFirst = podium && position == 0,
            AvatarSize = podium ? (position == 0 ? 92 : 72) : 44,
            StepHeight = podium ? (position == 0 ? 78 : position == 1 ? 58 : 44) : 0,
            HintText = Hint(e),
        };
    }

    private void Rebuild()
    {
        Rows.Clear();
        ShowMissing = ShowEmpty = ShowList = ShowPodium = ShowPinned = false;
        PodiumLeft = PodiumCenter = PodiumRight = Pinned = null;
        MeText = MeSubText = string.Empty;
        if (!_started) return;
        if (_data is null || _data.Missing)
        {
            ShowMissing = true;
            EmptyText = T(Scope switch { "team" => "Rating_MissingTeam", "school" => "Rating_MissingSchool", _ => "Rating_MissingRegion" });
            return;
        }
        if (_data.Me is { } me)
        {
            MeText = LocalizationManager.Format("Rating_MyPlace", me.Rank);
            MeSubText = LocalizationManager.Format("Rating_Points", me.Words);
        }
        else MeText = T("Rating_NoPlace");

        if (_data.Entries.Count == 0)
        {
            ShowEmpty = true;
            EmptyText = T("Rating_Empty");
            return;
        }

        // the first three on the podium (one or two entries work too: the podium just has fewer places); the others are rows
        var top = _data.Entries.Take(3).ToList();
        var first = ToRow(top[0], podium: true, position: 0);
        var second = top.Count > 1 ? ToRow(top[1], podium: true, position: 1) : null;
        var third = top.Count > 2 ? ToRow(top[2], podium: true, position: 2) : null;
        PodiumCenter = first;
        PodiumLeft = second;
        PodiumRight = third;
        ShowPodium = true;

        foreach (var e in _data.Entries.Skip(3)) Rows.Add(ToRow(e));
        ShowList = Rows.Count > 0;

        // the player is outside the shown ones: the own place stays under the list after a gap
        if (_data.Me is { } mine && !_data.Entries.Any(e => e.IsMe))
        {
            Pinned = ToRow(mine);
            ShowPinned = true;
        }
    }
}
