using System;
using System.Collections.Generic;

namespace BlockChainP33.Models
{
    public class Block
    {

        // Нумерація блока в ланцюжку
        public int Index { get; set; }
        // Хеш блока
        public string Hash { get; set; } = string.Empty;
        // Корінь дерева Меркла для транзакцій блока
        public string MerkleRoot { get; set; } = string.Empty;
        // Дані блока
        public string Data { get; set; } = string.Empty;
        // Список транзакцій, які містяться в блоці
        public List<Transaction> Transactions { get; set; } = new List<Transaction>();
        // Хеш попереднього блока
        public string PrevHash { get; set; } = string.Empty;
        // Автор створення блока
        public string Author { get; set; } = string.Empty;
        // Час створення блока
        public DateTime TimeStamp { get; set; }
        // Число, яке використовується для генерації хешу блока
        public long Nonce { get; set; }
        // Складність на момент майнінгу блока
        public int DifficultyAtMining { get; set; }
        // Кількість спроб при майнінгу
        public long Attempts { get; set; }
        // Тривалість майнінгу блока (в секундах)
        public decimal MiningDuration { get; set; }

        public int Difficulty { get; set; } = 1;
    }
}