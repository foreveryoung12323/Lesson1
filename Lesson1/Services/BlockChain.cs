using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using BlockChainP33.Models;

namespace BlockChainP33.Services
{
    public class BlockChain
    {
        public List<Block> Chain { get; set; }

        private readonly HashingService _hashingService;
        private readonly MiningService _miningService;
        private readonly WalletService _walletService;
        private readonly TransactionService _transactionService;
        private readonly BalanceService _balanceService;

        public Mempool Mempool { get; private set; }
        public int Difficulty { get; private set; } = 1;

        public readonly decimal _targetBlockTime = 0.25m;
        public readonly int _adjustEveryNBlocks = 3;
        public readonly decimal _miningReward = 10m; // Винагорода майнеру за видобутий блок
        public readonly int maxTransactionsPerBlock = 3; // Максимум транзакцій із мемпулу за один блок

        public BlockChain()
        {
            Chain = new List<Block>();
            _hashingService = new HashingService();
            _miningService = new MiningService(_hashingService);
            _transactionService = new TransactionService();
            _walletService = new WalletService();
            _balanceService = new BalanceService();
            Mempool = new Mempool(_transactionService);
            AddGenesisBlock();
        }

        public BlockChain(int difficulty, decimal targetBlockTime = 0.25m, int adjustEveryNBlocks = 3)
        {
            Chain = new List<Block>();
            _hashingService = new HashingService();
            _miningService = new MiningService(_hashingService);
            _transactionService = new TransactionService();
            _walletService = new WalletService();
            _balanceService = new BalanceService();
            Mempool = new Mempool(_transactionService);
            this.Difficulty = difficulty;
            this._targetBlockTime = targetBlockTime;
            this._adjustEveryNBlocks = adjustEveryNBlocks;
            AddGenesisBlock();
        }

        private void AddGenesisBlock()
        {
            var genesisBlock = new Block
            {
                Index = 0,
                Data = "Genesis Block",
                Transactions = new List<Transaction>(),
                Author = "System",
                PrevHash = "0",
                TimeStamp = DateTime.Parse("2023-06-01")
            };

            _miningService.MineBlock(genesisBlock, 1);
            Chain.Add(genesisBlock);
        }

        // Безпечне додавання транзакції в Mempool із перевіркою підпису та балансу
        public (bool isValid, string errorMessage) AddTransactionToMempool(Transaction transaction, bool checkBalance = true)
        {
            if (checkBalance)
            {
                var balanceCheck = _transactionService.ValidateBalance(transaction, Chain, Mempool.Pending.ToList());
                if (!balanceCheck.isValid)
                {
                    return (false, balanceCheck.errorMessage);
                }
            }

            return Mempool.AddTransaction(transaction);
        }

        public decimal GetCurrentReward()
        {
            const int halvingInterval = 5;
            int minedBlocks = Math.Max(0, Chain.Count - 1);
            int halvings = minedBlocks / halvingInterval;

            if (halvings >= 64)
                return 0m;

            decimal reward = _miningReward;
            for (int i = 0; i < halvings; i++)
            {
                reward /= 2m;
            }

            return reward;
        }

        public bool MineBlock(
            string minerAddress,
            bool allowEmptyBlock = false,
            bool checkBalances = true,
            bool fairSelection = true,
            int? maxTransactionsOverride = null)
        {
            if (string.IsNullOrWhiteSpace(minerAddress))
            {
                Console.WriteLine("[ВІДХИЛЕНО] Не вказано адресу майнера.");
                return false;
            }

            int blockTxLimit = maxTransactionsOverride ?? maxTransactionsPerBlock;
            var pendingTransactions = fairSelection
                ? Mempool.PeekFairTransactions(blockTxLimit)
                : Mempool.PeekTransactions(blockTxLimit);

            if (pendingTransactions.Count == 0 && !allowEmptyBlock)
            {
                Console.WriteLine("No transactions to mine.");
                return false;
            }

            decimal currentReward = GetCurrentReward();
            var blockTransactions = new List<Transaction>(pendingTransactions);
            var coinBaseTransaction = Transaction.CreateCoinbaseTransaction(minerAddress.Trim(), currentReward);
            blockTransactions.Insert(0, coinBaseTransaction);

            bool added = AddBlock(blockTransactions, minerAddress.Trim(), checkBalances: checkBalances);
            if (added)
            {
                Mempool.RemoveTransactions(pendingTransactions);
            }
            return added;
        }

