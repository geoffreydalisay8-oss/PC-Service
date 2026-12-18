using System;
using System.Configuration;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace PCServicesSystem
{
    internal sealed class ApiClient : IDisposable
    {
        internal static string AccessToken { get; set; } = string.Empty;
        internal static int SelectedCompanyId { get; set; } = 0;
        private readonly HttpClient _httpClient;

        internal ApiClient()
        {
            var baseUrl = ConfigurationManager.AppSettings["ApiBaseUrl"];
            Uri uri;
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out uri))
                throw new InvalidOperationException("Set a valid ApiBaseUrl in PC Service.exe.config.");

            int companyId = SelectedCompanyId;
            if (companyId <= 0 && (!int.TryParse(ConfigurationManager.AppSettings["CompanyId"], out companyId) || companyId <= 0))
                throw new InvalidOperationException("Set a valid CompanyId in PC Service.exe.config.");

            _httpClient = new HttpClient { BaseAddress = new Uri(uri.AbsoluteUri.TrimEnd('/') + "/") };
            if (!string.IsNullOrWhiteSpace(AccessToken))
                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AccessToken);
            CompanyPath = "api/companies/" + companyId + "/";
        }

        internal Uri BaseAddress { get { return _httpClient.BaseAddress; } }
        internal string CompanyPath { get; private set; }

        internal async Task<T> GetAsync<T>(string relativeUri)
        {
            using (var response = await _httpClient.GetAsync(relativeUri))
            {
                await EnsureSuccessAsync(response);
                return await response.Content.ReadFromJsonAsync<T>();
            }
        }

        internal async Task<TResponse> PostForAsync<TRequest, TResponse>(string relativeUri, TRequest request)
        {
            using (var response = await _httpClient.PostAsJsonAsync(relativeUri, request))
            {
                await EnsureSuccessAsync(response);
                return await response.Content.ReadFromJsonAsync<TResponse>();
            }
        }

        internal async Task DeleteAsync(string relativeUri)
        {
            using (var response = await _httpClient.DeleteAsync(relativeUri))
                await EnsureSuccessAsync(response);
        }

        internal async Task PostAsync<T>(string relativeUri, T request)
        {
            using (var response = await _httpClient.PostAsJsonAsync(relativeUri, request))
                await EnsureSuccessAsync(response);
        }

        internal async Task PutAsync<T>(string relativeUri, T request)
        {
            using (var response = await _httpClient.PutAsJsonAsync(relativeUri, request))
                await EnsureSuccessAsync(response);
        }

        internal async Task SendAsync<T>(HttpMethod method, string relativeUri, T requestBody)
        {
            using (var request = new HttpRequestMessage(method, relativeUri)
            {
                Content = JsonContent.Create(requestBody)
            })
            using (var response = await _httpClient.SendAsync(request))
                await EnsureSuccessAsync(response);
        }

        private static async Task EnsureSuccessAsync(HttpResponseMessage response)
        {
            if (response.IsSuccessStatusCode)
                return;

            var responseBody = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                "API returned " + (int)response.StatusCode + " " + response.ReasonPhrase +
                (string.IsNullOrWhiteSpace(responseBody) ? "." : ": " + responseBody));
        }

        public void Dispose()
        {
            _httpClient.Dispose();
        }
    }
}
