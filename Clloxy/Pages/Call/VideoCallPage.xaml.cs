using Clloxy.ViewModels.Call;

namespace Clloxy.Pages.Call
{
    public partial class VideoCallPage : ContentPage
    {
        public VideoCallPage(VideoCallViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            var vm = (VideoCallViewModel)BindingContext;
            if (!string.IsNullOrEmpty(vm.PeerId))
                await vm.InitiateVideoCallCommand.ExecuteAsync(null);
        }
    }
}
