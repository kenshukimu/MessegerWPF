using Newtonsoft.Json;
using System.Net.Http;
using System.Text;

namespace KyoboChatClient.Class
{
    public static class HttpClientHelper
    {
        public static async Task<HttpResponseMessage> GetAsync(string url)
        {
            HttpClient _http = HttpClientFactory.Create();
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            return await _http.SendAsync(request);
        }

        public static async Task<HttpResponseMessage> PostAsync<T>(string url, T data)
        {
            HttpClient _http = HttpClientFactory.Create();
            var content = new StringContent(JsonConvert.SerializeObject(data), Encoding.UTF8, "application/json");
            var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
            return await _http.SendAsync(request);
        }

        public static async Task<HttpResponseMessage> PostAsync(string url, HttpContent content)
        {
            HttpClient _http = HttpClientFactory.Create();
            var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
            return await _http.SendAsync(request);
        }

        public static async Task<HttpResponseMessage> PutAsync<T>(string url, T data)
        {
            HttpClient _http = HttpClientFactory.Create();
            var content = new StringContent(JsonConvert.SerializeObject(data), Encoding.UTF8, "application/json");
            var request = new HttpRequestMessage(HttpMethod.Put, url) { Content = content };
            return await _http.SendAsync(request);
        }

        public static async Task<HttpResponseMessage> DeleteAsync(string url)
        {
            HttpClient _http = HttpClientFactory.Create();
            var request = new HttpRequestMessage(HttpMethod.Delete, url);
            return await _http.SendAsync(request);
        }
    }
}