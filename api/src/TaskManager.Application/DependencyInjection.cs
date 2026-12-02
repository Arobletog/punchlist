using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using TaskManager.Application.Features.Activity;
using TaskManager.Application.Features.Activity.Interfaces;
using TaskManager.Application.Features.Auth;
using TaskManager.Application.Features.Auth.Interfaces;
using TaskManager.Application.Features.Tasks;
using TaskManager.Application.Features.Tasks.Interfaces;
using TaskManager.Application.Features.Users;
using TaskManager.Application.Features.Users.Interfaces;

namespace TaskManager.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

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
