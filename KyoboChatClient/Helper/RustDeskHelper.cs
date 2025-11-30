using System.IO;

namespace KyoboChatClient.Helper
{
    public static class RustDeskHelper
    {
        public static void ApplyServerConfig(string idServer, string relayServer)
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "RustDesk", "config");

            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "config.toml");
            string content = $@"
                    id-server = ""{idServer}""
                    relay-server = ""{relayServer}""
                    key = """"
                    ";
            File.WriteAllText(path, content.Trim());
        }
    }
}