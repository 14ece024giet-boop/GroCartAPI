using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace GroCartAPI.Utility.StaticClass
{
    public static class CryptoHelper
    {
        // AES key must be 16, 24 or 32 bytes long. 
        // Here it's exactly 32 bytes (characters).
        private static readonly byte[] Key = Encoding.UTF8.GetBytes("your-32-char-long-secret-key!!!!");

        // Initialization Vector must be exactly 16 bytes.
        private static readonly byte[] IV = Encoding.UTF8.GetBytes("1234567890ABCDEF");

        public static string EncryptString(string plainText)
        {
            using Aes aes = Aes.Create();
            aes.Key = Key;
            aes.IV = IV;

            using MemoryStream memoryStream = new();
            using (CryptoStream cryptoStream = new(memoryStream, aes.CreateEncryptor(), CryptoStreamMode.Write))
            using (StreamWriter streamWriter = new(cryptoStream))
            {
                streamWriter.Write(plainText);
            }

            byte[] encrypted = memoryStream.ToArray();
            return Convert.ToBase64String(encrypted);
        }
        
        public static string DecryptString(string cipherText)
        {
            byte[] buffer = Convert.FromBase64String(cipherText);

            using Aes aes = Aes.Create();
            aes.Key = Key;
            aes.IV = IV;

            using MemoryStream memoryStream = new(buffer);
            using CryptoStream cryptoStream = new(memoryStream, aes.CreateDecryptor(), CryptoStreamMode.Read);
            using StreamReader streamReader = new(cryptoStream);
            return streamReader.ReadToEnd();
        }
    }
}
