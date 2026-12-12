using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

public class Note
{
    [BsonId, BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public static class NoteValidator
{
    public static bool IsValid(Note? note, out string error)
    {
        if (note is null) { error = "Note is required."; return false; }
        if (string.IsNullOrWhiteSpace(note.Title)) { error = "Title is required."; return false; }
        if (note.Title.Length > 100) { error = "Title must be 100 characters or fewer."; return false; }
        if (note.Content.Length > 2000) { error = "Content must be 2000 characters or fewer."; return false; }
        error = "";
        return true;
    }
}
