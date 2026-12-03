using System;
using System.Collections.Generic;
using BlockChainP33.Models;

namespace BlockChainP33.Services
{
    public class TransactionService
    {
        private readonly WalletService _walletService = new WalletService();
        private readonly BalanceService _balanceService = new BalanceService();

        public Transaction CreateTransaction(string from, string to, decimal amount, Wallet wallet, string? customId = null)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet), "Wallet is required to sign the transaction.");
            }

            var tx = new Transaction(from, to, amount, wallet.PublicKey, customId);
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
                if (string.IsNullOrWhiteSpace(transaction.To))
                    return (false, "Miner recipient address is required for coinbase transaction.");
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
            if (transaction.PublicKey == null || transaction.PublicKey.Length == 0)
            {
                return (false, "Public key is required.");
            }
            if (transaction.Signature == null || transaction.Signature.Length == 0)
            {
                return (false, "Transaction signature is required.");
            }

            // Захист Рівня 2: перевірка, що адреса From належить власнику PublicKey
            string derivedAddress = _walletService.GetAddress(transaction.PublicKey);
            if (!derivedAddress.Equals(transaction.From.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return (false, "Sender address does not match the public key.");
            }

            if (!_walletService.VerifySignature(transaction.GetDataToSign(), transaction.Signature, transaction.PublicKey))
            {
                return (false, "Invalid signature.");
            }

            return (true, string.Empty);
        }

        // Перевірка достатності балансу відправника з урахуванням підтвердженого ланцюга та Mempool
        public (bool isValid, string errorMessage) ValidateBalance(Transaction transaction, List<Block> chain, List<Transaction> pendingTransactions)
        {
            if (transaction == null)
            {
                return (false, "Transaction object is null.");
            }

            if (transaction.IsCoinbase)
            {
                return (true, string.Empty);
            }

            decimal availableBalance = _balanceService.GetAvailableBalance(transaction.From, chain, pendingTransactions, transaction.Id);
            if (availableBalance < transaction.Amount)
            {
                return (false, $"Insufficient balance for {transaction.From}. Available: {availableBalance}, Required: {transaction.Amount}.");
            }

            return (true, string.Empty);
        }
    }
}