using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using BlockChainP33.Models;

namespace BlockChainP33.Services
{
    public class MiningService
    {
        private readonly HashingService _hashingService;

        public MiningService(HashingService hashingService)
        {
            _hashingService = hashingService;
        }

        public MiningService() : this(new HashingService())
        {
        }

        public long MineBlock(Block block, int difficulty)
        {
            block.DifficultyAtMining = difficulty;
            string target = new string('0', difficulty);
            long attempts = 0;
            block.Nonce = 0;

            var startTime = Stopwatch.StartNew();

            while (true)
            {
                block.Hash = _hashingService.ComputeBlockHash(block);
                attempts++;

                if (block.Hash.StartsWith(target))
                {
                    startTime.Stop();
                    block.Attempts = attempts;
                    block.MiningDuration = (decimal)startTime.Elapsed.TotalSeconds;
                    break;
                }

                block.Nonce++;
            }

            return attempts;
        }

        public async Task<long> MineBlockAsync(Block block, int difficulty)
        {
            return await Task.Run(() => MineBlock(block, difficulty));
        }

        public async Task<long> MineBlockParallelAsync(Block block, int difficulty)
        {
            block.DifficultyAtMining = difficulty;
            int threadCount = Environment.ProcessorCount;
            string target = new string('0', difficulty);
            using var cts = new CancellationTokenSource();
            object lockObj = new object();
            long totalAttempts = 0;
            bool isFound = false;

            var startTime = Stopwatch.StartNew();
            var tasks = new Task[threadCount];

            for (int i = 0; i < threadCount; i++)
            {
                int threadIndex = i;
                tasks[i] = Task.Run(() =>
                {
                    long localNonce = threadIndex;
                    long localAttempts = 0;

                    while (!cts.Token.IsCancellationRequested)
                    {
                        string hash = _hashingService.ComputeBlockHash(block, localNonce);
                        localAttempts++;

                        if (hash.StartsWith(target))
                        {
                            lock (lockObj)
                            {
                                if (!isFound)
                                {
                                    isFound = true;
                                    startTime.Stop();
                                    block.Nonce = localNonce;
                                    block.Hash = hash;
                                    block.MiningDuration = (decimal)startTime.Elapsed.TotalSeconds;
                                    cts.Cancel();
                                }
                            }
                            break;
                        }

                        localNonce += threadCount;
                    }

                    Interlocked.Add(ref totalAttempts, localAttempts);
                });
            }

            await Task.WhenAll(tasks);
            block.Attempts = totalAttempts;
            return totalAttempts;
        }
    }
}