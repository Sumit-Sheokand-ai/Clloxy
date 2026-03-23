using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main;

public partial class LocationPickerPage : ContentPage
{
    public LocationPickerPage(LocationPickerViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
