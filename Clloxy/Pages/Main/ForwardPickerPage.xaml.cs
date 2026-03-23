using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main;

public partial class ForwardPickerPage : ContentPage
{
    public ForwardPickerPage(ForwardPickerViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
