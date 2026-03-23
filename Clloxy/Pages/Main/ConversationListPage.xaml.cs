using Clloxy.Services;
using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main
{
    public partial class ConversationListPage : ContentPage
    {
        private readonly ConversationListViewModel _vm;
        private readonly InAppNotificationService _notifications;

        public ConversationListPage(ConversationListViewModel vm, InAppNotificationService notifications)
        {
            InitializeComponent();
            BindingContext = _vm = vm;
            _notifications = notifications;
            _notifications.NotificationReceived += OnNotificationReceived;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await _vm.LoadConversationsCommand.ExecuteAsync(null);
        }

        private void OnNotificationReceived(InAppNotification notification)
        {
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                NotificationBanner.SenderName = notification.SenderName;
                NotificationBanner.SenderInitial = notification.SenderName.Length > 0
                    ? notification.SenderName[0].ToString().ToUpper() : "?";
                NotificationBanner.Preview = notification.Preview;
                NotificationBanner.TapCommand = new Command(async () =>
                {
                    NotificationBanner.IsVisible = false;
                    await Shell.Current.GoToAsync(
                        $"ChatPage?peerId={notification.SenderId}&peerName={Uri.EscapeDataString(notification.SenderName)}");
                });
                NotificationBanner.IsVisible = true;
                await Task.Delay(3000);
                NotificationBanner.IsVisible = false;
            });
        }
    }
}
