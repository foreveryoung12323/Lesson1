using System;
using System.Security.Cryptography;

namespace BlockChainP33.Models
{
    public class Wallet
    {
        public string Name { get; set; }
        public string Address { get; set; }
        public byte[] PublicKey { get; set; }
        private byte[] _privateKey;

        public Wallet(string name, string address, byte[] publicKey, byte[] privateKey)
        {
            Name = name;
            Address = address;
            PublicKey = publicKey;
            _privateKey = privateKey;
        }

        // Метод для підпису даних за допомогою приватного ключа
        public byte[] Sign(byte[] data)
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportECPrivateKey(_privateKey, out _); // Імпортування приватного ключа
            return ecdsa.SignData(data, HashAlgorithmName.SHA256);
        }
    }
}