using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using Plugin.Fingerprint;
using LinkUp.Services;
using LinkUp.Services.Abstractions;
using LinkUp.Database;
using LinkUp.ViewModels.Auth;
using LinkUp.ViewModels.Chat;
using LinkUp.ViewModels.Call;
using LinkUp.ViewModels.Group;
using LinkUp.ViewModels.Settings;
using LinkUp.Pages.Auth;
using LinkUp.Pages.Main;
using LinkUp.Pages.Call;
using LinkUp.Pages.Group;
using LinkUp.Pages.Settings;

namespace LinkUp
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .UseMauiCommunityToolkit()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            // Biometric plugin — SetCurrentActivityResolver is Android-only
#if ANDROID
            CrossFingerprint.SetCurrentActivityResolver(
                () => Platform.CurrentActivity);
#endif

            // Core services
            builder.Services.AddSingleton<ISecureStorageService, SecureStorageService>();
            builder.Services.AddSingleton<IApiClient, ApiClient>();
            builder.Services.AddSingleton<IAuthService, AuthService>();
            builder.Services.AddSingleton<LocalDatabase>();
            builder.Services.AddSingleton<SignalProtocolService>();
            builder.Services.AddSingleton<DeviceRegistrationService>();
            builder.Services.AddSingleton<WebSocketService>();
            builder.Services.AddSingleton<Database.Repositories.MessageRepository>();
            builder.Services.AddSingleton<MessagingService>();
            builder.Services.AddSingleton<MediaEncryptionService>();
            builder.Services.AddSingleton<AudioRecorderService>();
            builder.Services.AddSingleton<CallService>();
            builder.Services.AddSingleton<BiometricService>();

            // ViewModels (transient — each page gets a fresh instance)
            builder.Services.AddTransient<PhoneEntryViewModel>();
            builder.Services.AddTransient<VerificationViewModel>();
            builder.Services.AddTransient<ConversationListViewModel>();
            builder.Services.AddTransient<ChatViewModel>();
            builder.Services.AddTransient<VoiceCallViewModel>();
            builder.Services.AddTransient<VideoCallViewModel>();
            builder.Services.AddTransient<GroupListViewModel>();
            builder.Services.AddTransient<CreateGroupViewModel>();
            builder.Services.AddTransient<GroupChatViewModel>();
            builder.Services.AddTransient<YouViewModel>();
            builder.Services.AddTransient<WallpaperPickerViewModel>();
            builder.Services.AddTransient<StorageDataViewModel>();

            // Pages
            builder.Services.AddTransient<PhoneEntryPage>();
            builder.Services.AddTransient<VerificationPage>();
            builder.Services.AddTransient<ConversationListPage>();
            builder.Services.AddTransient<ChatPage>();
            builder.Services.AddTransient<VoiceCallPage>();
            builder.Services.AddTransient<VideoCallPage>();
            builder.Services.AddTransient<YouPage>();
            builder.Services.AddTransient<LinkedDevicesPage>();
            builder.Services.AddTransient<LinkDevicePage>();
            builder.Services.AddTransient<GroupListPage>();
            builder.Services.AddTransient<CreateGroupPage>();
            builder.Services.AddTransient<GroupChatPage>();
            builder.Services.AddTransient<WallpaperPickerPage>();
            builder.Services.AddTransient<StorageDataPage>();

            // HTTP client
            builder.Services.AddHttpClient("linkup", client =>
            {
                client.BaseAddress = new Uri(Constants.ApiBaseUrl);
                client.DefaultRequestHeaders.Add("Accept", "application/json");
                client.Timeout = TimeSpan.FromSeconds(30);
            });

#if DEBUG
            builder.Logging.AddDebug();
#endif

            return builder.Build();
        }
    }
}
