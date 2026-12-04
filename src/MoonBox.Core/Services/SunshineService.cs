using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;

namespace MoonBox.Core.Services
{
    public class SunshineService
    {
        private readonly HttpClient _httpClient;
        private ConnectionConfiguration? _configuration;

        public SunshineService(HttpClient httpClient)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        }

        public SunshineService(HttpClient httpClient, Uri serviceUri, string username, string password)
            : this(httpClient)
        {
            Configure(serviceUri, username, password);
        }

        public void Configure(Uri serviceUri, string username, string password)
        {
            ArgumentNullException.ThrowIfNull(serviceUri);
            ArgumentNullException.ThrowIfNull(username);
            ArgumentNullException.ThrowIfNull(password);

            if (!serviceUri.IsAbsoluteUri || (serviceUri.Scheme != Uri.UriSchemeHttp && serviceUri.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException("The Sunshine service URI must be an absolute HTTP or HTTPS URI.", nameof(serviceUri));
            }

            if (!string.IsNullOrEmpty(serviceUri.Query) || !string.IsNullOrEmpty(serviceUri.Fragment))
            {
                throw new ArgumentException("The Sunshine service URI must not contain a query or fragment.", nameof(serviceUri));
            }

            var uriBuilder = new UriBuilder(serviceUri)
            {
                Path = serviceUri.AbsolutePath.TrimEnd('/') + "/api/"
            };
            var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}"));
            var configuration = new ConnectionConfiguration(
                uriBuilder.Uri,
                new AuthenticationHeaderValue("Basic", credentials));

            Volatile.Write(ref _configuration, configuration);
        }

        public Task<JsonNode?> GetCsrfTokenAsync(CancellationToken cancellationToken = default) =>
            SendForJsonAsync(HttpMethod.Get, "csrf-token", authenticated: true, cancellationToken: cancellationToken);

        public Task<JsonNode?> GetApplicationsAsync(CancellationToken cancellationToken = default) =>
            SendForJsonAsync(HttpMethod.Get, "apps", authenticated: true, cancellationToken: cancellationToken);

        public Task SaveApplicationAsync(JsonNode application, CancellationToken cancellationToken = default) =>
            SendAsync(HttpMethod.Post, "apps", application, authenticated: true, cancellationToken);

        public Task CloseApplicationAsync(CancellationToken cancellationToken = default) =>
            SendAsync(HttpMethod.Post, "apps/close", authenticated: true, cancellationToken: cancellationToken);

