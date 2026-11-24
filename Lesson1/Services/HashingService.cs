using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using BlockChainP33.Models;

namespace BlockChainP33.Services
{
    public class HashingService
    {
        public string ComputeBlockHash(Block block)
        {
            return ComputeBlockHash(block, block.Nonce);
        }

        public string ComputeBlockHash(Block block, long nonce)
        {
            var stringTransactionRaw = block.Transactions != null
                ? string.Concat(block.Transactions.Select(t => t.ToRawString()))
                : string.Empty;

            var blockData = $"{block.Index}{block.PrevHash}{block.TimeStamp}{block.Data}{stringTransactionRaw}{nonce}{block.Author}{block.DifficultyAtMining}";
            return ComputeHash(blockData);
        }

        public string ComputeBlockHashBase64(Block block)
        {
            var stringTransactionRaw = block.Transactions != null
                ? string.Concat(block.Transactions.Select(t => t.ToRawString()))
                : string.Empty;

            var blockData = $"{block.Index}{block.PrevHash}{block.TimeStamp}{block.Data}{stringTransactionRaw}{block.Nonce}{block.Author}{block.DifficultyAtMining}";
            using (var sha256 = SHA256.Create())
            {
                var bytes = Encoding.UTF8.GetBytes(blockData);
                var hashBytes = sha256.ComputeHash(bytes);
                return Convert.ToBase64String(hashBytes);
            }
        }

        private string ComputeHash(string input)
        {
            using (var sha256 = SHA256.Create())
            {
                var bytes = Encoding.UTF8.GetBytes(input);
                var hashBytes = sha256.ComputeHash(bytes);
                return BitConverter.ToString(hashBytes).Replace("-", "").ToLower();
            }
        }
    }
}