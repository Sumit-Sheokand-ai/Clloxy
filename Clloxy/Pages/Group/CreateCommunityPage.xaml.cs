using Clloxy.ViewModels.Group;

namespace Clloxy.Pages.Group;

public partial class CreateCommunityPage : ContentPage
{
    public CreateCommunityPage(CreateCommunityViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
