using MoonBox.WPF.Properties;
using MoonBox.WPF.ViewModels.Windows;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace MoonBox.WPF.Views.Windows
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        readonly MainWindowVM viewmodel = new();
        public MainWindow()
        {
            InitializeComponent();
            this.DataContext = viewmodel;

            this.Width = Settings.Default.WindowSize.Width;
            this.Height = Settings.Default.WindowSize.Height;
        }

        private void SunshinePasswordBox_OnLoaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is MainWindowVM viewModel && sender is PasswordBox passwordBox)
            {
                passwordBox.Password = viewModel.SunshinePassword;
            }
        }

        private void SunshinePasswordBox_OnLostFocus(object sender, RoutedEventArgs e)
        {
            if (DataContext is MainWindowVM viewModel && sender is PasswordBox passwordBox)
            {
                viewModel.SunshinePassword = passwordBox.Password;
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            Settings.Default.WindowSize = new System.Drawing.Size((int)this.Width, (int)this.Height);
            Settings.Default.Save();

            this.Visibility = Visibility.Hidden;
            e.Cancel = true;
        }

        private void PasswordBox_Loaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is MainWindowVM viewModel && sender is PasswordBox passwordBox)
            {
                passwordBox.Password = viewModel.ScreenscraperPassword;
            }
        }

        private void PasswordBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (DataContext is MainWindowVM viewModel && sender is PasswordBox passwordBox)
            {
                viewModel.ScreenscraperPassword = passwordBox.Password;
            }
        }

        private void Close_Button_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}
