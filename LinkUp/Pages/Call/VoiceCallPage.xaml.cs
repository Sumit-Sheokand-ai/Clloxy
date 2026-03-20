using LinkUp.ViewModels.Call;

namespace LinkUp.Pages.Call
{
    public partial class VoiceCallPage : ContentPage
    {
        public VoiceCallPage(VoiceCallViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            var vm = (VoiceCallViewModel)BindingContext;
            if (!string.IsNullOrEmpty(vm.PeerId))
                await vm.InitiateCallCommand.ExecuteAsync(null);
        }
    }
}
