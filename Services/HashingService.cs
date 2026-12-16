using System.Security.Cryptography;
using System.Text;
using MyBlockChain.Models;
namespace MyBlockChain.Services
{
    public class HashingService
    {
        public string ComputeBlockHash(Block block)
        {
            var stringTransactionRaw = string.Concat(block.Transactions.Select(t => t.ToRawString()));
            var blockData = $"{block.Index}{block.PrevHash}{block.TimeStamp.ToString("O")} {block.MerkleRoot} {stringTransactionRaw}{block.Nonce}{block.DifficultyAtMining}";
            return ComputeHash(blockData);
        }

        public string ComputeHash(string data)
        {
            using (var sha256 = SHA256.Create())
            {
                var bytes = Encoding.UTF8.GetBytes(data);
                var hashBytes = sha256.ComputeHash(bytes);
                return BitConverter.ToString(hashBytes).Replace("-", "").ToLower();
            }
        }
    }
}