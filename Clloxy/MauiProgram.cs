using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using Plugin.Fingerprint;
using Clloxy.Services;
using LinkUp.Services;
using LinkUp.Services.Abstractions;
using LinkUp.Database;
using LinkUp.ViewModels.Auth;
using LinkUp.ViewModels.Chat;
using LinkUp.ViewModels.Call;
using LinkUp.ViewModels.Group;
using LinkUp.ViewModels.Settings;
using LinkUp.ViewModels.Status;
using LinkUp.ViewModels.Channel;
using LinkUp.Pages.Auth;
using LinkUp.Pages.Main;
using LinkUp.Pages.Call;
using LinkUp.Pages.Group;
using LinkUp.Pages.Settings;
using LinkUp.Pages.Status;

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
            builder.Services.AddSingleton<ChatLockService>();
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
            builder.Services.AddSingleton<LiveLocationService>();
            builder.Services.AddSingleton<ContactSyncService>();
            builder.Services.AddSingleton<AudioPlayerService>(); // needs MediaEncryptionService (auto-resolved)
            builder.Services.AddSingleton<InAppNotificationService>();
            builder.Services.AddSingleton<ITranslationService, TranslationService>();
            builder.Services.AddSingleton<ITranscriptionService, TranscriptionService>();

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
            builder.Services.AddTransient<ForwardPickerViewModel>();
            builder.Services.AddTransient<StarredMessagesViewModel>();
            builder.Services.AddTransient<StatusFeedViewModel>();
            builder.Services.AddTransient<StatusComposeViewModel>();
            builder.Services.AddTransient<StatusViewerViewModel>();
            builder.Services.AddTransient<ContactProfileViewModel>();
            builder.Services.AddTransient<CallsViewModel>();
            builder.Services.AddTransient<GroupInfoViewModel>();
            builder.Services.AddTransient<CreatePollViewModel>();
            builder.Services.AddTransient<TwoStepViewModel>();
            builder.Services.AddTransient<BroadcastListViewModel>();

            // Phase 5 — Search
            builder.Services.AddTransient<GlobalSearchViewModel>();

            // Phase 7 — Sticker picker
            builder.Services.AddTransient<StickerPickerViewModel>();

            // Phase 8 — Channels & Communities
            builder.Services.AddTransient<ChannelListViewModel>();
            builder.Services.AddTransient<ChannelViewModel>();
            builder.Services.AddTransient<CreateChannelViewModel>();
            builder.Services.AddTransient<CommunityListViewModel>();
            builder.Services.AddTransient<CommunityInfoViewModel>();
            builder.Services.AddTransient<CreateCommunityViewModel>();

            // Phase 9 — Group calls
            builder.Services.AddTransient<GroupCallViewModel>();

            // Phase 10 — Privacy & notifications
            builder.Services.AddTransient<PrivacySettingsViewModel>();
            builder.Services.AddTransient<GlobalNotificationsViewModel>();
            builder.Services.AddTransient<DisappearingMessagesViewModel>();

            // Phase 5 — Linked devices
            builder.Services.AddTransient<LinkedDevicesViewModel>();

            // Phase 6 + 13 — Backup & QR (ChatBackupViewModel needs LocalDatabase)
            builder.Services.AddTransient<ChatBackupViewModel>();
            builder.Services.AddTransient<QrCodeProfileViewModel>();

            // Sprint 1 — Message info (no VM needed)
            // Sprint 2 — New chat
            builder.Services.AddTransient<NewChatViewModel>();
            // Sprint 3 — Media viewer
            builder.Services.AddTransient<MediaViewerViewModel>();
            // Sprint 6 — In-chat search
            builder.Services.AddTransient<InChatSearchViewModel>();
            // Sprint 8 — Live location viewer
            builder.Services.AddTransient<LiveLocationViewerViewModel>();
            // Sprint 9 — Account management
            builder.Services.AddTransient<DeleteAccountViewModel>();
            builder.Services.AddTransient<AccountInfoViewModel>();
            builder.Services.AddTransient<ChangePhoneViewModel>();
            // Sprint 10 — Safety number
            builder.Services.AddTransient<SafetyNumberViewModel>();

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
            builder.Services.AddTransient<ForwardPickerPage>();
            builder.Services.AddTransient<StarredMessagesPage>();
            builder.Services.AddTransient<ContactProfilePage>();
            builder.Services.AddTransient<BroadcastListPage>();
            builder.Services.AddTransient<StatusFeedPage>();
            builder.Services.AddTransient<StatusComposePage>();
            builder.Services.AddTransient<StatusViewerPage>();
            builder.Services.AddTransient<CallsPage>();
            builder.Services.AddTransient<GroupInfoPage>();
            builder.Services.AddTransient<CreatePollPage>();
            builder.Services.AddTransient<TwoStepPage>();

            // Phase 5 — Search
            builder.Services.AddTransient<GlobalSearchPage>();

            // Phase 7 — Sticker picker
            builder.Services.AddTransient<StickerPickerPage>();

            // Phase 8 — Channels & Communities
            builder.Services.AddTransient<ChannelListPage>();
            builder.Services.AddTransient<ChannelPage>();
            builder.Services.AddTransient<CreateChannelPage>();
            builder.Services.AddTransient<Pages.Group.CommunityListPage>();
            builder.Services.AddTransient<Pages.Group.CommunityInfoPage>();
            builder.Services.AddTransient<Pages.Group.CreateCommunityPage>();

            // Phase 9 — Group calls
            builder.Services.AddTransient<Pages.Call.GroupCallPage>();

            // Phase 10 — Privacy & notifications
            builder.Services.AddTransient<PrivacySettingsPage>();
            builder.Services.AddTransient<GlobalNotificationsPage>();
            builder.Services.AddTransient<DisappearingMessagesPage>();

            // Phase 13 & 14 — Backup & QR
            builder.Services.AddTransient<ChatBackupPage>();
            builder.Services.AddTransient<QrCodeProfilePage>();

            // Sprint 1 — Message info
            builder.Services.AddTransient<Pages.Main.MessageInfoPage>();
            // Sprint 2 — New chat
            builder.Services.AddTransient<Pages.Main.NewChatPage>();
            // Sprint 3 — Media viewer
            builder.Services.AddTransient<Pages.Main.MediaViewerPage>();
            // Sprint 6 — In-chat search
            builder.Services.AddTransient<Pages.Main.InChatSearchPage>();
            // Sprint 8 — Live location viewer
            builder.Services.AddTransient<Pages.Main.LiveLocationViewerPage>();
            // Sprint 9 — Account management
            builder.Services.AddTransient<Pages.Settings.DeleteAccountPage>();
            builder.Services.AddTransient<Pages.Settings.AccountInfoPage>();
            builder.Services.AddTransient<Pages.Settings.ChangePhonePage>();
            // Sprint 10 — Safety number
            builder.Services.AddTransient<Pages.Main.SafetyNumberPage>();
            // Sprint Z — Onboarding
            builder.Services.AddTransient<Pages.Auth.OnboardingPage>();

            // Updates tab (Status + Channels combined)
            builder.Services.AddTransient<Clloxy.ViewModels.Chat.UpdatesViewModel>();
            builder.Services.AddTransient<Clloxy.Pages.Main.UpdatesPage>();

            // Task 10.1 — Business Catalog
            builder.Services.AddTransient<ViewModels.Business.BusinessCatalogViewModel>();
            builder.Services.AddTransient<Pages.Business.BusinessCatalogPage>();

            // Phase 11 — WhatsApp feature parity (ViewModels)
            builder.Services.AddTransient<ViewModels.Chat.KeptMessagesViewModel>();
            builder.Services.AddTransient<ViewModels.Channel.StarredChannelUpdatesViewModel>();
            builder.Services.AddTransient<QuickRepliesViewModel>();
            builder.Services.AddTransient<AwayMessageViewModel>();
            builder.Services.AddTransient<PrivacyCheckupViewModel>();
            builder.Services.AddTransient<ManageFoldersViewModel>();
            builder.Services.AddTransient<StatusAudienceViewModel>();
            builder.Services.AddTransient<ViewModels.Group.GroupEventsViewModel>();
            builder.Services.AddTransient<ViewModels.Group.CreateGroupEventViewModel>();
            builder.Services.AddTransient<ViewModels.Group.VoiceChatViewModel>();
            builder.Services.AddTransient<ViewModels.Group.GroupMessageHistoryViewModel>();

            // Phase 11 — WhatsApp feature parity (Pages)
            builder.Services.AddTransient<Pages.Main.KeptMessagesPage>();
            builder.Services.AddTransient<Pages.Main.StarredChannelUpdatesPage>();
            builder.Services.AddTransient<Pages.Settings.QuickRepliesPage>();
            builder.Services.AddTransient<Pages.Settings.AwayMessagePage>();
            builder.Services.AddTransient<Pages.Settings.PrivacyCheckupPage>();
            builder.Services.AddTransient<Pages.Settings.ManageFoldersPage>();
            builder.Services.AddTransient<Pages.Settings.StatusAudiencePage>();
            builder.Services.AddTransient<Pages.Group.GroupEventsPage>();
            builder.Services.AddTransient<Pages.Group.CreateGroupEventPage>();
            builder.Services.AddTransient<Pages.Group.VoiceChatPage>();
            builder.Services.AddTransient<Pages.Group.GroupMessageHistoryPage>();
            builder.Services.AddTransient<Pages.Community.CommunityEventsPage>();

            // HTTP client
            builder.Services.AddHttpClient("clloxy", client =>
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
