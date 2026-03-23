using Clloxy.ViewModels.Group;

namespace Clloxy.Pages.Group;

public partial class CreateGroupEventPage : ContentPage
{
    public CreateGroupEventPage(CreateGroupEventViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
