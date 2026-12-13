using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BlockChainP33.Models;

namespace BlockChainP33.Services
{
    public class BlockChain
    {
        private int _difficulty = 1;
        public readonly decimal _targetBlockTime = 2;
        public readonly int _adjustEveryNBlocks = 2;
        public readonly decimal _miningReward = 10;
        private int _maxTransactionsPerBlock = 4;

        public int Difficulty => _difficulty;
        public int MaxTransactionsPerBlock => _maxTransactionsPerBlock;
        public List<Block> Chain { get; set; }
        public Mempool Mempool { get; private set; }

        private readonly HashingService _hashingService;
        private readonly MiningService _miningService;
        private readonly BalanceService _balanceService;
        private readonly TransactionService _transactionService;
        private readonly MerkleService _merkleService;

        public BlockChain(IEnumerable<string>? initialWalletAddresses = null, decimal initialBalance = 0m, TimeSpan? transactionLifetime = null)
        {
            Chain = new List<Block>();
            _hashingService = new HashingService();
            _miningService = new MiningService(_hashingService);
            _transactionService = new TransactionService();
            _balanceService = new BalanceService();
            _merkleService = new MerkleService();
            Mempool = new Mempool(_transactionService, Chain, transactionLifetime);
            AddGenesisBlock(initialWalletAddresses, initialBalance);
        }

        public void SetMaxTransactionsPerBlock(int count)
        {
            if (count >= 0)
            {
                _maxTransactionsPerBlock = count;
            }
        }

        private void AddGenesisBlock(IEnumerable<string>? initialWalletAddresses, decimal initialBalance)
        {
            var genesisTransactions = new List<Transaction>();

            if (initialWalletAddresses != null && initialBalance > 0)
            {
                foreach (var address in initialWalletAddresses.Distinct())
                {
                    if (WalletService.IsValidAddress(address))
                    {
                        genesisTransactions.Add(Transaction.CreateCoinbaseTransaction(address, initialBalance));
                    }
                }
            }

            var genesisBlock = new Block
            {
                Index = 0,
                Data = "Genesis Block",
                Author = "Genesis",
                Transactions = genesisTransactions,
                MerkleRoot = _merkleService.ComputeMerkleRoot(genesisTransactions),
                PrevHash = "0",
                TimeStamp = DateTime.Parse("2023-06-01"),
                DifficultyAtMining = 1
            };

            _miningService.MineBlock(genesisBlock, 1);
            Chain.Add(genesisBlock);
        }

        public bool RestoreChain(List<Block> savedChain)
        {
            if (savedChain == null || savedChain.Count == 0)
                return false;

            var genesis = savedChain[0];
            if (genesis.Index != 0 || genesis.PrevHash != "0" ||
                genesis.Hash != _hashingService.ComputeBlockHash(genesis))
            {
                return false;
            }

            if (!IsChainValid(savedChain))
                return false;

            Chain.Clear();
            Chain.AddRange(savedChain);
            _difficulty = Chain[^1].DifficultyAtMining > 0 ? Chain[^1].DifficultyAtMining : Chain[^1].Difficulty;
            return true;
        }

        public Block MineBlock(string minerAddress, int? maxTransactionsOverride = null, bool useFairSelection = false)
        {
            Mempool.RemoveExpiredTransactions();

            int limit = maxTransactionsOverride ?? _maxTransactionsPerBlock;
            var pendingTransactions = useFairSelection
                ? Mempool.PeekFairTransactions(limit)
                : Mempool.PeekTransactions(limit);

            var validTransactions = new List<Transaction>();
            foreach (var tx in pendingTransactions)
            {
                var balanceCheck = _transactionService.ValidateTransactionBalance(tx, Chain, validTransactions);
                if (balanceCheck.isValid)
                {
                    validTransactions.Add(tx);
                }
            }

            var totalFee = validTransactions.Sum(tx => tx.Fee);
            var blockTransactions = new List<Transaction>(validTransactions);

            var coinBaseTransaction = Transaction.CreateCoinbaseTransaction(minerAddress, _miningReward + totalFee);
            blockTransactions.Insert(0, coinBaseTransaction);

            var newBlock = AddBlock(blockTransactions, minerAddress, limit);
            Mempool.RemoveTransactions(validTransactions);
            return newBlock;
        }

