using System;
using MyBlockChain.Models;

namespace MyBlockChain.Services
{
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
    }
    
}
