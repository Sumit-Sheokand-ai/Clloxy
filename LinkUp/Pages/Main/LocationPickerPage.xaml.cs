using LinkUp.ViewModels.Chat;

namespace LinkUp.Pages.Main;

public partial class LocationPickerPage : ContentPage
{
    public LocationPickerPage(LocationPickerViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
