using System;
using System.Collections.Generic;
using System.Linq;
using BlockChainP33.Services;

namespace BlockChainP33.Models
{
    public class Mempool
    {
        private readonly List<Transaction> _transactions;
        private readonly Dictionary<string, DateTime> _addedAt;
        private readonly TransactionService _transactionService;
        private readonly List<Block> _chain;
        private readonly TimeSpan _transactionLifetime;

        public Mempool(TransactionService transactionService, List<Block> chain, TimeSpan? transactionLifetime = null)
        {
            _transactions = new List<Transaction>();
            _addedAt = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            _transactionService = transactionService;
            _chain = chain;
            _transactionLifetime = transactionLifetime ?? TimeSpan.FromSeconds(60);
        }

        public TimeSpan TransactionLifetime => _transactionLifetime;

        public int Count => _transactions.Count;

        public IReadOnlyList<Transaction> Pending => _transactions.AsReadOnly();

        public int LastRemovedExpiredCount { get; private set; }

        public int TotalRemovedExpiredCount { get; private set; }

        public int RemoveExpiredTransactions(bool logToConsole = true)
        {
            var now = DateTime.Now;
            var expiredIds = _addedAt
                .Where(kvp => (now - kvp.Value) > _transactionLifetime)
                .Select(kvp => kvp.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (expiredIds.Count == 0)
            {
                LastRemovedExpiredCount = 0;
                return 0;
            }

            int removedCount = _transactions.RemoveAll(t => expiredIds.Contains(t.Id));
            foreach (var id in expiredIds)
            {
                _addedAt.Remove(id);
            }

            LastRemovedExpiredCount = removedCount;
            TotalRemovedExpiredCount += removedCount;

            if (logToConsole && removedCount > 0)
            {
                Console.WriteLine($"[Mempool] Видалено прострочених транзакцій (> {_transactionLifetime.TotalSeconds:0} с): {removedCount}. Зарезервовані кошти знову доступні.");
            }

            return removedCount;
        }

        public TimeSpan GetWaitingTime(string transactionId)
        {
            if (!string.IsNullOrWhiteSpace(transactionId) && _addedAt.TryGetValue(transactionId, out var addedTime))
            {
                return DateTime.Now - addedTime;
            }

            return TimeSpan.Zero;
        }

        public List<(Transaction Transaction, TimeSpan WaitingTime)> GetPendingWithWaitingTime()
        {
            var now = DateTime.Now;
            return _transactions
                .Select(tx => (
                    Transaction: tx,
                    WaitingTime: _addedAt.TryGetValue(tx.Id, out var addedTime) ? now - addedTime : TimeSpan.Zero
                ))
                .ToList();
        }

        public (bool isValid, string errorMessage) AddTransaction(Transaction transaction)
        {
            RemoveExpiredTransactions();

            if (transaction != null && _transactions.Any(t => t.Id == transaction.Id))
            {
                return (false, "Transaction already exists in the mempool.");
            }

            var validationResult = _transactionService.ValidateTransactionBalance(transaction!, _chain, _transactions);
            if (!validationResult.isValid)
            {
                return (false, validationResult.errorMessage);
            }

            _transactions.Add(transaction!);
            _addedAt[transaction!.Id] = DateTime.Now;
            return (true, string.Empty);
        }

        public List<Transaction> PeekTransactions(int max)
        {
            RemoveExpiredTransactions();
            return _transactions.OrderByDescending(order => order.Fee).Take(max).ToList();
        }

        public List<Transaction> PeekFairTransactions(int max)
        {
            RemoveExpiredTransactions();

            var selected = new List<Transaction>();
            if (max <= 0 || _transactions.Count == 0)
                return selected;

            var senderQueues = new Dictionary<string, Queue<Transaction>>(StringComparer.OrdinalIgnoreCase);
            var senderOrder = new List<string>();

            foreach (var tx in _transactions)
            {
                if (!senderQueues.TryGetValue(tx.From, out var queue))
                {
                    queue = new Queue<Transaction>();
                    senderQueues[tx.From] = queue;
                    senderOrder.Add(tx.From);
                }
                queue.Enqueue(tx);
            }

            bool addedInPass;
            do
            {
                addedInPass = false;
                foreach (var sender in senderOrder)
                {
                    if (selected.Count >= max)
                        break;

                    var queue = senderQueues[sender];
                    if (queue.Count > 0)
                    {
                        selected.Add(queue.Dequeue());
                        addedInPass = true;
                    }
                }
            } while (addedInPass && selected.Count < max);

            return selected;
        }

        public void RemoveTransactions(List<Transaction> transactions)
        {
            var idsToRemove = new HashSet<string>(transactions.Select(t => t.Id), StringComparer.OrdinalIgnoreCase);
            _transactions.RemoveAll(t => idsToRemove.Contains(t.Id));
            foreach (var id in idsToRemove)
            {
                _addedAt.Remove(id);
            }
        }
    }
}