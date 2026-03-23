using Clloxy.ViewModels.Group;

namespace Clloxy.Pages.Group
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
