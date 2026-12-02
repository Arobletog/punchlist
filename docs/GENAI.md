# Generative AI tools

**Scenario:** generate a RESTful API for a simple task management system: CRUD for tasks with
`title`, `description`, `status` and `due_date`, each task belonging to a user.

**Tool:** Claude Code. The task API in this repository came out of this exercise, so the samples
below are real code from `api/`. I kept working the same way for the later features.

## 1. The prompt

I plan first and only let it write code once I agree with the plan. The prompt gives the model what
I would give a teammate: the goal, the constraints, the rules that matter, and how I will judge it.

```text
Build a RESTful API for a simple task management system. Plan first; do not write code until I
approve the plan. Ask me about anything that is ambiguous instead of assuming.

Stack and structure
- .NET (latest installed SDK), ASP.NET Core Web API with controllers, PostgreSQL via EF Core + Npgsql.
- Clean Architecture with four projects: Domain, Application, Infrastructure, Api.
  Dependencies point inwards only. Application must not reference EF Core or ASP.NET Core.
- Keep it simple: plain application services, no MediatR/CQRS, no generic repository.

Domain
- Task: id, title (required, max 150), description (optional, max 2000),
  status (Pending | InProgress | Completed), due_date (optional date, no time), owner.
- User: id, email (unique, case-insensitive), full name, password hash.
- Entities enforce their own invariants; no public setters.

Behaviour
- Endpoints: POST /api/auth/register, POST /api/auth/login, GET /api/users/me,
  and GET/POST/PUT/DELETE under /api/tasks, with correct status codes
  (201 + Location on create, 204 on delete, RFC 7807 problem details for errors).
- JWT bearer authentication. Every task endpoint requires it.
- A user can only see and change their own tasks. Accessing someone else's task must
  return 404, not 403, so ids cannot be probed.
- Validation errors return 400 with per-field messages.
- A new task cannot have a due date in the past.
- Hash passwords with a standard library implementation. Never return or log the hash.

Quality bar
- Write the tests for each layer before its implementation: domain rules, use cases with
  mocked ports, repositories against a real relational engine, controllers, and a few
  end-to-end HTTP tests (including 401 without a token and cross-user access).
- The build must have zero warnings. Run the tests and show me the results.
- Seed a demo user and a few tasks in Development only.
- Tell me explicitly about anything you could not verify.
```

Why it is written this way:

- **Constraints, not adjectives.** "Application must not reference EF Core" can be checked. "Use
  clean code" cannot.
- **The security rules are spelled out**, because they are what gets left out of "a CRUD API".
- **It says what not to build**, which stops extra layers of abstraction.
- **It asks for proof and for honesty about gaps**, so I get evidence instead of "done".

## 2. Sample of the output

The use case for updating a task (`api/src/TaskManager.Application/Tasks/TaskService.cs`):

```csharp
public async Task<Result<TaskDto>> UpdateAsync(
    Guid id, UpdateTaskRequest request, CancellationToken cancellationToken)
{
    if (await updateValidator.ValidateRequestAsync(request, cancellationToken) is { } validationError)
    {
        return validationError;
    }

    var task = await FindOwnedTaskAsync(id, cancellationToken);

    if (task is null)
    {
        return TaskErrors.NotFound;
    }

    task.UpdateDetails(request.Title, request.Description, request.DueDate);
    task.ChangeStatus(request.Status);

    await unitOfWork.SaveChangesAsync(cancellationToken);

    return TaskDto.FromEntity(task);
}

private async Task<TaskItem?> FindOwnedTaskAsync(Guid id, CancellationToken cancellationToken)
{
    var task = await tasks.GetByIdAsync(id, cancellationToken);

    return task is not null && task.IsOwnedBy(currentUser.UserId) ? task : null;
}
```

And its controller action (`api/src/TaskManager.Api/Controllers/TasksController.cs`):

```csharp
[HttpPut("{id:guid}")]
public async Task<IActionResult> Update(Guid id, UpdateTaskRequest request, CancellationToken cancellationToken)
{
    var result = await taskService.UpdateAsync(id, request, cancellationToken);

    return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
}
```