        // Повна перевірка списку транзакцій до створення блоку та запуску майнінгу
        public bool ValidateTransactionsBeforeMining(List<Transaction> transactions, out string errorMessage, bool checkBalances = false)
        {
            if (transactions == null)
            {
                errorMessage = "Список транзакцій не може бути null.";
                return false;
            }

            var batchIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < transactions.Count; i++)
            {
                var tx = transactions[i];
                int position = i + 1;

                var fieldValidation = _transactionService.ValidateTransaction(tx);
                if (!fieldValidation.isValid)
                {
                    string txLabel = tx != null && !string.IsNullOrWhiteSpace(tx.Id) ? tx.Id : "без ID";
                    errorMessage = $"Транзакція #{position} (ID: '{txLabel}') має неправильні дані: {fieldValidation.errorMessage}";
                    return false;
                }

                if (checkBalances)
                {
                    var balanceValidation = _transactionService.ValidateBalance(tx, Chain, Mempool.Pending.ToList());
                    if (!balanceValidation.isValid)
                    {
                        errorMessage = $"Транзакція #{position} (ID: '{tx.Id}') не пройшла перевірку балансу: {balanceValidation.errorMessage}";
                        return false;
                    }
                }

                string normalizedId = tx.Id.Trim();

                if (!batchIds.Add(normalizedId))
                {
                    errorMessage = $"Дублікат ID '{normalizedId}' всередині нового блоку (повтор на позиції #{position} із {transactions.Count}).";
                    return false;
                }

                var existingInChain = FindTransactionById(normalizedId);
                if (existingInChain != null)
                {
                    errorMessage = $"Транзакція з ID '{normalizedId}' (позиція #{position}) вже існує в Blockchain у блоці #{existingInChain.Value.BlockIndex}.";
                    return false;
                }
            }

            errorMessage = string.Empty;
            return true;
        }

        public void AddBlock(string data, string author = "System")
        {
            var lastBlock = Chain[Chain.Count - 1];
            var newBlock = new Block
            {
                Index = lastBlock.Index + 1,
                Data = data,
                Transactions = new List<Transaction>(),
                Author = author,
                PrevHash = lastBlock.Hash,
                TimeStamp = DateTime.Now
            };

            _miningService.MineBlock(newBlock, Difficulty);
            Chain.Add(newBlock);
            AdjustDifficulty();
        }

        public bool AddBlock(List<Transaction> transactions, string author = "System", bool checkBalances = false)
        {
            if (!ValidateTransactionsBeforeMining(transactions, out string errorMessage, checkBalances))
            {
                Console.WriteLine($"[ВІДХИЛЕНО] Блок не створено, майнінг не запускався. Причина: {errorMessage}");
                return false;
            }

            var transactionCopy = new List<Transaction>(transactions);

            var lastBlock = Chain[Chain.Count - 1];
            var newBlock = new Block
            {
                Index = lastBlock.Index + 1,
                Data = $"Transactions count: {transactionCopy.Count}",
                Transactions = transactionCopy,
                Author = author,
                PrevHash = lastBlock.Hash,
                TimeStamp = DateTime.Now
            };

            _miningService.MineBlock(newBlock, Difficulty);
            Chain.Add(newBlock);
            AdjustDifficulty();
            return true;
        }

        public async Task<long> AddBlockAsync(string data, string author = "System")
        {
            var lastBlock = Chain[Chain.Count - 1];
            var newBlock = new Block
            {
                Index = lastBlock.Index + 1,
                Data = data,
                Transactions = new List<Transaction>(),
                Author = author,
                PrevHash = lastBlock.Hash,
                TimeStamp = DateTime.Now
            };

            long attempts = await _miningService.MineBlockAsync(newBlock, Difficulty);
            Chain.Add(newBlock);
            AdjustDifficulty();
            return attempts;
        }

