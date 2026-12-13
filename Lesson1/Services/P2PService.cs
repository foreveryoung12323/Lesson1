using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BlockChainP33.Models;

namespace BlockChainP33.Services
{
    public class P2PService
    {
        private readonly BlockChain _blockChain;
        private readonly TcpListener _listener;
        private readonly string _localIp;
        private readonly int _localPort;
        private readonly List<PeerEndpoint> _peers = new();
        private readonly HashSet<string> _seenBlockHashes = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _seenTransactionIds = new(StringComparer.OrdinalIgnoreCase);
        private readonly object _syncLock = new();
        private readonly Action? _onStateChanged;

        public P2PService(BlockChain blockChain, string ipAddress, int port, Action? onStateChanged = null)
        {
            _blockChain = blockChain;
            _localIp = ipAddress;
            _localPort = port;
            _onStateChanged = onStateChanged;
            _listener = new TcpListener(IPAddress.Parse(ipAddress), port);

            foreach (var b in _blockChain.Chain)
            {
                if (!string.IsNullOrEmpty(b.Hash)) _seenBlockHashes.Add(b.Hash);
                if (b.Transactions != null)
                {
                    foreach (var tx in b.Transactions) _seenTransactionIds.Add(tx.Id);
                }
            }
        }

        public IReadOnlyList<PeerEndpoint> GetPeers()
        {
            lock (_syncLock)
            {
                return _peers.Select(p => new PeerEndpoint(p.Ip, p.Port)).ToList();
            }
        }

        public bool AddPeer(string ip, int port, bool saveState = true)
        {
            if (string.IsNullOrWhiteSpace(ip) || port <= 0)
                return false;

            ip = ip.Trim();

            if (ip.Equals(_localIp, StringComparison.OrdinalIgnoreCase) && port == _localPort)
                return false;

            lock (_syncLock)
            {
                if (_peers.Any(p => p.Ip.Equals(ip, StringComparison.OrdinalIgnoreCase) && p.Port == port))
                    return false;

                _peers.Add(new PeerEndpoint(ip, port));
            }

            if (saveState) _onStateChanged?.Invoke();
            return true;
        }

        public void MarkLocalBlockCreated(Block block)
        {
            lock (_syncLock)
            {
                if (!string.IsNullOrEmpty(block.Hash))
                    _seenBlockHashes.Add(block.Hash);
                foreach (var tx in block.Transactions)
                    _seenTransactionIds.Add(tx.Id);
            }
        }

        public void MarkLocalTransactionCreated(Transaction tx)
        {
            lock (_syncLock)
            {
                _seenTransactionIds.Add(tx.Id);
            }
        }

        public async Task<NetworkMessage?> SendMessageAsync<T>(
            string type,
            T data,
            string ipAddress,
            int port,
            int timeoutSeconds = 3)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            var message = new NetworkMessage
            {
                Type = type,
                Data = JsonSerializer.SerializeToElement(data)
            };

            var jsonData = JsonSerializer.Serialize(message);
            var bytesToSend = Encoding.UTF8.GetBytes(jsonData);

            using var client = new TcpClient();
            try
            {
                await client.ConnectAsync(ipAddress, port, cts.Token);
                var stream = client.GetStream();
                await stream.WriteAsync(bytesToSend, 0, bytesToSend.Length, cts.Token);
                await stream.FlushAsync(cts.Token);
                client.Client.Shutdown(SocketShutdown.Send);

                using var networkReader = new StreamReader(stream, Encoding.UTF8);
                var responseJson = await networkReader.ReadToEndAsync(cts.Token);
                if (!string.IsNullOrEmpty(responseJson))
                {
                    var responseMessage = JsonSerializer.Deserialize<NetworkMessage>(responseJson);
                    if (responseMessage != null)
                    {
                        ProcessMessage(responseMessage);
                        return responseMessage;
                    }
                }
            }
            catch
            {
                // Недоступність окремої ноди не блокує роботу з іншими учасниками
            }

            return null;
        }

