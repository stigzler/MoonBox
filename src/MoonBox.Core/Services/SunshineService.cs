using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using System.Xml.Linq;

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

        public Task<JsonNode?> BrowseAsync(string? path = null, CancellationToken cancellationToken = default)
        {
            var endpoint = "browse";
            if (path is not null)
            {
                endpoint += $"?path={Uri.EscapeDataString(path)}";
            }

            return SendForJsonAsync(HttpMethod.Get, endpoint, authenticated: true, cancellationToken: cancellationToken);
        }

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

        public Task CloseApplicationAsync(CancellationToken cancellationToken = default) =>
            SendAsync(HttpMethod.Post, "apps/close", authenticated: true, cancellationToken: cancellationToken);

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

        public Task DeleteApplicationAsync(int index, CancellationToken cancellationToken = default)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            return SendAsync(HttpMethod.Delete, $"apps/{index}", authenticated: true, cancellationToken: cancellationToken);
        }

        public Task<byte[]> GetApplicationCoverAsync(int index, CancellationToken cancellationToken = default)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            return SendForBytesAsync($"covers/{index}", cancellationToken);
        }

        public Task<JsonNode?> GetApplicationsAsync(CancellationToken cancellationToken = default) =>
            SendForJsonAsync(HttpMethod.Get, "apps", authenticated: true, cancellationToken: cancellationToken);

        public Task<JsonNode?> GetConfigurationAsync(CancellationToken cancellationToken = default) =>
            SendForJsonAsync(HttpMethod.Get, "config", authenticated: true, cancellationToken: cancellationToken);

        public Task<JsonNode?> GetConfigurationLocaleAsync(CancellationToken cancellationToken = default) =>
            SendForJsonAsync(HttpMethod.Get, "configLocale", authenticated: false, cancellationToken: cancellationToken);

        public Task<JsonNode?> GetCsrfTokenAsync(CancellationToken cancellationToken = default) =>
                                                    SendForJsonAsync(HttpMethod.Get, "csrf-token", authenticated: true, cancellationToken: cancellationToken);
        public Task<JsonNode?> GetLogsAsync(CancellationToken cancellationToken = default) =>
            SendForJsonAsync(HttpMethod.Get, "logs", authenticated: true, cancellationToken: cancellationToken);

        public Task<JsonNode?> GetPairedClientsAsync(CancellationToken cancellationToken = default) =>
            SendForJsonAsync(HttpMethod.Get, "clients/list", authenticated: true, cancellationToken: cancellationToken);

        /// <summary>
        /// Gets the name Sunshine advertises to Moonlight, which is the <c>sunshine_name</c> setting falling back to
        /// the Sunshine host's machine name. The web API only exposes the raw config file, so the resolved value is
        /// read from the GameStream <c>serverinfo</c> endpoint instead.
        /// </summary>
        /// <returns>The advertised server name, or null if Sunshine did not report one.</returns>
        public async Task<string?> GetServerNameAsync(CancellationToken cancellationToken = default)
        {
            var configuration = Volatile.Read(ref _configuration)
                ?? throw new InvalidOperationException("Configure the Sunshine service before making API requests.");

            // The GameStream HTTP endpoint sits one port below the web UI (47990 -> 47989) and serves
            // /serverinfo without TLS or pairing. Credentials are deliberately not sent: this is plain HTTP.
            UriBuilder uriBuilder = new(configuration.ApiBaseUri)
            {
                Scheme = Uri.UriSchemeHttp,
                Port = configuration.ApiBaseUri.Port - 1,
                Path = "serverinfo",
            };

            using var request = new HttpRequestMessage(HttpMethod.Get, uriBuilder.Uri);
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            string xml = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            return XDocument.Parse(xml).Root?.Element("hostname")?.Value;
        }

        /// <summary>
        /// Resolves the name Moonlight knows this Sunshine server by, which is what the Moonlight <c>stream</c>
        /// command accepts as its host argument.
        /// </summary>
        /// <remarks>
        /// Prefers the GameStream <c>serverinfo</c> value, then the explicitly configured <c>sunshine_name</c>, and
        /// finally the URI host (Moonlight also accepts an address). This degrades gracefully when the GameStream
        /// port is remapped, such as when Sunshine sits behind a reverse proxy.
        /// </remarks>
        public async Task<string> ResolveServerNameAsync(CancellationToken cancellationToken = default)
        {
            var configuration = Volatile.Read(ref _configuration)
                ?? throw new InvalidOperationException("Configure the Sunshine service before making API requests.");

            string? name = null;

            try
            {
                name = await GetServerNameAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpRequestException or System.Xml.XmlException)
            {
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                try
                {
                    JsonNode? config = await GetConfigurationAsync(cancellationToken).ConfigureAwait(false);

                    if (config?["sunshine_name"] is JsonValue value && value.TryGetValue(out string? configuredName))
                    {
                        name = configuredName;
                    }
                }
                catch (HttpRequestException)
                {
                }
            }

            return string.IsNullOrWhiteSpace(name) ? configuration.ApiBaseUri.Host : name.Trim();
        }

        public Task<JsonNode?> GetVirtualInputStatusAsync(CancellationToken cancellationToken = default) =>
            SendForJsonAsync(HttpMethod.Get, "virtual-input/status", authenticated: true, cancellationToken: cancellationToken);

        public Task ResetDisplayDevicePersistenceAsync(CancellationToken cancellationToken = default) =>
            SendAsync(HttpMethod.Post, "reset-display-device-persistence", authenticated: true, cancellationToken: cancellationToken);

        public Task ResetPortalTokenAsync(CancellationToken cancellationToken = default) =>
            SendAsync(HttpMethod.Post, "reset-portal-token", authenticated: true, cancellationToken: cancellationToken);

        public Task RestartAsync(CancellationToken cancellationToken = default) =>
            SendAsync(HttpMethod.Post, "restart", authenticated: true, cancellationToken: cancellationToken);

        public Task SaveApplicationAsync(JsonNode application, CancellationToken cancellationToken = default) =>
                                                            SendAsync(HttpMethod.Post, "apps", application, authenticated: true, cancellationToken);
        public Task SaveConfigurationAsync(JsonObject configuration, CancellationToken cancellationToken = default) =>
            SendAsync(HttpMethod.Post, "config", configuration, authenticated: true, cancellationToken);

        public Task SetClientEnabledAsync(string uuid, bool enabled, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uuid);
            return SendAsync(HttpMethod.Post, "clients/update", new { uuid, enabled }, authenticated: true, cancellationToken);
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

        public Task UnpairAllClientsAsync(CancellationToken cancellationToken = default) =>
            SendAsync(HttpMethod.Post, "clients/unpair-all", authenticated: true, cancellationToken: cancellationToken);

        public Task UnpairClientAsync(string uuid, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uuid);
            return SendAsync(HttpMethod.Post, "clients/unpair", new { uuid }, authenticated: true, cancellationToken);
        }
        public Task UploadCoverAsync(string key, string url, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentException.ThrowIfNullOrWhiteSpace(url);
            return SendAsync(HttpMethod.Post, "covers/upload", new { key, url }, authenticated: true, cancellationToken);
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
        private sealed record ConnectionConfiguration(Uri ApiBaseUri, AuthenticationHeaderValue Authorization);
    }
}
