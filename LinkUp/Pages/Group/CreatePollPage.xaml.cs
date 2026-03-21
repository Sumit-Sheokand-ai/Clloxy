using LinkUp.ViewModels.Group;

namespace LinkUp.Pages.Group;

public partial class CreatePollPage : ContentPage
{
    public CreatePollPage(CreatePollViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
