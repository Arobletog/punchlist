using Microsoft.AspNetCore.Mvc;

namespace TaskManager.Api.Common;

/// <summary>
/// Base class for controllers. Actions only describe the successful path: a failed use case throws,
/// and <c>GlobalExceptionHandler</c> turns the exception into the response.
/// </summary>
[ApiController]
[Produces("application/json")]
public abstract class ApiController : ControllerBase;
