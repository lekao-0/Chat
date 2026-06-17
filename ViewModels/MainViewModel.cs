using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;  // ← ДОБАВИТЬ ЭТО
using System.Runtime.CompilerServices;
using System.Windows;
using ChatClient.Models;
using ChatClient.Services;
using ChatClient.Helpers;
using ChatShared;
using Microsoft.Win32;
namespace ChatClient.ViewModels
{
    public class MainViewModel : INotifyPropertyChanged
    {
        private readonly ChatService _chatService;
        private string _newMessage = string.Empty;
        private string _selectedUser = string.Empty;
        private string _connectionStatus = "Отключено";
        private string _connectionColor = "Red";
        private int _fileProgress;
        private bool _isTransferring;
        private bool _isConnected;
        
        public ObservableCollection<DisplayMessage> Messages { get; } = new();
        public ObservableCollection<string> Users { get; } = new();
        
        // Свойство для отображения ID клиента
        public string ClientId => _chatService.ClientId;
        
        public string NewMessage
        {
            get => _newMessage;
            set 
            { 
                _newMessage = value; 
                OnPropertyChanged(); 
            }
        }
        
        public string SelectedUser
        {
            get => _selectedUser;
            set 
            { 
                _selectedUser = value; 
                OnPropertyChanged(); 
            }
        }
        
        public string ConnectionStatus
        {
            get => _connectionStatus;
            set 
            { 
                _connectionStatus = value; 
                OnPropertyChanged(); 
            }
        }
        
        public string ConnectionColor
        {
            get => _connectionColor;
            set 
            { 
                _connectionColor = value; 
                OnPropertyChanged(); 
            }
        }
        
        public int FileProgress
        {
            get => _fileProgress;
            set 
            { 
                _fileProgress = value; 
                OnPropertyChanged(); 
            }
        }
        
        public bool IsTransferring
        {
            get => _isTransferring;
            set 
            { 
                _isTransferring = value; 
                OnPropertyChanged(); 
            }
        }
        
        public bool IsConnected
        {
            get => _isConnected;
            set 
            { 
                _isConnected = value; 
                OnPropertyChanged(); 
            }
        }
        
        // Команды
        public RelayCommand ConnectCommand { get; }
        public RelayCommand SendCommand { get; }
        public RelayCommand SendFileCommand { get; }
        public RelayCommand DisconnectCommand { get; }
        
