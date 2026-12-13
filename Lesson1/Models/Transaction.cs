using System;
using System.Text;

namespace BlockChainP33.Models
{
    public class Transaction
    {
        public string Id { get; set; } = string.Empty;
        public string From { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public DateTime Timestamp { get; set; }
        public byte[] PublicKey { get; set; } = Array.Empty<byte>();
        public byte[] Signature { get; set; } = Array.Empty<byte>();
        public bool IsCoinbase { get; set; }
        public decimal Fee { get; set; }

        public Transaction() { }

        public Transaction(string from, string to, decimal amount, byte[] publicKey, decimal fee = 0m, string? customId = null)
        {
            Id = string.IsNullOrWhiteSpace(customId) ? Guid.NewGuid().ToString() : customId.Trim();
            From = from;
            To = to;
            Amount = amount;
            Timestamp = DateTime.Now;
            PublicKey = publicKey;
            Signature = Array.Empty<byte>();
            IsCoinbase = false;
            Fee = fee;
        }

        // Фабричний метод для створення coinbase-транзакції (винагорода майнеру за блок + комісії)
        public static Transaction CreateCoinbaseTransaction(string minerAddress, decimal reward)
        {
            return new Transaction("COINBASE", minerAddress, reward, Array.Empty<byte>(), 0m, $"CB_{Guid.NewGuid().ToString("N")[..8]}")
            {
                IsCoinbase = true
            };
        }

        public string ToRawString()
        {
            return $"{Id}|{From}|{To}|{Amount}|{Fee}|{Timestamp}";
        }

        // Метод для отримання даних транзакції у вигляді масиву байтів, які будуть підписані відправником
        public byte[] GetDataToSign()
        {
            string dataToSign = $"{From}|{To}|{Amount}|{Fee}|{Timestamp}|{Id}";
            return Encoding.UTF8.GetBytes(dataToSign);
        }

        public override string ToString()
        {
            if (IsCoinbase)
            {
                return $"[COINBASE] ID: {Id}, To: {To}, Reward: +{Amount}, Timestamp: {Timestamp}";
            }

            string sigPreview = Signature != null && Signature.Length > 0
                ? Convert.ToHexString(Signature).ToLower()[..12] + "..."
                : "none";
            return $"Transaction ID: {Id}, From: {From}, To: {To}, Amount: {Amount}, Fee: {Fee}, Sig: {sigPreview}, Timestamp: {Timestamp}";
        }
    }
}