using Clloxy.ViewModels.Chat;

namespace Clloxy.Pages.Main;

public partial class CreateChannelPage : ContentPage
{
    public CreateChannelPage(CreateChannelViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
