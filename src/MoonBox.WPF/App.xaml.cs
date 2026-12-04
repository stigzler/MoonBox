using Bluegrams.Application;
using System.Configuration;
using System.Data;
using System.IO;
using System.Windows;

namespace MoonBox.WPF
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        public App()
        {
            // Needed when the exe is started directly (F5/designer) instead of by LaunchBox:
            // the iNKORE assemblies are not listed in deps.json, so nothing would load them.
            PluginHost.EnableAssemblyResolution();
        }
    }

}
