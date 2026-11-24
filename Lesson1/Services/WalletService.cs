using System;
using System.Security.Cryptography;
using BlockChainP33.Models;

namespace BlockChainP33.Services
{
    public class WalletService
    {
        public Wallet CreateWallet(string name)
        {
            // Генерація пари ключів (публічного та приватного)
            using var ecdsa = ECDsa.Create();
            var privateKey = ecdsa.ExportECPrivateKey(); // Зчитування приватного ключа
            var publicKey = ecdsa.ExportSubjectPublicKeyInfo(); // Зчитування публічного ключа

            var address = GetAddress(publicKey); // Скорочення адреси до 16 символів
            return new Wallet(name, address, publicKey, privateKey);
        }

        public string GetAddress(byte[] publicKey)
        {
            byte[] hash = SHA256.Create().ComputeHash(publicKey);
            return Convert.ToHexString(hash).ToLower()[..16];
        }

        public bool VerifySignature(byte[] data, byte[] signature, byte[] publicKey)
        {
            using var ecdsa = ECDsa.Create(); // Створення нового екземпляра ECDsa для перевірки підпису
            ecdsa.ImportSubjectPublicKeyInfo(publicKey, out _); // Імпортування публічного ключа
            return ecdsa.VerifyData(data, signature, HashAlgorithmName.SHA256); // Перевірка підпису даних за допомогою публічного ключа
        }
    }
}