        private bool ValidateBlockTransaction(List<Transaction> transactions, List<Block> chain, int? maxRegularTransactions = null)
        {
            int maxUserTx = maxRegularTransactions ?? _maxTransactionsPerBlock;

            if (transactions == null || transactions.Count == 0 || transactions.Count > maxUserTx + 1 || transactions.Any(t => t == null))
                return false;

            var coinbaseTransactions = transactions.Where(t => t.IsCoinbase).ToList();
            if (coinbaseTransactions.Count != 1)
                return false;

            if (!_transactionService.ValidateTransaction(transactions[0]).isValid)
                return false;

            var acceptedTransactions = new List<Transaction>();

            foreach (var transaction in transactions.Skip(1))
            {
                if (transaction.IsCoinbase)
                {
                    return false;
                }

                var validationResult = _transactionService.ValidateTransactionBalance(transaction, chain, acceptedTransactions);
                if (!validationResult.isValid)
                {
                    return false;
                }

                acceptedTransactions.Add(transaction);
            }

            return true;
        }

        private Block AddBlock(List<Transaction> transactions, string author, int? maxRegularTransactions = null)
        {
            if (!ValidateBlockTransaction(transactions, Chain, maxRegularTransactions))
            {
                throw new InvalidOperationException("Invalid transactions in the block.");
            }

            var transactionCopy = new List<Transaction>(transactions);

            var lastBlock = Chain[Chain.Count - 1];
            var merkleRoot = _merkleService.ComputeMerkleRoot(transactionCopy);
            var newBlock = new Block
            {
                Index = lastBlock.Index + 1,
                Data = $"Transactions: {transactionCopy.Count}",
                Author = author,
                Transactions = transactionCopy,
                PrevHash = lastBlock.Hash,
                TimeStamp = DateTime.Now,
                DifficultyAtMining = _difficulty,
                MerkleRoot = merkleRoot
            };

            _miningService.MineBlock(newBlock, _difficulty);
            Chain.Add(newBlock);
            AdjustDifficulty();
            return newBlock;
        }

        private bool ValidateBlock(Block block, List<Block> chain)
        {
            if (block == null || block.Transactions == null || block.Transactions.Count == 0)
            {
                return false;
            }

            if (!ValidateBlockTransaction(block.Transactions, chain))
            {
                return false;
            }

            var lastBlock = chain.Last();
            if (block.PrevHash != lastBlock.Hash)
            {
                return false;
            }

            if (block.Hash != _hashingService.ComputeBlockHash(block))
            {
                return false;
            }

            int reqDiff = block.DifficultyAtMining > 0 ? block.DifficultyAtMining : block.Difficulty;
            if (!block.Hash.StartsWith(new string('0', reqDiff)))
            {
                return false;
            }

            if (block.MerkleRoot != _merkleService.ComputeMerkleRoot(block.Transactions))
            {
                return false;
            }

            return true;
        }

        public bool TryAddBlock(Block block)
        {
            if (!ValidateBlock(block, Chain))
            {
                return false;
            }

            Chain.Add(block);
            AdjustDifficulty();
            Mempool.RemoveTransactions(block.Transactions);
            RevalidateMempool();
            return true;
        }

        private void RevalidateMempool()
        {
            var rejectedTransactions = new List<Transaction>();
            var validPending = new List<Transaction>();

            foreach (var transaction in Mempool.Pending)
            {
                var validationResult = _transactionService.ValidateTransactionBalance(transaction, Chain, validPending);
                if (!validationResult.isValid)
                {
                    rejectedTransactions.Add(transaction);
                }
                else
                {
                    validPending.Add(transaction);
                }
            }

            Mempool.RemoveTransactions(rejectedTransactions);
        }

        private void AdjustDifficulty()
        {
            var recentBlock = Chain.Where(b => b.Index > 0).TakeLast(_adjustEveryNBlocks).ToList();
            if (recentBlock.Count == 0) return;

            var avgTime = recentBlock.Average(b => b.MiningDuration);
            if (avgTime < _targetBlockTime)
            {
                _difficulty++;
                Console.WriteLine($"Difficulty increased to {_difficulty}");
            }
            else if (avgTime > _targetBlockTime)
            {
                _difficulty = Math.Max(1, _difficulty - 1);
                Console.WriteLine($"Difficulty decreased to {_difficulty}");
            }
        }

        public BigInteger GetChainWork(List<Block> chain)
        {
            BigInteger totalWork = 0;
            foreach (var block in chain)
            {
                int diff = block.DifficultyAtMining > 0 ? block.DifficultyAtMining : block.Difficulty;
                totalWork += BigInteger.Pow(16, diff);
            }
            return totalWork;
        }

        public bool IsChainValid() => IsChainValid(Chain);

        public bool IsChainValid(List<Block> chain)
        {
            for (int i = 1; i < chain.Count; i++)
            {
                if (!ValidateBlock(chain[i], chain.Take(i).ToList()))
                {
                    return false;
                }
            }

            return true;
        }

