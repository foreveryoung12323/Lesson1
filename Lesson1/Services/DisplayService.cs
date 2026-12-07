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
            Console.WriteLine($"Merkle Root: {block.MerkleRoot}");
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
                        Console.WriteLine($"  ID: {transaction.Id} | From: {transaction.From} -> To: {transaction.To} | Amount: {transaction.Amount} | Fee: {transaction.Fee}");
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

            DisplayMempool(blockChain.Mempool);
        }

        public void DisplayMempool(Mempool mempool)
        {
            int removedNow = mempool.RemoveExpiredTransactions(logToConsole: false);
            var items = mempool.GetPendingWithWaitingTime();

            Console.WriteLine($"Mempool ({items.Count} активних транзакцій | видалено прострочених зараз: {removedNow}, усього за сесію: {mempool.TotalRemovedExpiredCount}):");
            if (items.Count == 0)
            {
                Console.WriteLine("  The mempool is empty.");
            }
            else
            {
                foreach (var (transaction, waitingTime) in items)
                {
                    double remaining = Math.Max(0, (mempool.TransactionLifetime - waitingTime).TotalSeconds);
                    Console.WriteLine($"  ID: {transaction.Id} | From: {transaction.From} -> To: {transaction.To} | Amount: {transaction.Amount} | Fee: {transaction.Fee} | Очікує: {waitingTime.TotalSeconds:F1} с (залишилось: {remaining:F1} с)");
                }
            }
        }

        public void DisplayMempool(IEnumerable<Transaction> mempool)
        {
            var list = mempool.ToList();
            Console.WriteLine($"Mempool ({list.Count} transactions):");
            if (list.Count == 0)
            {
                Console.WriteLine("  The mempool is empty.");
            }
            else
            {
                foreach (var transaction in list)
                {
                    Console.WriteLine($"  ID: {transaction.Id} | From: {transaction.From} -> To: {transaction.To} | Amount: {transaction.Amount} | Fee: {transaction.Fee}");
                }
            }
        }

        public void DisplayEconomyAudit(BlockChain blockChain, IEnumerable<Wallet> wallets)
        {
            var walletList = wallets.ToList();
            decimal totalWalletsBalance = 0m;

            Console.WriteLine("==========================================");
            Console.WriteLine("              ECONOMY AUDIT               ");
            Console.WriteLine("==========================================");
            Console.WriteLine("Поточний баланс кожного гаманця:");

            foreach (var wallet in walletList)
            {
                decimal balance = blockChain.GetBalance(wallet.Address);
                totalWalletsBalance += balance;
                Console.WriteLine($"  {wallet.Name,-8} ({wallet.Address}): {balance}");
            }

            decimal totalPaidFees = blockChain.GetTotalPaidFees();
            decimal totalMinedWithoutFees = blockChain.GetTotalMinedCoinsWithoutFees();

            Console.WriteLine(new string('-', 42));
            Console.WriteLine($"Сума балансів усіх гаманців:                     {totalWalletsBalance}");
            Console.WriteLine($"Загальна сума сплачених комісій:                 {totalPaidFees}");
            Console.WriteLine($"Монети, створені майнінгом (без комісій):        {totalMinedWithoutFees}");
            Console.WriteLine($"Баланс емісії (Сума гаманців == Намайнено):      {totalWalletsBalance == totalMinedWithoutFees}");
        }
        public void DisplayMiningStatistics(BlockChain blockChain)
        {
            int minedBlocks = blockChain.Chain.Count(b => b.Index > 0);
            int coinbaseCount = blockChain.Chain
                .Where(b => b.Transactions != null)
                .SelectMany(b => b.Transactions)
                .Count(t => t.IsCoinbase);
            decimal totalCreatedCoins = blockChain.GetTotalCreatedCoins();

            Console.WriteLine("Статистика майнінгу:");
            Console.WriteLine($"  Усього блоків у ланцюгу: {blockChain.Chain.Count} (замайнено: {minedBlocks})");
            Console.WriteLine($"  Кількість Coinbase-транзакцій: {coinbaseCount}");
            Console.WriteLine($"  Створено монет у блокчейні: {totalCreatedCoins}");
        }
        public void DisplayMerkleVerification(BlockChain blockChain, string txId)
        {
            var (block, txIndex, proof, levels) = blockChain.GetTransactionMerkleDetails(txId);
            bool isVerified = blockChain.VerifyTransactionInChain(txId);

            if (block == null)
            {
                Console.WriteLine($"Транзакцію з ID '{txId}' не знайдено в ланцюгу. VerifyTransactionInChain = {isVerified}");
                return;
            }

            Console.WriteLine($"Блок #{block.Index} | Усього транзакцій у блоці: {block.Transactions.Count} | Позиція txIndex: {txIndex}");
            Console.WriteLine($"MerkleRoot блока: {block.MerkleRoot}");
            Console.WriteLine($"Рівнів у дереві Меркла: {levels.Count}");

            for (int i = 0; i < levels.Count; i++)
            {
                string label = i == 0 ? "Листки" : (i == levels.Count - 1 ? "Корінь" : $"Рівень {i}");
                Console.WriteLine($"  {label}: {string.Join(" | ", levels[i].Select(h => h[..10] + "..."))}");
            }

            Console.WriteLine($"Довжина доказу (Proof Count): {proof.Count}");
            for (int i = 0; i < proof.Count; i++)
            {
                string side = proof[i].IsLeft ? "Left" : "Right";
                Console.WriteLine($"  Крок {i + 1}: [{side}] {proof[i].Hash}");
            }

            Console.WriteLine($"VerifyTransactionInChain(\"{txId}\"): {isVerified}");
        }
    }
}