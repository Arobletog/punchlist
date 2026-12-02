namespace TaskManager.Api.Controllers;

public sealed record StatusResponse(string Service, string Status, DateTime ServerTimeUtc);
