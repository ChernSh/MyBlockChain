using MyBlockChain.Models;

namespace MyBlockChain.Services
{
    public class DisplayService
    {
        public void DisplayChain(BlockChain blockChain)
        {
            foreach (var block in blockChain.Chain)
            {
                Console.WriteLine($"Index: {block.Index}");
                Console.WriteLine($"Hash: {block.Hash}");
                Console.WriteLine($"PrevHash: {block.PrevHash}");
                Console.WriteLine($"TimeStamp: {block.TimeStamp}");
                Console.WriteLine($"Nonce: {block.Nonce}");
                Console.WriteLine($"Mining Duration: {block.MiningDuration} seconds");
                Console.WriteLine($"Difficulty: {block.DifficultyAtMining}");
                Console.WriteLine($"Attempts: {block.Nonce + 1}");
                Console.WriteLine($"Transactions:");
                    foreach (var transaction in block.Transactions)
                    {
                        Console.WriteLine($"  - Transaction: From: {transaction.From}, To: {transaction.To}, Amount: {transaction.Amount}");
                    }
                
                Console.WriteLine(new string('-', 30));
            }
        }
        public void PrintDifficultyHistory(BlockChain blockChain)
        {
            Console.WriteLine("History");
            Console.WriteLine($"Index | Difficulty | Attempts | Duration (s)");
            Console.WriteLine(new string('-', 48));

            foreach (var block in blockChain.Chain)
            {
                Console.WriteLine($"{block.Index, -5} | {block.DifficultyAtMining, -10} | {block.Nonce + 1, -8} | {block.MiningDuration}");
            }
            Console.WriteLine(new string('-', 48));
        }

        public void DisplayMempool(Mempool mempool)
        {
            Console.WriteLine("Mempool Transactions:");
            foreach (var transaction in mempool.Pending.ToList())
            {
                Console.WriteLine($"  - Transaction: From: {transaction.From}, To: {transaction.To}, Amount: {transaction.Amount}, Fee: {transaction.Fee}, Waiting: {mempool.GetWaitingSeconds(transaction.Id)}s");
            }
            Console.WriteLine(new string('-', 30));
        }
    }
}