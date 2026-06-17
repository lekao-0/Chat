using System.Windows;
using System.Windows.Input;
using ChatClient.ViewModels;

namespace ChatClient.Views
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            DataContext = new MainViewModel();
        }
        
        private void ChatInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && Keyboard.Modifiers != ModifierKeys.Shift)
            {
                if (DataContext is MainViewModel vm)
                {
                    vm.SendCommand.Execute(null);
                }
                e.Handled = true;
            }
        }
        
        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            if (DataContext is MainViewModel vm && vm.IsConnected)
            {
                vm.DisconnectCommand.Execute(null);
            }
        }
    }
}