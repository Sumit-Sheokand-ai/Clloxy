using Clloxy.ViewModels.Group;

namespace Clloxy.Pages.Group
{
    public partial class GroupListPage : ContentPage
    {
        public GroupListPage(GroupListViewModel vm)
        {
            InitializeComponent();
            BindingContext = vm;
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            if (BindingContext is GroupListViewModel vm)
                vm.LoadGroupsCommand.Execute(null);
        }
    }
}