        public MainViewModel()
        {
            _chatService = new ChatService();
            
            // Подписка на события сервиса
            _chatService.OnMessageReceived += OnMessageReceived;
            _chatService.OnUserListReceived += OnUserListReceived;
            _chatService.OnConnectionChanged += OnConnectionChanged;
            _chatService.OnFileProgress += (progress) =>
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    FileProgress = progress;
                    IsTransferring = progress < 100 && progress > 0;
                });
            };
            
            // Инициализация команд
            ConnectCommand = new RelayCommand(_ => Connect(), _ => !IsConnected);
            SendCommand = new RelayCommand(_ => SendMessage(), _ => IsConnected && !string.IsNullOrWhiteSpace(NewMessage));
            SendFileCommand = new RelayCommand(_ => SendFile(), _ => IsConnected);
            DisconnectCommand = new RelayCommand(_ => Disconnect(), _ => IsConnected);
            
            // Автоматическое подключение при запуске
            Connect();
        }
        
        private async void Connect()
        {
            try
            {
                ConnectionStatus = "Подключение...";
                ConnectionColor = "Orange";
                await _chatService.ConnectAsync("127.0.0.1", 8888);
            }
            catch (Exception ex)
            {
                AddSystemMessage($"Ошибка подключения: {ex.Message}", true);
                ConnectionStatus = "Ошибка";
                ConnectionColor = "Red";
            }
        }
        
        private async void SendMessage()
        {
            if (string.IsNullOrWhiteSpace(NewMessage)) return;
            
            var targetUser = string.IsNullOrEmpty(SelectedUser) ? "" : SelectedUser;
            await _chatService.SendMessageAsync(NewMessage, targetUser);
            
            // Добавляем своё сообщение в список
            AddOwnMessage(NewMessage, targetUser);
            
            NewMessage = "";
        }
        
        private async void SendFile()
        {
            var dialog = new OpenFileDialog();
            dialog.Title = "Выберите файл для отправки";
            dialog.Filter = "Все файлы (*.*)|*.*";
            
            if (dialog.ShowDialog() == true)
            {
                var fileName = Path.GetFileName(dialog.FileName);
                
                if (string.IsNullOrEmpty(SelectedUser))
                {
                    MessageBox.Show("Выберите пользователя для отправки файла", "Внимание", 
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                
                try
                {
                    IsTransferring = true;
                    FileProgress = 0;
                    AddSystemMessage($"Отправка файла '{fileName}' пользователю {SelectedUser}...");
                    await _chatService.SendFileAsync(dialog.FileName, SelectedUser);
                    AddSystemMessage($"Файл '{fileName}' успешно отправлен");
                }
                catch (Exception ex)
                {
                    AddSystemMessage($"Ошибка отправки файла: {ex.Message}", true);
                }
                finally
                {
                    await Task.Delay(1000);
                    IsTransferring = false;
                    FileProgress = 0;
                }
            }
        }
        
        private void Disconnect()
        {
            _chatService.Disconnect();
            AddSystemMessage("Вы отключились от сервера");
            Application.Current.Dispatcher.Invoke(() =>
            {
                Users.Clear();
            });
            IsConnected = false;
        }
        
        private void OnMessageReceived(Message msg)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                var displayMsg = new DisplayMessage
                {
                    Sender = msg.SenderId == _chatService.ClientId ? "Я" : msg.SenderId,
                    SenderId = msg.SenderId,
                    Content = msg.Content,
                    Timestamp = msg.Timestamp,
                    IsSystem = msg.Type == MessageType.Connected || msg.Type == MessageType.Error,
                    IsError = msg.Type == MessageType.Error,
                    IsOwn = msg.SenderId == _chatService.ClientId,
                    BackgroundColor = msg.SenderId == _chatService.ClientId ? "#DCF8C6" : "#FFFFFF"
                };
                
                if (msg.Type == MessageType.Connected)
                    displayMsg.Sender = "📢 Система";
                
                Messages.Add(displayMsg);
                
                // Автоматическая прокрутка вниз (через скролл)
                if (Messages.Count > 0)
                {
                    // UI обновится автоматически
                }
            });
        }
        
        private void OnUserListReceived(List<string> users)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                Users.Clear();
                foreach (var user in users.Where(u => u != _chatService.ClientId))
                {
                    Users.Add(user);
                }
            });
        }
        
        private void OnConnectionChanged(bool connected)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                IsConnected = connected;
                if (connected)
                {
                    ConnectionStatus = "✅ Подключено";
                    ConnectionColor = "Green";
                    AddSystemMessage($"Подключено к серверу. Ваш ID: {_chatService.ClientId}");
                }
                else
                {
                    ConnectionStatus = "❌ Отключено";
                    ConnectionColor = "Red";
                    AddSystemMessage("Соединение с сервером потеряно", true);
                }
            });
        }
        
        private void AddSystemMessage(string message, bool isError = false)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                Messages.Add(new DisplayMessage
                {
                    Sender = "📢 Система",
                    Content = message,
                    Timestamp = DateTime.Now,
                    IsSystem = true,
                    IsError = isError,
                    BackgroundColor = isError ? "#FFCDD2" : "#E3F2FD"
                });
            });
        }
        
        private void AddOwnMessage(string message, string recipient)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                var targetDisplay = string.IsNullOrEmpty(recipient) ? "всем" : recipient;
                Messages.Add(new DisplayMessage
                {
                    Sender = "Я",
                    Content = $"[Для {targetDisplay}] {message}",
                    Timestamp = DateTime.Now,
                    IsOwn = true,
                    BackgroundColor = "#DCF8C6"
                });
            });
        }
        
        public event PropertyChangedEventHandler? PropertyChanged;
        
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}