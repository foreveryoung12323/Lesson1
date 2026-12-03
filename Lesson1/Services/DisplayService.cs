using System;
using System.Collections.Generic;
using System.Linq;
using BlockChainP33.Models;

namespace BlockChainP33.Services
{
    public class DisplayService
    {
        public void DisplayBlock(Block? block)
        {
            if (block == null)
            {
                Console.WriteLine("Block not found.");
                Console.WriteLine(new string('-', 36));
                return;
            }

            Console.WriteLine($"Block Index: {block.Index}");
            Console.WriteLine($"Data: {block.Data}");
            Console.WriteLine($"Timestamp: {block.TimeStamp:dd.MM.yyyy HH:mm:ss}");
            Console.WriteLine($"Previous Hash: {block.PrevHash}");
            Console.WriteLine($"Block Hash: {block.Hash}");
            Console.WriteLine($"Author: {block.Author}");
            Console.WriteLine($"Nonce: {block.Nonce}");
            Console.WriteLine($"Difficulty: {block.DifficultyAtMining}");
            Console.WriteLine($"Attempts: {block.Attempts}");
            Console.WriteLine($"Mining Duration: {block.MiningDuration} seconds");

            if (block.Transactions != null && block.Transactions.Count > 0)
            {
                Console.WriteLine($"Transactions ({block.Transactions.Count}):");
                foreach (var transaction in block.Transactions)
                {
                    if (transaction.IsCoinbase)
                    {
                        Console.WriteLine($"  [COINBASE] ID: {transaction.Id} | To: {transaction.To} | Reward: +{transaction.Amount}");
                    }
                    else
                    {
                        Console.WriteLine($"  ID: {transaction.Id} | From: {transaction.From} -> To: {transaction.To} | Amount: {transaction.Amount}");
                    }
                }
            }

            Console.WriteLine(new string('-', 36));
        }

        public void DisplayChain(BlockChain blockChain)
        {
            Console.WriteLine($"Blockchain ({blockChain.Chain.Count} blocks):");
            foreach (var block in blockChain.Chain)
            {
                DisplayBlock(block);
            }

            DisplayMempool(blockChain.Mempool.Pending);
        }

        public void DisplayMempool(IEnumerable<Transaction> mempool)
        {
            var list = mempool.ToList();
            Console.WriteLine($"Mempool ({list.Count} transactions):");
            if (list.Count == 0)
            {
                Console.WriteLine("The mempool is empty.");
            }
            else
            {
                foreach (var transaction in list)
                {
                    Console.WriteLine($"  ID: {transaction.Id} | From: {transaction.From} -> To: {transaction.To} | Amount: {transaction.Amount}");
                }
            }
        }
    }
}