using MyBlockChain.Models;
using MyBlockChain.Services;
namespace MyBlockChain
{
    public class BlockChain
    {
        private int _difficulty = 1;
        public readonly decimal _targetBlockTime = 0.2m;
        public readonly int _adjustEveryNBlocks = 3;
        private readonly decimal _miningReward = 50;
        private readonly int _halvingInterval = 5;
        private readonly int _maxTransactionsPerBlock = 4;

        public List<Block> Chain { get; set; }
        private readonly HashingService _hashingService;
        private readonly MiningService _miningService;

        private readonly TransactionService _transactionService;
        private readonly WalletService _walletService;
        private readonly BalanceService _balanceService;
        private readonly MerkleService _merkleService;

        public Mempool _mempool{get; private set; }

        public BlockChain()
        {
            Chain = new List<Block>();
            _hashingService = new HashingService();
            _miningService = new MiningService(_hashingService);
            _transactionService = new TransactionService();
            _merkleService = new MerkleService();
            
            _walletService = new WalletService();
            _balanceService = new BalanceService();
            _mempool = new Mempool(_transactionService);
            AddGenesisBlock();
        }

        private void AddGenesisBlock()
        {
            var genesisBlock = new Block
            {
                Index = 0,
                Transactions = new List<Transaction>(),
                PrevHash = "0",
                TimeStamp = new DateTime(2026, 11, 14, 0, 0, 0, DateTimeKind.Utc),
                DifficultyAtMining = 1,
                MerkleRoot = _merkleService.ComputeMerkleRoot(new List<Transaction>())
            };
            _miningService.MineBlockParallelAsync(genesisBlock, 1).GetAwaiter().GetResult();
            Chain.Add(genesisBlock);
        }

        //public void MineBlock(string minerAddress)
        //{
        //    //var pendingTransactions = _mempool.PeekTransaction(_maxTransactionsPerBlock);
        //    var selectedTransactions = FairSelect();
        //    var totalFee = selectedTransactions.Sum(tx => tx.Fee);
        //    var coinbaseTransaction = Transaction.CreateCoinbaseTransaction(minerAddress, _miningReward + totalFee);
        //    //pendingTransactions.Insert(0, coinbaseTransaction);
        //    //AddBlock(pendingTransactions);
        //    //_mempool.RemoveTransaction(pendingTransactions);
        //    selectedTransactions.Insert(0, coinbaseTransaction);
        //    AddBlock(selectedTransactions, 1);
        //    _mempool.RemoveTransaction(selectedTransactions);
        //} 
        public async Task<Block> MineBlockParallelAsync(string minerAddress, int threadCount = 4)
        {
            _mempool.RemoveExpiredTransactions(60);
            var selectedTransactions = FairSelect();
            var totalFee = selectedTransactions.Sum(tx => tx.Fee);
            var coinbaseTransaction = Transaction.CreateCoinbaseTransaction(minerAddress, GetCurrentReward() + totalFee);
            selectedTransactions.Insert(0, coinbaseTransaction);
            var newBlock = await AddBlock(selectedTransactions, threadCount);
            _mempool.RemoveTransaction(selectedTransactions);
            return newBlock;
        }

        public List<Transaction> FairSelect()
        {
            var selected = new List<Transaction>();
            if (_mempool.Pending == null || _mempool.Pending.Count == 0)
            {
                return selected;
            }
            var queues = _mempool.Pending
            .GroupBy(tx => tx.From ?? string.Empty)
            .Select(group => new Queue<Transaction>(group))
            .ToList();
            while (selected.Count < _maxTransactionsPerBlock)
            {
                bool added = false;
                foreach (var queue in queues)
                {
                    if (selected.Count >= _maxTransactionsPerBlock)
                    {
                        break;
                    }

                    if (queue.Count > 0)
                    {
                        selected.Add(queue.Dequeue());
                        added = true;
                    }
                }
                if (!added)
                {
                    break;
                }
            }
            return selected;
        }

        //private void AddBlock(List<Transaction> transactions)
        //{
        //    var batchofTransactions = _mempool.PeekTransaction(_maxTransactionsPerBlock);
        //   if(!ValidateBlockTransaction(transactions, Chain))
        //    {
        //        throw new InvalidOperationException("Invalid transactions in the block.");
        //    }

