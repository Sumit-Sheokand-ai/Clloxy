using LinkUp.ViewModels.Chat;

namespace LinkUp.Pages.Main;

public partial class ForwardPickerPage : ContentPage
{
    public ForwardPickerPage(ForwardPickerViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
