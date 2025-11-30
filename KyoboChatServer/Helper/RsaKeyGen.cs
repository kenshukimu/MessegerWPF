/*using System.Security.Cryptography;
using System.Text;

class Program
{
    static void Main()
    {
        string privatePath = "server_private.pem";
        string publicPath = "server_public.pem";

        using var rsa = RSA.Create(2048); // ✅ 2048 비트 랜덤 RSA 키 생성

        // 개인키 → PEM
        var privateKeyBytes = rsa.ExportRSAPrivateKey();
        var privatePem = PemEncode("RSA PRIVATE KEY", privateKeyBytes);
        File.WriteAllText(privatePath, privatePem);

        // 공개키 → PEM
        var publicKeyBytes = rsa.ExportRSAPublicKey();
        var publicPem = PemEncode("RSA PUBLIC KEY", publicKeyBytes);
        File.WriteAllText(publicPath, publicPem);

        Console.WriteLine("✅ RSA 키 생성 완료");
        Console.WriteLine($"개인키: {privatePath}");
        Console.WriteLine($"공개키: {publicPath}");
    }

    static string PemEncode(string label, byte[] data)
    {
        var base64 = Convert.ToBase64String(data, Base64FormattingOptions.InsertLineBreaks);
        return $"-----BEGIN {label}-----\n{base64}\n-----END {label}-----";
    }
}
*/