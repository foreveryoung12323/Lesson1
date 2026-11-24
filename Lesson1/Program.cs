using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BlockChainP33.Models;
using BlockChainP33.Services;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

var displayService = new DisplayService();
var blockChainService = new BlockChain(difficulty: 1, targetBlockTime: 2, adjustEveryNBlocks: 3);
var miningService = new MiningService();
var hashingService = new HashingService();
var transactionService = new TransactionService();
var walletService = new WalletService();
var tempListTransaction = new List<Transaction>();

// Створення криптографічних гаманців (ECDSA)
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

Dictionary<string, string> GetAddressMap() =>
    wallets.Values.ToDictionary(w => w.Address, w => w.Name, StringComparer.OrdinalIgnoreCase);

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

while (true)
{
    Console.WriteLine($"\nCurrent Difficulty: {blockChainService.Difficulty} | Blocks in chain: {blockChainService.Chain.Count} | Pending tx: {tempListTransaction.Count}");
    Console.WriteLine("Select an option:");
    Console.WriteLine("1. Add Block (Sync)");
    Console.WriteLine("2. Add Block (Async single-thread)");
    Console.WriteLine("3. Add Block (Async multi-thread)");
    Console.WriteLine("4. Add 20 Blocks (Async - Dynamic Difficulty test)");
    Console.WriteLine("5. Display Chain");
    Console.WriteLine("6. Validate Chain");
    Console.WriteLine("7. Search by Data");
    Console.WriteLine("8. Tamper Block & Repair Chain");
    Console.WriteLine("9. Benchmark (1 thread vs Multi-thread)");
    Console.WriteLine("10. Print Difficulty History");
    Console.WriteLine("11. Create 8 Blocks & Print Difficulty History");
    Console.WriteLine("12. Test FindFirstInvalidBlock (Tamper Block #2)");
    Console.WriteLine("13. Add Signed Transaction (to mempool)");
    Console.WriteLine("14. Mine Block with Pending Transactions (Async)");
    Console.WriteLine("15. Show Balances (Who received & sent how much)");
    Console.WriteLine("16. Create 4 Blocks with 12 Signed Transactions (Level 1)");
    Console.WriteLine("17. Search Transaction by ID");
    Console.WriteLine("18. Search Transactions by User / Address (All / Sent / Received)");
    Console.WriteLine("19. Test Safe Block Creation (Level 2 - 5 tx batches)");
    Console.WriteLine("20. Show Wallets & Addresses");
    Console.WriteLine("21. Test Digital Signature Tampering (ECDSA)");
    Console.WriteLine("22. Create 5 Event Blocks & Display Chain");
    Console.WriteLine("23. Search Block by Index (Explorer)");
    Console.WriteLine("24. Security Check IsValid() & Tamper 2nd Block");
    Console.WriteLine("25. Run AuditBlockchain() (Full Report)");
    Console.WriteLine("26. Tamper Transaction Amount & Run AuditBlockchain()");
    Console.WriteLine("27. Level 1 & Level 2 Forgery Tests (Alice & Bob)");
    Console.WriteLine("0. Exit");
    Console.Write("Enter choice: ");

    var enter = Console.ReadLine()?.Trim();
    Console.WriteLine();

    switch (enter)
    {
        case "1":
            blockChainService.AddBlock("Bob send 100 coins to Alice", "Stepan");
            Console.WriteLine("Block added.");
            break;

        case "2":
            Console.Write("Mining async (1 thread)");
            var task1 = blockChainService.AddBlockAsync("Async transaction 1", "Stepan");
            while (!task1.IsCompleted)
            {
                Console.Write(".");
                await Task.Delay(200);
            }
            Console.WriteLine($"\nDone! Attempts: {await task1}");
            break;

        case "3":
            Console.Write($"Mining async ({Environment.ProcessorCount} threads)");
            var taskMulti = blockChainService.AddBlockParallelAsync("Parallel transaction", "Stepan");
            while (!taskMulti.IsCompleted)
            {
                Console.Write(".");
                await Task.Delay(200);
            }
            Console.WriteLine($"\nDone! Attempts: {await taskMulti}");
            break;

        case "4":
            for (int i = 0; i < 20; i++)
            {
                await blockChainService.AddBlockParallelAsync($"Block {i + 1} Data", "Stepan");
            }
            Console.WriteLine("20 blocks added.");
            break;

        case "5":
            displayService.DisplayChain(blockChainService);
            break;

        case "6":
            var isValid = blockChainService.IsChainValid();
            Console.WriteLine($"Is blockchain valid? {isValid}");
            blockChainService.FindFirstInvalidBlock();
            break;

        case "7":
            Console.Write("Enter search text: ");
            var query = Console.ReadLine() ?? "";
            var found = blockChainService.SearchByData(query);
            Console.WriteLine($"Found {found.Count} blocks:");
            foreach (var b in found)
            {
                displayService.DisplayBlock(b);
            }
            break;

        case "8":
            if (blockChainService.Chain.Count > 1)
            {
                blockChainService.Chain[1].Data = "Hacked Data!";
                Console.WriteLine("Block #1 data modified. Is chain valid? " + blockChainService.IsChainValid());
                blockChainService.RepairChain(1);
                Console.WriteLine("After repair. Is chain valid? " + blockChainService.IsChainValid());
            }
            else
            {
                Console.WriteLine("Add at least 1 block first.");
            }
            break;

        case "9":
            int benchDifficulty = 6;
            var timeNow = DateTime.Now;
            var lastBlock = blockChainService.Chain[blockChainService.Chain.Count - 1];

            var b1 = new Block
            {
                Index = lastBlock.Index + 1,
                Data = "Benchmark Data",
                Author = "Stepan",
                PrevHash = lastBlock.Hash,
                TimeStamp = timeNow
            };
            var b2 = new Block
            {
                Index = lastBlock.Index + 1,
                Data = "Benchmark Data",
                Author = "Stepan",
                PrevHash = lastBlock.Hash,
                TimeStamp = timeNow
            };

            Console.WriteLine($"Benchmarking at difficulty {benchDifficulty}...");
            var sw = Stopwatch.StartNew();
            long singleAttempts = await miningService.MineBlockAsync(b1, benchDifficulty);
            sw.Stop();
            long singleMs = sw.ElapsedMilliseconds;
            Console.WriteLine($"Single-thread: {singleMs} ms, attempts: {singleAttempts}, nonce: {b1.Nonce}");

            sw.Restart();
            long multiAttempts = await miningService.MineBlockParallelAsync(b2, benchDifficulty);
            sw.Stop();
            long multiMs = sw.ElapsedMilliseconds;
            Console.WriteLine($"Multi-thread:  {multiMs} ms, attempts: {multiAttempts}, nonce: {b2.Nonce}");

            if (multiMs > 0)
            {
                Console.WriteLine($"Speedup: {Math.Round((double)singleMs / multiMs, 2)}x");
            }
            break;

        case "10":
            blockChainService.PrintDifficultyHistory();
            break;

        case "11":
            for (int i = 0; i < 8; i++)
            {
                await blockChainService.AddBlockParallelAsync($"Block {i + 1} Data", "Stepan");
            }
            blockChainService.PrintDifficultyHistory();
            break;

        case "12":
            if (blockChainService.Chain.Count <= 2)
            {
                Console.WriteLine("Create at least 2 blocks first (use option 11 or 16).");
                break;
            }

            Console.WriteLine("Step 1: Changing Data in Block #2...");
            blockChainService.Chain[2].Data = "Tampered Data in Block #2!";
            blockChainService.FindFirstInvalidBlock();

            Console.WriteLine("\nStep 2: Manually recalculating Hash of Block #2 (without mining)...");
            blockChainService.Chain[2].Hash = hashingService.ComputeBlockHash(blockChainService.Chain[2]);
            Console.WriteLine($"New fake Hash of Block #2: {blockChainService.Chain[2].Hash}");
            blockChainService.FindFirstInvalidBlock();
            break;

        case "13":
            Console.WriteLine("Доступні гаманці: " + string.Join(", ", wallets.Values.Select(w => $"{w.Name} ({w.Address})")));
            Console.Write("Відправник (ім'я або адреса): ");
            string fromInput = Console.ReadLine()?.Trim() ?? "";
            Console.Write("Отримувач (ім'я або адреса): ");
            string toInput = Console.ReadLine()?.Trim() ?? "";
            Console.Write("Сума (Amount): ");
            string rawAmount = (Console.ReadLine() ?? "0").Replace(',', '.');
            decimal.TryParse(rawAmount, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal amount);

            if (string.IsNullOrWhiteSpace(fromInput) || string.IsNullOrWhiteSpace(toInput))
            {
                Console.WriteLine("Помилка валідації транзакції: Sender and recipient addresses are required.");
                break;
            }

            var senderWallet = ResolveWallet(fromInput);
            var recipientWallet = ResolveWallet(toInput);

            try
            {
                var tx = transactionService.CreateTransaction(senderWallet.Address, recipientWallet.Address, amount, senderWallet);
                tempListTransaction.Add(tx);

                Console.WriteLine("\n[Транзакцію підписано приватним ключем (ECDSA) та додано в мемпул]");
                Console.WriteLine($"  ID:          {tx.Id}");
                Console.WriteLine($"  Від кого:    {senderWallet.Name} ({tx.From}) [-{tx.Amount}]");
                Console.WriteLine($"  Кому прийде: {recipientWallet.Name} ({tx.To}) [+{tx.Amount}]");
                Console.WriteLine($"  Підпис:      {Convert.ToHexString(tx.Signature).ToLower()[..24]}...");
                Console.WriteLine("Щоб підтвердити переказ, запустіть пункт 14 (Mine Block).");
            }
            catch (ArgumentException ex)
            {
                Console.WriteLine($"Помилка валідації транзакції: {ex.Message}");
            }
            break;

        case "14":
            var snapshot = new List<Transaction>(tempListTransaction);
            Console.Write($"Mining block with {snapshot.Count} transactions");
            var mineTxTask = blockChainService.AddBlockParallelAsync(tempListTransaction, "Stepan");

            while (!mineTxTask.IsCompleted)
            {
                Console.Write(".");
                await Task.Delay(100);
            }

            long txAttempts = await mineTxTask;
            tempListTransaction.Clear();

            if (txAttempts < 0)
            {
                break;
            }

            int minedIndex = blockChainService.Chain.Count - 1;
            Console.WriteLine($"\nБлок #{minedIndex} видобуто! Attempts: {txAttempts}");

            if (snapshot.Count > 0)
            {
                var addrMap = GetAddressMap();
                Console.WriteLine("Підсумки зарахування за транзакціями в блоці:");
                foreach (var tx in snapshot)
                {
                    string fromLabel = addrMap.TryGetValue(tx.From, out var fn) ? $"{fn} ({tx.From})" : tx.From;
                    string toLabel = addrMap.TryGetValue(tx.To, out var tn) ? $"{tn} ({tx.To})" : tx.To;
                    Console.WriteLine($"  {fromLabel} (-{tx.Amount}) ---> {toLabel} (+{tx.Amount}) | Баланс отримувача: {blockChainService.GetBalance(tx.To)}");
                }
            }
            else
            {
                Console.WriteLine("Блок замайнено без транзакцій (порожній блок).");
            }
            break;

        case "15":
            blockChainService.PrintBalances(GetAddressMap());
            break;

        case "16":
            var batches = new List<List<Transaction>>
            {
                new List<Transaction>
                {
                    transactionService.CreateTransaction(stepanWallet.Address, aliceWallet.Address, 150m, stepanWallet, "TX01"),
                    transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 45m, aliceWallet, "TX02"),
                    transactionService.CreateTransaction(bobWallet.Address, stepanWallet.Address, 300m, bobWallet, "TX03")
                },
                new List<Transaction>
                {
                    transactionService.CreateTransaction(innaWallet.Address, pavloWallet.Address, 80m, innaWallet, "TX04"),
                    transactionService.CreateTransaction(stepanWallet.Address, bobWallet.Address, 120m, stepanWallet, "TX05"),
                    transactionService.CreateTransaction(pavloWallet.Address, stepanWallet.Address, 60m, pavloWallet, "TX06")
                },
                new List<Transaction>
                {
                    transactionService.CreateTransaction(bobWallet.Address, aliceWallet.Address, 95m, bobWallet, "TX07"),
                    transactionService.CreateTransaction(stepanWallet.Address, charlieWallet.Address, 210m, stepanWallet, "TX08"),
                    transactionService.CreateTransaction(charlieWallet.Address, bobWallet.Address, 30m, charlieWallet, "TX09")
                },
                new List<Transaction>
                {
                    transactionService.CreateTransaction(aliceWallet.Address, innaWallet.Address, 110m, aliceWallet, "TX10"),
                    transactionService.CreateTransaction(innaWallet.Address, stepanWallet.Address, 75m, innaWallet, "TX11"),
                    transactionService.CreateTransaction(bobWallet.Address, pavloWallet.Address, 50m, bobWallet, "TX12")
                }
            };

            foreach (var batch in batches)
            {
                blockChainService.AddBlock(batch, "Stepan");
            }

            Console.WriteLine("Створено та замайнено 4 блоки із 12 підписаними транзакціями (TX01 - TX12).");
            break;

        case "17":
            Console.Write("Введіть Id транзакції (наприклад, TX05): ");
            string searchId = Console.ReadLine()?.Trim() ?? "";

            var foundTx = blockChainService.FindTransactionById(searchId);
            if (foundTx != null)
            {
                Console.WriteLine($"Транзакцію знайдено у блоці #{foundTx.Value.BlockIndex}:");
                Console.WriteLine($"  {foundTx.Value.Tx}");
            }
            else
            {
                Console.WriteLine($"Транзакцію з Id '{searchId}' не знайдено.");
            }
            break;

        case "18":
            Console.Write("Введіть ім'я користувача (Stepan, Alice, Bob, Charlie, Inna, Pavlo) або 16-символьну адресу: ");
            string userInput = Console.ReadLine()?.Trim() ?? "";
            string targetAddress = wallets.TryGetValue(userInput, out var wFound) ? wFound.Address : userInput;

            Console.WriteLine("Фільтр операцій:");
            Console.WriteLine("1. Усі (відправлені та отримані)");
            Console.WriteLine("2. Тільки відправлені");
            Console.WriteLine("3. Тільки отримані");
            Console.Write("Оберіть фільтр (1-3): ");
            string? filterChoice = Console.ReadLine()?.Trim();

            string filter = filterChoice switch
            {
                "2" => "sent",
                "3" => "received",
                _ => "all"
            };

            var userHistory = blockChainService.GetTransactionsByUser(targetAddress, filter);
            if (userHistory.Count == 0)
            {
                Console.WriteLine($"Транзакцій для '{userInput}' ({targetAddress}) за обраним фільтром не знайдено.");
            }
            else
            {
                Console.WriteLine($"\nЗнайдено транзакцій для {userInput} ({targetAddress}): {userHistory.Count}");
                foreach (var item in userHistory)
                {
                    string direction = item.Tx.From.Equals(targetAddress, StringComparison.OrdinalIgnoreCase)
                        ? "[Відправлено]"
                        : "[Отримано]";
                    Console.WriteLine($"Блок #{item.BlockIndex} | {direction} {item.Tx}");
                }
            }
            break;

        case "19":
            Console.WriteLine("=== Тест 1: Валідний список із 5 підписаних транзакцій (SAFE01..SAFE05) ===");
            int countBefore1 = blockChainService.Chain.Count;
            var validBatch = new List<Transaction>
            {
                transactionService.CreateTransaction(stepanWallet.Address, aliceWallet.Address, 100m, stepanWallet, "SAFE01"),
                transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 40m, aliceWallet, "SAFE02"),
                transactionService.CreateTransaction(bobWallet.Address, innaWallet.Address, 25m, bobWallet, "SAFE03"),
                transactionService.CreateTransaction(innaWallet.Address, pavloWallet.Address, 15m, innaWallet, "SAFE04"),
                transactionService.CreateTransaction(pavloWallet.Address, stepanWallet.Address, 10m, pavloWallet, "SAFE05")
            };
            bool added1 = blockChainService.AddBlock(validBatch, "Stepan");
            Console.WriteLine($"Результат: {added1} | Блоків було: {countBefore1} -> стало: {blockChainService.Chain.Count}\n");

            Console.WriteLine("=== Тест 2: 5 транзакцій, але 1 має неправильні дані (від'ємна сума у BAD04) ===");
            int countBefore2 = blockChainService.Chain.Count;
            var badTx4 = new Transaction(innaWallet.Address, pavloWallet.Address, -50m, innaWallet.PublicKey, "BAD04");
            badTx4.Signature = innaWallet.Sign(badTx4.GetDataToSign());

            var invalidDataBatch = new List<Transaction>
            {
                transactionService.CreateTransaction(stepanWallet.Address, aliceWallet.Address, 50m, stepanWallet, "BAD01"),
                transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 30m, aliceWallet, "BAD02"),
                transactionService.CreateTransaction(bobWallet.Address, innaWallet.Address, 20m, bobWallet, "BAD03"),
                badTx4,
                transactionService.CreateTransaction(pavloWallet.Address, stepanWallet.Address, 10m, pavloWallet, "BAD05")
            };
            bool added2 = blockChainService.AddBlock(invalidDataBatch, "Stepan");
            Console.WriteLine($"Результат: {added2} | Блоків було: {countBefore2} -> стало: {blockChainService.Chain.Count} | Чи додалася BAD01: {blockChainService.FindTransactionById("BAD01") != null}\n");

            Console.WriteLine("=== Тест 3: 5 транзакцій, але ID 'DUP02' повторюється всередині нового блоку ===");
            int countBefore3 = blockChainService.Chain.Count;
            var duplicateInsideBatch = new List<Transaction>
            {
                transactionService.CreateTransaction(stepanWallet.Address, aliceWallet.Address, 50m, stepanWallet, "DUP01"),
                transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 30m, aliceWallet, "DUP02"),
                transactionService.CreateTransaction(bobWallet.Address, innaWallet.Address, 20m, bobWallet, "DUP03"),
                transactionService.CreateTransaction(innaWallet.Address, pavloWallet.Address, 15m, innaWallet, "DUP02"),
                transactionService.CreateTransaction(pavloWallet.Address, stepanWallet.Address, 10m, pavloWallet, "DUP05")
            };
            bool added3 = blockChainService.AddBlock(duplicateInsideBatch, "Stepan");
            Console.WriteLine($"Результат: {added3} | Блоків було: {countBefore3} -> стало: {blockChainService.Chain.Count} | Чи додалася DUP01: {blockChainService.FindTransactionById("DUP01") != null}\n");

            Console.WriteLine("=== Тест 4: 5 транзакцій, але 'SAFE03' вже існує в Blockchain ===");
            int countBefore4 = blockChainService.Chain.Count;
            var replayBatch = new List<Transaction>
            {
                transactionService.CreateTransaction(stepanWallet.Address, aliceWallet.Address, 50m, stepanWallet, "REP01"),
                transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 30m, aliceWallet, "REP02"),
                transactionService.CreateTransaction(bobWallet.Address, innaWallet.Address, 25m, bobWallet, "SAFE03"),
                transactionService.CreateTransaction(innaWallet.Address, pavloWallet.Address, 15m, innaWallet, "REP04"),
                transactionService.CreateTransaction(pavloWallet.Address, stepanWallet.Address, 10m, pavloWallet, "REP05")
            };
            bool added4 = blockChainService.AddBlock(replayBatch, "Stepan");
            Console.WriteLine($"Результат: {added4} | Блоків було: {countBefore4} -> стало: {blockChainService.Chain.Count} | Чи додалася REP01: {blockChainService.FindTransactionById("REP01") != null}");
            break;

        case "20":
            Console.WriteLine("--- Криптографічні гаманці (ECDSA) ---");
            foreach (var w in wallets.Values)
            {
                string pubPreview = Convert.ToHexString(w.PublicKey).ToLower()[..24] + "...";
                Console.WriteLine($"Ім'я: {w.Name,-10} | Адреса: {w.Address} | PublicKey: {pubPreview}");
            }
            Console.WriteLine("---------------------------------------");
            break;

        case "21":
            Console.WriteLine("=== Тест цифрового підпису (Inna -> Pavlo, 10 монет) ===");
            var validSignedTx = transactionService.CreateTransaction(innaWallet.Address, pavloWallet.Address, 10m, innaWallet, "SIG01");
            var check1 = transactionService.ValidateTransaction(validSignedTx);
            Console.WriteLine($"1. Оригінальна підписана транзакція: isValid = {check1.isValid}");

            Console.WriteLine("\n2. Спроба підмінити суму з 10 на 1000 після підпису...");
            validSignedTx.Amount = 1000m;
            var check2 = transactionService.ValidateTransaction(validSignedTx);
            Console.WriteLine($"   Результат перевірки: isValid = {check2.isValid} | Причина: {check2.errorMessage}");

            Console.WriteLine("\n3. Спроба додати підроблену транзакцію в блокчейн...");
            blockChainService.AddBlock(new List<Transaction> { validSignedTx }, "Hacker");
            break;

        case "22":
            var events = new[]
            {
                "Реєстрація користувача: Stepan (ID #101)",
                "Поповнення балансу: Stepan +500 грн",
                "Покупка товару: Ноутбук ASUS (Замовлення #4521)",
                "Переказ коштів: Stepan -> Alice (150 грн)",
                "Зміна налаштувань безпеки: увімкнено 2FA для Stepan"
            };

            foreach (var ev in events)
            {
                blockChainService.AddBlock(ev, "Stepan");
            }

            Console.WriteLine("Створено 5 блоків із різними подіями. Повний ланцюг:\n");
            displayService.DisplayChain(blockChainService);
            break;

        case "23":
            Console.Write("Введіть Index блоку для пошуку: ");
            if (int.TryParse(Console.ReadLine()?.Trim(), out int searchIndex))
            {
                var foundByIndex = blockChainService.GetBlockByIndex(searchIndex);
                if (foundByIndex != null)
                {
                    Console.WriteLine($"\nЗнайдено блок з Index = {searchIndex}:");
                    displayService.DisplayBlock(foundByIndex);
                }
                else
                {
                    Console.WriteLine($"Блок з Index = {searchIndex} не знайдено.");
                }
            }
            else
            {
                Console.WriteLine("Некоректний Index. Введіть ціле число.");
            }
            break;

        case "24":
            if (blockChainService.Chain.Count < 2)
            {
                Console.WriteLine("Спочатку створіть блоки (наприклад, оберіть пункт 22).");
                break;
            }

            bool validBefore = blockChainService.IsValid(out int invalidIndexBefore);
            Console.WriteLine($"Перевірка IsValid() до зміни даних: {validBefore}");

            Console.WriteLine("\nЗмінюємо Data у другому блоці ланцюга (Chain[1], Index = 1)...");
            blockChainService.Chain[1].Data = "ПІДРОБЛЕНА ПОДІЯ: Переказ 999999 грн на рахунок зловмисника";

            bool validAfter = blockChainService.IsValid(out int firstInvalidIndex);
            Console.WriteLine($"Перевірка IsValid() після зміни даних: {validAfter}");

            if (!validAfter)
            {
                Console.WriteLine($"[УВАГА] Blockchain пошкоджений! Номер першого неправильного блоку: Index = {firstInvalidIndex}");
                blockChainService.FindFirstInvalidBlock();
            }
            break;

        case "25":
            blockChainService.AuditBlockchain(GetAddressMap());
            break;

        case "26":
            var targetBlock = blockChainService.Chain.FirstOrDefault(b => b.Transactions != null && b.Transactions.Count > 0);
            if (targetBlock == null)
            {
                var auditBatch1 = new List<Transaction>
                {
                    transactionService.CreateTransaction(stepanWallet.Address, aliceWallet.Address, 150m, stepanWallet, "AUD01"),
                    transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 50m, aliceWallet, "AUD02")
                };
                var auditBatch2 = new List<Transaction>
                {
                    transactionService.CreateTransaction(stepanWallet.Address, innaWallet.Address, 200m, stepanWallet, "AUD03"),
                    transactionService.CreateTransaction(innaWallet.Address, pavloWallet.Address, 75m, innaWallet, "AUD04")
                };
                blockChainService.AddBlock(auditBatch1, "Stepan");
                blockChainService.AddBlock(auditBatch2, "Stepan");
                targetBlock = blockChainService.Chain.First(b => b.Transactions != null && b.Transactions.Count > 0);
            }
            blockChainService.AuditBlockchain(GetAddressMap());

            var targetTx = targetBlock.Transactions[0];
            decimal originalAmount = targetTx.Amount;
            decimal tamperedAmount = originalAmount + 500m;

            Console.WriteLine($"Підміна Amount транзакції '{targetTx.Id}' у блоці #{targetBlock.Index} ({originalAmount} -> {tamperedAmount}) ");
            targetTx.Amount = tamperedAmount;

            Console.WriteLine("\n=== Крок 3: Повторний запуск AuditBlockchain() після підміни Amount ===");
            blockChainService.AuditBlockchain(GetAddressMap());
            break;
        case "27":
            var validTx = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 25m, aliceWallet, "L1_OK");
            bool addedValid = blockChainService.AddBlock(new List<Transaction> { validTx }, "Miner");
            Console.WriteLine($"1. Валідна транзакція Alice -> Bob (25 монет) додана в блокчейн: {addedValid}");

            var tamperedAmountTx = transactionService.CreateTransaction(aliceWallet.Address, bobWallet.Address, 25m, aliceWallet, "L1_FAKE");
            tamperedAmountTx.Amount = 500m;
            var checkL1 = transactionService.ValidateTransaction(tamperedAmountTx);
            Console.WriteLine($"2. Підміна суми 25 -> 500 після підпису: isValid = {checkL1.isValid} | Причина: {checkL1.errorMessage}");
            blockChainService.AddBlock(new List<Transaction> { tamperedAmountTx }, "Hacker");
            var forgedTxA = new Transaction(aliceWallet.Address, bobWallet.Address, 100m, aliceWallet.PublicKey, "L2_FORGE_A");
            forgedTxA.Signature = bobWallet.Sign(forgedTxA.GetDataToSign());

            var checkL2A = transactionService.ValidateTransaction(forgedTxA);
            Console.WriteLine($"1. Варіант А (From = Alice, PublicKey = Alice, підпис = bob.Sign): isValid = {checkL2A.isValid} | Причина: {checkL2A.errorMessage}");
            blockChainService.AddBlock(new List<Transaction> { forgedTxA }, "BobHacker");

            var forgedTxB = new Transaction(aliceWallet.Address, bobWallet.Address, 100m, bobWallet.PublicKey, "L2_FORGE_B");
            forgedTxB.Signature = bobWallet.Sign(forgedTxB.GetDataToSign());

            var checkL2B = transactionService.ValidateTransaction(forgedTxB);
            Console.WriteLine($"2. Варіант Б (From = Alice, PublicKey = Bob, підпис = bob.Sign):   isValid = {checkL2B.isValid} | Причина: {checkL2B.errorMessage}");
            blockChainService.AddBlock(new List<Transaction> { forgedTxB }, "BobHacker");

            Console.WriteLine($"\nПідсумкова перевірка цілісності ланцюга IsValid(): {blockChainService.IsValid()}");
            break;

        case "0":
            return;

        default:
            Console.WriteLine("Invalid option.");
            break;
    }
}