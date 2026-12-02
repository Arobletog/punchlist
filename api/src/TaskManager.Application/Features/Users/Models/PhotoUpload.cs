namespace TaskManager.Application.Features.Users.Models;

/// <summary>An uploaded photo. Its real format is detected from the content, never trusted from the client.</summary>
public sealed record PhotoUpload(Stream Content, long Length);
