using Newtonsoft.Json.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;

namespace KyoboChatServer.Helper
{
    public static class AppSettingsHelper
    {
        /// <summary>
        /// ✅ MaxUsers 변경 후 메모리 구성 즉시 갱신 (Program.Configuration이 없어도 작동)
        /// </summary>
        public static void UpdateMaxUsers(int newValue, IServiceProvider? serviceProvider = null)
        {
            try
            {
                string filePath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");

                if (!File.Exists(filePath))
                {
                    Console.WriteLine("⚠️ appsettings.json 파일을 찾을 수 없습니다.");
                    return;
                }

                // 1️⃣ JSON 파일 읽기 및 수정
                var json = JObject.Parse(File.ReadAllText(filePath));

                if (json["ChatSettings"] == null)
                    json["ChatSettings"] = new JObject();

                json["ChatSettings"]["MaxUsers"] = newValue;

                File.WriteAllText(filePath, json.ToString(Newtonsoft.Json.Formatting.Indented));

                Console.WriteLine($"✅ appsettings.json 갱신됨: ChatSettings.MaxUsers = {newValue}");

                // 2️⃣ IConfigurationRoot가 주입된 경우 리로드
                if (serviceProvider != null)
                {
                    var configRoot = serviceProvider.GetService<IConfiguration>() as IConfigurationRoot;
                    configRoot?.Reload();
                    Console.WriteLine("🔄 Configuration 리로드 완료");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ UpdateMaxUsers 예외: {ex.Message}");
            }
        }
    }
}
