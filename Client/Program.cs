using Client.Classes;
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Client
{
    class Program
    {
        private static TcpClient _client;
        private static NetworkStream _stream;

        private static string _uniqueCode = "";
        private static DateTime _connectedAt;
        private static bool _isConnected = false;

        private static string _serverIp = "127.0.0.1";
        private static int _serverPort = 5000;

        private static int _renewalIntervalSeconds = 15;
        static async Task Main(string[] args)
        {
            LoadOrCreateConfig();

            Console.WriteLine("Менеджер лицензий");
            Console.WriteLine("=================");

            try
            {
                await ConnectToServerAsync();

                if (!_isConnected)
                    return;

                var renewalTask = Task.Run(RenewalLoopAsync);
                var displayTask = Task.Run(DisplayInfoLoopAsync);

                Console.WriteLine("\nНажмите Enter для отключения.");

                Console.ReadLine();

                _isConnected = false;

                _client?.Close();

                await Task.WhenAll(renewalTask, displayTask);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка: {ex.Message}");
            }

            Console.WriteLine("Клиент завершил работу.");
        }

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
                    _renewalIntervalSeconds = config.RenewalIntervalSeconds;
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
                    ServerPort = _serverPort,
                    RenewalIntervalSeconds = _renewalIntervalSeconds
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

        static async Task ConnectToServerAsync()
        {
            Console.WriteLine(
                $"\nПодключение к {_serverIp}:{_serverPort}..."
            );

            _client = new TcpClient();

            await _client.ConnectAsync(
                IPAddress.Parse(_serverIp),
                _serverPort
            );

            _stream = _client.GetStream();

            string response = await ReadMessageAsync();

            using JsonDocument document =
                JsonDocument.Parse(response);

            JsonElement root = document.RootElement;

            string status = root.GetProperty("Status").GetString();

            if (status == "Rejected")
            {
                Console.WriteLine(
                    root.GetProperty("Message").GetString()
                );

                _client.Close();
                return;
            }

            if (status == "Success")
            {
                _uniqueCode = root
                    .GetProperty("UniqueCode")
                    .GetString();

                _connectedAt = DateTime.Now;
                _isConnected = true;

                Console.WriteLine("Лицензия успешно получена!");
                Console.WriteLine($"Код: {_uniqueCode}");
            }
        }

        static async Task<string> ReadMessageAsync()
        {
            StringBuilder builder = new StringBuilder();

            byte[] buffer = new byte[1024];

            while (true)
            {
                int bytesRead = await _stream.ReadAsync(
                    buffer,
                    0,
                    buffer.Length
                );

                if (bytesRead == 0)
                    throw new Exception("Сервер разорвал соединение.");

                string part = Encoding.UTF8.GetString(
                    buffer,
                    0,
                    bytesRead
                );

                builder.Append(part);

                string result = builder.ToString();

                int newlineIndex = result.IndexOf('\n');

                if (newlineIndex >= 0)
                    return result.Substring(0, newlineIndex).Trim();
            }
        }

        static async Task DisplayInfoLoopAsync()
        {
            while (_isConnected)
            {
                Console.Clear();

                IPEndPoint localEndPoint =
                    (IPEndPoint)_client.Client.LocalEndPoint;

                Console.WriteLine("================================");
                Console.WriteLine("       ИНФОРМАЦИЯ О ЛИЦЕНЗИИ");
                Console.WriteLine("================================");

                Console.WriteLine(
                    $"Дата подключения: {_connectedAt:dd.MM.yyyy}"
                );

                Console.WriteLine(
                    $"Время подключения: {_connectedAt:HH:mm:ss}"
                );

                Console.WriteLine(
                    $"Продолжительность: {DateTime.Now - _connectedAt:hh\\:mm\\:ss}"
                );

                Console.WriteLine(
                    $"IP клиента: {localEndPoint.Address}"
                );

                Console.WriteLine(
                    $"Порт клиента: {localEndPoint.Port}"
                );

                Console.WriteLine(
                    $"Уникальный код: {_uniqueCode}"
                );

                Console.WriteLine(
                    $"Статус: {(_isConnected ? "Подключен" : "Отключен")}"
                );

                Console.WriteLine("================================");

                await Task.Delay(1000);
            }
        }

        static async Task RenewalLoopAsync()
        {
            while (_isConnected)
            {
                await Task.Delay(_renewalIntervalSeconds * 1000);

                if (!_isConnected)
                    break;

                try
                {
                    string request = JsonSerializer.Serialize(
                        new
                        {
                            Action = "Renew",
                            UniqueCode = _uniqueCode
                        }
                    ) + "\n";

                    byte[] data = Encoding.UTF8.GetBytes(request);

                    await _stream.WriteAsync(data, 0, data.Length);

                    string response = await ReadMessageAsync();

                    using JsonDocument document =
                        JsonDocument.Parse(response);

                    string status = document.RootElement
                        .GetProperty("Status")
                        .GetString();

                    if (status == "Renewed")
                    {
                        Console.WriteLine(
                            $"[{DateTime.Now:HH:mm:ss}] Лицензия подтверждена."
                        );
                    }
                    else if (status == "Disconnected")
                    {
                        Console.WriteLine(
                            "Лицензия отключена сервером."
                        );

                        _isConnected = false;
                    }
                    else
                    {
                        Console.WriteLine(
                            "Неизвестный ответ сервера."
                        );

                        _isConnected = false;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine(
                        $"Ошибка проверки лицензии: {ex.Message}"
                    );

                    _isConnected = false;
                }
            }
        }


    }
}