using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using System.Net.Http;
using System.Text;

namespace KyoboChatClient.Helper
{
    public static class JsonHelper
    {
        private static readonly JsonSerializerSettings _settings = new JsonSerializerSettings
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            NullValueHandling = NullValueHandling.Ignore,
            StringEscapeHandling = StringEscapeHandling.Default // ✅ HTML 태그 이스케이프 방지
        };

        public static string ToJson(object obj)
        {
            var json = JsonConvert.SerializeObject(obj, _settings);

            // 디버깅 로그
            System.Diagnostics.Debug.WriteLine("직렬화 결과: " + json);

            return json;
        }


        public static StringContent ToHttpContent(object obj)
        {
            var json = JsonConvert.SerializeObject(obj, _settings);

            // 디버깅용 확인 (로그 출력)
            System.Diagnostics.Debug.WriteLine("직렬화 결과: " + json);

            return new StringContent(json, Encoding.UTF8, "application/json");
        }
    }
}
