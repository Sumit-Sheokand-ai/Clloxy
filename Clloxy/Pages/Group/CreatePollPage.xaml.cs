using Clloxy.ViewModels.Group;

namespace Clloxy.Pages.Group;

public partial class CreatePollPage : ContentPage
{
    public CreatePollPage(CreatePollViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
