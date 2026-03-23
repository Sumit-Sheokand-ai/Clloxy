using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main
{
    public partial class LiveLocationViewerPage : ContentPage
    {
        public LiveLocationViewerPage(LiveLocationViewerViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            if (BindingContext is LiveLocationViewerViewModel vm)
                vm.StartListeningCommand.Execute(null);
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            if (BindingContext is LiveLocationViewerViewModel vm)
                vm.StopListeningCommand.Execute(null);
        }
    }
}
