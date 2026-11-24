using System;
using System.Text;

namespace BlockChainP33.Models
{
    public class Transaction
    {
        // Ідентифікатор транзакції
        public string Id { get; set; }
        // Адреса відправника
        public string From { get; set; }
        // Адреса отримувача
        public string To { get; set; }
        // Сума переказу
        public decimal Amount { get; set; }
        // Дата та час створення транзакції
        public DateTime Timestamp { get; set; }
        // Публічний ключ відправника
        public byte[] PublicKey { get; set; }
        // Підпис транзакції за допомогою приватного ключа
        public byte[] Signature { get; set; }

        // Конструктор для створення транзакції з публічним ключем
        public Transaction(string from, string to, decimal amount, byte[] publicKey, string? customId = null)
        {
            Id = string.IsNullOrWhiteSpace(customId) ? Guid.NewGuid().ToString() : customId.Trim();
            From = from;
            To = to;
            Amount = amount;
            Timestamp = DateTime.Now;
            PublicKey = publicKey;
            Signature = Array.Empty<byte>();
        }

        // Метод для отримання рядкового представлення транзакції (включаючи підпис для хешування блока)
        public string ToRawString()
        {
            string pubKeyStr = PublicKey != null ? Convert.ToBase64String(PublicKey) : string.Empty;
            string sigStr = Signature != null ? Convert.ToBase64String(Signature) : string.Empty;
            return $"{Id}|{From}|{To}|{Amount}|{Timestamp}|{pubKeyStr}|{sigStr}";
        }

        // Метод для отримання даних транзакції у вигляді масиву байтів, які будуть підписані відправником
        public byte[] GetDataToSign()
        {
            string dataToSign = $"{From}{To}{Amount}{Timestamp}";
            return Encoding.UTF8.GetBytes(dataToSign);
        }

        // Метод для отримання рядкового представлення транзакції
        public override string ToString()
        {
            string sigPreview = Signature != null && Signature.Length > 0
                ? Convert.ToHexString(Signature).ToLower()[..12] + "..."
                : "none";
            return $"Transaction ID: {Id}, From: {From}, To: {To}, Amount: {Amount}, Sig: {sigPreview}, Timestamp: {Timestamp}";
        }
    }
}