        //    var lastBlock = Chain[Chain.Count - 1];
        //    var tr = new List<Transaction>(transactions);
        //    //var coinbaseTransaction = Transaction.CreateCoinbaseTransaction(minerAddress, _miningReward);
        //    //tr.Insert(0, coinbaseTransaction);
        //    var merkleRoot = _merkleService.ComputeMerkleRoot(tr);
        //    var newBlock = new Block
        //    {
        //        Index = lastBlock.Index + 1,
        //        Transactions = tr,
        //        PrevHash = lastBlock.Hash,
        //        TimeStamp = DateTime.Now,
        //        DifficultyAtMining = _difficulty,
        //        MerkleRoot = merkleRoot
        //    };

        //    _miningService.MineBlock(newBlock, _difficulty);
        //    Chain.Add(newBlock);
        //    AdjustDifficulty();
        //}

        private async Task<Block> AddBlock(List<Transaction> transactions, int threadCount=4)
        {
            if (!ValidateBlockTransaction(transactions, Chain))
            {
                throw new InvalidOperationException("Invalid transactions in the block.");
            }

            var lastBlock = Chain[Chain.Count - 1];
            var tr = new List<Transaction>(transactions);
            var merkleRoot = _merkleService.ComputeMerkleRoot(tr);
            var newBlock = new Block
            {
                Index = lastBlock.Index + 1,
                Transactions = tr,
                PrevHash = lastBlock.Hash,
                TimeStamp = DateTime.Now,
                DifficultyAtMining = _difficulty,
                MerkleRoot = merkleRoot
            };
            await _miningService.MineBlockParallelAsync(newBlock, _difficulty, threadCount);
            Chain.Add(newBlock);
            AdjustDifficulty();
            return newBlock;
        }

        private bool ValidateBlockTransaction(List<Transaction> transactions, List<Block> chain)
        {
            if (transactions == null || transactions.Count == 0 || transactions.Count > _maxTransactionsPerBlock + 1 || transactions.Any(t => t == null))
            {
                return false;
            }
            var coinbaseTransaction = transactions.Where(t => t.IsCoinbase).ToList();
            if (coinbaseTransaction.Count != 1)
            {
                return false;
            }
            var remainingMempool = _mempool.Pending
                .Where(p => !transactions.Any(t => t.Id == p.Id))
                .ToList();

            foreach (var transaction in transactions.Skip(1))
            {
                if (transaction.IsCoinbase)
                {
                    return false;
                }
                var validationResult = _transactionService.ValidateTransactionBalance(transaction, chain, remainingMempool);
                if (!validationResult.isValid)
                {
                    return false;
                }
            }
            return true;
        }

        private void AdjustDifficulty()
        {
            var recentBlock = Chain.Where(b => b.Index > 0).TakeLast(_adjustEveryNBlocks).ToList();
            if (recentBlock.Count == 0) return;

            var avgTime = recentBlock.Average(b => b.MiningDuration);
            if (avgTime < _targetBlockTime)
            {
                _difficulty++;
                Console.WriteLine($"Difficulty increased to {_difficulty}");
            }
            else if (avgTime > _targetBlockTime)
            {
                _difficulty = Math.Max(1, _difficulty - 1);
                Console.WriteLine($"Difficulty decreased to {_difficulty}");
            }
        }

        public decimal GetCurrentReward()
        {
            int halvings = Chain.Count / _halvingInterval;
            decimal reward = _miningReward;
            for (int i = 0; i < halvings; i++)
            {
                reward /= 2m;
            }
            return reward;
        }

        public bool IsChainValid()
        {
            for (int i = 1; i < Chain.Count; i++)
            {
                if (!ValidateBlock(Chain[i], Chain.Take(i).ToList()))
                {
                    return false;
                }
            }
            return true;
        }

        public bool TryReplaceChain(List<Block> newChain)
        {
            if (newChain.Count <= Chain.Count || newChain == null)
            {
                return false;
            }
            for (int i = 1; i < newChain.Count; i++)
            {
                if (!ValidateBlock(newChain[i], newChain.Take(i).ToList()))
                {
                    return false;
                }
            }
            Chain = newChain;
            RevalidateMempool();
            Console.WriteLine($"Chain replaced! New length: {Chain.Count}");
            return true;
        }

        private bool ValidateBlock(Block block, List<Block> chain)
        {
            if (block == null || block.Transactions == null || (block.Index > 0 && block.Transactions.Count == 0))
            {
                return false;
            }

            if (block.Index > 0 && !ValidateBlockTransaction(block.Transactions, chain))
            {
                return false;
            }

            var lastBlock = chain.Last();
            if (block.PrevHash != lastBlock.Hash)
            {
                return false;
            }

            if (block.Hash != _hashingService.ComputeBlockHash(block))
            {
                return false;
            }

            int diff = block.DifficultyAtMining;
            if (block.Hash.Length < diff || block.Hash.Substring(0, diff) != new string('0', diff))
            {
                return false;
            }

            if (block.MerkleRoot != _merkleService.ComputeMerkleRoot(block.Transactions))
            {
                return false;
            }

            return true;
        }

