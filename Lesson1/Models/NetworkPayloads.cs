using System.Collections.Generic;
using BlockChainP33.Services;

namespace BlockChainP33.Models
{
    public class MerkleProofResponse
    {
        public string Status { get; set; } = "NotFound"; 
        public Transaction? Transaction { get; set; }
        public int BlockIndex { get; set; } = -1;
        public string BlockHash { get; set; } = string.Empty;
        public List<MerkleProofStep> Proof { get; set; } = new();
    }
}