using LinkUp.ViewModels.Settings;

namespace LinkUp.Pages.Settings
{
    public partial class StorageDataPage : ContentPage
    {
        private readonly StorageDataViewModel _vm;

        public StorageDataPage(StorageDataViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
            _vm = vm;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            _vm.LoadSizesCommand.Execute(null);
        }
    }
}
