using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using MoonBox.Core.Models;
using MoonBox.Core.Services;
using MoonBox.WPF.Models;
using MoonBox.WPF.Security;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Net.Http;
using System.Net.Security;
using System.Reflection;
using System.Security.Policy;
using System.Text.Json;
using System.Text.Json.Nodes;
using Unbroken.LaunchBox.Plugins;
using Unbroken.LaunchBox.Plugins.Capabilities.Connections;
using Unbroken.LaunchBox.Plugins.Data;

namespace MoonBox.WPF.ViewModels.Windows
{
    internal partial class MainWindowVM : ObservableObject
    {
        private static readonly HttpClient SharedHttpClient = CreateSunshineHttpClient();
        private readonly LaunchboxService _launchboxService = new();
        private readonly SunshineService _sunshineService = new(SharedHttpClient);

        /// <summary>
        /// The plugin version, taken from the &lt;Version&gt; property in Directory.Build.props.
        /// </summary>
        public string ApplicationVersion { get; } = ResolveApplicationVersion();

        [ObservableProperty]
        private JsonNode? applications;

        [ObservableProperty]
        private string appVersion = "";

        [ObservableProperty]
        private string emulatorName = Properties.Settings.Default.EmulatorName;

        [ObservableProperty]
        private bool isLoading;

        [ObservableProperty]
        private bool isProgressIndeterminate = true;

        [ObservableProperty]
        private int progressMaximum = 1;

        [ObservableProperty]
        private string? progressMessage;

        [ObservableProperty]
        private int progressValue;

        [ObservableProperty]
        private string? message = string.Empty;

        [ObservableProperty]
        private MessageType messageType = MessageType.None;

        [ObservableProperty]
        private string moonlightExePath = Properties.Settings.Default.MoonlightPath;

        [ObservableProperty]
        private string platformName = Properties.Settings.Default.PlatformName;

        [ObservableProperty]
        private string screenscraperPassword = Properties.Settings.Default.ScreenscraperPassword;

        [ObservableProperty]
        private string screenscraperUsername = Properties.Settings.Default.ScreenscraperUsername;

        // The view model always holds the plain password; only the persisted setting is encrypted.
        [ObservableProperty]
        private string sunshinePassword = DpapiProtector.Unprotect(Properties.Settings.Default.SunshinePassword);

        [ObservableProperty]
        private string sunshineServiceUri = Properties.Settings.Default.SunshineUri;

        [ObservableProperty]
        private string sunshineUsername = Properties.Settings.Default.SunshineUsername;

        [ObservableProperty]
        private bool updateOnBigboxStart = Properties.Settings.Default.UpdateOnBigboxStart;

        [ObservableProperty]
        private bool updateOnLaunchboxStart = Properties.Settings.Default.UpdateOnLaunchboxStart;


        public MainWindowVM()
        {
            // A password saved before DPAPI was introduced stays readable, but is upgraded on first load so it
            // does not linger in plain text for users who never touch the field.
            var settings = Properties.Settings.Default;

            if (!DpapiProtector.IsProtected(settings.SunshinePassword))
            {
                try
                {
                    settings.SunshinePassword = DpapiProtector.Protect(SunshinePassword);
                    settings.Save();
                }
                catch (ConfigurationErrorsException)
                {
                    // Not fatal: the password keeps working and is encrypted on the next edit.
                }
            }
        }

        protected async override void OnPropertyChanged(PropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);

            var settings = Properties.Settings.Default;
            switch (e.PropertyName)
            {
                case nameof(UpdateOnLaunchboxStart):
                    settings.UpdateOnLaunchboxStart = UpdateOnLaunchboxStart;
                    break;
                case nameof(UpdateOnBigboxStart):
                    settings.UpdateOnBigboxStart = UpdateOnBigboxStart;
                    break;
                case nameof(MoonlightExePath):
                    settings.MoonlightPath = MoonlightExePath;
                    break;
                case nameof(SunshineServiceUri):
                    settings.SunshineUri = SunshineServiceUri;
                    break;
                case nameof(SunshineUsername):
                    settings.SunshineUsername = SunshineUsername;
                    break;
                case nameof(SunshinePassword):
                    settings.SunshinePassword = DpapiProtector.Protect(SunshinePassword);
                    break;
                case nameof(PlatformName):
                    settings.PlatformName = PlatformName;
                    break;
                case nameof(EmulatorName):
                    settings.EmulatorName = EmulatorName;
                    break;
                case nameof(ScreenscraperUsername):
                    settings.ScreenscraperUsername = ScreenscraperUsername;
                    await _launchboxService.UpdateScreenscraperCredentials(ScreenscraperUsername, ScreenscraperPassword);
                    break;
                case nameof(ScreenscraperPassword):
                    settings.ScreenscraperPassword = ScreenscraperPassword;
                    await _launchboxService.UpdateScreenscraperCredentials(ScreenscraperUsername, ScreenscraperPassword);
                    break;
                default:
                    return;
            }

            try
            {
                settings.Save();
            }
            catch (ConfigurationErrorsException ex)
            {
                UpdateMessage(MessageType.Error, $"Could not save settings: {ex.Message}");
            }
        }

