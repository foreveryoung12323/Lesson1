using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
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
        private readonly List<(string ip, int port)> _peers;

        public P2PService(BlockChain blockChain, string ipAddress, int port)
        {
            _blockChain = blockChain;
            _listener = new TcpListener(IPAddress.Parse(ipAddress), port);
            _peers = new List<(string ip, int port)>();
        }

        public P2PService(BlockChain blockChain, int port)
        {
            _blockChain = blockChain;
            _listener = new TcpListener(IPAddress.Any, port);
            _peers = new List<(string ip, int port)>();
        }

        public void AddPeer(string ip, int port)
        {
            if (!_peers.Contains((ip, port)))
            {
                _peers.Add((ip, port));
            }
        }

        public async Task<NetworkMessage?> SendMessageAsync<T>(
            string type,
            T data,
            string ipAddress,
            int port,
            CancellationToken cancellationToken = default)
        {
            var message = new NetworkMessage
            {
                Type = type,
                Data = JsonSerializer.SerializeToElement(data)
            };

            var jsonData = JsonSerializer.Serialize(message);
            var bytesToSend = Encoding.UTF8.GetBytes(jsonData);

            using (var client = new TcpClient())
            {
                try
                {
                    await client.ConnectAsync(ipAddress, port, cancellationToken);
                    var stream = client.GetStream();
                    await stream.WriteAsync(bytesToSend, 0, bytesToSend.Length, cancellationToken);
                    await stream.FlushAsync(cancellationToken);
                    client.Client.Shutdown(SocketShutdown.Send);

                    using (var networkReader = new StreamReader(stream, Encoding.UTF8))
                    {
                        var responseJson = await networkReader.ReadToEndAsync(cancellationToken);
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
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error sending message to {ipAddress}:{port} - {ex.Message}");
                }

                return null;
            }
        }

        public async Task SendBroadcastAsync<T>(string type, T data)
        {
            foreach (var peer in _peers)
            {
                await SendMessageAsync(type, data, peer.ip, peer.port);
                Console.WriteLine($"[{type}] sent to {peer.ip}:{peer.port}");
            }
        }

        public async Task SyncChainAsync()
        {
            if (_peers.Count == 0)
            {
                Console.WriteLine("Зареєстрованих нод (пірів) немає.");
                return;
            }

            foreach (var peer in _peers)
            {
                Console.WriteLine($"Запит ланцюга (GET_CHAIN) у {peer.ip}:{peer.port}...");
                await SendMessageAsync("GET_CHAIN", "", peer.ip, peer.port);
            }
        }

        public async Task<(bool IsOnline, double ResponseTimeMs)> PingPeerAsync(string ipAddress, int port)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            var stopwatch = Stopwatch.StartNew();

            var response = await SendMessageAsync(
                "PING",
                new { Timestamp = DateTime.UtcNow },
                ipAddress,
                port,
                cts.Token);

            stopwatch.Stop();

            if (response != null && response.Type == "PONG")
            {
                return (true, stopwatch.Elapsed.TotalMilliseconds);
            }

            return (false, 0);
        }

        public async Task CheckPeersAsync()
        {
            if (_peers.Count == 0)
            {
                Console.WriteLine("Зареєстрованих нод (пірів) немає.");
                return;
            }

            Console.WriteLine("Перевірка зареєстрованих нод (PING -> PONG):");
            foreach (var peer in _peers)
            {
                var (isOnline, responseTimeMs) = await PingPeerAsync(peer.ip, peer.port);
                if (isOnline)
                {
                    Console.WriteLine($"  {peer.ip}:{peer.port} -> ONLINE (відповідь PONG за {responseTimeMs:F2} мс)");
                }
                else
                {
                    Console.WriteLine($"  {peer.ip}:{peer.port} -> OFFLINE (немає відповіді протягом 3 с або з'єднання неможливе)");
                }
            }
        }

        private async Task ListenAsync()
        {
            while (true)
            {
                try
                {
                    using (var client = await _listener.AcceptTcpClientAsync())
                    using (var streamReader = new StreamReader(client.GetStream(), Encoding.UTF8, leaveOpen: true))
                    {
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
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"\n[P2P] Помилка обробки з'єднання: {ex.Message}");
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
                    var newChain = networkMessage.Data.Deserialize<List<Block>>();
                    if (newChain != null)
                    {
                        bool replaced;
                        lock (_blockChain)
                        {
                            replaced = _blockChain.TryReplaceChain(newChain);
                        }

                        Console.WriteLine(replaced
                            ? $"[P2P] Ланцюг замінено на довший із більшою роботою PoW (блоків: {newChain.Count}, Work: {_blockChain.GetChainWork(newChain)})."
                            : $"[P2P] Отримано ланцюг ({newChain.Count} блоків), але поточний ланцюг має не меншу роботу PoW — заміна не потрібна.");
                    }
                    break;

                default:
                    Console.WriteLine($"Unknown message type: {networkMessage.Type}");
                    break;
            }

            return null;
        }

        private void HandleNewBlock(JsonElement jsonElement)
        {
            var block = jsonElement.Deserialize<Block>();
            if (block != null)
            {
                bool added;
                lock (_blockChain)
                {
                    added = _blockChain.TryAddBlock(block);
                }

                Console.WriteLine(added
                    ? $"\n[P2P] Отримано та додано блок #{block.Index} (Hash: {block.Hash[..12]}...)"
                    : $"\n[P2P] Отриманий блок #{block.Index} відхилено під час валідації (можливий форк — виконайте Sync Chain).");
            }
        }

        private void HandleNewTransaction(JsonElement jsonElement)
        {
            var transaction = jsonElement.Deserialize<Transaction>();
            if (transaction != null)
            {
                (bool isValid, string errorMessage) result;
                lock (_blockChain)
                {
                    result = _blockChain.Mempool.AddTransaction(transaction);
                }

                Console.WriteLine(result.isValid
                    ? $"\n[P2P] Отримано та додано транзакцію {transaction.Id} у Mempool"
                    : $"\n[P2P] Отриману транзакцію відхилено: {result.errorMessage}");
            }
        }

        public void StartListening()
        {
            _listener.Start();
            Task.Run(() => ListenAsync());
        }
    }
}