        public bool TryAddBlock(Block block)
        {
            if (!ValidateBlock(block, Chain))
            {
                return false;
            }

            Chain.Add(block);
            return true;
        }

        private void RevalidateMempool()
        {
            var rejectedTransactions = new List<Transaction>();

            foreach (var transaction in _mempool.Pending)
            {
                var validationResult = _transactionService.ValidateTransactionBalance(transaction, Chain, _mempool.Pending.ToList());
                if (!validationResult.isValid)
                {
                    rejectedTransactions.Add(transaction);
                }
            }
            _mempool.RemoveTransaction(rejectedTransactions);
        }


        public void AuditBlockchain(List<Wallet> wallets)
        {
            var issues = new List<string>();
            var ids = new List<string>();

            for (int i = 0; i < Chain.Count; i++)
            {
                var block = Chain[i];

                if (block.Hash != _hashingService.ComputeBlockHash(block))
                {
                    issues.Add($"Block #{block.Index}: Hash is not matching.");
                }

                if (i > 0 && block.PrevHash != Chain[i - 1].Hash)
                {
                    issues.Add($"Block #{block.Index}: PrevHash is not matching.");
                }

                if (block.MerkleRoot != _merkleService.ComputeMerkleRoot(block.Transactions))
                {
                    issues.Add($"Block #{block.Index}: MerkleRoot is not matching.");
                }

                var prevChain = Chain.Take(i).ToList();

                foreach (var tx in block.Transactions)
                {
                    if (ids.Contains(tx.Id))
                    {
                        issues.Add($"Block #{block.Index}: repeated transaction id '{tx.Id}'.");
                    }
                    else
                    {
                        ids.Add(tx.Id);
                    }

                    if (!tx.IsCoinbase)
                    {
                        var check = _transactionService.ValidateTransactionBalance(tx, prevChain, new List<Transaction>());
                        if (!check.isValid)
                        {
                            issues.Add($"Block #{block.Index}: invalid transaction '{tx.Id}' ({check.errorMessage}).");
                        }
                    }
                }
            }
            var allTransactions = Chain.SelectMany(b => b.Transactions).ToList();
            int totalBlocks = Chain.Count;
            int totalTransactions = allTransactions.Count;
            decimal totalTransfers = allTransactions.Where(t => !t.IsCoinbase).Sum(t => t.Amount);
            string topUser = "None";
            int maxOps = 0;
            foreach (var w in wallets)
            {
                int ops = allTransactions.Count(t => t.From == w.Address || t.To == w.Address);
                if (ops > maxOps)
                {
                    maxOps = ops;
                    topUser = $"{w.Name} ({ops})";
                }
            }

            string res = issues.Count == 0 ? "valid" : "invalid";
            foreach (var issue in issues)
            {
                Console.WriteLine($"Problem: {issue}");
            }
            Console.WriteLine($"Blocks: {totalBlocks}");
            Console.WriteLine($"Transactions: {totalTransactions}");
            Console.WriteLine($"Total transfers amount: {totalTransfers}");
            Console.WriteLine($"Top user by operations: {topUser}");
            Console.WriteLine($"Blockchain status: {res}");
        }


        public decimal GetBalance(string address)
        {
            return _balanceService.GetBalance(address, Chain);
        }

        public void FindTransactionById(string transactionId)
        {
            if (string.IsNullOrWhiteSpace(transactionId))
            {
                Console.WriteLine("Transaction ID cannot be empty.");
                return;
            }

            int latestIndex = Chain.Count > 0 ? Chain.Last().Index : 0;

            foreach (var block in Chain)
            {
                var tx = block.Transactions.FirstOrDefault(t => t.Id.Equals(transactionId, StringComparison.OrdinalIgnoreCase));
                if (tx != null)
                {
                    int confirmations = latestIndex - block.Index + 1;
                    Console.WriteLine("Status: Confirmed");
                    Console.WriteLine($"Block #{block.Index} (Hash: {block.Hash})");
                    Console.WriteLine($"Confirmations: {confirmations}");
                    Console.WriteLine($"Data: {tx}");
                    return;
                }
            }

            var pendingTx = _mempool.Pending.FirstOrDefault(t => t.Id.Equals(transactionId, StringComparison.OrdinalIgnoreCase));
            if (pendingTx != null)
            {
                Console.WriteLine("Status: Pending (in Mempool)");
                Console.WriteLine("Block: None (not mined yet)");
                Console.WriteLine("Confirmations: 0");
                Console.WriteLine($"Data: {pendingTx}");
                return;
            }

            Console.WriteLine($"\nTransaction with ID '{transactionId}' not found in blockchain or Mempool.");
        }

