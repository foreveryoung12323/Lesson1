using System;
using System.Collections.Generic;
using System.Linq;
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

        public BlockChain(IEnumerable<string>? initialWalletAddresses = null, decimal initialBalance = 100m, TimeSpan? transactionLifetime = null)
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

        public void MineBlock(string minerAddress, int? maxTransactionsOverride = null, bool useFairSelection = false)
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

            AddBlock(blockTransactions, minerAddress, limit);
            Mempool.RemoveTransactions(validTransactions);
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

        private void AddBlock(List<Transaction> transactions, string author, int? maxRegularTransactions = null)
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

        public bool IsChainValid()
        {
            for (int i = 1; i < Chain.Count; i++)
            {
                var currentBlock = Chain[i];
                var previousBlock = Chain[i - 1];

                if (currentBlock.MerkleRoot != _merkleService.ComputeMerkleRoot(currentBlock.Transactions))
                {
                    return false;
                }

                if (currentBlock.Hash != _hashingService.ComputeBlockHash(currentBlock))
                {
                    return false;
                }

                if (currentBlock.PrevHash != previousBlock.Hash)
                {
                    return false;
                }
            }

            return true;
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

        public decimal GetBalance(string address)
        {
            return _balanceService.GetBalance(address, Chain);
        }

        public decimal GetTotalPaidFees()
        {
            return _balanceService.GetTotalPaidFees(Chain);
        }

        public decimal GetTotalMinedCoinsWithoutFees()
        {
            return _balanceService.GetTotalMinedCoinsWithoutFees(Chain);
        }

        public decimal GetTotalCreatedCoins()
        {
            return _balanceService.GetTotalCreatedCoins(Chain);
        }
    }
}