        public Task DeleteApplicationAsync(int index, CancellationToken cancellationToken = default)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            return SendAsync(HttpMethod.Delete, $"apps/{index}", authenticated: true, cancellationToken: cancellationToken);
        }

        public Task<JsonNode?> GetPairedClientsAsync(CancellationToken cancellationToken = default) =>
            SendForJsonAsync(HttpMethod.Get, "clients/list", authenticated: true, cancellationToken: cancellationToken);

        public Task UnpairClientAsync(string uuid, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uuid);
            return SendAsync(HttpMethod.Post, "clients/unpair", new { uuid }, authenticated: true, cancellationToken);
        }

        public Task UnpairAllClientsAsync(CancellationToken cancellationToken = default) =>
            SendAsync(HttpMethod.Post, "clients/unpair-all", authenticated: true, cancellationToken: cancellationToken);

        public Task SetClientEnabledAsync(string uuid, bool enabled, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uuid);
            return SendAsync(HttpMethod.Post, "clients/update", new { uuid, enabled }, authenticated: true, cancellationToken);
        }

        public Task<JsonNode?> GetConfigurationAsync(CancellationToken cancellationToken = default) =>
            SendForJsonAsync(HttpMethod.Get, "config", authenticated: true, cancellationToken: cancellationToken);

        public Task SaveConfigurationAsync(JsonObject configuration, CancellationToken cancellationToken = default) =>
            SendAsync(HttpMethod.Post, "config", configuration, authenticated: true, cancellationToken);

        public Task<JsonNode?> GetConfigurationLocaleAsync(CancellationToken cancellationToken = default) =>
            SendForJsonAsync(HttpMethod.Get, "configLocale", authenticated: false, cancellationToken: cancellationToken);

        public Task<byte[]> GetApplicationCoverAsync(int index, CancellationToken cancellationToken = default)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            return SendForBytesAsync($"covers/{index}", cancellationToken);
        }

        public Task UploadCoverAsync(string key, string url, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentException.ThrowIfNullOrWhiteSpace(url);
            return SendAsync(HttpMethod.Post, "covers/upload", new { key, url }, authenticated: true, cancellationToken);
        }

        public Task<JsonNode?> BrowseAsync(string? path = null, CancellationToken cancellationToken = default)
        {
            var endpoint = "browse";
            if (path is not null)
            {
                endpoint += $"?path={Uri.EscapeDataString(path)}";
            }

            return SendForJsonAsync(HttpMethod.Get, endpoint, authenticated: true, cancellationToken: cancellationToken);
        }

        public Task<JsonNode?> GetLogsAsync(CancellationToken cancellationToken = default) =>
            SendForJsonAsync(HttpMethod.Get, "logs", authenticated: true, cancellationToken: cancellationToken);

        public Task ChangePasswordAsync(
            string currentUsername,
            string currentPassword,
            string newUsername,
            string newPassword,
            string confirmNewPassword,
            CancellationToken cancellationToken = default)
        {
            var body = new { currentUsername, currentPassword, newUsername, newPassword, confirmNewPassword };
            return SendAsync(HttpMethod.Post, "password", body, authenticated: true, cancellationToken);
        }

        public Task<JsonNode?> SubmitPinAsync(
            string pairingId,
            string pin,
            string name,
            CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(pairingId);
            ArgumentException.ThrowIfNullOrWhiteSpace(pin);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            return SendForJsonAsync(HttpMethod.Post, "pin", new { pairing_id = pairingId, pin, name }, authenticated: true, cancellationToken);
        }

        public Task ResetDisplayDevicePersistenceAsync(CancellationToken cancellationToken = default) =>
            SendAsync(HttpMethod.Post, "reset-display-device-persistence", authenticated: true, cancellationToken: cancellationToken);

        public Task ResetPortalTokenAsync(CancellationToken cancellationToken = default) =>
            SendAsync(HttpMethod.Post, "reset-portal-token", authenticated: true, cancellationToken: cancellationToken);

        public Task RestartAsync(CancellationToken cancellationToken = default) =>
            SendAsync(HttpMethod.Post, "restart", authenticated: true, cancellationToken: cancellationToken);

        public Task<JsonNode?> GetVirtualInputStatusAsync(CancellationToken cancellationToken = default) =>
            SendForJsonAsync(HttpMethod.Get, "virtual-input/status", authenticated: true, cancellationToken: cancellationToken);

        private async Task<JsonNode?> SendForJsonAsync(
            HttpMethod method,
            string endpoint,
            object? body = null,
            bool authenticated = true,
            CancellationToken cancellationToken = default)
        {
            using var request = CreateRequest(method, endpoint, body, authenticated);
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<JsonNode>(cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        private async Task SendAsync(
            HttpMethod method,
            string endpoint,
            object? body = null,
            bool authenticated = true,
            CancellationToken cancellationToken = default)
        {
            using var request = CreateRequest(method, endpoint, body, authenticated);
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
        }

        private async Task<byte[]> SendForBytesAsync(string endpoint, CancellationToken cancellationToken)
        {
            using var request = CreateRequest(HttpMethod.Get, endpoint, body: null, authenticated: true);
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        }

        private HttpRequestMessage CreateRequest(HttpMethod method, string endpoint, object? body, bool authenticated)
        {
            var configuration = Volatile.Read(ref _configuration)
                ?? throw new InvalidOperationException("Configure the Sunshine service before making API requests.");
            var request = new HttpRequestMessage(method, new Uri(configuration.ApiBaseUri, endpoint));
            if (authenticated)
            {
                request.Headers.Authorization = configuration.Authorization;
            }

            if (body is not null)
            {
                request.Content = JsonContent.Create(body);
            }

            return request;
        }

        private sealed record ConnectionConfiguration(Uri ApiBaseUri, AuthenticationHeaderValue Authorization);
    }
}
