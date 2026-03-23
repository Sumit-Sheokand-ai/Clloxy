using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Clloxy.Services.Abstractions;

namespace Clloxy.ViewModels.Settings
{
    public partial class AccountInfoViewModel : ObservableObject
    {
        private readonly IAuthService _authService;

        [ObservableProperty]
        public partial string PhoneNumber { get; set; } = "—";

        [ObservableProperty]
        public partial string MemberSince { get; set; } = "—";

        [ObservableProperty]
        public partial string DeviceId { get; set; } = "—";

        public AccountInfoViewModel(IAuthService authService)
        {
            _authService = authService;
        }

        public void LoadAsync()
        {
            PhoneNumber = Preferences.Get("user_phone", "+1 000 000 0000");
            DeviceId = Preferences.Get(Constants.DeviceIdKey, "Unknown");
            MemberSince = Preferences.Get("member_since", DateTime.Now.ToString("MMMM yyyy"));
        }

        [RelayCommand]
        private async Task ChangeNumberAsync()
        {
            await Shell.Current.GoToAsync("ChangePhone");
        }

        [RelayCommand]
        private async Task DeleteAccountAsync()
        {
            await Shell.Current.GoToAsync("DeleteAccount");
        }
    }
}
