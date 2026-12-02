using TaskManager.Domain.Entities;

namespace TaskManager.Application.Abstractions;

public interface IJwtTokenGenerator
{
    AccessToken Generate(User user);
}
