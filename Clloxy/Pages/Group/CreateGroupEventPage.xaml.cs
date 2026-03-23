using LinkUp.ViewModels.Group;

namespace LinkUp.Pages.Group;

public partial class CreateGroupEventPage : ContentPage
{
    public CreateGroupEventPage(CreateGroupEventViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
