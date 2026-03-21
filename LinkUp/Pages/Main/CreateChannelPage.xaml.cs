using LinkUp.ViewModels.Chat;

namespace LinkUp.Pages.Main;

public partial class CreateChannelPage : ContentPage
{
    public CreateChannelPage(CreateChannelViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
