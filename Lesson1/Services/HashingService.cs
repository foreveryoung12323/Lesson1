using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using BlockChainP33.Models;

namespace BlockChainP33.Services
{
    public class HashingService
    {
        private readonly MerkleService _merkleService = new MerkleService();

        public string ComputeBlockHash(Block block)
        {
            return ComputeBlockHash(block, block.Nonce);
        }

        public string ComputeBlockHash(Block block, long nonce)
        {
            string merkleRoot = string.IsNullOrEmpty(block.MerkleRoot)
                ? _merkleService.ComputeMerkleRoot(block.Transactions)
                : block.MerkleRoot;

            var blockData = $"{block.Index}{block.PrevHash}{block.TimeStamp}{block.Data}{merkleRoot}{nonce}{block.Author}{block.DifficultyAtMining}";
            return ComputeHash(blockData);
        }

        public string ComputeMerkleRoot(List<Transaction>? transactions)
        {
            return _merkleService.ComputeMerkleRoot(transactions);
        }

        private string ComputeHash(string input)
        {
            using var sha256 = SHA256.Create();
            var bytes = Encoding.UTF8.GetBytes(input);
            var hashBytes = sha256.ComputeHash(bytes);
            return BitConverter.ToString(hashBytes).Replace("-", "").ToLower();
        }
    }
}