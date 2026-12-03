using System;
using System.Collections.Generic;
using BlockChainP33.Models;

namespace BlockChainP33.Services
{
    public class BalanceService
    {
        // Підрахунок підтвердженого балансу адреси за всіма блоками ланцюга
        public decimal GetBalance(string address, List<Block> chain)
        {
            if (string.IsNullOrWhiteSpace(address) || chain == null)
                return 0m;

            string target = address.Trim();
            decimal balance = 0m;

            foreach (var block in chain)
            {
                if (block.Transactions == null) continue;

                foreach (var tx in block.Transactions)
                {
                    if (tx.To.Equals(target, StringComparison.OrdinalIgnoreCase))
                    {
                        balance += tx.Amount;
                    }

                    if (!tx.IsCoinbase && tx.From.Equals(target, StringComparison.OrdinalIgnoreCase))
                    {
                        balance -= tx.Amount;
                    }
                }
            }

            return balance;
        }

        // Підрахунок доступного балансу з урахуванням транзакцій, що вже чекають у Mempool
        public decimal GetAvailableBalance(string address, List<Block> chain, IEnumerable<Transaction>? pendingTransactions, string? excludeTxId = null)
        {
            decimal balance = GetBalance(address, chain);
            if (string.IsNullOrWhiteSpace(address) || pendingTransactions == null)
                return balance;

            string target = address.Trim();

            foreach (var tx in pendingTransactions)
            {
                if (tx == null || tx.IsCoinbase) continue;
                if (!string.IsNullOrWhiteSpace(excludeTxId) && tx.Id.Equals(excludeTxId, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (tx.From.Equals(target, StringComparison.OrdinalIgnoreCase))
                {
                    balance -= tx.Amount;
                }
            }

            return balance;
        }
        // Скільки всього Amount витратив конкретний користувач у підтверджених блоках
        public decimal GetSpentAmount(string address, List<Block> chain)
        {
            if (string.IsNullOrWhiteSpace(address) || chain == null)
                return 0m;

            string target = address.Trim();
            decimal spent = 0m;

            foreach (var block in chain)
            {
                if (block.Transactions == null) continue;

                foreach (var tx in block.Transactions)
                {
                    if (!tx.IsCoinbase && tx.From.Equals(target, StringComparison.OrdinalIgnoreCase))
                    {
                        spent += tx.Amount;
                    }
                }
            }

            return spent;
        }

        // Загальна сума використаного Amount по всьому ланцюгу
        public decimal GetTotalTransferredAmount(List<Block> chain, bool includeCoinbase = false)
        {
            if (chain == null) return 0m;

            decimal total = 0m;
            foreach (var block in chain)
            {
                if (block.Transactions == null) continue;

                foreach (var tx in block.Transactions)
                {
                    if (!includeCoinbase && tx.IsCoinbase) continue;
                    total += tx.Amount;
                }
            }

            return total;
        }
    }
}