using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Chat
{
    public partial class GlobalSearchViewModel : ObservableObject
    {
        private readonly IApiClient _apiClient;
        private CancellationTokenSource? _debounce;

        [ObservableProperty]
        public partial string Query { get; set; } = string.Empty;

        [ObservableProperty]
        public partial ObservableCollection<SearchResultItem> Results { get; set; } = new();

        [ObservableProperty]
        public partial string EmptyMessage { get; set; } = "Search for contacts, groups, or channels";

        public GlobalSearchViewModel(IApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        partial void OnQueryChanged(string value)
        {
            _debounce?.Cancel();
            _debounce = new CancellationTokenSource();
            var token = _debounce.Token;
            Task.Delay(300, token).ContinueWith(
                t => { if (!t.IsCanceled) MainThread.BeginInvokeOnMainThread(() => _ = SearchAsync(value)); },
                TaskScheduler.Default);
        }

        private async Task SearchAsync(string q)
        {
            if (string.IsNullOrWhiteSpace(q))
            {
                Results.Clear();
                EmptyMessage = "Search for contacts, groups, or channels";
                return;
            }

            try
            {
                var encodedQ = Uri.EscapeDataString(q);
                var (contacts, groups, channels) = await (
                    _apiClient.GetDataAsync<ContactsResult>($"/api/search/contacts?q={encodedQ}"),
                    _apiClient.GetDataAsync<GroupsResult>($"/api/search/groups?q={encodedQ}"),
                    _apiClient.GetDataAsync<ChannelsResult>($"/api/search/channels?q={encodedQ}")
                ).WhenAll();

                var items = new List<SearchResultItem>();

                if (contacts?.Results?.Count > 0)
                {
                    items.Add(new SearchResultItem { IsSectionHeader = true, SectionHeader = "CONTACTS" });
                    items.AddRange(contacts.Results.Select(c => new SearchResultItem
                    {
                        Id = c.Id,
                        Name = c.DisplayName,
                        Subtitle = c.PhoneNumber,
                        Type = "contact",
                    }));
                }

                if (groups?.Results?.Count > 0)
                {
                    items.Add(new SearchResultItem { IsSectionHeader = true, SectionHeader = "GROUPS" });
                    items.AddRange(groups.Results.Select(g => new SearchResultItem
                    {
                        Id = g.Id,
                        Name = g.Name,
                        Subtitle = $"{g.MemberCount} members",
                        Type = "group",
                    }));
                }

                if (channels?.Results?.Count > 0)
                {
                    items.Add(new SearchResultItem { IsSectionHeader = true, SectionHeader = "CHANNELS" });
                    items.AddRange(channels.Results.Select(ch => new SearchResultItem
                    {
                        Id = ch.Id,
                        Name = ch.Name,
                        Subtitle = $"{ch.FollowerCount} followers",
                        Type = "channel",
                    }));
                }

                Results = new ObservableCollection<SearchResultItem>(items);
                if (items.Count == 0) EmptyMessage = "No results found";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Search] Error: {ex.Message}");
                EmptyMessage = "Search failed. Try again.";
            }
        }

        private class ContactsResult
        {
            public List<ContactDto> Results { get; set; } = new();
        }
        private class ContactDto
        {
            public string Id { get; set; } = string.Empty;
            public string DisplayName { get; set; } = string.Empty;
            public string? PhoneNumber { get; set; }
        }
        private class GroupsResult
        {
            public List<GroupDto> Results { get; set; } = new();
        }
        private class GroupDto
        {
            public string Id { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
            public int MemberCount { get; set; }
        }
        private class ChannelsResult
        {
            public List<ChannelDto> Results { get; set; } = new();
        }
        private class ChannelDto
        {
            public string Id { get; set; } = string.Empty;
            public string Name { get; set; } = string.Empty;
            public int FollowerCount { get; set; }
        }
    }

    // Extension to run three tasks in parallel
    public static class TaskExtensions
    {
        public static async Task<(T1, T2, T3)> WhenAll<T1, T2, T3>(
            this (Task<T1?>, Task<T2?>, Task<T3?>) tasks)
        {
            await Task.WhenAll(tasks.Item1, tasks.Item2, tasks.Item3);
            return (tasks.Item1.Result!, tasks.Item2.Result!, tasks.Item3.Result!);
        }
    }

    public partial class SearchResultItem : ObservableObject
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Subtitle { get; set; }
        public string Type { get; set; } = string.Empty;
        public bool IsSectionHeader { get; set; }
        public string SectionHeader { get; set; } = string.Empty;
    }
}
