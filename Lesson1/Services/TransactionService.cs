using System;
using System.Collections.Generic;
using BlockChainP33.Models;

namespace BlockChainP33.Services
{
    public class TransactionService
    {
        private readonly WalletService _walletService = new WalletService();
        private readonly BalanceService _balanceService = new BalanceService();

        public Transaction CreateTransaction(string from, string to, decimal amount, decimal fee, Wallet wallet, string? customId = null)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet), "Wallet is required to sign the transaction.");
            }

            var tx = new Transaction(from, to, amount, wallet.PublicKey, fee, customId);
            tx.Signature = wallet.Sign(tx.GetDataToSign());

            var validationResult = ValidateTransaction(tx);
            if (!validationResult.isValid)
            {
                throw new ArgumentException(validationResult.errorMessage);
            }

            return tx;
        }

        public (bool isValid, string errorMessage) ValidateTransaction(Transaction? transaction)
        {
            if (transaction == null)
            {
                return (false, "Transaction object is null.");
            }

            // Перевірка, чи є транзакція coinbase (створена як винагорода за майнінг блоку)
            if (transaction.IsCoinbase)
            {
                if (!WalletService.IsValidAddress(transaction.To))
                    return (false, "Invalid miner recipient address.");
                if (transaction.Amount <= 0)
                    return (false, "Coinbase reward must be greater than zero.");

                return (true, string.Empty);
            }

            if (string.IsNullOrWhiteSpace(transaction.Id))
            {
                return (false, "Transaction ID is required.");
            }
            if (string.IsNullOrWhiteSpace(transaction.From))
            {
                return (false, "Sender address is required.");
            }
            if (string.IsNullOrWhiteSpace(transaction.To))
            {
                return (false, "Recipient address is required.");
            }
            if (transaction.From.Trim().Equals(transaction.To.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return (false, "Sender and recipient cannot be the same.");
            }
            if (transaction.Amount <= 0)
            {
                return (false, "Transaction amount must be greater than zero.");
            }
            if (transaction.Fee < 0)
            {
                return (false, "Transaction fee cannot be negative.");
            }
            if (transaction.Fee > decimal.MaxValue - transaction.Amount)
            {
                return (false, "Transaction amount and fee exceed maximum allowed value.");
            }
            if (transaction.PublicKey == null || transaction.PublicKey.Length == 0)
            {
                return (false, "Public key is required.");
            }
            if (transaction.Signature == null || transaction.Signature.Length == 0)
            {
                return (false, "Transaction signature is required.");
            }

            if (!_walletService.VerifySignature(transaction.GetDataToSign(), transaction.Signature, transaction.PublicKey))
            {
                return (false, "Invalid signature.");
            }

            if (!WalletService.IsValidAddress(transaction.From))
            {
                return (false, "Invalid sender address.");
            }

            if (!WalletService.IsValidAddress(transaction.To))
            {
                return (false, "Invalid recipient address.");
            }

            if (_walletService.GetAddress(transaction.PublicKey) != transaction.From)
            {
                return (false, "Public key does not match sender address.");
            }

            return (true, string.Empty);
        }

        // Новий об'єднаний метод перевірки транзакції та достатності балансу (з конспекту)
        public (bool isValid, string errorMessage) ValidateTransactionBalance(Transaction transaction, List<Block> chain, List<Transaction> mempool)
        {
            var validationResult = ValidateTransaction(transaction);
            if (!validationResult.isValid)
            {
                return validationResult;
            }

            if (transaction.IsCoinbase)
            {
                return (true, string.Empty);
            }

            if (!_balanceService.HasSufficientBalance(transaction.From, transaction.Amount + transaction.Fee, chain, mempool))
            {
                return (false, "Insufficient balance for the transaction.");
            }

            return (true, string.Empty);
        }

        public (bool isValid, string errorMessage) ValidateBalance(Transaction transaction, List<Block> chain, List<Transaction> mempool)
        {
            return ValidateTransactionBalance(transaction, chain, mempool);
        }
    }
}