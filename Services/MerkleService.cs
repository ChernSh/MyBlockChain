using System;
using MyBlockChain.Models;

namespace MyBlockChain.Services
{
    public class MerkleProofStep
    {
        public string Hash { get; set; } = string.Empty;
        public bool IsLeftSibling { get; set; }
    }

    public class MerkleProofData
    {
        public string TransactionId { get; set; } = string.Empty;
        public Transaction? Transaction { get; set; }
        public int BlockIndex { get; set; } = -1;
        public string BlockHash { get; set; } = string.Empty;
        public string MerkleRoot { get; set; } = string.Empty;
        public List<MerkleProofStep> Steps { get; set; } = new List<MerkleProofStep>();
        public string Status { get; set; } = string.Empty;
    }
    public class MerkleService
    {
        private readonly HashingService _hashingService = new HashingService();
        public string ComputeMerkleRoot(List<Transaction> transactions)
		{
			var transactionHeashes = transactions.Select(t => _hashingService.ComputeHash(t.ToRawString())).ToList();
			if (transactionHeashes.Count == 0)
				return string.Empty;
			while (transactionHeashes.Count > 1)
			{
				var newLevel = new List<string>();
				for (int i = 0; i < transactionHeashes.Count; i += 2)
				{
					if (i + 1 < transactionHeashes.Count)
					{
						var combinedHash = _hashingService.ComputeHash(transactionHeashes[i] + transactionHeashes[i + 1]);
						newLevel.Add(combinedHash);
					}
					else
					{
						newLevel.Add(transactionHeashes[i]);
					}
				}
				transactionHeashes = newLevel;
			}
			return transactionHeashes[0];
		}

        public List<(string Hash, bool IsLeftSibling)> BuildProof(List<Transaction> transactions, int index)
        {
            var proof = new List<(string Hash, bool IsLeftSibling)>();
            if (transactions == null || index < 0 || index >= transactions.Count)
                return proof;
            var level = transactions.Select(t => _hashingService.ComputeHash(t.ToRawString())).ToList();
            int currentIndex = index;

            while (level.Count > 1)
            {
                var nextLevel = new List<string>();
                for (int i = 0; i < level.Count; i += 2)
                {
                    if (i + 1 < level.Count)
                    {
                        if (currentIndex == i)
                        {
                            proof.Add((level[i + 1], false));
                        }
                        else if (currentIndex == i + 1)
                        {
                            proof.Add((level[i], true));
                        }

                        nextLevel.Add(_hashingService.ComputeHash(level[i] + level[i + 1]));
                    }
                    else
                    {
                        nextLevel.Add(level[i]);
                    }
                }

                currentIndex /= 2;
                level = nextLevel;
            }

            return proof;
        }

        public bool VerifyProof(Transaction transaction, List<(string Hash, bool IsLeftSibling)> proof, string expectedMerkleRoot)
        {
            if (transaction == null || string.IsNullOrEmpty(expectedMerkleRoot))
                return false;
            string currentHash = _hashingService.ComputeHash(transaction.ToRawString());
            foreach (var step in proof)
            {
                currentHash = step.IsLeftSibling
                    ? _hashingService.ComputeHash(step.Hash + currentHash)
                    : _hashingService.ComputeHash(currentHash + step.Hash);
            }
            return currentHash == expectedMerkleRoot;
        }

        public List<MerkleProofStep> BuildProofSteps(List<Transaction> transactions, int index)
        {
            return BuildProof(transactions, index)
                .Select(p => new MerkleProofStep { Hash = p.Hash, IsLeftSibling = p.IsLeftSibling })
                .ToList();
        }

        public bool VerifyProofData(MerkleProofData proofData, string expectedMerkleRoot)
        {
            if (proofData?.Transaction == null || string.IsNullOrWhiteSpace(expectedMerkleRoot))
                return false;

            var tuples = (proofData.Steps ?? new List<MerkleProofStep>())
                .Select(s => (s.Hash, s.IsLeftSibling))
                .ToList();

            return VerifyProof(proofData.Transaction, tuples, expectedMerkleRoot);
        }
    }
    
}
