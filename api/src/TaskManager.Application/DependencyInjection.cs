using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using TaskManager.Application.Activity;
using TaskManager.Application.Auth;
using TaskManager.Application.Tasks;
using TaskManager.Application.Users;

namespace TaskManager.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ITaskService, TaskService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IUserManagementService, UserManagementService>();
        services.AddScoped<IUserPhotoService, UserPhotoService>();
        services.AddScoped<IEmailConfirmationFlow, EmailConfirmationFlow>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();
        services.AddScoped<IActivityLogService, ActivityLogService>();

        return services;
    }
}
