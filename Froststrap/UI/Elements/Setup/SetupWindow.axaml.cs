using Avalonia.Interactivity;
using Froststrap.UI.Elements.Base;
using Froststrap.UI.ViewModels.Setup;

namespace Froststrap.UI.Elements.Setup
{
    public partial class SetupWindow : AvaloniaWindow
    {
        public NextAction CloseAction = NextAction.Terminate;

        public SetupWindow()
        {
            var viewModel = new SetupViewModel();
            viewModel.FinishRequested += action =>
            {
                CloseAction = action;
                Close();
            };

            DataContext = viewModel;
            InitializeComponent();
            Title = $"{App.BrandName} Setup";
        }

        private void Close_Click(object? sender, RoutedEventArgs e) => Close();
    }
}