        public async Task<long> AddBlockParallelAsync(string data, string author = "System")
        {
            var lastBlock = Chain[Chain.Count - 1];
            var newBlock = new Block
            {
                Index = lastBlock.Index + 1,
                Data = data,
                Transactions = new List<Transaction>(),
                Author = author,
                PrevHash = lastBlock.Hash,
                TimeStamp = DateTime.Now
            };

            long attempts = await _miningService.MineBlockParallelAsync(newBlock, Difficulty);
            Chain.Add(newBlock);
            AdjustDifficulty();
            return attempts;
        }

        public async Task<long> AddBlockParallelAsync(List<Transaction> transactions, string author = "System")
        {
            if (!ValidateTransactionsBeforeMining(transactions, out string errorMessage))
            {
                Console.WriteLine($"[ВІДХИЛЕНО] Блок не створено, майнінг не запускався. Причина: {errorMessage}");
                return -1;
            }

            var transactionCopy = new List<Transaction>(transactions);

            var lastBlock = Chain[Chain.Count - 1];
            var newBlock = new Block
            {
                Index = lastBlock.Index + 1,
                Data = $"Transactions count: {transactionCopy.Count}",
                Transactions = transactionCopy,
                Author = author,
                PrevHash = lastBlock.Hash,
                TimeStamp = DateTime.Now
            };

            long attempts = await _miningService.MineBlockParallelAsync(newBlock, Difficulty);
            Chain.Add(newBlock);
            AdjustDifficulty();
            return attempts;
        }

        public (Transaction Tx, int BlockIndex)? FindTransactionById(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return null;

            string targetId = id.Trim();
            foreach (var block in Chain)
            {
                if (block.Transactions == null) continue;

                var foundTx = block.Transactions.FirstOrDefault(t =>
                    t.Id.Equals(targetId, StringComparison.OrdinalIgnoreCase));

                if (foundTx != null)
                {
                    return (foundTx, block.Index);
                }
            }

            return null;
        }

        public List<(Transaction Tx, int BlockIndex)> GetTransactionsByUser(string user, string filter = "all")
        {
            var results = new List<(Transaction Tx, int BlockIndex)>();
            if (string.IsNullOrWhiteSpace(user))
                return results;

            string targetUser = user.Trim();

            foreach (var block in Chain)
            {
                if (block.Transactions == null) continue;

                foreach (var tx in block.Transactions)
                {
                    bool isSender = !tx.IsCoinbase && tx.From.Equals(targetUser, StringComparison.OrdinalIgnoreCase);
                    bool isRecipient = tx.To.Equals(targetUser, StringComparison.OrdinalIgnoreCase);

                    if (filter == "sent" && isSender)
                    {
                        results.Add((tx, block.Index));
                    }
                    else if (filter == "received" && isRecipient)
                    {
                        results.Add((tx, block.Index));
                    }
                    else if (filter == "all" && (isSender || isRecipient))
                    {
                        results.Add((tx, block.Index));
                    }
                }
            }

            return results;
        }

        public decimal GetBalance(string user)
        {
            return _balanceService.GetBalance(user, Chain);
        }

        public void PrintBalances(Dictionary<string, string>? addressToName = null)
        {
            var users = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var block in Chain)
            {
                if (block.Transactions == null) continue;
                foreach (var tx in block.Transactions)
                {
                    if (!tx.IsCoinbase && !string.IsNullOrWhiteSpace(tx.From))
                        users.Add(tx.From);
                    if (!string.IsNullOrWhiteSpace(tx.To))
                        users.Add(tx.To);
                }
            }

            if (users.Count == 0)
            {
                Console.WriteLine("У підтверджених блоках поки немає транзакцій.");
                return;
            }