        private static string ResolveApplicationVersion()
        {
            Assembly assembly = typeof(MainWindowVM).Assembly;

            string? informational = assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

            if (string.IsNullOrWhiteSpace(informational))
            {
                return assembly.GetName().Version?.ToString(3) ?? "1.0.0";
            }

            // The SDK appends "+<source revision>" when a commit hash is available.
            int metadataIndex = informational.IndexOf('+');

            return metadataIndex < 0 ? informational : informational[..metadataIndex];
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

        [RelayCommand]
        private async Task LoadApplicationsAsync()
        {
            string errorMessage = null;
            UpdateMessage(MessageType.None, string.Empty);

            // Checks
            if (!Uri.TryCreate(SunshineServiceUri, UriKind.Absolute, out var serviceUri))
            {
                UpdateMessage(MessageType.Error, "Enter a valid absolute Sunshine service URI, such as https://192.168.1.220:47990.");
                return;
            }

            IPlatform? platform = PluginHelper.DataManager.GetPlatformByName(PlatformName);

            if (platform == null)
            {
                UpdateMessage(MessageType.Error, $"Platform could not be found in Launchbox: {PlatformName}");
                return;                
            }

            IsLoading = true;
            IsProgressIndeterminate = true;
            ProgressMessage = "Connecting to Sunshine...";
            ProgressMaximum = 1;
            ProgressValue = 0;

            try
            {
                _sunshineService.Configure(serviceUri, SunshineUsername, SunshinePassword);
                Applications = await _sunshineService.GetApplicationsAsync();

                if (Applications is not JsonObject root || root["apps"] is not JsonArray apps)
                {
                    UpdateMessage(MessageType.Warning, "Sunshine returned no application list.");
                }
                else
                {
                    // The server name is read from Sunshine rather than configured, so it always matches
                    // whatever the local Moonlight client has paired against.
                    ProgressMessage = "Reading the Sunshine server name...";
                    string serverName = await _sunshineService.ResolveServerNameAsync();

                    ProgressMaximum = Math.Max(apps.Count, 1);
                    ProgressValue = 0;
                    IsProgressIndeterminate = false;

                    // Progress<T> marshals its reports through the captured UI SynchronizationContext.
                    var progress = new Progress<SyncProgress>(report =>
                    {
                        ProgressMessage = report.Message;
                        ProgressValue = report.Completed;
                        ProgressMaximum = Math.Max(report.Total, 1);
                    });

                    string result = await _launchboxService.UpdateMoonlightApplications(apps, _sunshineService, PlatformName, MoonlightExePath, serverName, progress);

                    if (result != string.Empty)
                    {
                        UpdateMessage(MessageType.Error, $"Error whilst updating applications: {result}");

                    }
                    else
                    {
                        UpdateMessage(MessageType.Success, "Games/Applications Updated Successfully.");
                    }

                    PluginHelper.LaunchBoxMainViewModel.RefreshData();

                }
            }
            catch (ArgumentException ex)
            {
                errorMessage = ex.Message;
                UpdateMessage(MessageType.Error, errorMessage);
            }
            catch (HttpRequestException ex)
            {
                errorMessage = $"Could not connect to Sunshine: {ex.Message}";
                UpdateMessage(MessageType.Error, errorMessage);
            }
            catch (JsonException ex)
            {
                errorMessage = $"Sunshine returned invalid JSON: {ex.Message}";
                UpdateMessage(MessageType.Warning, errorMessage);
            }
            finally
            {
                IsLoading = false;
                IsProgressIndeterminate = true;
                ProgressMessage = string.Empty;
                ProgressValue = 0;
            }
        }

        [RelayCommand]
        private void UpdateMoonlightPath()
        {
            OpenFileDialog openFileDialog = new OpenFileDialog()
             {
                Title = "Select moonlight.exe",
                FileName = "moonlight.exe",
                Filter = "Moonlight Executable (moonlight.exe)|moonlight.exe",
                 InitialDirectory = Path.GetDirectoryName(MoonlightExePath)
            };

            var result = openFileDialog.ShowDialog();

            if (!result == true) return;

            if (Path.GetFileName(openFileDialog.FileName) != "Moonlight.exe")
            {
                UpdateMessage(MessageType.Error, "File selected was not Moonlight.exe. Path unchanged.");
                return;
            }

            MoonlightExePath = openFileDialog.FileName;
            UpdateMessage(MessageType.Success, "Moonlight.exe path changed.");

        }

        [RelayCommand]
        private async Task MakeLaunchboxPLatformEmulator()
        {
            string errorText = string.Empty;
            if (String.IsNullOrEmpty(PlatformName))
            {
                errorText = "Platform Name cannot be null";
            }
            //else if (string.IsNullOrEmpty(EmulatorName))
            //{
            //    errorText = "Emulator Name cannot be null";
            //}
            else if (string.IsNullOrEmpty(MoonlightExePath))
            {
                errorText = "Moonlight path cannot be null";
            }
            else if (!File.Exists(MoonlightExePath))
            {
                errorText = "The Moonlight Exe does not exist";
            }
            else if (PluginHelper.DataManager.GetAllPlatforms().Any(p => p.Name == PlatformName))
            {
                errorText = $"A Launchbox Platform of this name already exists: [{PlatformName}].";
            }
            //else if (PluginHelper.DataManager.GetAllEmulators().Any(e => e.Title == EmulatorName))
            //{
            //    errorText = $"A Launchbox Emulator of this name already exists: {EmulatorName}. Edit Manually";
            //}

            if (errorText != string.Empty)
            {
                UpdateMessage(MessageType.Error, errorText);
                return;
            }
            try
            {
                await _launchboxService.EnsurePlatform(PlatformName, Properties.Settings.Default.MoonlightPlatformDescription);
                UpdateMessage(MessageType.Success, "Launchbox Moonlight Platform Created");
            }
            catch (Exception e)
            {
                UpdateMessage(MessageType.Error, $"Could not update Launchbox Platform/Emulator: {e.Message}");
            }
        }

        private void UpdateMessage(MessageType messageType, string message)
        {
            MessageType = messageType;
            Message = message;
        }
    }
}
