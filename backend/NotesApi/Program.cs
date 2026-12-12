using MongoDB.Bson;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);

// Settings come from environment variables (Kubernetes Secret / Vault in the cluster)
var mongoUri = builder.Configuration["MONGO_URI"] ?? "mongodb://localhost:27017";
var dbName   = builder.Configuration["MONGO_DB"]  ?? "notesdb";

var client = new MongoClient(mongoUri);
var notes  = client.GetDatabase(dbName).GetCollection<Note>("notes");

var app = builder.Build();

// Liveness/readiness check (use this for Kubernetes probes)
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapGet("/api/notes", async () =>
    Results.Ok(await notes.Find(_ => true).SortByDescending(n => n.CreatedAt).ToListAsync()));

app.MapPost("/api/notes", async (Note note) =>
{
    if (!NoteValidator.IsValid(note, out var error)) return Results.BadRequest(new { error });
    note.Id = ObjectId.GenerateNewId().ToString();
    note.CreatedAt = DateTime.UtcNow;
    await notes.InsertOneAsync(note);
    return Results.Created($"/api/notes/{note.Id}", note);
});

app.MapPut("/api/notes/{id}", async (string id, Note note) =>
{
    if (!NoteValidator.IsValid(note, out var error)) return Results.BadRequest(new { error });
    var update = Builders<Note>.Update.Set(n => n.Title, note.Title).Set(n => n.Content, note.Content);
    var result = await notes.UpdateOneAsync(n => n.Id == id, update);
    return result.MatchedCount == 0 ? Results.NotFound() : Results.NoContent();
});

app.MapDelete("/api/notes/{id}", async (string id) =>
{
    var result = await notes.DeleteOneAsync(n => n.Id == id);
    return result.DeletedCount == 0 ? Results.NotFound() : Results.NoContent();
});

app.Run();
