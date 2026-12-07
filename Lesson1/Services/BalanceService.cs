using System;
using System.Collections.Generic;
using System.Linq;
using BlockChainP33.Models;

namespace BlockChainP33.Services
{
    public class BalanceService
    {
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
                        balance -= (tx.Amount + tx.Fee);
                    }
                }
            }

            return balance;
        }

        public bool HasSufficientBalance(string address, decimal amount, List<Block> chain, List<Transaction> mempool)
        {
            if (string.IsNullOrWhiteSpace(address))
                return false;

            var balance = GetBalance(address, chain);

            foreach (var transaction in mempool)
            {
                if (!transaction.IsCoinbase && transaction.From.Equals(address.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    balance -= (transaction.Amount + transaction.Fee);
                }
            }

            return balance >= amount;
        }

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
                    balance -= (tx.Amount + tx.Fee);
                }
            }

            return balance;
        }

        public decimal GetTotalPaidFees(List<Block> chain)
        {
            if (chain == null) return 0m;

            return chain
                .Where(b => b.Transactions != null)
                .SelectMany(b => b.Transactions)
                .Where(t => !t.IsCoinbase)
                .Sum(t => t.Fee);
        }

        public decimal GetTotalMinedCoinsWithoutFees(List<Block> chain)
        {
            if (chain == null) return 0m;

            decimal totalMined = 0m;
            foreach (var block in chain)
            {
                if (block.Transactions == null) continue;

                decimal coinbaseTotal = block.Transactions.Where(t => t.IsCoinbase).Sum(t => t.Amount);
                decimal blockFees = block.Transactions.Where(t => !t.IsCoinbase).Sum(t => t.Fee);
                totalMined += (coinbaseTotal - blockFees);
            }

            return totalMined;
        }
        public decimal GetTotalCreatedCoins(List<Block> chain)
        {
            if (chain == null) return 0m;

            decimal total = 0m;
            foreach (var block in chain)
            {
                if (block.Transactions == null) continue;

                foreach (var tx in block.Transactions)
                {
                    if (tx.IsCoinbase)
                    {
                        total += tx.Amount;
                    }
                }
            }

            return total;
        }
    }
}