using TaskManager.Application.Abstractions;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Features.Activity;

public static class ActivityClients
{
    /// <summary>Turns the raw facts about a request into what the activity log stores.</summary>
    public static ActivityClient Describe(ClientInfo client)
    {
        var agent = UserAgentParser.Parse(client.UserAgent);

        return new ActivityClient(
            client.IpAddress,
            client.UserAgent,
            agent.Browser,
            agent.OperatingSystem,
            agent.DeviceType,
            client.CountryCode);
    }
}
