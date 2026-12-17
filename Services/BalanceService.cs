using System;
using System.Collections.Generic;
using System.Linq;
using MyBlockChain.Models;

namespace MyBlockChain.Services
{
    public class BalanceService
    {
        public decimal GetBalance(string address, List<Block> chain)
        {
            decimal balance = 0;
            foreach (var block in chain)
            {
                foreach (var transaction in block.Transactions)
                {
                    if (!transaction.IsCoinbase && transaction.From == address)
                    {
                        balance -= transaction.Amount + transaction.Fee;
                    }
                    if (transaction.To == address)
                    {
                        balance += transaction.Amount;
                    }
                }
            }
            return balance;
        }

        public bool HasSufficientBalance(
            string address,
            decimal requiredAmount,
            List<Block> chain,
            IEnumerable<Transaction> mempool,
            string? excludeTransactionId = null)
        {
            decimal balance = GetBalance(address, chain);
            foreach (var transaction in mempool)
            {
                if (transaction.Id == excludeTransactionId)
                {
                    continue;
                }
                if (!transaction.IsCoinbase && transaction.From == address)
                {
                    balance -= transaction.Amount + transaction.Fee;
                }
            }
            return balance >= requiredAmount;
        }

        public decimal GetReservedBalance(string address, IEnumerable<Transaction> mempool)
        {
            decimal reserved = 0;
            foreach (var transaction in mempool)
            {
                if (!transaction.IsCoinbase && transaction.From == address)
                {
                    reserved += transaction.Amount + transaction.Fee;
                }
            }
            return reserved;
        }

    }
}