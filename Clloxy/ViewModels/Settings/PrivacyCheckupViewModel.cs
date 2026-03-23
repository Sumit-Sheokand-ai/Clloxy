using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Clloxy.ViewModels.Settings
{
    public record PrivacyStep(string Title, string Description, string SettingKey, bool DefaultValue);

    public partial class PrivacyCheckupViewModel : ObservableObject
    {
        public List<PrivacyStep> Steps { get; } =
        [
            new("Last Seen", "Who can see when you were last active?", "lastSeenVisible", true),
            new("Profile Photo", "Who can see your profile photo?", "profilePhotoVisible", true),
            new("Read Receipts", "Allow others to see when you've read messages?", "readReceiptsEnabled", true),
            new("Silence Unknown Callers", "Block calls from unknown numbers?", "silenceUnknownCallers", false),
            new("Two-Step Verification", "Add a PIN for extra security?", "twoStepEnabled", false),
        ];

        [ObservableProperty] public partial int CurrentStepIndex { get; set; }
        [ObservableProperty] public partial bool CurrentValue { get; set; }

        public PrivacyStep CurrentStep => Steps[CurrentStepIndex];

        partial void OnCurrentStepIndexChanged(int value)
        {
            if (value < Steps.Count)
                CurrentValue = Steps[value].DefaultValue;
            OnPropertyChanged(nameof(CurrentStep));
        }

        [RelayCommand]
        private async Task NextStep()
        {
            if (CurrentStepIndex < Steps.Count - 1)
                CurrentStepIndex++;
            else
                await Shell.Current.GoToAsync("..");
        }
    }
}
