using LinkUp.ViewModels.Chat;

namespace LinkUp.Pages.Main
{
    public partial class SafetyNumberPage : ContentPage
    {
        public SafetyNumberPage(SafetyNumberViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            if (BindingContext is SafetyNumberViewModel vm)
                vm.ComputeSafetyNumberCommand.Execute(null);
        }
    }
}
