using LinkUp.ViewModels.Group;

namespace LinkUp.Pages.Group;

public partial class GroupEventsPage : ContentPage
{
    public GroupEventsPage(GroupEventsViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is GroupEventsViewModel vm)
            vm.LoadCommand.Execute(null);
    }
}
