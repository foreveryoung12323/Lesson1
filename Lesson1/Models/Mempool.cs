using System;
using System.Collections.Generic;
using System.Linq;
using BlockChainP33.Services;

namespace BlockChainP33.Models
{
    public class Mempool
    {
        private readonly List<Transaction> _transactions;
        private readonly TransactionService _transactionService;

        public Mempool(TransactionService transactionService)
        {
            _transactions = new List<Transaction>();
            _transactionService = transactionService;
        }

        public int Count => _transactions.Count;

        public IReadOnlyList<Transaction> Pending => _transactions.AsReadOnly();

        public (bool isValid, string errorMessage) AddTransaction(Transaction transaction)
        {
            if (transaction == null)
            {
                return (false, "Transaction object is null.");
            }

            if (transaction.IsCoinbase)
            {
                return (false, "Coinbase transactions cannot be added manually to mempool.");
            }

            var validationResult = _transactionService.ValidateTransaction(transaction);
            if (!validationResult.isValid)
            {
                return (false, validationResult.errorMessage);
            }

            if (_transactions.Any(t => t.Id.Equals(transaction.Id, StringComparison.OrdinalIgnoreCase)))
            {
                return (false, "Transaction already exists in the mempool.");
            }

            _transactions.Add(transaction);
            return (true, string.Empty);
        }

        public List<Transaction> PeekTransactions(int max)
        {
            return _transactions.Take(max).ToList();
        }

        public void RemoveTransactions(List<Transaction> transactions)
        {
            var idsToRemove = new HashSet<string>(transactions.Select(t => t.Id), StringComparer.OrdinalIgnoreCase);
            _transactions.RemoveAll(t => idsToRemove.Contains(t.Id));
        }
        public List<Transaction> PeekFairTransactions(int maxCount)
        {
            var selected = new List<Transaction>();
            if (maxCount <= 0 || Pending == null || !Pending.Any())
                return selected;

            var senderQueues = new Dictionary<string, Queue<Transaction>>(StringComparer.OrdinalIgnoreCase);
            var senderOrder = new List<string>();

            foreach (var tx in Pending)
            {
                if (tx == null) continue;
                string senderKey = tx.From.Trim();

                if (!senderQueues.TryGetValue(senderKey, out var queue))
                {
                    queue = new Queue<Transaction>();
                    senderQueues[senderKey] = queue;
                    senderOrder.Add(senderKey);
                }

                queue.Enqueue(tx);
            }


            bool addedInPass;
            do
            {
                addedInPass = false;

                foreach (var sender in senderOrder)
                {
                    if (selected.Count >= maxCount)
                        break;

                    var queue = senderQueues[sender];
                    if (queue.Count > 0)
                    {
                        selected.Add(queue.Dequeue());
                        addedInPass = true;
                    }
                }
            } while (addedInPass && selected.Count < maxCount);

            return selected;
        }
    }
}