using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using ChatShared;

namespace ChatClient.Services
{
    public class ChatService : IDisposable
    {
        private TcpClient? _tcpClient;
        private NetworkStream? _stream;
        private readonly string _clientId = Guid.NewGuid().ToString()[..8];
        private bool _isConnected;
        
        public string ClientId => _clientId;
        public bool IsConnected => _isConnected;
        
        public event Action<Message>? OnMessageReceived;
        public event Action<List<string>>? OnUserListReceived;
        public event Action<bool>? OnConnectionChanged;
        public event Action<int>? OnFileProgress;
        
        public async Task ConnectAsync(string host, int port)
        {
            try
            {
                _tcpClient = new TcpClient();
                await _tcpClient.ConnectAsync(host, port);
                _stream = _tcpClient.GetStream();
                _isConnected = true;
                
                var loginMsg = new Message(MessageType.Login, _clientId, _clientId);
                await SendAsync(loginMsg);
                
                OnConnectionChanged?.Invoke(true);
                
                _ = Task.Run(ReceiveMessagesAsync);
            }
            catch (Exception ex)
            {
                OnMessageReceived?.Invoke(new Message(MessageType.Error, "SYSTEM", $"Ошибка подключения: {ex.Message}"));
                throw;
            }
        }
        
        private async Task ReceiveMessagesAsync()
        {
            var buffer = new byte[65536];
            
            while (_isConnected && _tcpClient != null && _tcpClient.Connected)
            {
                try
                {
                    var lengthBuffer = new byte[4];
                    var bytesRead = await _stream!.ReadAsync(lengthBuffer, 0, 4);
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
            
            _isConnected = false;
            OnConnectionChanged?.Invoke(false);
        }
        
        private async Task HandleMessageAsync(Message message)
        {
            switch (message.Type)
            {
                case MessageType.UserList:
                    var users = JsonSerializer.Deserialize<List<string>>(message.Content);
                    OnUserListReceived?.Invoke(users ?? new List<string>());
                    break;
                    
                case MessageType.Broadcast:
                case MessageType.Private:
                case MessageType.Connected:
                    OnMessageReceived?.Invoke(message);
                    break;
                    
                case MessageType.FileChunk:
                    await SaveFileChunkAsync(message);
                    break;
                    
                case MessageType.Error:
                    OnMessageReceived?.Invoke(message);
                    break;
            }
        }
        
        private async Task SaveFileChunkAsync(Message message)
        {
            var downloadsPath = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Downloads",
                "ChatDownloads"
            );
            System.IO.Directory.CreateDirectory(downloadsPath);
            
            var filePath = System.IO.Path.Combine(downloadsPath, message.FileName);
            
            using (var fs = new System.IO.FileStream(filePath, System.IO.FileMode.OpenOrCreate, System.IO.FileAccess.Write))
            {
                fs.Seek(message.ChunkIndex * 64 * 1024, System.IO.SeekOrigin.Begin);
                await fs.WriteAsync(message.FileData, 0, message.FileData.Length);
            }
            
            var progress = (int)((message.ChunkIndex + 1) * 100.0 / message.TotalChunks);
            OnFileProgress?.Invoke(progress);
            
            if (message.ChunkIndex == message.TotalChunks - 1)
            {
                OnMessageReceived?.Invoke(new Message(
                    MessageType.Broadcast, 
                    "SYSTEM", 
                    $"✅ Файл '{message.FileName}' сохранён в {downloadsPath}"
                ));
            }
        }
        
        public async Task SendMessageAsync(string text, string recipientId = "")
        {
            var type = string.IsNullOrEmpty(recipientId) ? MessageType.Broadcast : MessageType.Private;
            var message = new Message(type, _clientId, text)
            {
                RecipientId = recipientId
            };
            await SendAsync(message);
        }
        
        public async Task SendFileAsync(string filePath, string recipientId)
        {
            var fileInfo = new System.IO.FileInfo(filePath);
            const int chunkSize = 64 * 1024;
            
            var fileInfoMsg = new Message(MessageType.FileInfo, _clientId, "")
            {
                RecipientId = recipientId,
                FileName = fileInfo.Name,
                FileSize = fileInfo.Length
            };
            await SendAsync(fileInfoMsg);
            
            await Task.Delay(500);
            
            var fileData = await System.IO.File.ReadAllBytesAsync(filePath);
            int totalChunks = (int)Math.Ceiling((double)fileData.Length / chunkSize);
            
            for (int i = 0; i < totalChunks; i++)
            {
                int offset = i * chunkSize;
                int length = Math.Min(chunkSize, fileData.Length - offset);
                var chunk = new byte[length];
                Array.Copy(fileData, offset, chunk, 0, length);
                
                var chunkMsg = new Message(MessageType.FileChunk, _clientId, "")
                {
                    RecipientId = recipientId,
                    FileName = fileInfo.Name,
                    ChunkIndex = i,
                    TotalChunks = totalChunks,
                    FileData = chunk
                };
                await SendAsync(chunkMsg);
                
                var progress = (int)((i + 1) * 100.0 / totalChunks);
                OnFileProgress?.Invoke(progress);
            }
        }
        
        private async Task SendAsync(Message message)
        {
            if (_stream == null || !_isConnected) return;
            
            var json = JsonSerializer.Serialize(message);
            var data = Encoding.UTF8.GetBytes(json);
            var lengthBuffer = BitConverter.GetBytes(data.Length);
            
            await _stream.WriteAsync(lengthBuffer, 0, 4);
            await _stream.WriteAsync(data, 0, data.Length);
            await _stream.FlushAsync();
        }
        
        public void Disconnect()
        {
            _isConnected = false;
            _stream?.Close();
            _tcpClient?.Close();
            OnConnectionChanged?.Invoke(false);
        }
        
        public void Dispose()
        {
            Disconnect();
        }
    }
}