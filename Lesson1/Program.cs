using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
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

Console.Write("Введіть IP іншого вузла (Enter = 127.0.0.2): ");
string otherIp = (Console.ReadLine() ?? "").Trim();
if (string.IsNullOrWhiteSpace(otherIp)) otherIp = "127.0.0.2";

Console.Write("Введіть порт іншого вузла (Enter = 5000): ");
string rawOtherPort = (Console.ReadLine() ?? "").Trim();
int otherPort = int.TryParse(rawOtherPort, out int parsedOtherPort) ? parsedOtherPort : 5000;

var p2pService = new P2PService(blockChainService, localIp, port);
if (!string.IsNullOrWhiteSpace(otherIp) && otherPort > 0)
{
    p2pService.AddPeer(otherIp, otherPort);
}
p2pService.StartListening();

var aliceWallet = walletService.CreateWallet("Alice");
var bobWallet = walletService.CreateWallet("Bob");
var charlieWallet = walletService.CreateWallet("Charlie");
var innaWallet = walletService.CreateWallet("Inna");
var pavloWallet = walletService.CreateWallet("Pavlo");
var stepanWallet = walletService.CreateWallet("Stepan");

var wallets = new Dictionary<string, Wallet>(StringComparer.OrdinalIgnoreCase)
{
    ["Alice"] = aliceWallet,
    ["Bob"] = bobWallet,
    ["Charlie"] = charlieWallet,
    ["Inna"] = innaWallet,
    ["Pavlo"] = pavloWallet,
    ["Stepan"] = stepanWallet
};

var ticketOrders = new List<TicketOrder>();
Transaction? secondOrderTx = null;
int nextTicketNumber = 1;

Wallet ResolveWallet(string input)
{
    if (wallets.TryGetValue(input, out var byName))
        return byName;

    var byAddress = wallets.Values.FirstOrDefault(w =>
        w.Address.Equals(input, StringComparison.OrdinalIgnoreCase));
    if (byAddress != null)
        return byAddress;

    var created = walletService.CreateWallet(input);
    wallets[input] = created;
    return created;
}

string ResolveRecipientAddress(string input)
{
    if (wallets.TryGetValue(input, out var byName))
        return byName.Address;

    var byAddress = wallets.Values.FirstOrDefault(w =>
        w.Address.Equals(input, StringComparison.OrdinalIgnoreCase));
    if (byAddress != null)
        return byAddress.Address;

    if (WalletService.IsValidAddress(input))
        return input.ToLower();

    var created = walletService.CreateWallet(input);
    wallets[input] = created;
    return created.Address;
}

string GetNameByAddress(string address) =>
    wallets.Values.FirstOrDefault(w => w.Address.Equals(address, StringComparison.OrdinalIgnoreCase))?.Name ?? address;

