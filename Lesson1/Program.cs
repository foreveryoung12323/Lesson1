using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using BlockChainP33.Models;
using BlockChainP33.Services;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

var displayService = new DisplayService();
var blockChainService = new BlockChain();
var transactionService = new TransactionService();
var walletService = new WalletService();

Console.Write("Введіть IP свого вузла (Enter = 127.0.0.1): ");
string localIp = (Console.ReadLine() ?? "").Trim();
if (string.IsNullOrWhiteSpace(localIp)) localIp = "127.0.0.1";

Console.Write("Введіть порт свого вузла (Enter = 5000): ");
string rawPort = (Console.ReadLine() ?? "").Trim();
int port = int.TryParse(rawPort, out int parsedPort) ? parsedPort : 5000;

Console.Write("Введіть IP початкової ноди мережі (Enter = пропустити): ");
string bootstrapIp = (Console.ReadLine() ?? "").Trim();

int bootstrapPort = 0;
if (!string.IsNullOrWhiteSpace(bootstrapIp))
{
    Console.Write("Введіть порт початкової ноди (Enter = 5000): ");
    string rawBootstrapPort = (Console.ReadLine() ?? "").Trim();
    bootstrapPort = int.TryParse(rawBootstrapPort, out int parsedBp) ? parsedBp : 5000;
}

var storageService = new StorageService(localIp, port);
var wallets = new Dictionary<string, Wallet>(StringComparer.OrdinalIgnoreCase);
Wallet activeWallet = null!;
P2PService p2pService = null!;

void SaveCurrentState()
{
    if (p2pService == null || activeWallet == null) return;

    NodeState snapshot;
    lock (blockChainService)
    {
        snapshot = new NodeState
        {
            Chain = blockChainService.Chain.ToList(),
            Mempool = blockChainService.Mempool.Pending.ToList(),
            Wallets = wallets.Values.Select(w => new WalletSnapshot
            {
                Name = w.Name,
                Address = w.Address,
                PublicKey = w.PublicKey,
                PrivateKey = w.PrivateKey
            }).ToList(),
            ActiveWalletAddress = activeWallet.Address,
            Peers = p2pService.GetPeers().ToList()
        };
    }

    storageService.SaveState(snapshot);
}

var loadedState = storageService.LoadState();
if (loadedState != null)
{
    bool chainRestored = blockChainService.RestoreChain(loadedState.Chain);
    if (chainRestored)
    {
        Console.WriteLine($"[Storage] Відновлено валідний блокчейн ({blockChainService.Chain.Count} блоків).");

        int restoredTx = 0;
        foreach (var tx in loadedState.Mempool)
        {
            if (blockChainService.Mempool.AddTransaction(tx).isValid)
                restoredTx++;
        }
        Console.WriteLine($"[Storage] Відновлено {restoredTx} валідних транзакцій у Mempool.");

        foreach (var ws in loadedState.Wallets)
        {
            if (!string.IsNullOrWhiteSpace(ws.Address) && ws.PublicKey.Length > 0 && ws.PrivateKey.Length > 0)
            {
                var w = new Wallet(ws.Name, ws.Address, ws.PublicKey, ws.PrivateKey);
                wallets[w.Address] = w;
            }
        }

        if (!string.IsNullOrWhiteSpace(loadedState.ActiveWalletAddress) &&
            wallets.TryGetValue(loadedState.ActiveWalletAddress, out var restoredActive))
        {
            activeWallet = restoredActive;
        }
    }
    else
    {
        Console.WriteLine("[Storage] Збережений блокчейн не пройшов перевірку валідності — запущено з чистого стану.");
    }
}

if (wallets.Count == 0)
{
    var defaultWallet = walletService.CreateWallet("Stepan");
    wallets[defaultWallet.Address] = defaultWallet;
    activeWallet = defaultWallet;
}
else if (activeWallet == null)
{
    activeWallet = wallets.Values.First();
}

p2pService = new P2PService(blockChainService, localIp, port, SaveCurrentState);

if (loadedState != null && loadedState.Peers != null)
{
    foreach (var peer in loadedState.Peers)
    {
        p2pService.AddPeer(peer.Ip, peer.Port, saveState: false);
    }
}

p2pService.StartListening();
await p2pService.BootstrapAndSyncAsync(bootstrapIp, bootstrapPort);
SaveCurrentState();

Wallet? FindWalletByNameOrAddress(string input)
{
    if (wallets.TryGetValue(input, out var byAddr))
        return byAddr;

    return wallets.Values.FirstOrDefault(w =>
        w.Name.Equals(input, StringComparison.OrdinalIgnoreCase));
}