            Console.WriteLine("\n--- Рух коштів та баланси гаманців ---");
            foreach (var user in users)
            {
                decimal received = 0m;
                decimal sent = 0m;

                foreach (var block in Chain)
                {
                    if (block.Transactions == null) continue;
                    foreach (var tx in block.Transactions)
                    {
                        if (tx.To.Equals(user, StringComparison.OrdinalIgnoreCase))
                            received += tx.Amount;
                        if (!tx.IsCoinbase && tx.From.Equals(user, StringComparison.OrdinalIgnoreCase))
                            sent += tx.Amount;
                    }
                }

                string label = addressToName != null && addressToName.TryGetValue(user, out var ownerName)
                    ? $"{ownerName} ({user})"
                    : user;

                decimal net = _balanceService.GetBalance(user, Chain);
                Console.WriteLine($"Гаманець: {label,-26} | Прийшло: +{received,-8} | Пішло: -{sent,-8} | Підсумковий баланс: {net}");
            }
            Console.WriteLine("--------------------------------------\n");
        }

        private void AdjustDifficulty()
        {
            int minedBlocks = Chain.Count - 1;
            if (minedBlocks == 0 || minedBlocks % _adjustEveryNBlocks != 0)
            {
                return;
            }

            var recentBlocks = Chain.Where(b => b.Index > 0).TakeLast(_adjustEveryNBlocks).ToList();
            if (recentBlocks.Count == 0) return;

            var avgTime = recentBlocks.Average(b => b.MiningDuration);
            if (avgTime < _targetBlockTime)
            {
                Difficulty++;
                Console.WriteLine($"Difficulty increased to {Difficulty} (avg time: {avgTime:F4}s)");
            }
            else if (avgTime > _targetBlockTime)
            {
                Difficulty = Math.Max(1, Difficulty - 1);
                Console.WriteLine($"Difficulty decreased to {Difficulty} (avg time: {avgTime:F4}s)");
            }
        }

        public void PrintDifficultyHistory()
        {
            Console.WriteLine("\n--- Difficulty History ---");
            foreach (var block in Chain)
            {
                Console.WriteLine($"Block #{block.Index} | Difficulty: {block.DifficultyAtMining} | Attempts: {block.Attempts} | MiningDuration: {block.MiningDuration:F4}s");
            }
            Console.WriteLine("--------------------------\n");
        }

        public Block? FindFirstInvalidBlock()
        {
            int checkedTransactions = 0;

            for (int i = 0; i < Chain.Count; i++)
            {
                var currentBlock = Chain[i];

                string computedHash = _hashingService.ComputeBlockHash(currentBlock);
                if (currentBlock.Hash != computedHash)
                {
                    Console.WriteLine($"[Invalid Block] Block #{currentBlock.Index}: Invalid Hash (stored hash does not match computed block/transaction data).");
                    return currentBlock;
                }

                string target = new string('0', currentBlock.DifficultyAtMining);
                if (!currentBlock.Hash.StartsWith(target))
                {
                    Console.WriteLine($"[Invalid Block] Block #{currentBlock.Index}: Proof of Work mismatch (hash does not start with {currentBlock.DifficultyAtMining} zeros required at mining).");
                    return currentBlock;
                }

                if (i > 0)
                {
                    var previousBlock = Chain[i - 1];
                    if (currentBlock.PrevHash != previousBlock.Hash)
                    {
                        Console.WriteLine($"[Invalid Block] Block #{currentBlock.Index}: Broken PreviousHash (does not match Block #{previousBlock.Index} Hash).");
                        return currentBlock;
                    }
                }

                if (currentBlock.Transactions != null)
                {
                    foreach (var tx in currentBlock.Transactions)
                    {
                        var txValidation = _transactionService.ValidateTransaction(tx);
                        if (!txValidation.isValid)
                        {
                            Console.WriteLine($"[Invalid Block] Block #{currentBlock.Index}: Invalid Transaction (ID: {tx.Id}) - {txValidation.errorMessage}");
                            return currentBlock;
                        }
                        checkedTransactions++;
                    }
                }
            }

            Console.WriteLine($"[Valid] No invalid blocks found. Checked {Chain.Count} blocks and {checkedTransactions} transactions.");
            return null;
        }

        public void RepairChain(int startIndex)
        {
            if (startIndex < 0 || startIndex >= Chain.Count)
            {
                Console.WriteLine($"Invalid start index for repair: {startIndex}");
                return;
            }

            var stopwatch = Stopwatch.StartNew();
            int reminedBlocksCount = 0;
            long totalAttempts = 0;

            for (int i = startIndex; i < Chain.Count; i++)
            {
                var currentBlock = Chain[i];

                if (i == 0)
                {
                    currentBlock.PrevHash = "0";
                }
                else
                {
                    currentBlock.PrevHash = Chain[i - 1].Hash;
                }

                int blockDiff = currentBlock.DifficultyAtMining > 0 ? currentBlock.DifficultyAtMining : Difficulty;
                long attempts = _miningService.MineBlock(currentBlock, blockDiff);
                totalAttempts += attempts;
                reminedBlocksCount++;

                Console.WriteLine($"[Repair] Block #{currentBlock.Index} re-mined! Hash: {currentBlock.Hash} | Attempts: {attempts}");
            }

            stopwatch.Stop();
            Console.WriteLine($"Re-mined Blocks Count: {reminedBlocksCount}");
            Console.WriteLine($"Total Mining Attempts: {totalAttempts}");
            Console.WriteLine($"Elapsed Time: {stopwatch.Elapsed.TotalSeconds:F3} seconds ({stopwatch.ElapsedMilliseconds} ms)\n");
        }

        public bool IsChainValid()
        {
            return IsValid();
        }

        public Block? GetBlockByIndex(int index)
        {
            return Chain.FirstOrDefault(b => b.Index == index);
        }

        public List<Block> SearchByData(string query)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                return new List<Block>();
            }

            return Chain.Where(b => b.Data != null && b.Data.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        public bool IsValid()
        {
            return IsValid(out _);
        }

        public bool IsValid(out int firstInvalidBlockIndex)
        {
            for (int i = 0; i < Chain.Count; i++)
            {
                var currentBlock = Chain[i];

                string computedHash = _hashingService.ComputeBlockHash(currentBlock);
                if (currentBlock.Hash != computedHash)
                {
                    firstInvalidBlockIndex = currentBlock.Index;
                    return false;
                }

                string target = new string('0', currentBlock.DifficultyAtMining);
                if (!currentBlock.Hash.StartsWith(target))
                {
                    firstInvalidBlockIndex = currentBlock.Index;
                    return false;
                }

                if (i > 0)
                {
                    var previousBlock = Chain[i - 1];
                    if (currentBlock.PrevHash != previousBlock.Hash)
                    {
                        firstInvalidBlockIndex = currentBlock.Index;
                        return false;
                    }
                }

                if (currentBlock.Transactions != null)
                {
                    foreach (var tx in currentBlock.Transactions)
                    {
                        if (!_transactionService.ValidateTransaction(tx).isValid)
                        {
                            firstInvalidBlockIndex = currentBlock.Index;
                            return false;
                        }
                    }
                }
            }

            firstInvalidBlockIndex = -1;
            return true;
        }

        public bool AuditBlockchain(Dictionary<string, string>? addressToName = null)
        {
            var issues = new List<string>();
            var seenTransactionIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var userOperationsCount = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            int totalTransactions = 0;
            decimal totalTransferAmount = 0m;

            for (int i = 0; i < Chain.Count; i++)
            {
                var currentBlock = Chain[i];
                if (i == 0)
                {
                    if (currentBlock.PrevHash != "0")
                    {
                        issues.Add($"Блок #{currentBlock.Index}: некоректний PreviousHash у Genesis-блоку (очікувалось '0', фактично '{currentBlock.PrevHash}').");
                    }
                }
                else
                {
                    var previousBlock = Chain[i - 1];
                    if (currentBlock.PrevHash != previousBlock.Hash)
                    {
                        issues.Add($"Блок #{currentBlock.Index}: порушено зв'язок PreviousHash (не збігається з Hash попереднього блоку #{previousBlock.Index}).");
                    }
                }

                string computedHash = _hashingService.ComputeBlockHash(currentBlock);
                if (currentBlock.Hash != computedHash)
                {
                    issues.Add($"Блок #{currentBlock.Index}: недійсний Hash блоку (збережений хеш не відповідає обчисленому хешу даних та транзакцій).");
                }

                string target = new string('0', currentBlock.DifficultyAtMining);
                if (!currentBlock.Hash.StartsWith(target))
                {
                    issues.Add($"Блок #{currentBlock.Index}: порушення Proof of Work (хеш не починається з {currentBlock.DifficultyAtMining} нулів).");
                }

                if (currentBlock.Transactions != null)
                {
                    foreach (var tx in currentBlock.Transactions)
                    {
                        totalTransactions++;
                        if (tx != null)
                        {
                            totalTransferAmount += tx.Amount;

                            if (!tx.IsCoinbase && !string.IsNullOrWhiteSpace(tx.From))
                            {
                                string sender = tx.From.Trim();
                                userOperationsCount[sender] = userOperationsCount.GetValueOrDefault(sender, 0) + 1;
                            }

                            if (!string.IsNullOrWhiteSpace(tx.To))
                            {
                                string recipient = tx.To.Trim();
                                userOperationsCount[recipient] = userOperationsCount.GetValueOrDefault(recipient, 0) + 1;
                            }
                        }

                        var txValidation = _transactionService.ValidateTransaction(tx);
                        if (!txValidation.isValid)
                        {
                            string txIdLabel = tx != null && !string.IsNullOrWhiteSpace(tx.Id) ? tx.Id : "без ID";
                            issues.Add($"Блок #{currentBlock.Index}: невалідна транзакція (ID: '{txIdLabel}') — {txValidation.errorMessage}");
                        }

                        if (tx != null && !string.IsNullOrWhiteSpace(tx.Id))
                        {
                            string normalizedId = tx.Id.Trim();
                            if (seenTransactionIds.TryGetValue(normalizedId, out int firstBlockIndex))
                            {
                                if (firstBlockIndex != currentBlock.Index)
                                {
                                    issues.Add($"Блок #{currentBlock.Index}: виявлено повторний Transaction Id '{normalizedId}', який вже існує у блоці #{firstBlockIndex}.");
                                }
                                else
                                {
                                    issues.Add($"Блок #{currentBlock.Index}: виявлено дублікат Transaction Id '{normalizedId}' всередині цього ж блоку.");
                                }
                            }
                            else
                            {
                                seenTransactionIds[normalizedId] = currentBlock.Index;
                            }
                        }
                    }
                }
            }

            string mostActiveUserInfo = "немає транзакцій";
            if (userOperationsCount.Count > 0)
            {
                var topUser = userOperationsCount
                    .OrderByDescending(kv => kv.Value)
                    .ThenBy(kv => kv.Key)
                    .First();

                string displayName = addressToName != null && addressToName.TryGetValue(topUser.Key, out var ownerName)
                    ? $"{ownerName} ({topUser.Key})"
                    : topUser.Key;

                mostActiveUserInfo = $"{displayName} — {topUser.Value} операцій";
            }

            bool isAuditPassed = issues.Count == 0;
            if (isAuditPassed)
            {
                Console.WriteLine("Перевірка цілісності: порушень не виявлено.");
            }
            else
            {
                Console.WriteLine($"Виявлено порушень цілісності ({issues.Count}):");
                for (int idx = 0; idx < issues.Count; idx++)
                {
                    Console.WriteLine($"  {idx + 1}. {issues[idx]}");
                }
            }


            Console.WriteLine($"Кількість блоків:                          {Chain.Count}");
            Console.WriteLine($"Загальна кількість транзакцій:             {totalTransactions}");
            Console.WriteLine($"Загальна сума переказів:                   {totalTransferAmount}");
            Console.WriteLine($"Користувач із найбільшою к-стю операцій:   {mostActiveUserInfo}");
            Console.WriteLine($"Результат перевірки Blockchain:            {(isAuditPassed ? "ВАЛІДНИЙ" : "ПОШКОДЖЕНИЙ")}");
            return isAuditPassed;
        }
        public decimal GetSpentAmount(string user)
        {
            return _balanceService.GetSpentAmount(user, Chain);
        }

        public decimal GetTotalTransferredAmount(bool includeCoinbase = false)
        {
            return _balanceService.GetTotalTransferredAmount(Chain, includeCoinbase);
        }
    }
}