        public async Task SendBroadcastAsync<T>(string type, T data)
        {
            var peersSnapshot = GetPeers();
            foreach (var peer in peersSnapshot)
            {
                await SendMessageAsync(type, data, peer.Ip, peer.Port);
            }
        }

        public async Task BootstrapAndSyncAsync(string? bootstrapIp, int bootstrapPort)
        {
            if (!string.IsNullOrWhiteSpace(bootstrapIp) && bootstrapPort > 0)
            {
                AddPeer(bootstrapIp, bootstrapPort, saveState: false);
            }

            var initialPeers = GetPeers();
            if (initialPeers.Count == 0)
            {
                _onStateChanged?.Invoke();
                return;
            }

            foreach (var peer in initialPeers)
            {
                await SendMessageAsync("GET_PEERS", "", peer.Ip, peer.Port);
            }

            var selfEndpoint = new PeerEndpoint(_localIp, _localPort);
            foreach (var peer in GetPeers())
            {
                await SendMessageAsync("ANNOUNCE_PEER", selfEndpoint, peer.Ip, peer.Port);
            }

            await SyncChainAndMempoolAsync();
            _onStateChanged?.Invoke();
        }

        public async Task SyncChainAndMempoolAsync()
        {
            var peersSnapshot = GetPeers();
            if (peersSnapshot.Count == 0)
            {
                Console.WriteLine("Зареєстрованих нод (пірів) немає.");
                return;
            }

            foreach (var peer in peersSnapshot)
            {
                await SendMessageAsync("GET_PEERS", "", peer.Ip, peer.Port);
                await SendMessageAsync("GET_CHAIN", "", peer.Ip, peer.Port);
                await SendMessageAsync("GET_MEMPOOL", "", peer.Ip, peer.Port);
            }
        }

        public async Task<(bool IsOnline, double ResponseTimeMs)> PingPeerAsync(string ipAddress, int port)
        {
            var stopwatch = Stopwatch.StartNew();
            var response = await SendMessageAsync(
                "PING",
                new { Timestamp = DateTime.UtcNow },
                ipAddress,
                port,
                timeoutSeconds: 3);
            stopwatch.Stop();

            if (response != null && response.Type == "PONG")
            {
                return (true, stopwatch.Elapsed.TotalMilliseconds);
            }

            return (false, 0);
        }

        public async Task CheckPeersAsync()
        {
            var peersSnapshot = GetPeers();
            if (peersSnapshot.Count == 0)
            {
                Console.WriteLine("Зареєстрованих нод (пірів) немає.");
                return;
            }

            Console.WriteLine("Перевірка зареєстрованих нод (PING -> PONG):");
            foreach (var peer in peersSnapshot)
            {
                var (isOnline, responseTimeMs) = await PingPeerAsync(peer.Ip, peer.Port);
                Console.WriteLine(isOnline
                    ? $"  {peer.Ip}:{peer.Port} -> ONLINE (PONG за {responseTimeMs:F2} мс)"
                    : $"  {peer.Ip}:{peer.Port} -> OFFLINE (немає відповіді протягом 3 с)");
            }
        }

        public async Task<MerkleProofResponse?> RequestMerkleProofFromPeersAsync(string txId)
        {
            var peersSnapshot = GetPeers();
            MerkleProofResponse? fallbackResponse = null;

            foreach (var peer in peersSnapshot)
            {
                var responseMsg = await SendMessageAsync("GET_MERKLE_PROOF", txId, peer.Ip, peer.Port);
                if (responseMsg != null && responseMsg.Type == "MERKLE_PROOF")
                {
                    var proofResponse = responseMsg.Data.Deserialize<MerkleProofResponse>();
                    if (proofResponse != null)
                    {
                        if (proofResponse.Status == "Confirmed")
                            return proofResponse;

                        fallbackResponse ??= proofResponse;
                    }
                }
            }

            return fallbackResponse;
        }

