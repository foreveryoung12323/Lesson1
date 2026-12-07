using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using BlockChainP33.Models;

namespace BlockChainP33.Services
{
    public class MerkleProofStep
    {
        public string Hash { get; set; }
        public bool IsLeft { get; set; }

        public MerkleProofStep(string hash, bool isLeft)
        {
            Hash = hash;
            IsLeft = isLeft;
        }
    }

    public class MerkleService
    {
        public string ComputeMerkleRoot(List<Transaction>? transactions)
        {
            if (transactions == null || transactions.Count == 0)
            {
                return ComputeHash(string.Empty);
            }

            var currentLevel = transactions
                .Select(t => ComputeHash(t.ToRawString()))
                .ToList();

            while (currentLevel.Count > 1)
            {
                if (currentLevel.Count % 2 != 0)
                {
                    currentLevel.Add(currentLevel[^1]);
                }

                var nextLevel = new List<string>();
                for (int i = 0; i < currentLevel.Count; i += 2)
                {
                    nextLevel.Add(ComputeHash(currentLevel[i] + currentLevel[i + 1]));
                }

                currentLevel = nextLevel;
            }

            return currentLevel[0];
        }

        public List<MerkleProofStep> BuildMerkleProof(List<Transaction>? transactions, int txIndex)
        {
            var proof = new List<MerkleProofStep>();

            if (transactions == null || txIndex < 0 || txIndex >= transactions.Count)
            {
                return proof;
            }

            var currentLevel = transactions
                .Select(t => ComputeHash(t.ToRawString()))
                .ToList();

            int index = txIndex;

            while (currentLevel.Count > 1)
            {
                if (currentLevel.Count % 2 != 0)
                {
                    currentLevel.Add(currentLevel[^1]);
                }

                if (index % 2 == 0)
                {
                    proof.Add(new MerkleProofStep(currentLevel[index + 1], isLeft: false));
                }
                else
                {
                    proof.Add(new MerkleProofStep(currentLevel[index - 1], isLeft: true));
                }

                var nextLevel = new List<string>();
                for (int i = 0; i < currentLevel.Count; i += 2)
                {
                    nextLevel.Add(ComputeHash(currentLevel[i] + currentLevel[i + 1]));
                }

                currentLevel = nextLevel;
                index /= 2;
            }

            return proof;
        }

        public bool VerifyMerkleProof(Transaction transaction, List<MerkleProofStep> proof, string merkleRoot)
        {
            if (transaction == null || proof == null || string.IsNullOrEmpty(merkleRoot))
            {
                return false;
            }

            string currentHash = ComputeHash(transaction.ToRawString());

            foreach (var step in proof)
            {
                currentHash = step.IsLeft
                    ? ComputeHash(step.Hash + currentHash)
                    : ComputeHash(currentHash + step.Hash);
            }

            return currentHash == merkleRoot;
        }

        public List<List<string>> GetMerkleTreeLevels(List<Transaction>? transactions)
        {
            var levels = new List<List<string>>();
            if (transactions == null || transactions.Count == 0)
            {
                return levels;
            }

            var currentLevel = transactions
                .Select(t => ComputeHash(t.ToRawString()))
                .ToList();

            levels.Add(new List<string>(currentLevel));

            while (currentLevel.Count > 1)
            {
                if (currentLevel.Count % 2 != 0)
                {
                    currentLevel.Add(currentLevel[^1]);
                }

                var nextLevel = new List<string>();
                for (int i = 0; i < currentLevel.Count; i += 2)
                {
                    nextLevel.Add(ComputeHash(currentLevel[i] + currentLevel[i + 1]));
                }

                levels.Add(nextLevel);
                currentLevel = nextLevel;
            }

            return levels;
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