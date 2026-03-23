using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Settings
{
    public partial class YouViewModel : ObservableObject
    {
        private readonly IAuthService _authService;
        private readonly ISecureStorageService _secureStorage;
        private readonly IApiClient _apiClient;
        private readonly BiometricService _biometric;

        [ObservableProperty]
        public partial string DisplayName { get; set; }

        [ObservableProperty]
        public partial string PhoneNumber { get; set; }

        [ObservableProperty]
        public partial string Initials { get; set; }

        [ObservableProperty]
        public partial string? AvatarUrl { get; set; }

        [ObservableProperty]
        public partial bool HasAvatar { get; set; }

        [ObservableProperty]
        public partial bool IsAppLockEnabled { get; set; }

        [ObservableProperty]
        public partial bool IsReadReceiptsEnabled { get; set; }

        [ObservableProperty]
        public partial bool IsMessagePreviewEnabled { get; set; }

        [ObservableProperty]
        public partial bool IsMessageNotificationsEnabled { get; set; }

        [ObservableProperty]
        public partial bool IsGroupNotificationsEnabled { get; set; }

        [ObservableProperty]
        public partial string CurrentTheme { get; set; }

        [ObservableProperty]
        public partial string About { get; set; } = "Hey there! I am using LinkUp.";

        [ObservableProperty]
        public partial string LastSeenVisibility { get; set; } = "Everyone";

        [ObservableProperty]
        public partial string ProfilePhotoVisibility { get; set; } = "Everyone";

        // Guard to avoid re-entrancy in OnIsAppLockEnabledChanged
        private bool _appLockChanging;

        public YouViewModel(IAuthService authService, ISecureStorageService secureStorage, IApiClient apiClient, BiometricService biometric)
        {
            _authService = authService;
            _secureStorage = secureStorage;
            _apiClient = apiClient;
            _biometric = biometric;
            DisplayName = string.Empty;
            PhoneNumber = string.Empty;
            Initials = "?";
            CurrentTheme = "system";
        }

        [RelayCommand]
        private async Task LoadProfileAsync()
        {
            var name = await _secureStorage.GetAsync(Constants.AuthDisplayName);
            var phone = await _secureStorage.GetAsync(Constants.AuthPhone);
            var avatarUrl = await _secureStorage.GetAsync(Constants.AuthAvatarUrl);

            DisplayName = name ?? string.Empty;
            PhoneNumber = phone ?? string.Empty;
            Initials = ComputeInitials(DisplayName);

            if (!string.IsNullOrEmpty(avatarUrl))
            {
                AvatarUrl = avatarUrl;
                HasAvatar = true;
            }

            _appLockChanging = true;
            IsAppLockEnabled = Preferences.Default.Get(Constants.PrefAppLock, true);
            _appLockChanging = false;

            IsReadReceiptsEnabled = Preferences.Default.Get(Constants.PrefReadReceipts, true);
            IsMessagePreviewEnabled = Preferences.Default.Get(Constants.PrefMessagePreview, true);
            IsMessageNotificationsEnabled = Preferences.Default.Get(Constants.PrefNotifMessages, true);
            IsGroupNotificationsEnabled = Preferences.Default.Get(Constants.PrefNotifGroups, true);

            var savedTheme = Preferences.Default.Get(Constants.PrefTheme, "system");
            CurrentTheme = savedTheme switch
            {
                "light" => "Light",
                "dark"  => "Dark",
                _       => "System Default",
            };
        }

        [RelayCommand]
        private async Task ChangeAvatarAsync()
        {
            var action = await Shell.Current.DisplayActionSheetAsync(
                "Change Profile Photo", "Cancel", null,
                "Camera", "Photo Library", "Choose File");

            if (action is null or "Cancel") return;

            FileResult? fileResult = action switch
            {
                "Camera"        => await MediaPicker.Default.CapturePhotoAsync(),
                "Photo Library" => (await MediaPicker.Default.PickPhotosAsync()).FirstOrDefault(),
                _               => await PickFileAsync(),
            };

            if (fileResult is null) return;

            using var stream = await fileResult.OpenReadAsync();
            if (stream.Length > Constants.MaxMediaBytes)
            {
                await Shell.Current.DisplayAlertAsync("File Too Large",
                    "Maximum file size is 100 MB. Please choose a smaller file.", "OK");
                return;
            }

            try
            {
                // Get presigned upload URL
                var uploadResponse = await _apiClient.PostAsync<UploadUrlResponse>(
                    "/api/media/upload-url",
                    new { mimeType = fileResult.ContentType ?? "image/jpeg", fileSize = stream.Length });

                if (uploadResponse?.Data is null) return;
                var uploadData = uploadResponse.Data;

                // Upload bytes via presigned PUT URL
                using var httpClient = new HttpClient();
                var content = new StreamContent(stream);
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                    fileResult.ContentType ?? "image/jpeg");
                var putResponse = await httpClient.PutAsync(uploadData.UploadUrl, content);
                if (!putResponse.IsSuccessStatusCode) return;

                // Store mediaId as avatarUrl on server
                await _apiClient.PutAsync<object>("/api/users/me", new { avatarUrl = uploadData.MediaId });

                // Fetch the download URL to display locally
                var downloadResponse = await _apiClient.GetAsync<DownloadUrlResponse>(
                    $"/api/media/download-url/{uploadData.MediaId}");

                var finalUrl = downloadResponse?.Data?.DownloadUrl ?? uploadData.MediaId;
                await _secureStorage.SetAsync(Constants.AuthAvatarUrl, finalUrl);
                AvatarUrl = finalUrl;
                HasAvatar = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Avatar] Upload failed: {ex.Message}");
                await Shell.Current.DisplayAlertAsync("Upload Failed",
                    "Could not upload photo. Please try again.", "OK");
            }
        }

        [RelayCommand]
        private async Task EditDisplayNameAsync()
        {
            var current = DisplayName;
            var newName = await Shell.Current.DisplayPromptAsync(
                "Edit Name",
                "Enter your display name",
                initialValue: current,
                maxLength: 50,
                keyboard: Keyboard.Text);

            if (string.IsNullOrWhiteSpace(newName) || newName == current)
                return;

            await _secureStorage.SetAsync(Constants.AuthDisplayName, newName.Trim());

            try
            {
                await _apiClient.PutAsync<object>("/api/users/me", new { displayName = newName.Trim() });
            }
            catch
            {
                // Best-effort — local update still applied
            }

            DisplayName = newName.Trim();
            Initials = ComputeInitials(DisplayName);
        }

        [RelayCommand]
        private async Task PickThemeAsync()
        {
            var choice = await Shell.Current.DisplayActionSheetAsync(
                "Theme", "Cancel", null, "Light", "Dark", "System Default");
            if (choice is null or "Cancel") return;

            Application.Current!.UserAppTheme = choice switch
            {
                "Light" => AppTheme.Light,
                "Dark"  => AppTheme.Dark,
                _       => AppTheme.Unspecified,
            };

            var prefValue = choice.ToLower().Replace(" default", "");
            Preferences.Default.Set(Constants.PrefTheme, prefValue);
            CurrentTheme = choice;
        }

        [RelayCommand]
        private async Task GoToWallpaperPickerAsync()
        {
            await Shell.Current.GoToAsync("WallpaperPicker");
        }

        [RelayCommand]
        private async Task GoToStorageDataAsync()
        {
            await Shell.Current.GoToAsync("StorageData");
        }

        [RelayCommand]
        private async Task GoToLinkedDevicesAsync()
        {
            await Shell.Current.GoToAsync("LinkedDevices");
        }

        [RelayCommand]
        private async Task LogoutAsync()
        {
            var confirm = await Shell.Current.DisplayAlertAsync(
                "Log Out",
                "Are you sure you want to log out?",
                "Log Out", "Cancel");

            if (!confirm) return;

            await _authService.LogoutAsync();

            if (Shell.Current is AppShell shell)
                shell.ShowAuthFlow();
        }

        [RelayCommand]
        private async Task LogoutAllAsync()
        {
            var confirm = await Shell.Current.DisplayAlertAsync(
                "Log Out All Devices",
                "This will end all active sessions on all devices. Continue?",
                "Log Out All", "Cancel");

            if (!confirm) return;

            await _authService.LogoutAllDevicesAsync();

            if (Shell.Current is AppShell shell)
                shell.ShowAuthFlow();
        }

        partial void OnIsAppLockEnabledChanged(bool value)
        {
            if (_appLockChanging) return;

            if (!value)
            {
                // Require re-authentication before disabling app lock
                MainThread.BeginInvokeOnMainThread(async () =>
                {
                    bool ok = await _biometric.AuthenticateAsync("Confirm to disable App Lock");
                    if (!ok)
                    {
                        _appLockChanging = true;
                        IsAppLockEnabled = true; // revert
                        _appLockChanging = false;
                        return;
                    }
                    Preferences.Default.Set(Constants.PrefAppLock, false);
                });
                return;
            }

            Preferences.Default.Set(Constants.PrefAppLock, true);
        }

        partial void OnIsReadReceiptsEnabledChanged(bool value) =>
            Preferences.Default.Set(Constants.PrefReadReceipts, value);

        partial void OnIsMessagePreviewEnabledChanged(bool value) =>
            Preferences.Default.Set(Constants.PrefMessagePreview, value);

        partial void OnIsMessageNotificationsEnabledChanged(bool value) =>
            Preferences.Default.Set(Constants.PrefNotifMessages, value);

        partial void OnIsGroupNotificationsEnabledChanged(bool value) =>
            Preferences.Default.Set(Constants.PrefNotifGroups, value);

        private static async Task<FileResult?> PickFileAsync()
        {
            var options = new PickOptions
            {
                PickerTitle = "Select a file",
                FileTypes = FilePickerFileType.Images,
            };
            return await FilePicker.PickAsync(options);
        }

        private static string ComputeInitials(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "?";

            var words = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length >= 2)
                return $"{char.ToUpper(words[0][0])}{char.ToUpper(words[^1][0])}";

            return name.Length >= 2
                ? $"{char.ToUpper(name[0])}{char.ToUpper(name[1])}"
                : char.ToUpper(name[0]).ToString();
        }

        [RelayCommand]
        private async Task EditAboutAsync()
        {
            var newAbout = await Shell.Current.CurrentPage.DisplayPromptAsync(
                "About", "What's on your mind?", initialValue: About, maxLength: 139);
            if (newAbout == null) return;
            About = newAbout;
            try
            {
                await _apiClient.PutAsync<object>("/api/users/me/about", new { about = newAbout });
            }
            catch { }
        }

        [RelayCommand]
        private async Task SetLastSeenVisibilityAsync()
        {
            var choice = await Shell.Current.CurrentPage.DisplayActionSheet(
                "Last Seen & Online", "Cancel", null, "Everyone", "My Contacts", "Nobody");
            if (choice == null || choice == "Cancel") return;
            LastSeenVisibility = choice;
            var code = choice == "Nobody" ? "NOBODY" : choice == "My Contacts" ? "CONTACTS" : "EVERYONE";
            try { await _apiClient.PutAsync<object>("/api/users/me/privacy", new { lastSeenVisibility = code }); } catch { }
        }

        [RelayCommand]
        private async Task SetProfilePhotoVisibilityAsync()
        {
            var choice = await Shell.Current.CurrentPage.DisplayActionSheet(
                "Profile Photo", "Cancel", null, "Everyone", "My Contacts", "Nobody");
            if (choice == null || choice == "Cancel") return;
            ProfilePhotoVisibility = choice;
            var code = choice == "Nobody" ? "NOBODY" : choice == "My Contacts" ? "CONTACTS" : "EVERYONE";
            try { await _apiClient.PutAsync<object>("/api/users/me/privacy", new { profilePhotoVisibility = code }); } catch { }
        }

        [RelayCommand]
        private async Task GoToTwoStepAsync()
        {
            await Shell.Current.GoToAsync("TwoStep");
        }

        [RelayCommand]
        private async Task GoToPrivacySettingsAsync()
        {
            await Shell.Current.GoToAsync("PrivacySettings");
        }

        [RelayCommand]
        private async Task GoToChatBackupAsync()
        {
            await Shell.Current.GoToAsync("ChatBackup");
        }

        [RelayCommand]
        private async Task GoToQrCodeProfileAsync()
        {
            await Shell.Current.GoToAsync("QrCodeProfile");
        }

        [RelayCommand]
        private async Task GoToAccountInfoAsync()
        {
            await Shell.Current.GoToAsync("AccountInfo");
        }

        [RelayCommand]
        private async Task GoToDeleteAccountAsync()
        {
            await Shell.Current.GoToAsync("DeleteAccount");
        }

        // DTOs for API responses
        private record UploadUrlResponse(string UploadUrl, string MediaId);
        private record DownloadUrlResponse(string DownloadUrl);
    }
}
