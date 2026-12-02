namespace TaskManager.Domain.Enums;

public enum UserRole
{
    /// <summary>Manages their own tasks and profile.</summary>
    User = 0,

    /// <summary>Can additionally manage every user account.</summary>
    Admin = 1
}