        public MerkleProofData BuildMerkleProofForTransaction(string txId)
        {
            if (string.IsNullOrWhiteSpace(txId))
                return new MerkleProofData { TransactionId = txId ?? "", Status = "Not found" };

            var pendingTx = _mempool.Pending.FirstOrDefault(t => t.Id.Equals(txId, StringComparison.OrdinalIgnoreCase));
            if (pendingTx != null)
            {
                return new MerkleProofData
                {
                    TransactionId = pendingTx.Id,
                    Transaction = pendingTx,
                    Status = "In Mempool (no Merkle Proof yet)"
                };
            }

            foreach (var block in Chain)
            {
                int index = block.Transactions.FindIndex(t => t.Id.Equals(txId, StringComparison.OrdinalIgnoreCase));
                if (index != -1)
                {
                    var tx = block.Transactions[index];
                    return new MerkleProofData
                    {
                        TransactionId = tx.Id,
                        Transaction = tx,
                        BlockIndex = block.Index,
                        BlockHash = block.Hash,
                        MerkleRoot = block.MerkleRoot,
                        Steps = _merkleService.BuildProofSteps(block.Transactions, index),
                        Status = "Confirmed"
                    };
                }
            }

            return new MerkleProofData { TransactionId = txId, Status = "Not found" };
        }

        public (bool isValid, string message) VerifyRemoteMerkleProof(MerkleProofData? proof)
        {
            if (proof == null || proof.Transaction == null)
                return (false, "Proof data or transaction is missing.");

            if (proof.BlockIndex < 0)
                return (false, $"Transaction is not in a block (status: {proof.Status}).");

            if (!IsChainValid())
                return (false, "Local blockchain is not valid; cannot trust local Merkle Root.");

            var localBlock = Chain.FirstOrDefault(b => b.Index == proof.BlockIndex);
            if (localBlock == null)
                return (false, $"Block #{proof.BlockIndex} is missing in local blockchain.");

            if (!string.IsNullOrEmpty(proof.BlockHash) && localBlock.Hash != proof.BlockHash)
                return (false, $"Block #{proof.BlockIndex} hash mismatch with local blockchain.");

            bool valid = _merkleService.VerifyProofData(proof, localBlock.MerkleRoot);
            return valid
                ? (true, $"Merkle Proof is valid against Block #{localBlock.Index} MerkleRoot.")
                : (false, $"Merkle Proof is invalid against Block #{localBlock.Index} MerkleRoot.");
        }

        public void FindTransactionsByUser(string username, string filter = "all")
        {
            int count = 0;
            string targetUser = (username ?? string.Empty).ToLower();

            foreach (var block in Chain)
            {
                foreach (var tx in block.Transactions)
                {
                    string fromUser = (tx.From ?? string.Empty).ToLower();
                    string toUser = (tx.To ?? string.Empty).ToLower();

                    bool isSender = fromUser.Equals(targetUser);
                    bool isReceiver = toUser.Equals(targetUser);

                    bool match = false;
                    if (filter == "sent")
                    {
                        match = isSender;
                    }
                    else if (filter == "received")
                    {
                        match = isReceiver;
                    }
                    else
                    {
                        match = isSender || isReceiver;
                    }

                    if (match)
                    {
                        string role = isSender ? "From" : "To";
                        Console.WriteLine($"  - Block #{block.Index} [{role}] | {tx}");
                        count++;
                    }
                }
            }

            if (count == 0)
            {
                Console.WriteLine("No transactions found for this user.");
            }
            else
            {
                Console.WriteLine($"Total transactions found: {count}");
            }
        }

        public bool VerifyTransactionInChain(string txId)
        {
            if (string.IsNullOrWhiteSpace(txId))
                return false;
            foreach (var block in Chain)
            {
                int index = block.Transactions.FindIndex(t => t.Id == txId);
                if (index != -1)
                {
                    var tx = block.Transactions[index];
                    var proof = _merkleService.BuildProof(block.Transactions, index);
                    return _merkleService.VerifyProof(tx, proof, block.MerkleRoot);
                }
            }
            return false;
        }
    }
}