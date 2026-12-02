using Client.Classes;
using System;
using System.IO;
using System.Text.Json;

namespace Client
{
    class Program
    {
        private static string _serverIp = "127.0.0.1";
        private static int _serverPort = 5000;

        static void Main(string[] args)
        {
            LoadOrCreateConfig();

            Console.WriteLine("Менеджер лицензий");
            Console.WriteLine("=================");

            Console.WriteLine($"IP сервера: {_serverIp}");
            Console.WriteLine($"Порт сервера: {_serverPort}");

            Console.ReadLine();
        }

        // Загрузка или создание конфигурации
        static void LoadOrCreateConfig()
        {
            string path = "client_config.json";

            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);

                var config =
                    JsonSerializer.Deserialize<ClientConfig>(json);

                if (config != null)
                {
                    _serverIp = config.ServerIp;
                    _serverPort = config.ServerPort;
                }
            }
            else
            {
                Console.WriteLine("Первоначальная настройка клиента");

                Console.Write("IP сервера (127.0.0.1): ");
                string ip = Console.ReadLine();

                if (!string.IsNullOrWhiteSpace(ip))
                    _serverIp = ip;

                Console.Write("Порт сервера (5000): ");

                if (int.TryParse(Console.ReadLine(), out int port))
                    _serverPort = port;

                var config = new ClientConfig
                {
                    ServerIp = _serverIp,
                    ServerPort = _serverPort
                };

                File.WriteAllText(
                    path,
                    JsonSerializer.Serialize(
                        config,
                        new JsonSerializerOptions
                        {
                            WriteIndented = true
                        }
                    )
                );

                Console.WriteLine("Настройки сохранены!");
            }
        }
    }
}