using Clloxy.ViewModels.Settings;

namespace Clloxy.Pages.Settings
{
    public partial class LinkedDevicesPage : ContentPage
    {
        private readonly LinkedDevicesViewModel _viewModel;

        public LinkedDevicesPage(LinkedDevicesViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            BindingContext = viewModel;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            _viewModel.LoadCommand.Execute(null);
        }
    }
}
