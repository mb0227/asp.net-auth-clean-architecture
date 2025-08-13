using Microsoft.Extensions.Configuration;
using System.Security.Cryptography;
using System.Text;

namespace CommonOperations.Encryption
{
    public class Encryption
    {
        public static string EncryptPassword(string password, IConfiguration config)
        {
            string secretKey = config["Encryption:SecretKey"]!;
            string ivKey = config["Encryption:IV"]!;

            using (Aes aes = Aes.Create())
            {
                aes.Key = Encoding.UTF8.GetBytes(secretKey);
                aes.IV = Encoding.UTF8.GetBytes(ivKey);
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;

                using (var ms = new MemoryStream())
                using (var encryptor = aes.CreateEncryptor(aes.Key, aes.IV))
                using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
                {
                    byte[] plainBytes = Encoding.UTF8.GetBytes(password);
                    cs.Write(plainBytes, 0, plainBytes.Length);
                    cs.FlushFinalBlock();
                    return Convert.ToBase64String(ms.ToArray());
                }
            }
        }
    }
}
