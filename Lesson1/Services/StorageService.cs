using System;
using System.IO;
using System.Text;
using System.Text.Json;
using BlockChainP33.Models;

namespace BlockChainP33.Services
{
    public class StorageService
    {
        private readonly string _nodeDirectory;
        private readonly string _stateFilePath;
        private readonly object _fileLock = new();

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        public string StateFilePath => _stateFilePath;

        public StorageService(string ip, int port)
        {
            string safeIp = ip.Replace(':', '_').Replace('.', '_');
            _nodeDirectory = Path.Combine(AppContext.BaseDirectory, "node_data", $"node_{safeIp}_{port}");
            Directory.CreateDirectory(_nodeDirectory);
            _stateFilePath = Path.Combine(_nodeDirectory, "state.json");
        }

        public void SaveState(NodeState state)
        {
            lock (_fileLock)
            {
                try
                {
                    Directory.CreateDirectory(_nodeDirectory);
                    state.SavedAtUtc = DateTime.UtcNow;

                    string json = JsonSerializer.Serialize(state, JsonOptions);
                    string tempFile = _stateFilePath + ".tmp";

                    File.WriteAllText(tempFile, json, Encoding.UTF8);
                    File.Move(tempFile, _stateFilePath, overwrite: true);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Storage] Помилка збереження стану: {ex.Message}");
                }
            }
        }

        public NodeState? LoadState()
        {
            lock (_fileLock)
            {
                if (!File.Exists(_stateFilePath))
                {
                    return null;
                }

                try
                {
                    string json = File.ReadAllText(_stateFilePath, Encoding.UTF8);
                    if (string.IsNullOrWhiteSpace(json))
                    {
                        Console.WriteLine("[Storage] Файл стану порожній. Використовується чистий стан.");
                        return null;
                    }

                    var state = JsonSerializer.Deserialize<NodeState>(json, JsonOptions);
                    if (state == null || state.Chain == null || state.Chain.Count == 0)
                    {
                        Console.WriteLine("[Storage] Некоректна структура файлу стану. Використовується чистий стан.");
                        return null;
                    }

                    return state;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Storage] Пошкоджений файл стану ({ex.Message}). Поточний стан збережено без змін.");
                    return null;
                }
            }
        }
    }
}