        public bool TryReplaceChain(List<Block> newChain)
        {
            if (newChain == null || newChain.Count <= Chain.Count)
                return false;

            if (GetChainWork(newChain) <= GetChainWork(Chain))
                return false;

            if (!IsChainValid(newChain))
                return false;

            var newChainTxIds = new HashSet<string>(
                newChain.SelectMany(b => b.Transactions).Select(t => t.Id));

            var transactions = Mempool.Pending
                .Concat(Chain.SelectMany(b => b.Transactions))
                .Where(t => !t.IsCoinbase && !newChainTxIds.Contains(t.Id))
                .DistinctBy(t => t.Id)
                .ToList();

            Chain.Clear();
            Chain.AddRange(newChain);
            _difficulty = Chain[^1].DifficultyAtMining > 0 ? Chain[^1].DifficultyAtMining : Chain[^1].Difficulty;

            Mempool.RemoveTransactions(Mempool.Pending.ToList());

            foreach (var item in transactions)
            {
                Mempool.AddTransaction(item);
            }

            return true;
        }

        public (string Status, Transaction? Tx, Block? Block, int Confirmations) FindTransaction(string txId)
        {
            if (string.IsNullOrWhiteSpace(txId))
                return ("NotFound", null, null, 0);

            foreach (var block in Chain)
            {
                if (block.Transactions == null) continue;
                var tx = block.Transactions.FirstOrDefault(t => t.Id.Equals(txId, StringComparison.OrdinalIgnoreCase));
                if (tx != null)
                {
                    int confirmations = Chain.Count - block.Index;
                    return ("Confirmed", tx, block, confirmations);
                }
            }

            var pendingTx = Mempool.Pending.FirstOrDefault(t => t.Id.Equals(txId, StringComparison.OrdinalIgnoreCase));
            if (pendingTx != null)
            {
                return ("InMempool", pendingTx, null, 0);
            }

            return ("NotFound", null, null, 0);
        }

        public MerkleProofResponse BuildMerkleProofResponse(string txId)
        {
            var found = FindTransaction(txId);
            if (found.Status == "Confirmed" && found.Tx != null && found.Block != null)
            {
                int txIndex = found.Block.Transactions.FindIndex(t => t.Id == found.Tx.Id);
                var proof = _merkleService.BuildMerkleProof(found.Block.Transactions, txIndex);

                return new MerkleProofResponse
                {
                    Status = "Confirmed",
                    Transaction = found.Tx,
                    BlockIndex = found.Block.Index,
                    BlockHash = found.Block.Hash,
                    Proof = proof
                };
            }

            if (found.Status == "InMempool" && found.Tx != null)
            {
                return new MerkleProofResponse
                {
                    Status = "InMempool",
                    Transaction = found.Tx
                };
            }

            return new MerkleProofResponse { Status = "NotFound" };
        }

        public bool VerifyExternalMerkleProof(Transaction tx, List<MerkleProofStep> proof, string expectedMerkleRoot)
        {
            return _merkleService.VerifyMerkleProof(tx, proof, expectedMerkleRoot);
        }

        public bool VerifyTransactionInChain(string txId)
        {
            if (string.IsNullOrWhiteSpace(txId))
                return false;

            foreach (var block in Chain)
            {
                if (block.Transactions == null) continue;

                int txIndex = block.Transactions.FindIndex(t => t.Id == txId);
                if (txIndex != -1)
                {
                    var proof = _merkleService.BuildMerkleProof(block.Transactions, txIndex);
                    return _merkleService.VerifyMerkleProof(block.Transactions[txIndex], proof, block.MerkleRoot);
                }
            }

            return false;
        }

        public (Block? Block, int TxIndex, List<MerkleProofStep> Proof, List<List<string>> TreeLevels) GetTransactionMerkleDetails(string txId)
        {
            foreach (var block in Chain)
            {
                if (block.Transactions == null) continue;

                int txIndex = block.Transactions.FindIndex(t => t.Id == txId);
                if (txIndex != -1)
                {
                    var proof = _merkleService.BuildMerkleProof(block.Transactions, txIndex);
                    var levels = _merkleService.GetMerkleTreeLevels(block.Transactions);
                    return (block, txIndex, proof, levels);
                }
            }

            return (null, -1, new List<MerkleProofStep>(), new List<List<string>>());
        }

        public decimal GetBalance(string address) => _balanceService.GetBalance(address, Chain);
        public decimal GetTotalPaidFees() => _balanceService.GetTotalPaidFees(Chain);
        public decimal GetTotalMinedCoinsWithoutFees() => _balanceService.GetTotalMinedCoinsWithoutFees(Chain);
        public decimal GetTotalCreatedCoins() => _balanceService.GetTotalCreatedCoins(Chain);
    }
}