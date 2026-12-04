using Bluegrams.Application;
using MoonBox.WPF.Views.Windows;
using System;
using System.IO;
using System.Reflection;
using Unbroken.LaunchBox.Plugins;

namespace MoonBox.WPF
{
    /// <summary>
    /// De Facto entry point
    /// </summary>
    internal class PluginHost
    {
        private static readonly object _padlock = new object();
        private static PluginHost? _instance;
        private static bool _assemblyResolverRegistered;

        private MainWindow? mainWindow;

        private PluginHost()
        {
            // iNKORE is shipped as *.dll.dep and only resolved on demand, so LaunchBox never loads it at startup.
            EnableAssemblyResolution();

            // setup portable settings to detach from launchbox settings
            string pluginDllPath = typeof(MoonBox.WPF.App).Assembly.Location;
            string pluginFolder = Path.GetDirectoryName(pluginDllPath);

            PortableSettingsProvider.SettingsFileName = "settings.config";
            PortableSettingsProvider.SettingsDirectory = $"{pluginFolder}";
            PortableSettingsProvider.ApplyProvider(WPF.Properties.Settings.Default);

        }

        internal static PluginHost Instance {
            get {
                lock (_padlock)
                {
                    if (_instance == null)
                    {
                        _instance = new PluginHost();
                    }
                    return _instance;
                }
            }
        }

        internal static void EnableAssemblyResolution()
        {
            lock (_padlock)
            {
                if (_assemblyResolverRegistered)
                {
                    return;
                }

                AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;
                _assemblyResolverRegistered = true;
            }
        }

        private static Assembly? OnAssemblyResolve(object? sender, ResolveEventArgs args)
        {
            string assemblyName = new AssemblyName(args.Name).Name ?? string.Empty;

            if (assemblyName != "iNKORE.UI.WPF" &&
                assemblyName != "iNKORE.UI.WPF.Modern" &&
                assemblyName != "iNKORE.UI.WPF.Modern.Controls")
            {
                return null;
            }

            string pluginDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? AppContext.BaseDirectory;
            string targetPath = Path.Combine(pluginDir, assemblyName + ".dll.dep");

            return File.Exists(targetPath) ? Assembly.LoadFrom(targetPath) : null;
        }

        internal void ShowAdminWindow()
        {
            mainWindow ??= new MainWindow();
            mainWindow.ShowDialog();
        }

    }
}