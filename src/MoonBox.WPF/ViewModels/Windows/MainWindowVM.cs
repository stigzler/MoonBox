using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MoonBox.Core.Services;
using MoonBox.WPF.Models;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Configuration;
using System.IO;
using System.Net.Http;
using System.Net.Security;
using System.Text.Json;
using System.Text.Json.Nodes;
using Unbroken.LaunchBox.Plugins;

namespace MoonBox.WPF.ViewModels.Windows
{
    internal partial class MainWindowVM : ObservableObject
    {
        private static readonly HttpClient SharedHttpClient = CreateSunshineHttpClient();
        private readonly LaunchboxService _launchboxService = new();
        private readonly SunshineService _sunshineService = new(SharedHttpClient);
        [ObservableProperty]
        private JsonNode? applications;

        [ObservableProperty]
        private string emulatorName = Properties.Settings.Default.EmulatorName;

        [ObservableProperty]
        private bool isLoading;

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

        [ObservableProperty]
        private string sunshineClientName = Properties.Settings.Default.SunshineClientName;

        [ObservableProperty]
        private string sunshinePassword = Properties.Settings.Default.SunshinePassword;

        [ObservableProperty]
        private string sunshineServiceUri = Properties.Settings.Default.SunshineUri;

        [ObservableProperty]
        private string sunshineUsername = Properties.Settings.Default.SunshineUsername;

        public MainWindowVM()
        {
        }

        protected async override void OnPropertyChanged(PropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);

            var settings = Properties.Settings.Default;
            switch (e.PropertyName)
            {
                case nameof(MoonlightExePath):
                    settings.MoonlightPath = MoonlightExePath;
                    break;
                case nameof(SunshineClientName):
                    settings.SunshineClientName = SunshineClientName;
                    break;
                case nameof(SunshineServiceUri):
                    settings.SunshineUri = SunshineServiceUri;
                    break;
                case nameof(SunshineUsername):
                    settings.SunshineUsername = SunshineUsername;
                    break;
                case nameof(SunshinePassword):
                    settings.SunshinePassword = SunshinePassword;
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
            if (!Uri.TryCreate(SunshineServiceUri, UriKind.Absolute, out var serviceUri))
            {
                UpdateMessage(MessageType.Error, "Enter a valid absolute Sunshine service URI, such as https://192.168.1.220:47990.");
                return;
            }

            IsLoading = true;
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
                    string result = await _launchboxService.UpdateMoonlightApplications(apps, PlatformName, MoonlightExePath, SunshineClientName);

                    if (result != string.Empty)
                    {
                        UpdateMessage(MessageType.Error, $"Error whilst updating applications: {result}");

                    }
                    else
                    {
                        UpdateMessage(MessageType.Success, "Games/Applications Updated Successfully.");
                    }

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
            }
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
            //else if (string.IsNullOrEmpty(SunshineClientName))
            //{
            //    errorText = "Sunshine Client Name cannot be null";
            //}
            else if (!File.Exists(MoonlightExePath))
            {
                errorText = "The sunshine Exe does not exist";
            }
            else if (PluginHelper.DataManager.GetAllPlatforms().Any(p => p.Name == PlatformName))
            {
                errorText = $"A Launchbox Platform of this name already exists: {PlatformName}. Edit Manually.";
            }
            else if (PluginHelper.DataManager.GetAllEmulators().Any(e => e.Title == EmulatorName))
            {
                errorText = $"A Launchbox Emulator of this name already exists: {EmulatorName}. Edit Manually";
            }

            if (errorText != string.Empty)
            {
                UpdateMessage(MessageType.Error, errorText);
                return;
            }

            try
            {
                await _launchboxService.EnsurePlatform(PlatformName, Properties.Settings.Default.MoonlightPlatformDescription);
                UpdateMessage(MessageType.Success, "Launchbox Moonlight Platform Updated");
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
