using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using ChatShared;

namespace ChatServer;

class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("╔══════════════════════════════════════╗");
        Console.WriteLine("║       TCP ЧАТ СЕРВЕР v1.0           ║");
        Console.WriteLine("╚══════════════════════════════════════╝");
        Console.WriteLine();
        
        Console.Write("Введите порт (по умолчанию 8888): ");
        int port = int.TryParse(Console.ReadLine(), out int p) ? p : 8888;
        
        var server = new ChatServer(port);
        await server.StartAsync();
    }
}

public class ChatServer
{
    private readonly int _port;
    private TcpListener? _listener;
    private readonly Dictionary<string, ClientSession> _clients = new();
    private readonly object _lock = new();

    public ChatServer(int port)
    {
        _port = port;
    }

    public async Task StartAsync()
    {
        _listener = new TcpListener(IPAddress.Any, _port);
        _listener.Start();
        
        Console.WriteLine($"[Сервер] Запущен на порту {_port}");
        Console.WriteLine($"[Сервер] Ожидание подключений...");
        Console.WriteLine(new string('-', 50));
        
        while (true)
        {
            try
            {
                var tcpClient = await _listener.AcceptTcpClientAsync();
                var session = new ClientSession(tcpClient, this);
                // ИСПРАВЛЕНО: добавлен async/await
                _ = Task.Run(async () => await session.ProcessAsync());
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Ошибка] {ex.Message}");
            }
        }
    }

    public void AddClient(string clientId, ClientSession session)
    {
        lock (_lock)
        {
            _clients[clientId] = session;
        }
        Console.WriteLine($"[+] Клиент {clientId} подключился. Всего: {_clients.Count}");
        BroadcastUserList();
    }

    public void RemoveClient(string clientId)
    {
        lock (_lock)
        {
            _clients.Remove(clientId);
        }
        Console.WriteLine($"[-] Клиент {clientId} отключился. Осталось: {_clients.Count}");
        BroadcastUserList();
    }

    public async Task SendToClientAsync(string clientId, Message message)
    {
        if (_clients.TryGetValue(clientId, out var session))
        {
            await session.SendAsync(message);
        }
    }

    public async Task BroadcastAsync(Message message, string? excludeId = null)
    {
        var tasks = _clients
            .Where(kvp => kvp.Key != excludeId)
            .Select(kvp => kvp.Value.SendAsync(message));
        
        await Task.WhenAll(tasks);
    }

    private async Task BroadcastUserList()
    {
        var userList = _clients.Keys.ToList();
        var json = JsonSerializer.Serialize(userList);
        var message = new Message(MessageType.UserList, "SERVER", json);
        await BroadcastAsync(message);
    }
}

public class ClientSession
{
    private readonly string _clientId;
    private readonly TcpClient _tcpClient;
    private NetworkStream _stream;
    private readonly ChatServer _server;

    public ClientSession(TcpClient tcpClient, ChatServer server)
    {
        _clientId = Guid.NewGuid().ToString()[..8];
        _tcpClient = tcpClient;
        _stream = tcpClient.GetStream();
        _server = server;
    }

    public async Task ProcessAsync()
    {
        _server.AddClient(_clientId, this);
        
        var welcomeMsg = new Message(MessageType.Connected, "SERVER", $"Добро пожаловать! Ваш ID: {_clientId}");
        await SendAsync(welcomeMsg);
        
        var buffer = new byte[65536];
        
        while (_tcpClient.Connected)
        {
            try
            {
                var lengthBuffer = new byte[4];
                var bytesRead = await _stream.ReadAsync(lengthBuffer, 0, 4);
                if (bytesRead != 4) break;
                
                int messageLength = BitConverter.ToInt32(lengthBuffer, 0);
                if (messageLength <= 0 || messageLength > 100 * 1024 * 1024) break;
                
                var messageBuffer = new byte[messageLength];
                int totalRead = 0;
                while (totalRead < messageLength)
                {
                    var read = await _stream.ReadAsync(messageBuffer, totalRead, messageLength - totalRead);
                    if (read == 0) break;
                    totalRead += read;
                }
                
                var json = Encoding.UTF8.GetString(messageBuffer, 0, totalRead);
                var message = JsonSerializer.Deserialize<Message>(json);
                
                if (message != null)
                {
                    await HandleMessageAsync(message);
                }
            }
            catch (Exception)
            {
                break;
            }
        }
        
        _server.RemoveClient(_clientId);
        _tcpClient.Close();
    }

    private async Task HandleMessageAsync(Message message)
    {
        switch (message.Type)
        {
            case MessageType.Broadcast:
                Console.WriteLine($"[{_clientId} -> всем] {message.Content}");
                await _server.BroadcastAsync(message, _clientId);
                break;
                
            case MessageType.Private:
                Console.WriteLine($"[{_clientId} -> {message.RecipientId}] {message.Content}");
                await _server.SendToClientAsync(message.RecipientId, message);
                break;
                
            case MessageType.FileInfo:
            case MessageType.FileChunk:
                Console.WriteLine($"[Файл] {_clientId} -> {message.RecipientId}: {message.FileName}");
                await _server.SendToClientAsync(message.RecipientId, message);
                break;
        }
    }

    public async Task SendAsync(Message message)
    {
        var json = JsonSerializer.Serialize(message);
        var data = Encoding.UTF8.GetBytes(json);
        var lengthBuffer = BitConverter.GetBytes(data.Length);
        
        await _stream.WriteAsync(lengthBuffer, 0, 4);
        await _stream.WriteAsync(data, 0, data.Length);
        await _stream.FlushAsync();
    }
}