        private async Task ListenAsync()
        {
            while (true)
            {
                try
                {
                    using var client = await _listener.AcceptTcpClientAsync();
                    using var streamReader = new StreamReader(client.GetStream(), Encoding.UTF8, leaveOpen: true);

                    var jsonData = await streamReader.ReadToEndAsync();
                    if (!string.IsNullOrEmpty(jsonData))
                    {
                        var message = JsonSerializer.Deserialize<NetworkMessage>(jsonData);
                        if (message != null)
                        {
                            var res = ProcessMessage(message);
                            if (res != null)
                            {
                                var writer = new StreamWriter(client.GetStream(), Encoding.UTF8, leaveOpen: true);
                                await writer.WriteAsync(JsonSerializer.Serialize(res));
                                await writer.FlushAsync();
                            }
                        }
                    }
                }
                catch
                {
                    // Продовжуємо прийом з'єднань
                }
            }
        }

        private NetworkMessage? ProcessMessage(NetworkMessage networkMessage)
        {
            switch (networkMessage.Type)
            {
                case "Block":
                    HandleNewBlock(networkMessage.Data);
                    break;

                case "Transaction":
                    HandleNewTransaction(networkMessage.Data);
                    break;

                case "PING":
                    return new NetworkMessage
                    {
                        Type = "PONG",
                        Data = JsonSerializer.SerializeToElement(new { Timestamp = DateTime.UtcNow })
                    };

                case "PONG":
                    break;

                case "GET_PEERS":
                    {
                        var list = GetPeers().ToList();
                        list.Add(new PeerEndpoint(_localIp, _localPort));
                        return new NetworkMessage
                        {
                            Type = "PEERS",
                            Data = JsonSerializer.SerializeToElement(list)
                        };
                    }

                case "PEERS":
                    {
                        var receivedPeers = networkMessage.Data.Deserialize<List<PeerEndpoint>>();
                        if (receivedPeers != null)
                        {
                            bool anyAdded = false;
                            foreach (var p in receivedPeers)
                            {
                                if (AddPeer(p.Ip, p.Port, saveState: false))
                                {
                                    anyAdded = true;
                                    Console.WriteLine($"\n[P2P] Виявлено нового учасника мережі: {p.Ip}:{p.Port}");
                                }
                            }

                            if (anyAdded)
                            {
                                _onStateChanged?.Invoke();
                                var self = new PeerEndpoint(_localIp, _localPort);
                                _ = Task.Run(async () =>
                                {
                                    foreach (var p in receivedPeers)
                                    {
                                        if (!(p.Ip.Equals(_localIp, StringComparison.OrdinalIgnoreCase) && p.Port == _localPort))
                                        {
                                            await SendMessageAsync("ANNOUNCE_PEER", self, p.Ip, p.Port);
                                        }
                                    }
                                });
                            }
                        }
                        break;
                    }

                case "ANNOUNCE_PEER":
                    {
                        var announced = networkMessage.Data.Deserialize<PeerEndpoint>();
                        if (announced != null && AddPeer(announced.Ip, announced.Port, saveState: true))
                        {
                            Console.WriteLine($"\n[P2P] Підключився новий учасник мережі: {announced.Ip}:{announced.Port}");
                            _ = Task.Run(() => SendBroadcastAsync("ANNOUNCE_PEER", announced));
                        }
                        break;
                    }

                case "GET_CHAIN":
                    lock (_blockChain)
                    {
                        return new NetworkMessage
                        {
                            Type = "CHAIN",
                            Data = JsonSerializer.SerializeToElement(_blockChain.Chain)
                        };
                    }

                case "CHAIN":
                    {
                        var newChain = networkMessage.Data.Deserialize<List<Block>>();
                        if (newChain != null)
                        {
                            bool replaced;
                            lock (_blockChain)
                            {
                                replaced = _blockChain.TryReplaceChain(newChain);
                            }

                            if (replaced)
                            {
                                lock (_syncLock)
                                {
                                    foreach (var b in newChain)
                                    {
                                        if (!string.IsNullOrEmpty(b.Hash)) _seenBlockHashes.Add(b.Hash);
                                        foreach (var tx in b.Transactions) _seenTransactionIds.Add(tx.Id);
                                    }
                                }
                                _onStateChanged?.Invoke();
                                Console.WriteLine($"\n[P2P] Ланцюг синхронізовано (блоків: {newChain.Count}, Work: {_blockChain.GetChainWork(newChain)}).");
                            }
                        }
                        break;
                    }

                case "GET_MEMPOOL":
                    lock (_blockChain)
                    {
                        return new NetworkMessage
                        {
                            Type = "MEMPOOL",
                            Data = JsonSerializer.SerializeToElement(_blockChain.Mempool.Pending.ToList())
                        };
                    }

                case "MEMPOOL":
                    {
                        var pendingList = networkMessage.Data.Deserialize<List<Transaction>>();
                        if (pendingList != null)
                        {
                            int addedCount = 0;
                            lock (_blockChain)
                            {
                                foreach (var tx in pendingList)
                                {
                                    if (_blockChain.Mempool.AddTransaction(tx).isValid)
                                    {
                                        addedCount++;
                                        lock (_syncLock) _seenTransactionIds.Add(tx.Id);
                                    }
                                }
                            }

                            if (addedCount > 0)
                            {
                                _onStateChanged?.Invoke();
                                Console.WriteLine($"\n[P2P] Синхронізовано {addedCount} транзакцій у Mempool.");
                            }
                        }
                        break;
                    }

                case "GET_MERKLE_PROOF":
                    {
                        var txId = networkMessage.Data.Deserialize<string>() ?? string.Empty;
                        MerkleProofResponse proofResponse;
                        lock (_blockChain)
                        {
                            proofResponse = _blockChain.BuildMerkleProofResponse(txId);
                        }

                        return new NetworkMessage
                        {
                            Type = "MERKLE_PROOF",
                            Data = JsonSerializer.SerializeToElement(proofResponse)
                        };
                    }

                case "MERKLE_PROOF":
                    break;
            }

            return null;
        }

