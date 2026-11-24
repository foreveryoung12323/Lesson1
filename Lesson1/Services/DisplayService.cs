using System;
using BlockChainP33.Models;

namespace BlockChainP33.Services
{
    public class DisplayService
    {
        public void DisplayBlock(Block? block)
        {
            if (block == null)
            {
                Console.WriteLine("Block not found");
                Console.WriteLine(new string('-', 45));
                return;
            }
            Console.WriteLine($"Index:              {block.Index}");
            Console.WriteLine($"TimeStamp:          {block.TimeStamp}");
            Console.WriteLine($"Data:               {block.Data}");
            Console.WriteLine($"PreviousHash:       {block.PrevHash}");
            Console.WriteLine($"Hash:               {block.Hash}");
            Console.WriteLine($"Author:             {block.Author}");
            Console.WriteLine($"Nonce:              {block.Nonce}");
            Console.WriteLine($"DifficultyAtMining: {block.DifficultyAtMining}");
            Console.WriteLine($"Attempts:           {block.Attempts}");
            Console.WriteLine($"Mining Duration:    {block.MiningDuration} seconds");

            if (block.Transactions != null && block.Transactions.Count > 0)
            {
                foreach (var transaction in block.Transactions)
                {
                    Console.WriteLine($"Transaction: From {transaction.From} To {transaction.To} Amount {transaction.Amount} (ID: {transaction.Id})");
                }
            }

            Console.WriteLine(new string('-', 45));
        }

        public void DisplayChain(BlockChain blockChain)
        {
            foreach (var block in blockChain.Chain)
            {
                DisplayBlock(block);
            }
        }
    }
}