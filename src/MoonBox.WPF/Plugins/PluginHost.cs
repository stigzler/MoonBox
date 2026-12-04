using Bluegrams.Application;
using MoonBox.Core.Models;
using MoonBox.Core.Services;
using MoonBox.WPF.Models;
using MoonBox.WPF.Properties;
using MoonBox.WPF.Security;
using MoonBox.WPF.Views.Windows;
using System;
using System.Dynamic;
using System.IO;
using System.Net.Http;
using System.Net.Security;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Unbroken.LaunchBox.Plugins;
using Unbroken.LaunchBox.Plugins.Data;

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

        private static HttpClient CreateSunshineHttpClient()
        {
            var handler = new HttpClientHandler
            {
                // Sunshine's web UI uses a self-signed certificate (CN=Sunshine Gamestream Host),
                // so the default validator rejects it as untrusted with a name mismatch.
                ServerCertificateCustomValidationCallback = static (_, certificate, _, errors) =>
                    errors == SslPolicyErrors.None ||
                    (certificate is not null &&
                     certificate.Subject.Contains("CN=Sunshine Gamestream Host", StringComparison.OrdinalIgnoreCase)),
            };

            return new HttpClient(handler);
        }

        internal async void LaunchboxEventReceived(string eventType)
        {
            switch (eventType)
            {
                case SystemEventTypes.LaunchBoxStartupCompleted:
                    if (Settings.Default.UpdateOnLaunchboxStart)
                    {
                        bool success = await UpdateApplications();
                        if (success) PluginHelper.LaunchBoxMainViewModel.RefreshData();
                    }
                    break;
                case SystemEventTypes.BigBoxStartupCompleted:
                    if (Settings.Default.UpdateOnBigboxStart) await UpdateApplications();
                    break;
                case SystemEventTypes.PluginInitialized:
                    break;
                case SystemEventTypes.GameStarting:
                    break;
                case SystemEventTypes.BigBoxShutdownBeginning:
                    break;
                case SystemEventTypes.LaunchBoxShutdownBeginning:
                    break;
                case SystemEventTypes.SelectionChanged:
                    break;
            }
        }




        /// <summary>
        /// Updates the configured application platform using the Sunshine service URI.
        /// </summary>
        internal async Task<bool> UpdateApplications()
        {
            Settings settings = Properties.Settings.Default;

            // Checks
            if (!Uri.TryCreate(Properties.Settings.Default.SunshineUri, UriKind.Absolute, out var serviceUri)) return false;

            IPlatform? platform = PluginHelper.DataManager.GetPlatformByName(settings.PlatformName);

            if (platform == null) return false;

            try
            {
                HttpClient SharedHttpClient = CreateSunshineHttpClient();

                SunshineService _sunshineService = new SunshineService(SharedHttpClient);

                _sunshineService.Configure(serviceUri, settings.SunshineUsername, DpapiProtector.Unprotect(settings.SunshinePassword));

                JsonNode? applications = await _sunshineService.GetApplicationsAsync();

                if (applications is not JsonObject root || root["apps"] is not JsonArray apps)
                {
                    return false;
                }
                else
                {
                    // The server name is read from Sunshine rather than configured, so it always matches
                    // whatever the local Moonlight client has paired against.
                    string serverName = await _sunshineService.ResolveServerNameAsync();

                    LaunchboxService _launchboxService = new();

                    string result = await _launchboxService.UpdateMoonlightApplications(apps, _sunshineService, settings.PlatformName,
                        settings.MoonlightPath, serverName);

                    return true;

                    //PluginHelper.LaunchBoxMainViewModel.RefreshData();
                }
            }
            catch (ArgumentException ex)
            {
                return false;
            }

        }

    }
}