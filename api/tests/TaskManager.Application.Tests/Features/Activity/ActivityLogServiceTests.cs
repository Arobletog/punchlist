using NSubstitute;
using Shouldly;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Common;
using TaskManager.Application.Exceptions;
using TaskManager.Application.Features.Activity;
using TaskManager.Application.Features.Activity.Models;
using TaskManager.Application.Features.Activity.Validators;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Application.Tests.Features.Activity;

public class ActivityLogServiceTests
{
    private static readonly DateTime Now = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);

    private readonly IActivityLogRepository _activityLog = Substitute.For<IActivityLogRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ActivityLogService _sut;

    public ActivityLogServiceTests()
    {
        _currentUser.IsAdmin.Returns(true);
        _activityLog.ListAsync(Arg.Any<ActivityLogFilter>(), Arg.Any<CancellationToken>())
            .Returns(new ActivityLogPage([], 0));

        _sut = new ActivityLogService(_activityLog, _currentUser, new ActivityLogQueryValidator());
    }

    [Fact]
    public async Task ListAsync_WhenCallerIsNotAnAdmin_IsForbiddenAndReadsNothing()
    {
        _currentUser.IsAdmin.Returns(false);

        var exception = await Should.ThrowAsync<ForbiddenException>(
            () => _sut.ListAsync(new ActivityLogQuery(), TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(ActivityLogErrors.AdminRequired().Code);
        await _activityLog.DidNotReceiveWithAnyArgs().ListAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ListAsync_ReturnsThePageWithItsPosition()
    {
        var entry = ActivityLogEntry.Create(
            ActivityAction.Created, "Task", Guid.NewGuid(), "Write report", null, Guid.NewGuid(), "jane@example.com", Now);
        _activityLog.ListAsync(Arg.Any<ActivityLogFilter>(), Arg.Any<CancellationToken>())
            .Returns(new ActivityLogPage([entry], 51));

        var result = await _sut.ListAsync(new ActivityLogQuery(Page: 2, PageSize: 25), TestContext.Current.CancellationToken);

        result.Items.ShouldHaveSingleItem().ShouldBe(ActivityLogDto.FromEntity(entry));
        result.Page.ShouldBe(2);
        result.PageSize.ShouldBe(25);
        result.TotalCount.ShouldBe(51);
        result.TotalPages.ShouldBe(3);
    }

    [Fact]
    public async Task ListAsync_ByDefault_AsksForTheFirstPageOfTwentyFiveWithoutFilters()
    {
        await _sut.ListAsync(new ActivityLogQuery(), TestContext.Current.CancellationToken);

        await _activityLog.Received(1).ListAsync(
            new ActivityLogFilter(null, null, 1, 25), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ListAsync_PassesTheFiltersOn_TreatingABlankEntityTypeAsNoFilter()
    {
        await _sut.ListAsync(new ActivityLogQuery(1, 10, ActivityAction.Deleted, " User "), TestContext.Current.CancellationToken);
        await _sut.ListAsync(new ActivityLogQuery(1, 10, null, "  "), TestContext.Current.CancellationToken);

        await _activityLog.Received(1).ListAsync(
            new ActivityLogFilter(ActivityAction.Deleted, "User", 1, 10), Arg.Any<CancellationToken>());
        await _activityLog.Received(1).ListAsync(
            new ActivityLogFilter(null, null, 1, 10), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0, 25, nameof(ActivityLogQuery.Page))]
    [InlineData(1, 0, nameof(ActivityLogQuery.PageSize))]
    [InlineData(1, 101, nameof(ActivityLogQuery.PageSize))]
    public async Task ListAsync_WithAnInvalidPage_ThrowsValidation(int page, int pageSize, string invalidField)
    {
        var exception = await Should.ThrowAsync<ValidationException>(
            () => _sut.ListAsync(new ActivityLogQuery(page, pageSize), TestContext.Current.CancellationToken));

        exception.Errors.Keys.ShouldBe([invalidField]);
        await _activityLog.DidNotReceiveWithAnyArgs().ListAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void PagedResult_WithNoItems_HasNoPages()
    {
        new PagedResult<ActivityLogDto>([], 1, 25, 0).TotalPages.ShouldBe(0);
    }
}
