using LinkUp.ViewModels.Group;

namespace LinkUp.Pages.Group
{
    public partial class CreateGroupPage : ContentPage
    {
        public CreateGroupPage(CreateGroupViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
        }
    }
}
