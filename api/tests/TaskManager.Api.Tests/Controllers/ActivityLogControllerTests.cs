using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Shouldly;
using TaskManager.Api.Controllers;
using TaskManager.Application.Activity;
using TaskManager.Domain.Enums;

namespace TaskManager.Api.Tests.Controllers;

public class ActivityLogControllerTests
{
    private readonly IActivityLogService _service = Substitute.For<IActivityLogService>();
    private readonly ActivityLogController _sut;

    public ActivityLogControllerTests() => _sut = new ActivityLogController(_service);

    [Fact]
    public void Controller_IsRestrictedToAdministrators()
    {
        typeof(ActivityLogController).GetCustomAttribute<AuthorizeAttribute>()!.Roles.ShouldBe("Admin");
    }

    [Fact]
    public async Task List_PassesPagingAndFiltersToTheUseCase_AndReturnsThePage()
    {
        var page = new PagedResult<ActivityLogDto>([], 2, 10, 0);
        _service.ListAsync(new ActivityLogQuery(2, 10, ActivityAction.Deleted, "User"), Arg.Any<CancellationToken>())
            .Returns(page);

        var result = await _sut.List(ActivityAction.Deleted, "User", TestContext.Current.CancellationToken, page: 2, pageSize: 10);

        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(page);
    }

    [Fact]
    public async Task List_WhenTheUseCaseRefuses_ReturnsForbiddenProblem()
    {
        _service.ListAsync(Arg.Any<ActivityLogQuery>(), Arg.Any<CancellationToken>())
            .Returns(ActivityLogErrors.AdminRequired);

        var result = await _sut.List(null, null, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }
}