while (true)
{
    blockChainService.Mempool.RemoveExpiredTransactions();

    Console.WriteLine($"\nNode: {localIp}:{port} -> Peer: {otherIp}:{otherPort} | Difficulty: {blockChainService.Difficulty} | Blocks: {blockChainService.Chain.Count} | Work: {blockChainService.GetChainWork(blockChainService.Chain)} | Mempool: {blockChainService.Mempool.Count}");
    Console.WriteLine("Select an option:");
    Console.WriteLine("1. Mine Block");
    Console.WriteLine("2. Add Transaction (Manual)");
    Console.WriteLine("3. Display Chain");
    Console.WriteLine("4. Display Mempool");
    Console.WriteLine("5. Validate Chain");
    Console.WriteLine("6. Display Wallet Balances");
    Console.WriteLine("7. Add 20 Blocks");
    Console.WriteLine("8. 10 Transactions + Validate Chain + Check N Amount");
    Console.WriteLine("9. 6 Transactions with Fees -> Mempool -> Mine & Coinbase (+Fees)");
    Console.WriteLine("10. Fair Transaction Selection (20 tx vs 1 tx each)");
    Console.WriteLine("11. Forged Signature & Address Validation Demo");
    Console.WriteLine("12. Economy Audit");
    Console.WriteLine("13. Перевірка подвійного списання коштів");
    Console.WriteLine("14. Термін життя транзакцій у Mempool (60 сек TTL)");
    Console.WriteLine("15. Статистика майнінгу");
    Console.WriteLine("16. Дерево Меркла та перевірка транзакції за Id");
    Console.WriteLine("17. Перевірити замовлення");
    Console.WriteLine("18. Check Peers");
    Console.WriteLine("19. Sync Chain");
    Console.WriteLine("0. Exit");
    Console.Write("Enter choice: ");

    var enter = Console.ReadLine()?.Trim();
    Console.WriteLine();

    switch (enter)
    {
        case "1":
            Console.Write("Miner name or address (Enter = Alice): ");
            string minerInput = Console.ReadLine()?.Trim() ?? "";
            var miner = string.IsNullOrWhiteSpace(minerInput) ? aliceWallet : ResolveWallet(minerInput);

            try
            {
                Block newBlock;
                lock (blockChainService)
                {
                    newBlock = blockChainService.MineBlock(miner.Address);
                }

                var coinbaseReward = newBlock.Transactions.First(t => t.IsCoinbase).Amount;
                Console.WriteLine($"Block #{newBlock.Index} mined by {miner.Name} (+{coinbaseReward} Coinbase reward, including fees).");

                await p2pService.SendBroadcastAsync("Block", newBlock);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
            }
            break;

        case "2":
            blockChainService.Mempool.RemoveExpiredTransactions();

            Console.WriteLine("Wallets: " + string.Join(", ", wallets.Values.Select(w =>
            {
                decimal confirmed = blockChainService.GetBalance(w.Address);
                decimal pendingOut = blockChainService.Mempool.Pending
                    .Where(t => !t.IsCoinbase && t.From.Equals(w.Address, StringComparison.OrdinalIgnoreCase))
                    .Sum(t => t.Amount + t.Fee);
                decimal available = confirmed - pendingOut;

                return pendingOut > 0
                    ? $"{w.Name} [{confirmed} | доступно: {available}]"
                    : $"{w.Name} [{confirmed}]";
            })));

            Console.Write("From (name or address): ");
            string fromInput = Console.ReadLine()?.Trim() ?? "";
            Console.Write("To (name or address): ");
            string toInput = Console.ReadLine()?.Trim() ?? "";

            Console.Write("Amount: ");
            string rawAmount = (Console.ReadLine() ?? "").Trim().Replace(',', '.');
            if (!decimal.TryParse(rawAmount, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal amount))
            {
                Console.WriteLine("Error: Invalid amount format.");
                break;
            }

            Console.Write("Fee (Enter = 0): ");
            string rawFee = (Console.ReadLine() ?? "").Trim().Replace(',', '.');
            decimal fee = 0m;
            if (!string.IsNullOrWhiteSpace(rawFee) &&
                !decimal.TryParse(rawFee, NumberStyles.Any, CultureInfo.InvariantCulture, out fee))
            {
                Console.WriteLine("Error: Invalid fee format.");
                break;
            }

            if (string.IsNullOrWhiteSpace(fromInput) || string.IsNullOrWhiteSpace(toInput))
            {
                Console.WriteLine("Error: Sender and recipient are required.");
                break;
            }

            var sender = ResolveWallet(fromInput);
            string recipientAddress = ResolveRecipientAddress(toInput);
            string recipientLabel = GetNameByAddress(recipientAddress);

            try
            {
                var tx = transactionService.CreateTransaction(sender.Address, recipientAddress, amount, fee, sender);
                var res = blockChainService.Mempool.AddTransaction(tx);
                Console.WriteLine(res.isValid
                    ? $"Transaction added to mempool: {sender.Name} -> {recipientLabel} (Amount: {amount}, Fee: {fee}, Total: {amount + fee})"
                    : $"Error: {res.errorMessage}");

                if (res.isValid)
                {
                    await p2pService.SendBroadcastAsync("Transaction", tx);
                }
            }
            catch (ArgumentException ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
            }
            break;

        case "3":
            displayService.DisplayChain(blockChainService);
            break;

        case "4":
            displayService.DisplayMempool(blockChainService.Mempool);
            break;

        case "5":
            Console.WriteLine($"Is blockchain valid? {blockChainService.IsChainValid()}");
            break;

        case "6":
            Console.WriteLine("Wallet Balances:");
            foreach (var w in wallets.Values)
            {
                Console.WriteLine($"  {w.Name,-8} ({w.Address}): {blockChainService.GetBalance(w.Address)}");
            }

            var knownAddresses = new HashSet<string>(wallets.Values.Select(w => w.Address), StringComparer.OrdinalIgnoreCase);
            var externalAddresses = blockChainService.Chain
                .SelectMany(b => b.Transactions)
                .SelectMany(t => new[] { t.From, t.To })
                .Where(addr => WalletService.IsValidAddress(addr) && !knownAddresses.Contains(addr))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var addr in externalAddresses)
            {
                Console.WriteLine($"  External ({addr}): {blockChainService.GetBalance(addr)}");
            }
            break;

        case "7":
            for (int i = 0; i < 20; i++)
            {
                blockChainService.MineBlock(aliceWallet.Address);
            }
            Console.WriteLine("20 blocks mined.");
            break;

        case "8":
            Console.Write("Введіть цільову кількість Amount (N) для перевірки (Enter = 40): ");
            string rawN = (Console.ReadLine() ?? "").Trim().Replace(',', '.');
            decimal targetN = 40m;
            if (!string.IsNullOrWhiteSpace(rawN) &&
                (!decimal.TryParse(rawN, NumberStyles.Any, CultureInfo.InvariantCulture, out targetN) || targetN <= 0))
            {
                targetN = 40m;
            }

            while (blockChainService.GetBalance(stepanWallet.Address) < 25m) blockChainService.MineBlock(stepanWallet.Address);
            while (blockChainService.GetBalance(aliceWallet.Address) < 10m) blockChainService.MineBlock(aliceWallet.Address);
            while (blockChainService.GetBalance(bobWallet.Address) < 5m) blockChainService.MineBlock(bobWallet.Address);

            decimal usedBefore = blockChainService.Chain
                .SelectMany(b => b.Transactions)
                .Where(t => !t.IsCoinbase)
                .Sum(t => t.Amount);

            var tenTransactions = new List<Transaction>
            {
                transactionService.CreateTransaction(stepanWallet.Address, aliceWallet.Address,   5m, 0m, stepanWallet),
                transactionService.CreateTransaction(stepanWallet.Address, bobWallet.Address,     6m, 0m, stepanWallet),
                transactionService.CreateTransaction(stepanWallet.Address, charlieWallet.Address, 4m, 0m, stepanWallet),
                transactionService.CreateTransaction(stepanWallet.Address, innaWallet.Address,    5m, 0m, stepanWallet),
                transactionService.CreateTransaction(stepanWallet.Address, pavloWallet.Address,   5m, 0m, stepanWallet),
                transactionService.CreateTransaction(aliceWallet.Address,  bobWallet.Address,     4m, 0m, aliceWallet),
                transactionService.CreateTransaction(aliceWallet.Address,  charlieWallet.Address, 3m, 0m, aliceWallet),
                transactionService.CreateTransaction(aliceWallet.Address,  innaWallet.Address,    3m, 0m, aliceWallet),
                transactionService.CreateTransaction(bobWallet.Address,    pavloWallet.Address,   3m, 0m, bobWallet),
                transactionService.CreateTransaction(bobWallet.Address,    stepanWallet.Address,  2m, 0m, bobWallet)
            };

            foreach (var t in tenTransactions)
            {
                var addRes = blockChainService.Mempool.AddTransaction(t);
                if (!addRes.isValid)
                {
                    Console.WriteLine($"Skipped tx: {addRes.errorMessage}");
                }
            }

            while (blockChainService.Mempool.Count > 0)
            {
                blockChainService.MineBlock(stepanWallet.Address);
            }

            decimal usedAfter = blockChainService.Chain
                .SelectMany(b => b.Transactions)
                .Where(t => !t.IsCoinbase)
                .Sum(t => t.Amount);
            decimal usedInTenTx = usedAfter - usedBefore;

            Console.WriteLine($"Is blockchain valid? {blockChainService.IsChainValid()}");
            Console.WriteLine($"Задане N: {targetN} | Використано Amount у 10 транзакціях: {usedInTenTx}");
            Console.WriteLine($"Чи використано N Amount: {usedInTenTx == targetN}");
            break;

        case "9":
            while (blockChainService.GetBalance(stepanWallet.Address) < 15m) blockChainService.MineBlock(stepanWallet.Address);
            while (blockChainService.GetBalance(aliceWallet.Address) < 16m) blockChainService.MineBlock(aliceWallet.Address);
            while (blockChainService.GetBalance(bobWallet.Address) < 23m) blockChainService.MineBlock(bobWallet.Address);
            while (blockChainService.GetBalance(charlieWallet.Address) < 27m) blockChainService.MineBlock(charlieWallet.Address);
            while (blockChainService.GetBalance(innaWallet.Address) < 34m) blockChainService.MineBlock(innaWallet.Address);
            while (blockChainService.GetBalance(pavloWallet.Address) < 18m) blockChainService.MineBlock(pavloWallet.Address);

            var sixTransactions = new List<Transaction>
            {
                transactionService.CreateTransaction(stepanWallet.Address,  aliceWallet.Address,   10m, 5m, stepanWallet),
                transactionService.CreateTransaction(aliceWallet.Address,   bobWallet.Address,     15m, 1m, aliceWallet),
                transactionService.CreateTransaction(bobWallet.Address,     charlieWallet.Address, 20m, 3m, bobWallet),
                transactionService.CreateTransaction(charlieWallet.Address, innaWallet.Address,    25m, 2m, charlieWallet),
                transactionService.CreateTransaction(innaWallet.Address,    pavloWallet.Address,   30m, 4m, innaWallet),
                transactionService.CreateTransaction(pavloWallet.Address,   stepanWallet.Address,  12m, 6m, pavloWallet)
            };

            foreach (var t in sixTransactions)
            {
                var res9 = blockChainService.Mempool.AddTransaction(t);
                if (!res9.isValid)
                {
                    Console.WriteLine($"Error adding tx: {res9.errorMessage}");
                }
            }

            Console.WriteLine("6 транзакцій з різними комісіями (Fee) додано в Mempool:");
            displayService.DisplayMempool(blockChainService.Mempool);

            while (blockChainService.Mempool.Count > 0)
            {
                blockChainService.MineBlock(stepanWallet.Address);
                var b = blockChainService.Chain[^1];
                var cb = b.Transactions.First(t => t.IsCoinbase);
                Console.WriteLine($"Блок #{b.Index} замайнено -> Coinbase Reward (10 + Fees): +{cb.Amount}");
            }

            displayService.DisplayMempool(blockChainService.Mempool);
            Console.WriteLine($"Is blockchain valid? {blockChainService.IsChainValid()}");
            break;

        case "10":
            while (blockChainService.GetBalance(stepanWallet.Address) < 25m) blockChainService.MineBlock(stepanWallet.Address);
            while (blockChainService.GetBalance(aliceWallet.Address) < 11m) blockChainService.MineBlock(aliceWallet.Address);
            while (blockChainService.GetBalance(bobWallet.Address) < 21m) blockChainService.MineBlock(bobWallet.Address);
            while (blockChainService.GetBalance(charlieWallet.Address) < 31m) blockChainService.MineBlock(charlieWallet.Address);
            while (blockChainService.GetBalance(innaWallet.Address) < 41m) blockChainService.MineBlock(innaWallet.Address);

            for (int i = 1; i <= 20; i++)
            {
                var stTx = transactionService.CreateTransaction(stepanWallet.Address, pavloWallet.Address, i * 0.1m, 0.1m, stepanWallet);
                blockChainService.Mempool.AddTransaction(stTx);
            }

            blockChainService.Mempool.AddTransaction(transactionService.CreateTransaction(aliceWallet.Address, pavloWallet.Address, 10m, 0.1m, aliceWallet));
            blockChainService.Mempool.AddTransaction(transactionService.CreateTransaction(bobWallet.Address, pavloWallet.Address, 20m, 0.1m, bobWallet));
            blockChainService.Mempool.AddTransaction(transactionService.CreateTransaction(charlieWallet.Address, pavloWallet.Address, 30m, 0.1m, charlieWallet));
            blockChainService.Mempool.AddTransaction(transactionService.CreateTransaction(innaWallet.Address, pavloWallet.Address, 40m, 0.1m, innaWallet));

            Console.WriteLine($"Усього в Mempool: {blockChainService.Mempool.Count} транзакцій (20 від Stepan + по 1 від Alice, Bob, Charlie, Inna).");

            int blockLimit = 6;
            blockChainService.SetMaxTransactionsPerBlock(blockLimit);
            blockChainService.MineBlock(pavloWallet.Address, maxTransactionsOverride: blockLimit, useFairSelection: true);

            var minedFirst = blockChainService.Chain[^1];
            Console.WriteLine($"\nБлок #{minedFirst.Index} (ліміт {blockLimit} транзакцій):");
            foreach (var t in minedFirst.Transactions.Where(t => !t.IsCoinbase))
            {
                Console.WriteLine($"  {GetNameByAddress(t.From),-8} -> {GetNameByAddress(t.To),-8} | Amount: {t.Amount} | Fee: {t.Fee}");
            }

            Console.WriteLine($"\nЗалишилось у Mempool після 1-го блоку: {blockChainService.Mempool.Count} (видалено лише {blockLimit} підтверджених).");

            while (blockChainService.Mempool.Count > 0)
            {
                blockChainService.MineBlock(pavloWallet.Address, maxTransactionsOverride: blockLimit, useFairSelection: true);
            }

            Console.WriteLine($"Усі блоки домайнено. Mempool: {blockChainService.Mempool.Count} | IsValid: {blockChainService.IsChainValid()}");
            break;

        case "11":
            if (blockChainService.GetBalance(aliceWallet.Address) < 6m)
            {
                blockChainService.MineBlock(aliceWallet.Address);
            }

            Console.WriteLine("FORGED SIGNATURE DEMO");

            var forgedByBob = new Transaction(aliceWallet.Address, bobWallet.Address, 5m, aliceWallet.PublicKey, 1m);
            forgedByBob.Signature = bobWallet.Sign(forgedByBob.GetDataToSign());

            var check1 = transactionService.ValidateTransaction(forgedByBob);
            var add1 = blockChainService.Mempool.AddTransaction(forgedByBob);
            Console.WriteLine("Alice created a transaction to Bob; Bob tried to sign it.");
            Console.WriteLine($"Forged transaction is valid? {check1.isValid}");
            Console.WriteLine($"Reason: {check1.errorMessage}");
            Console.WriteLine($"Blockchain rejected forged transaction: {add1.errorMessage}\n");

            var spoofedPubKeyTx = new Transaction(aliceWallet.Address, bobWallet.Address, 5m, bobWallet.PublicKey, 1m);
            spoofedPubKeyTx.Signature = bobWallet.Sign(spoofedPubKeyTx.GetDataToSign());

            var check2 = transactionService.ValidateTransaction(spoofedPubKeyTx);
            Console.WriteLine("Bob used Alice's address as sender, but attached his own PublicKey:");
            Console.WriteLine($"Spoofed transaction is valid? {check2.isValid}");
            Console.WriteLine($"Reason: {check2.errorMessage}\n");

            var validTx = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 5m, 1m, aliceWallet);
            var addValid = blockChainService.Mempool.AddTransaction(validTx);
            Console.WriteLine($"Valid transaction (Alice -> Bob, signed by Alice): {addValid.isValid}");

            blockChainService.MineBlock(aliceWallet.Address);
            Console.WriteLine($"Balances -> Alice: {blockChainService.GetBalance(aliceWallet.Address)}, Bob: {blockChainService.GetBalance(bobWallet.Address)}");
            Console.WriteLine("END OF RESULT");
            break;

        case "12":
            displayService.DisplayEconomyAudit(blockChainService, wallets.Values);
            break;

        case "13":
            Console.WriteLine("   ПЕРЕВІРКА ПОДВІЙНОГО СПИСАННЯ КОШТІВ   ");

            Console.WriteLine("---Витрата всього балансу (50 монет) кількома транзакціями ---");
            var chain1 = new BlockChain(new[] { aliceWallet.Address, bobWallet.Address, stepanWallet.Address }, initialBalance: 50m);
            Console.WriteLine($"Початковий баланс Alice: {chain1.GetBalance(aliceWallet.Address)} | Майнер: Stepan");

            var s1Tx1 = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 20m, 1m, aliceWallet);
            var s1Tx2 = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 15m, 2m, aliceWallet);
            var s1Tx3 = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 10m, 2m, aliceWallet);

            var r1_1 = chain1.Mempool.AddTransaction(s1Tx1);
            var r1_2 = chain1.Mempool.AddTransaction(s1Tx2);
            var r1_3 = chain1.Mempool.AddTransaction(s1Tx3);
            Console.WriteLine($"  Tx1 (20 + Fee 1 = 21): додано = {r1_1.isValid}");
            Console.WriteLine($"  Tx2 (15 + Fee 2 = 17): додано = {r1_2.isValid}");
            Console.WriteLine($"  Tx3 (10 + Fee 2 = 12): додано = {r1_3.isValid}");

            chain1.MineBlock(stepanWallet.Address);
            var minedBlock1 = chain1.Chain[^1];
            int confirmedCount1 = minedBlock1.Transactions.Count(t => !t.IsCoinbase);
            Console.WriteLine($"  Майнінг виконано (Stepan). Підтверджено транзакцій у блоці #{minedBlock1.Index}: {confirmedCount1}/3");
            Console.WriteLine($"  Баланс Alice після майнінгу: {chain1.GetBalance(aliceWallet.Address)} (очікується 0)");
            Console.WriteLine($"  Баланс Bob: {chain1.GetBalance(bobWallet.Address)} | Баланс майнера Stepan: {chain1.GetBalance(stepanWallet.Address)}\n");

            Console.WriteLine("---Подвійне списання (2 транзакції > 50 монет) ---");
            var chain2 = new BlockChain(new[] { aliceWallet.Address, bobWallet.Address, stepanWallet.Address }, initialBalance: 50m);
            Console.WriteLine($"Початковий баланс Alice: {chain2.GetBalance(aliceWallet.Address)} | Майнер: Stepan");

            var s2Tx1 = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 30m, 2m, aliceWallet);
            var s2Tx2 = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 20m, 1m, aliceWallet);

            var r2_1 = chain2.Mempool.AddTransaction(s2Tx1);
            var r2_2 = chain2.Mempool.AddTransaction(s2Tx2);
            Console.WriteLine($"  Tx1 (30 + Fee 2 = 32): додано = {r2_1.isValid}");
            Console.WriteLine($"  Tx2 (20 + Fee 1 = 21): додано = {r2_2.isValid} | Причина відхилення: {r2_2.errorMessage}");

            chain2.MineBlock(stepanWallet.Address);
            var minedBlock2 = chain2.Chain[^1];
            Console.WriteLine($"  Майнінг виконано (Stepan). Підтверджено транзакцій у блоці #{minedBlock2.Index}: {minedBlock2.Transactions.Count(t => !t.IsCoinbase)}");
            Console.WriteLine($"  Баланс Alice: {chain2.GetBalance(aliceWallet.Address)} | Баланс Bob: {chain2.GetBalance(bobWallet.Address)}\n");

            Console.WriteLine("--- Alice (50 монет) -> Amount 40 + Fee 2 ---");
            var chain3 = new BlockChain(new[] { aliceWallet.Address, bobWallet.Address, stepanWallet.Address }, initialBalance: 50m);
            Console.WriteLine($"Початковий баланс Alice: {chain3.GetBalance(aliceWallet.Address)} | Майнер: Stepan");

            var s3Tx = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 40m, 2m, aliceWallet);
            var r3 = chain3.Mempool.AddTransaction(s3Tx);
            Console.WriteLine($"  Tx (40 + Fee 2 = 42): додано в Mempool = {r3.isValid}");

            chain3.MineBlock(stepanWallet.Address);
            var minedBlock3 = chain3.Chain[^1];
            bool inBlock = minedBlock3.Transactions.Any(t => t.Id == s3Tx.Id);
            Console.WriteLine($"  Майнінг виконано (Stepan). Транзакція потрапила до блоку #{minedBlock3.Index}: {inBlock}");
            Console.WriteLine($"  Баланс Alice: {chain3.GetBalance(aliceWallet.Address)} (50 - 42 = 8)");
            Console.WriteLine($"  Баланс Bob: {chain3.GetBalance(bobWallet.Address)} (50 + 40 = 90)");
            Console.WriteLine($"  Баланс майнера Stepan: {chain3.GetBalance(stepanWallet.Address)} (50 + 10 + 2 = 62)");
            break;

        case "14":
            Console.WriteLine("   ТЕРМІН ЖИТТЯ ТРАНЗАКЦІЙ У MEMPOOL (60с) ");
            var ttlChain = new BlockChain(new[] { aliceWallet.Address, bobWallet.Address, stepanWallet.Address }, initialBalance: 50m);
            Console.WriteLine($"1. Початковий баланс Alice: {ttlChain.GetBalance(aliceWallet.Address)} монет.");

            var txFirst = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 40m, 2m, aliceWallet);
            var addFirst = ttlChain.Mempool.AddTransaction(txFirst);
            Console.WriteLine($"2. Додано Tx1 (Amount: 40, Fee: 2, зарезервовано: 42): isValid = {addFirst.isValid}");
            displayService.DisplayMempool(ttlChain.Mempool);

            Console.WriteLine("\n3. Спроба Alice створити новий переказ Tx2 (Amount: 20, Fee: 1 = 21) до закінчення 60 с:");
            var txSecond = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 20m, 1m, aliceWallet);
            var addSecondBeforeExpiry = ttlChain.Mempool.AddTransaction(txSecond);
            Console.WriteLine($"   Результат: isValid = {addSecondBeforeExpiry.isValid} | Причина: {addSecondBeforeExpiry.errorMessage}");

            Console.WriteLine("\n4. Очікування завершення терміну життя Tx1 (61 секунда)...");
            for (int elapsed = 10; elapsed <= 60; elapsed += 10)
            {
                Thread.Sleep(10_000);
                Console.WriteLine($"   Пройшло {elapsed} с -> час очікування Tx1: {ttlChain.Mempool.GetWaitingTime(txFirst.Id).TotalSeconds:F1} с");
            }
            Thread.Sleep(1_100);

            Console.WriteLine("\n5. Повторна спроба Alice додати Tx2 (Amount: 20, Fee: 1) після 60 с:");
            var addSecondAfterExpiry = ttlChain.Mempool.AddTransaction(txSecond);
            Console.WriteLine($"   Результат: isValid = {addSecondAfterExpiry.isValid} (кошти розблоковано, Tx2 прийнято!)");
            displayService.DisplayMempool(ttlChain.Mempool);

            ttlChain.MineBlock(stepanWallet.Address);
            var finalBlock = ttlChain.Chain[^1];
            Console.WriteLine($"\n6. Майнінг блоку #{finalBlock.Index} виконано (Stepan).");
            Console.WriteLine($"   Підтверджено транзакцій у блоці: {finalBlock.Transactions.Count(t => !t.IsCoinbase)} (Tx1 не потрапила в блок)");
            Console.WriteLine($"   Фінальні баланси -> Alice: {ttlChain.GetBalance(aliceWallet.Address)}, Bob: {ttlChain.GetBalance(bobWallet.Address)}, Stepan: {ttlChain.GetBalance(stepanWallet.Address)}");
            Console.WriteLine($"   IsChainValid: {ttlChain.IsChainValid()}");
            break;

        case "15":
            displayService.DisplayMiningStatistics(blockChainService);
            break;

        case "16":
            Console.WriteLine($"Поточний ліміт транзакцій у блоці (maxTransactionsPerBlock): {blockChainService.MaxTransactionsPerBlock}");
            Console.Write("Змінити ліміт (4, 2, 1 або 0 для блоку лише з Coinbase; Enter = залишити): ");
            string rawLimit = Console.ReadLine()?.Trim() ?? "";
            if (int.TryParse(rawLimit, out int newLimit) && newLimit >= 0)
            {
                blockChainService.SetMaxTransactionsPerBlock(newLimit);
                Console.WriteLine($"Новий ліміт maxTransactionsPerBlock: {blockChainService.MaxTransactionsPerBlock}");
            }

            Console.WriteLine("\nОстанні транзакції в блоках:");
            foreach (var b in blockChainService.Chain)
            {
                foreach (var t in b.Transactions)
                {
                    string type = t.IsCoinbase ? "COINBASE" : "TX";
                    Console.WriteLine($"  Block #{b.Index} [{type}] ID: {t.Id}");
                }
            }

            Console.Write("\nВведіть Tx ID для перевірки (Enter = остання транзакція): ");
            string inputTxId = Console.ReadLine()?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(inputTxId) && blockChainService.Chain[^1].Transactions.Count > 0)
            {
                inputTxId = blockChainService.Chain[^1].Transactions[^1].Id;
            }

            Console.WriteLine();
            displayService.DisplayMerkleVerification(blockChainService, inputTxId);
            break;

        case "17":
            if (ticketOrders.Count == 0)
            {
                while (blockChainService.GetBalance(aliceWallet.Address) < 30m) blockChainService.MineBlock(aliceWallet.Address);
                while (blockChainService.GetBalance(bobWallet.Address) < 30m) blockChainService.MineBlock(bobWallet.Address);

                decimal ticketPrice = 25m;

                var tx1 = transactionService.CreateTransaction(aliceWallet.Address, pavloWallet.Address, ticketPrice, 2m, aliceWallet);
                blockChainService.Mempool.AddTransaction(tx1);

                secondOrderTx = transactionService.CreateTransaction(bobWallet.Address, pavloWallet.Address, ticketPrice, 3m, bobWallet);

                ticketOrders.Add(new TicketOrder
                {
                    OrderId = 1,
                    BuyerName = "Alice",
                    Price = ticketPrice,
                    Fee = 2m,
                    TransactionId = tx1.Id
                });

                ticketOrders.Add(new TicketOrder
                {
                    OrderId = 2,
                    BuyerName = "Bob",
                    Price = ticketPrice,
                    Fee = 3m,
                    TransactionId = secondOrderTx.Id
                });

                Console.WriteLine("Створено 2 замовлення на квиток за ціною 25 монет. Платіж за Замовлення #1 додано в Mempool.");
            }

            void PrintOrdersStatus()
            {
                int issuedTickets = 0;
                Console.WriteLine("Стан замовлень:");

                foreach (var order in ticketOrders)
                {
                    var confirmedBlock = blockChainService.Chain.FirstOrDefault(b =>
                        b.Transactions != null && b.Transactions.Any(t => t.Id == order.TransactionId));

                    if (confirmedBlock != null)
                    {
                        if (string.IsNullOrEmpty(order.TicketNumber))
                        {
                            order.TicketNumber = $"TCK-{nextTicketNumber:D4}";
                            nextTicketNumber++;
                        }

                        issuedTickets++;
                        Console.WriteLine($"  Замовлення #{order.OrderId} ({order.BuyerName}) | Ціна: {order.Price} | TxID: {order.TransactionId} -> Оплачено | Квиток: {order.TicketNumber} (Блок #{confirmedBlock.Index})");
                    }
                    else if (blockChainService.Mempool.Pending.Any(t => t.Id == order.TransactionId))
                    {
                        Console.WriteLine($"  Замовлення #{order.OrderId} ({order.BuyerName}) | Ціна: {order.Price} | TxID: {order.TransactionId} -> Очікує підтвердження");
                    }
                    else
                    {
                        Console.WriteLine($"  Замовлення #{order.OrderId} ({order.BuyerName}) | Ціна: {order.Price} | TxID: {order.TransactionId} -> Платіж ще не надіслано в Mempool");
                    }
                }

                Console.WriteLine($"Видано квитків касою: {issuedTickets}");
            }

            PrintOrdersStatus();

            bool firstPaid = !string.IsNullOrEmpty(ticketOrders[0].TicketNumber);
            bool secondInMempool = secondOrderTx != null && blockChainService.Mempool.Pending.Any(t => t.Id == secondOrderTx.Id);
            bool secondPaid = !string.IsNullOrEmpty(ticketOrders[1].TicketNumber);

            if (firstPaid && !secondInMempool && !secondPaid && secondOrderTx != null)
            {
                Console.Write("\nДодати платіж за Замовлення #2 до Mempool? (y/n): ");
                string addSecond = (Console.ReadLine() ?? "").Trim().ToLower();
                if (addSecond == "y" || addSecond == "д" || addSecond == "так")
                {
                    var res2 = blockChainService.Mempool.AddTransaction(secondOrderTx);
                    Console.WriteLine(res2.isValid
                        ? "Платіж за Замовлення #2 додано в Mempool.\n"
                        : $"Error: {res2.errorMessage}\n");

                    PrintOrdersStatus();
                }
            }
            break;

        case "18":
            await p2pService.CheckPeersAsync();
            break;

        case "19":
            await p2pService.SyncChainAsync();
            break;

        case "0":
            return;

        default:
            Console.WriteLine("Invalid option. Please try again.");
            break;
    }
}