using System;
using MyBlockChain.Models;
using System.Security.Cryptography;
using System.Data;
namespace MyBlockChain.Services
{
    public class TransactionService
    {
        private readonly WalletService _walletService = new WalletService();
        private readonly BalanceService _balanceService = new BalanceService();
        public Transaction CreateTransaction(string from, string to, decimal amount, decimal fee, Wallet wallet)
        {
            var transaction = new Transaction(from, to, amount, fee, wallet.PublicKey);
            transaction.Signature = wallet.Sign(transaction.GetDataToSign());
            var (isValid, errorMessage) = ValidateTransaction(transaction);
            if (!isValid)
            {
                throw new ArgumentException(errorMessage);
            }
            return transaction;
        }

        public (bool isValid, string errorMessage) ValidateTransaction(Transaction transaction)
        {
            if (transaction.IsCoinbase)
                return (true, string.Empty);
            if (string.IsNullOrWhiteSpace(transaction.From))
                return (false, "Sender address is required.");
            if (string.IsNullOrWhiteSpace(transaction.To))
                return (false, "Recipient address is required.");
            if (transaction.Amount <= 0)
                return (false, "Amount must be greater than zero.");
            if (transaction.PublicKey == null || transaction.PublicKey.Length == 0)
                return (false, "Public key is required.");
            if (transaction.Signature == null || transaction.Signature.Length == 0)
                return (false, "Signature is required.");
            if (!_walletService.VerifySignature(transaction.GetDataToSign(), transaction.Signature, transaction.PublicKey))
                return (false, "Invalid signature.");
            if(!WalletService.IsValidAddress(transaction.From))
                return (false, "Invalid sender address.");
            if(!WalletService.IsValidAddress(transaction.To))
                return (false, "Invalid recipient address.");
            if(transaction.Fee < 0)
                return (false, "Transaction fee cannot be negative.");
            if(transaction.Amount + transaction.Fee > decimal.MaxValue)
                return (false, "Total of amount and fee exceeds maximum allowed value.");
            if (_walletService.GetAddress(transaction.PublicKey) != transaction.From)
                return (false, "Sender address does not match public key.");
            return (true, string.Empty);
        }

        public (bool isValid, string errorMessage) ValidateBalance(Transaction transaction, List<Block> chain, List<Transaction> mempool)
        {
            if (transaction.IsCoinbase)
                return (true, string.Empty);
            if(!_balanceService.HasSufficientBalance(transaction.From, transaction.Amount + transaction.Fee, chain, mempool))
                return (false, "Insufficient balance.");

            var validattionResult = ValidateTransaction(transaction);
            if (!validattionResult.isValid)
                return validattionResult;

            return (true, string.Empty);
        }

        public (bool isValid, string errorMessage) ValidateTransactionBalance(
            Transaction transaction,
            List<Block> chain,
            List<Transaction> mempool)
        {
            var validationResult = ValidateTransaction(transaction);
            if (!validationResult.isValid)
                return validationResult;
            if (!_balanceService.HasSufficientBalance(
                    transaction.From,
                    transaction.Amount + transaction.Fee,
                    chain,
                    mempool,
                    transaction.Id))
                return (false, "Insufficient balance.");
            return (true, string.Empty);
        }
    }
}
