using System.Diagnostics;
using MyBlockChain.Models;
namespace MyBlockChain.Services
{
    public class MiningService
    {
        private readonly HashingService _hashingService;

        public MiningService(HashingService hashingService)
        {
            _hashingService = hashingService;
        }

        //public void MineBlock(Block block, int difficulty)
        //{
        //    var target = new string('0', difficulty);
        //    var startTime = Stopwatch.StartNew();
        //    block.Nonce = 0;
        //    while (true)
        //    {
        //        block.Hash = _hashingService.ComputeBlockHash(block);
        //        if (block.Hash.Substring(0, difficulty) == target)
        //        {
        //            startTime.Stop();
        //            block.MiningDuration = (decimal)startTime.Elapsed.TotalSeconds;
        //            Console.WriteLine($"Block #{block.Index} mined: {block.Hash} in {block.MiningDuration} s ({block.Nonce + 1} attempts)");
        //            break;
        //        }
        //        block.Nonce++;

        //        if (block.Nonce % 100000 == 0)
        //        {
        //            Console.WriteLine($"Mining... Current Nonce: {block.Nonce}, Current Hash: {block.Hash}");
        //        }
        //    }
        //}

        public async Task MineBlockParallelAsync(Block block, int difficulty, int threads = 4)
        {
            var target = new string('0', difficulty);
            var startTime = Stopwatch.StartNew();
            var lockObj = new object();
            bool isFound = false;

            var tasks = new Task[threads];

            for (int i = 0; i < threads; i++)
            {
                int threadIndex = i;
                tasks[i] = Task.Run(() =>
                {
                    var localBlock = new Block
                    {
                        Index = block.Index,
                        Transactions = block.Transactions,
                        PrevHash = block.PrevHash,
                        TimeStamp = block.TimeStamp,
                        MerkleRoot = block.MerkleRoot,
                        DifficultyAtMining = block.DifficultyAtMining,
                        Nonce = threadIndex
                    };

                    while (true)
                    {
                        lock (lockObj)
                        {
                            if (isFound)
                                break;
                        }

                        localBlock.Hash = _hashingService.ComputeBlockHash(localBlock);

                        if (localBlock.Hash.Substring(0, difficulty) == target)
                        {
                            lock (lockObj)
                            {
                                if (!isFound)
                                {
                                    startTime.Stop();
                                    isFound = true;
                                    block.Nonce = localBlock.Nonce;
                                    block.Hash = localBlock.Hash;
                                    block.MiningDuration = (decimal)startTime.Elapsed.TotalSeconds;
                                    Console.WriteLine($"Block #{block.Index} mined (Thread #{threadIndex+1}): {block.Hash} in {block.MiningDuration} s");
                                }
                            }
                            break;
                        }

                        localBlock.Nonce += 100000;
                    }
                });
            }
            await Task.WhenAll(tasks);
        }
    }
}