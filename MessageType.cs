namespace ChatShared;

public enum MessageType
{
    // Служебные сообщения
    Login = 1,
    Logout = 2,
    UserList = 3,
    
    // Чат
    Broadcast = 10,
    Private = 11,
    
    // Файлы
    FileInfo = 20,
    FileChunk = 21,
    FileRequest = 22,
    FileAccepted = 23,
    
    // Статусы
    Connected = 30,
    Disconnected = 31,
    Error = 99
}