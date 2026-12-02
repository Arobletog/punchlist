namespace TaskManager.Application.Abstractions;

/// <summary>A file read from the storage. The caller owns the stream and must dispose it.</summary>
public sealed record StoredFile(Stream Content, string ContentType);
