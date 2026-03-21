using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LinkUp.Services.Abstractions;

namespace LinkUp.ViewModels.Auth
{
    public record CountryInfo(string Name, string DialCode, string FlagEmoji)
    {
        public string Display => $"{FlagEmoji}  {DialCode}";
        public override string ToString() => Display;
    }

    public partial class PhoneEntryViewModel : ObservableObject
    {
        private readonly IAuthService _authService;

        public IReadOnlyList<CountryInfo> Countries { get; } = new List<CountryInfo>
        {
            new("Afghanistan",            "+93",  "🇦🇫"),
            new("Albania",               "+355", "🇦🇱"),
            new("Algeria",               "+213", "🇩🇿"),
            new("Argentina",             "+54",  "🇦🇷"),
            new("Australia",             "+61",  "🇦🇺"),
            new("Austria",               "+43",  "🇦🇹"),
            new("Bangladesh",            "+880", "🇧🇩"),
            new("Belgium",               "+32",  "🇧🇪"),
            new("Brazil",                "+55",  "🇧🇷"),
            new("Canada",                "+1",   "🇨🇦"),
            new("Chile",                 "+56",  "🇨🇱"),
            new("China",                 "+86",  "🇨🇳"),
            new("Colombia",              "+57",  "🇨🇴"),
            new("Croatia",               "+385", "🇭🇷"),
            new("Czech Republic",        "+420", "🇨🇿"),
            new("Denmark",               "+45",  "🇩🇰"),
            new("Egypt",                 "+20",  "🇪🇬"),
            new("Ethiopia",              "+251", "🇪🇹"),
            new("Finland",               "+358", "🇫🇮"),
            new("France",                "+33",  "🇫🇷"),
            new("Germany",               "+49",  "🇩🇪"),
            new("Ghana",                 "+233", "🇬🇭"),
            new("Greece",                "+30",  "🇬🇷"),
            new("Hong Kong",             "+852", "🇭🇰"),
            new("Hungary",               "+36",  "🇭🇺"),
            new("India",                 "+91",  "🇮🇳"),
            new("Indonesia",             "+62",  "🇮🇩"),
            new("Iran",                  "+98",  "🇮🇷"),
            new("Iraq",                  "+964", "🇮🇶"),
            new("Ireland",               "+353", "🇮🇪"),
            new("Israel",                "+972", "🇮🇱"),
            new("Italy",                 "+39",  "🇮🇹"),
            new("Japan",                 "+81",  "🇯🇵"),
            new("Jordan",                "+962", "🇯🇴"),
            new("Kenya",                 "+254", "🇰🇪"),
            new("Kuwait",                "+965", "🇰🇼"),
            new("Lebanon",               "+961", "🇱🇧"),
            new("Malaysia",              "+60",  "🇲🇾"),
            new("Mexico",                "+52",  "🇲🇽"),
            new("Morocco",               "+212", "🇲🇦"),
            new("Netherlands",           "+31",  "🇳🇱"),
            new("New Zealand",           "+64",  "🇳🇿"),
            new("Nigeria",               "+234", "🇳🇬"),
            new("Norway",                "+47",  "🇳🇴"),
            new("Pakistan",              "+92",  "🇵🇰"),
            new("Peru",                  "+51",  "🇵🇪"),
            new("Philippines",           "+63",  "🇵🇭"),
            new("Poland",                "+48",  "🇵🇱"),
            new("Portugal",              "+351", "🇵🇹"),
            new("Romania",               "+40",  "🇷🇴"),
            new("Russia",                "+7",   "🇷🇺"),
            new("Saudi Arabia",          "+966", "🇸🇦"),
            new("Singapore",             "+65",  "🇸🇬"),
            new("South Africa",          "+27",  "🇿🇦"),
            new("South Korea",           "+82",  "🇰🇷"),
            new("Spain",                 "+34",  "🇪🇸"),
            new("Sri Lanka",             "+94",  "🇱🇰"),
            new("Sweden",                "+46",  "🇸🇪"),
            new("Switzerland",           "+41",  "🇨🇭"),
            new("Taiwan",                "+886", "🇹🇼"),
            new("Thailand",              "+66",  "🇹🇭"),
            new("Turkey",                "+90",  "🇹🇷"),
            new("Ukraine",               "+380", "🇺🇦"),
            new("United Arab Emirates",  "+971", "🇦🇪"),
            new("United Kingdom",        "+44",  "🇬🇧"),
            new("United States",         "+1",   "🇺🇸"),
            new("Venezuela",             "+58",  "🇻🇪"),
            new("Vietnam",               "+84",  "🇻🇳"),
        };

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ContinueCommand))]
        public partial CountryInfo? SelectedCountry { get; set; }

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ContinueCommand))]
        public partial string LocalNumber { get; set; }

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ContinueCommand))]
        public partial string DisplayName { get; set; }

        [ObservableProperty]
        public partial bool IsLoading { get; set; }

        [ObservableProperty]
        public partial string? ErrorMessage { get; set; }

        [ObservableProperty]
        public partial bool IsNewUser { get; set; }

        /// <summary>Full E.164 phone: dial code + local digits (spaces/dashes stripped).</summary>
        private string PhoneNumber =>
            (SelectedCountry?.DialCode ?? "") + (LocalNumber?.Replace(" ", "").Replace("-", "") ?? "");

        public PhoneEntryViewModel(IAuthService authService)
        {
            _authService = authService;
            LocalNumber = string.Empty;
            DisplayName = string.Empty;
            IsNewUser = true;
            SelectedCountry = Countries.FirstOrDefault(c => c.Name == "United States");
        }

        private bool CanContinue =>
            !IsLoading &&
            SelectedCountry != null &&
            !string.IsNullOrWhiteSpace(LocalNumber) &&
            LocalNumber.Replace(" ", "").Replace("-", "").Length >= 5 &&
            (!IsNewUser || !string.IsNullOrWhiteSpace(DisplayName));

        [RelayCommand(CanExecute = nameof(CanContinue))]
        private async Task ContinueAsync()
        {
            IsLoading = true;
            ErrorMessage = null;

            try
            {
                var purpose = IsNewUser ? "REGISTER" : "LOGIN";
                var phone = PhoneNumber;
                var name = DisplayName.Trim();

                var result = await _authService.RequestOtpAsync(phone, purpose, IsNewUser ? name : null);
                if (!result.Success)
                {
                    ErrorMessage = result.Error ?? "Failed to send verification code";
                    return;
                }

                var navParams = new Dictionary<string, object>
                {
                    { "Phone", phone },
                    { "Purpose", purpose },
                    { "DisplayName", name },
                };
                await Shell.Current.GoToAsync("VerificationPage", navParams);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Network error: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private void ToggleMode()
        {
            IsNewUser = !IsNewUser;
            ErrorMessage = null;
        }
    }
}