## 3. How I validated it

I treat generated code like a pull request from a fast colleague I have not worked with before.
Nothing is accepted because it looks right.

1. **Zero warnings.** Warnings are findings, not noise.
2. **Run the tests, and read them.** 409 backend and 269 frontend tests pass, but that only means
   something if each rule in the prompt has a test that fails when the rule is removed.
3. **Check the architecture mechanically.** `Domain` references nothing. `Application` references
   only `Domain`.
4. **Read the migrations** to confirm the schema matches the intent.
5. **Test the real HTTP pipeline**, not only mocked units.
6. **Review the security paths by hand**: tokens, hashing, what the DTOs expose, where the user id
   comes from.
7. **Run it against the real things.** The suite swaps the database, mail server and storage for
   fakes, which proves the logic but not the adapters. So I also ran it against PostgreSQL, a real
   SMTP inbox and S3, and walked every screen in the browser at phone and desktop sizes.

## 4. What I corrected

Problems I found while reviewing and running the output:

| Found by | Problem | Fix |
|---|---|---|
| Thinking about a real user | "Due date cannot be in the past" compared against UTC. Someone in the Americas picking *today* in the evening was rejected. Every test passed. | One day of slack on the server, the date picker limited to the user's local today, and a test for it. |
| End-to-end testing | A deleted user kept a valid token, and creating a task then failed with a 500. A demoted administrator kept admin access until the token expired. | The account is re-checked on every request and the role is read from the database. |
| Code review | After login the app redirected to the `returnUrl` parameter as given: an open redirect. | Only in-app paths are accepted. |
| Design review | "Show the photo on the login page" was first done by looking the photo up by email, which reveals who has an account. | The browser remembers the last signed-in user instead. |
| Design review | The photo upload trusted the content type sent by the browser. | The format is read from the file's first bytes. |
| Reading the migration | The generated migration dropped a column with data in it and would have locked existing accounts out. | Hand-written data steps in the migration. |
| Real browser | A dialog opened with focus on its close button, so Enter closed it instead of saving. Unit tests cannot see that. | The first field takes focus. |
| End-to-end testing | After editing a user the page said "A confirmation email was sent" when none was. | The message depends on the email actually changing. |

The time-zone bug is the one I would point at: it compiles, passes its tests and reads fine, and is
only caught by thinking about who uses the feature.

## 5. Edge cases, authentication and validation

**Authentication**
- JWT signed with HMAC-SHA256. Issuer, audience, signature and lifetime are validated with the same
  settings used to issue the token.
- The API will not start without a signing key of at least 32 characters.
- Passwords are hashed with salted PBKDF2.
- Login gives the same answer for an unknown email and a wrong password.
- The user id always comes from the token, never from the request body or URL.
- An account cannot sign in until its email is confirmed. Confirmation and reset links are stored
  hashed, expire, and work once.

**Authorization**
- Ownership is checked in the Application layer. Someone else's task looks like a missing one (404).
- User administration needs the administrator role, checked on the controller and in the use cases.
- An administrator cannot delete themselves or change their own role.

**Validation**
- Two levels: request validators for friendly per-field messages, and the entities' own rules as the
  last line of defence.
- Unknown enum values are rejected.
- Titles are trimmed, emails are trimmed and lower-cased, and a unique index backs the email check.

**Other edge cases**
- An overdue task can still be edited. Only creation checks the due date.
- Saving a record whose values did not change does not count as a modification.
- An upload that claims to be an image but is not, or is larger than it says, is rejected.
- Opening a confirmation link twice is harmless.
- Unexpected errors return a generic 500. Details go to the log, not to the client.

**Known limitations**
- Two registrations with the same email at the same instant: the unique index stops the duplicate,
  but the loser gets a 500 instead of a 409.
- No lockout or rate limiting on the sign-in and forgot-password endpoints.
- The data tests run on SQLite, so PostgreSQL-specific behaviour is only covered by hand.
- Emails are sent inside the request, not from a queue with retries.
