using System.Transactions;

namespace MyBlockChain.Models
{
    public class Block
    {
        public int Index { get; set; }
        public string Hash { get; set; }
        public List<Transaction> Transactions { get; set; }
        public string PrevHash { get; set; }
        public DateTime TimeStamp { get; set; }
        public long Nonce { get; set; }
        public decimal MiningDuration { get; set; }
        public string MerkleRoot { get; set; }
        public int DifficultyAtMining { get; set; }
    }
}