using System;
using System.Windows;
using System.Windows.Threading;

namespace TainanOpenData.App
{
    public partial class MainWindow : Window
    {
        private readonly DispatcherTimer _clockTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };

        public MainWindow()
        {
            InitializeComponent();

            MainTabs.SelectedIndex = 0;

            HeaderClock.Text = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss");
            _clockTimer.Tick += (_, _) => HeaderClock.Text = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss");
            _clockTimer.Start();

            PreviewKeyDown += MainWindow_PreviewKeyDown;
        }

        /// <summary>
        /// Ctrl+1／2／3：快速切換臺南三筆資料集並立即下載（方便示範與操作）。
        /// </summary>
        private async void MainWindow_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if ((System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) == 0) return;

            int index = e.Key switch
            {
                System.Windows.Input.Key.D1 or System.Windows.Input.Key.NumPad1 => 0,
                System.Windows.Input.Key.D2 or System.Windows.Input.Key.NumPad2 => 1,
                System.Windows.Input.Key.D3 or System.Windows.Input.Key.NumPad3 => 2,
                _ => -1
            };

            if (index < 0) return;

            e.Handled = true;
            MainTabs.SelectedIndex = 1;
            await TainanPage.QuickLoadAsync(index);
        }
    }
}