        private void HandleNewBlock(JsonElement jsonElement)
        {
            var block = jsonElement.Deserialize<Block>();
            if (block == null || string.IsNullOrEmpty(block.Hash))
                return;

            lock (_syncLock)
            {
                if (_seenBlockHashes.Contains(block.Hash))
                    return;

                _seenBlockHashes.Add(block.Hash);
            }

            bool added;
            lock (_blockChain)
            {
                added = _blockChain.TryAddBlock(block);
            }

            if (added)
            {
                lock (_syncLock)
                {
                    foreach (var tx in block.Transactions)
                        _seenTransactionIds.Add(tx.Id);
                }

                _onStateChanged?.Invoke();
                Console.WriteLine($"\n[P2P] Отримано та додано блок #{block.Index} (Hash: {block.Hash[..12]}...)");
                _ = Task.Run(() => SendBroadcastAsync("Block", block));
            }
            else
            {
                Console.WriteLine($"\n[P2P] Блок #{block.Index} не підійшов до локальної гілки — запускаємо синхронізацію...");
                _ = Task.Run(() => SyncChainAndMempoolAsync());
            }
        }

        private void HandleNewTransaction(JsonElement jsonElement)
        {
            var transaction = jsonElement.Deserialize<Transaction>();
            if (transaction == null || string.IsNullOrEmpty(transaction.Id))
                return;

            lock (_syncLock)
            {
                if (_seenTransactionIds.Contains(transaction.Id))
                    return;

                _seenTransactionIds.Add(transaction.Id);
            }

            (bool isValid, string errorMessage) result;
            lock (_blockChain)
            {
                result = _blockChain.Mempool.AddTransaction(transaction);
            }

            if (result.isValid)
            {
                _onStateChanged?.Invoke();
                Console.WriteLine($"\n[P2P] Отримано транзакцію {transaction.Id} у Mempool");
                _ = Task.Run(() => SendBroadcastAsync("Transaction", transaction));
            }
        }

        public void StartListening()
        {
            _listener.Start();
            Task.Run(() => ListenAsync());
        }
    }
}