void PrintWalletsTable()
{
    blockChainService.Mempool.RemoveExpiredTransactions();
    Console.WriteLine("Список гаманців ноди:");
    int idx = 1;
    foreach (var w in wallets.Values)
    {
        decimal confirmed = blockChainService.GetBalance(w.Address);
        decimal reserved = blockChainService.Mempool.Pending
            .Where(t => !t.IsCoinbase && t.From.Equals(w.Address, StringComparison.OrdinalIgnoreCase))
            .Sum(t => t.Amount + t.Fee);
        decimal available = confirmed - reserved;
        string marker = w.Address.Equals(activeWallet.Address, StringComparison.OrdinalIgnoreCase) ? " [ACTIVE]" : "";

        Console.WriteLine($"  {idx}. {w.Name,-10} | Адреса: {w.Address} | Підтверджено: {confirmed} | Зарезервовано: {reserved} | Доступно: {available}{marker}");
        idx++;
    }
}

while (true)
{
    blockChainService.Mempool.RemoveExpiredTransactions();

    decimal activeConfirmed = blockChainService.GetBalance(activeWallet.Address);
    decimal activeReserved = blockChainService.Mempool.Pending
        .Where(t => !t.IsCoinbase && t.From.Equals(activeWallet.Address, StringComparison.OrdinalIgnoreCase))
        .Sum(t => t.Amount + t.Fee);
    decimal activeAvailable = activeConfirmed - activeReserved;

    Console.WriteLine($"\nNode: {localIp}:{port} | Peers: {p2pService.GetPeers().Count} | Difficulty: {blockChainService.Difficulty} | Blocks: {blockChainService.Chain.Count} | Mempool: {blockChainService.Mempool.Count}");
    Console.WriteLine($"Active Wallet: {activeWallet.Name} ({activeWallet.Address}) | Confirmed: {activeConfirmed} | Reserved: {activeReserved} | Available: {activeAvailable}");
    Console.WriteLine("Select an option:");
    Console.WriteLine("1. Mine Block (на активний гаманець)");
    Console.WriteLine("2. Переказ коштів з активного гаманця");
    Console.WriteLine("3. Керування гаманцями (список / створити / обрати активний)");
    Console.WriteLine("4. Display Chain");
    Console.WriteLine("5. Display Mempool");
    Console.WriteLine("6. Validate Chain");
    Console.WriteLine("7. Blockchain Explorer (пошук транзакції за ID)");
    Console.WriteLine("8. Запит та перевірка Merkle Proof по мережі (за ID транзакції)");
    Console.WriteLine("9. Учасники мережі (список / Check Peers / Sync)");
    Console.WriteLine("10. Economy Audit");
    Console.WriteLine("11. Статистика майнінгу");
    Console.WriteLine("0. Exit");
    Console.Write("Enter choice: ");

    var choice = Console.ReadLine()?.Trim();
    Console.WriteLine();

    switch (choice)
    {
        case "1":
            try
            {
                Block newBlock;
                lock (blockChainService)
                {
                    newBlock = blockChainService.MineBlock(activeWallet.Address);
                }

                p2pService.MarkLocalBlockCreated(newBlock);
                SaveCurrentState();

                var reward = newBlock.Transactions.First(t => t.IsCoinbase).Amount;
                Console.WriteLine($"Блок #{newBlock.Index} замайнено на активний гаманець {activeWallet.Name} ({activeWallet.Address}) (+{reward} Coinbase).");

                await p2pService.SendBroadcastAsync("Block", newBlock);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Помилка майнінгу: {ex.Message}");
            }
            break;

        case "2":
            PrintWalletsTable();
            Console.WriteLine($"\nВідправник (активний): {activeWallet.Name} ({activeWallet.Address})");
            Console.Write("Адреса (або ім'я локального гаманця) отримувача: ");
            string toInput = (Console.ReadLine() ?? "").Trim();

            string recipientAddress = toInput;
            var localRecipient = FindWalletByNameOrAddress(toInput);
            if (localRecipient != null)
            {
                recipientAddress = localRecipient.Address;
            }
            else if (WalletService.IsValidAddress(toInput))
            {
                recipientAddress = toInput.ToLower();
            }
            else
            {
                Console.WriteLine("Помилка: Невалідна адреса отримувача.");
                break;
            }

            Console.Write("Сума (Amount): ");
            string rawAmount = (Console.ReadLine() ?? "").Trim().Replace(',', '.');
            if (!decimal.TryParse(rawAmount, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal amount))
            {
                Console.WriteLine("Помилка: Некоректний формат суми.");
                break;
            }

            Console.Write("Комісія (Fee, Enter = 0): ");
            string rawFee = (Console.ReadLine() ?? "").Trim().Replace(',', '.');
            decimal fee = 0m;
            if (!string.IsNullOrWhiteSpace(rawFee) &&
                !decimal.TryParse(rawFee, NumberStyles.Any, CultureInfo.InvariantCulture, out fee))
            {
                Console.WriteLine("Помилка: Некоректний формат комісії.");
                break;
            }

            try
            {
                var tx = transactionService.CreateTransaction(activeWallet.Address, recipientAddress, amount, fee, activeWallet);
                bool added;
                string err;
                lock (blockChainService)
                {
                    var res = blockChainService.Mempool.AddTransaction(tx);
                    added = res.isValid;
                    err = res.errorMessage;
                }

                if (added)
                {
                    p2pService.MarkLocalTransactionCreated(tx);
                    SaveCurrentState();
                    Console.WriteLine($"Транзакцію {tx.Id} додано в Mempool ({activeWallet.Address} -> {recipientAddress}, Amount: {amount}, Fee: {fee}).");
                    await p2pService.SendBroadcastAsync("Transaction", tx);
                }
                else
                {
                    Console.WriteLine($"Помилка: {err}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Помилка створення транзакції: {ex.Message}");
            }
            break;

        case "3":
            PrintWalletsTable();
            Console.WriteLine("\nОберіть дію:");
            Console.WriteLine("  1. Створити новий гаманець");
            Console.WriteLine("  2. Обрати активний гаманець");
            Console.WriteLine("  0. Назад");
            Console.Write("Вибір: ");
            string wChoice = (Console.ReadLine() ?? "").Trim();

            if (wChoice == "1")
            {
                Console.Write("Введіть ім'я нового гаманця: ");
                string newName = (Console.ReadLine() ?? "").Trim();
                if (string.IsNullOrWhiteSpace(newName))
                {
                    Console.WriteLine("Ім'я не може бути порожнім.");
                    break;
                }

                var created = walletService.CreateWallet(newName);
                wallets[created.Address] = created;
                activeWallet = created;
                SaveCurrentState();
                Console.WriteLine($"Створено та активовано гаманець {created.Name} ({created.Address}).");
            }
            else if (wChoice == "2")
            {
                Console.Write("Введіть номер, ім'я або адресу гаманця: ");
                string selectInput = (Console.ReadLine() ?? "").Trim();

                Wallet? target = null;
                if (int.TryParse(selectInput, out int index) && index >= 1 && index <= wallets.Count)
                {
                    target = wallets.Values.ElementAt(index - 1);
                }
                else
                {
                    target = FindWalletByNameOrAddress(selectInput);
                }

                if (target != null)
                {
                    activeWallet = target;
                    SaveCurrentState();
                    Console.WriteLine($"Активний гаманець змінено на: {activeWallet.Name} ({activeWallet.Address}).");
                }
                else
                {
                    Console.WriteLine("Гаманець не знайдено.");
                }
            }
            break;

        case "4":
            displayService.DisplayChain(blockChainService);
            break;

        case "5":
            displayService.DisplayMempool(blockChainService.Mempool);
            break;

        case "6":
            Console.WriteLine($"Is blockchain valid? {blockChainService.IsChainValid()}");
            break;

        case "7":
            Console.Write("Введіть унікальний ID транзакції (Enter = остання транзакція у ланцюжку): ");
            string searchId = (Console.ReadLine() ?? "").Trim();
            if (string.IsNullOrWhiteSpace(searchId) && blockChainService.Chain[^1].Transactions.Count > 0)
            {
                searchId = blockChainService.Chain[^1].Transactions[^1].Id;
            }

            var found = blockChainService.FindTransaction(searchId);
            if (found.Status == "NotFound" || found.Tx == null)
            {
                Console.WriteLine($"Транзакцію '{searchId}' не знайдено ні в блокчейні, ні в Mempool.");
            }
            else
            {
                Console.WriteLine("=== Blockchain Explorer ===");
                Console.WriteLine($"  ID:            {found.Tx.Id}");
                Console.WriteLine($"  Статус:        {(found.Status == "Confirmed" ? "Підтверджено (Confirmed)" : "Очікує в Mempool (Pending)")}");
                Console.WriteLine($"  Тип:           {(found.Tx.IsCoinbase ? "Coinbase" : "Звичайний переказ")}");
                Console.WriteLine($"  Відправник:    {found.Tx.From}");
                Console.WriteLine($"  Отримувач:     {found.Tx.To}");
                Console.WriteLine($"  Сума (Amount): {found.Tx.Amount}");
                Console.WriteLine($"  Комісія (Fee): {found.Tx.Fee}");
                Console.WriteLine($"  Час:           {found.Tx.Timestamp:yyyy-MM-dd HH:mm:ss}");
                if (found.Block != null)
                {
                    Console.WriteLine($"  Номер блоку:   #{found.Block.Index} (Hash: {found.Block.Hash})");
                    Console.WriteLine($"  Підтверджень:  {found.Confirmations}");
                }
                else
                {
                    Console.WriteLine("  Номер блоку:   Ще не включено до блоку");
                    Console.WriteLine("  Підтверджень:  0");
                }
            }
            break;

        case "8":
            Console.Write("Введіть ID транзакції для запиту Merkle Proof у іншої ноди: ");
            string proofTxId = (Console.ReadLine() ?? "").Trim();
            if (string.IsNullOrWhiteSpace(proofTxId))
            {
                Console.WriteLine("ID транзакції не може бути порожнім.");
                break;
            }

            var proofResponse = await p2pService.RequestMerkleProofFromPeersAsync(proofTxId);
            if (proofResponse == null)
            {
                Console.WriteLine("Не вдалося отримати відповідь від пірів (немає онлайн-нод або транзакцію не знайдено).");
                break;
            }

            if (proofResponse.Status == "NotFound" || proofResponse.Transaction == null)
            {
                Console.WriteLine($"Інша нода повідомила: транзакцію '{proofTxId}' не знайдено.");
                break;
            }

            if (proofResponse.Status == "InMempool")
            {
                Console.WriteLine($"Транзакція '{proofTxId}' перебуває у Mempool іншої ноди та ще не включена до блоку (Merkle Proof відсутній).");
                break;
            }

            var localBlock = blockChainService.Chain.FirstOrDefault(b =>
                b.Index == proofResponse.BlockIndex && b.Hash == proofResponse.BlockHash);

            if (localBlock == null)
            {
                Console.WriteLine($"Блок #{proofResponse.BlockIndex} ({proofResponse.BlockHash}) відсутній у локальному ланцюжку! Виконайте синхронізацію (пункт 9).");
                break;
            }

            if (!blockChainService.IsChainValid())
            {
                Console.WriteLine("Помилка: Локальний блокчейн невалідний — перевірка Merkle Proof неможлива.");
                break;
            }

            bool isProofValid = blockChainService.VerifyExternalMerkleProof(
                proofResponse.Transaction,
                proofResponse.Proof,
                localBlock.MerkleRoot);

            Console.WriteLine("=== Незалежна перевірка Merkle Proof ===");
            Console.WriteLine($"  Транзакція ID:    {proofResponse.Transaction.Id}");
            Console.WriteLine($"  Переказ:          {proofResponse.Transaction.From} -> {proofResponse.Transaction.To} ({proofResponse.Transaction.Amount})");
            Console.WriteLine($"  Блок:             #{localBlock.Index}");
            Console.WriteLine($"  Локальний Root:   {localBlock.MerkleRoot}");
            Console.WriteLine($"  Кроків доказу:    {proofResponse.Proof.Count} (передано лише сусідні хеші, без списку транзакцій блоку)");
            for (int i = 0; i < proofResponse.Proof.Count; i++)
            {
                Console.WriteLine($"    Крок {i + 1}: {JsonSerializer.Serialize(proofResponse.Proof[i])}");
            }
            Console.WriteLine($"  Результат перевірки: {(isProofValid ? "VALID (доказ підтверджено!)" : "INVALID (доказ недійсний!)")}");
            break;

        case "9":
            var peers = p2pService.GetPeers();
            Console.WriteLine($"Відомі учасники мережі ({peers.Count}):");
            foreach (var p in peers)
            {
                Console.WriteLine($"  - {p.Ip}:{p.Port}");
            }

            Console.WriteLine("\nОберіть дію:");
            Console.WriteLine("  1. Check Peers (PING -> PONG)");
            Console.WriteLine("  2. Синхронізувати пірів, блокчейн та Mempool");
            Console.WriteLine("  3. Підключити нову початкову ноду вручну");
            Console.WriteLine("  0. Назад");
            Console.Write("Вибір: ");
            string pChoice = (Console.ReadLine() ?? "").Trim();

            if (pChoice == "1")
            {
                await p2pService.CheckPeersAsync();
            }
            else if (pChoice == "2")
            {
                await p2pService.SyncChainAndMempoolAsync();
            }
            else if (pChoice == "3")
            {
                Console.Write("IP ноди: ");
                string newIp = (Console.ReadLine() ?? "").Trim();
                Console.Write("Порт ноди: ");
                if (int.TryParse((Console.ReadLine() ?? "").Trim(), out int newPort))
                {
                    await p2pService.BootstrapAndSyncAsync(newIp, newPort);
                }
            }
            break;

        case "10":
            displayService.DisplayEconomyAudit(blockChainService, wallets.Values);
            break;

        case "11":
            displayService.DisplayMiningStatistics(blockChainService);
            break;

        case "0":
            SaveCurrentState();
            return;

        default:
            Console.WriteLine("Invalid option. Please try again.");
            break;
    }
}