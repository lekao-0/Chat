namespace ChatClient.Models;

public class FileMetadata
{
    public string FileId { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public string SenderId { get; set; } = string.Empty;
}