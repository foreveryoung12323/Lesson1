using System;
using System.Collections.Generic;

namespace BlockChainP33.Models
{
    public class NodeState
    {
        public List<Block> Chain { get; set; } = new();
        public List<Transaction> Mempool { get; set; } = new();
        public List<WalletSnapshot> Wallets { get; set; } = new();
        public string ActiveWalletAddress { get; set; } = string.Empty;
        public List<PeerEndpoint> Peers { get; set; } = new();
        public DateTime SavedAtUtc { get; set; } = DateTime.UtcNow;
    }

    public class WalletSnapshot
    {
        public string Name { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public byte[] PublicKey { get; set; } = Array.Empty<byte>();
        public byte[] PrivateKey { get; set; } = Array.Empty<byte>();
    }

    public class PeerEndpoint
    {
        public string Ip { get; set; } = string.Empty;
        public int Port { get; set; }

        public PeerEndpoint() { }

        public PeerEndpoint(string ip, int port)
        {
            Ip = ip;
            Port = port;
        }
    }
}