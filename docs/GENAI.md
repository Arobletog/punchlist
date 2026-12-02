# Generative AI tools

**Scenario:** generate a RESTful API for a simple task management system, CRUD for tasks with
`title`, `description`, `status` and `due_date`, each task associated with a user.

**Tool:** Claude Code (CLI agent). The task API in this repository is the output of this exercise, so
the samples below are real code from `api/`, not a separate toy example.

The same way of working was then used for the follow-up features (user management, email
confirmation, profile photos in S3 / Azure Blob Storage, audit fields, responsive layout); the
corrections found there are included in section 4.

## 1. The prompt

I work in two steps: first a planning prompt (no code is written until I approve the plan), then
implementation. The prompt gives the model the same things I would give a teammate: the goal, the
constraints, the rules that matter, and how I will judge the result.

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

- **Constraints over adjectives.** "Application must not reference EF Core" is checkable; "use clean
  code" is not.
- **The security rules are spelled out** (ownership, 404 vs 403, password handling), because these are
  exactly what a model tends to leave out when asked for "a CRUD API".
- **It says what *not* to build**, which stops the model from adding layers of abstraction.
- **It asks for verification and for honesty about gaps**, so I get evidence instead of "done".

## 2. Representative output

The use-case service for tasks (`api/src/TaskManager.Application/Tasks/TaskService.cs`):

```csharp
public sealed class TaskService(
    ITaskRepository tasks,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IValidator<CreateTaskRequest> createValidator,
    IValidator<UpdateTaskRequest> updateValidator) : ITaskService
{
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
}
```

And the matching controller action (`api/src/TaskManager.Api/Controllers/TasksController.cs`):

```csharp
[HttpPut("{id:guid}")]
[ProducesResponseType<TaskDto>(StatusCodes.Status200OK)]
[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public async Task<IActionResult> Update(Guid id, UpdateTaskRequest request, CancellationToken cancellationToken)
{
    var result = await taskService.UpdateAsync(id, request, cancellationToken);

    return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
}
```

## 3. How I validated the AI's suggestions

I treat generated code like a pull request from a fast colleague I have not worked with before:
nothing is accepted because it looks right.

1. **Compile with zero warnings.** Warnings are treated as findings, not noise.
2. **Run the tests, and read them.** 320 backend and 209 frontend tests pass, but a green suite only
   means something if the tests assert behaviour. I check that each rule in the prompt has a test
   that would fail if the rule were removed, for example
   `UpdateAsync_WhenTaskBelongsToAnotherUser_ReturnsNotFoundAndLeavesTaskUntouched`.
3. **Check the architecture mechanically.** Project references are the proof: `Domain` has none,
   `Application` references only `Domain` and has no EF Core or ASP.NET package.
4. **Read the generated migration** to confirm the schema matches the intent (unique index on email,
   foreign key with cascade, `date` for the due date, `timestamptz` for timestamps).
5. **Exercise the real HTTP pipeline**, not only mocked units: the `WebApplicationFactory` tests go
   through routing, model binding, JWT validation and JSON serialization.
6. **Review the security-relevant paths by hand**: token generation and validation settings, password
   hashing, what the DTOs expose, where the user id comes from.
7. **Run it against the real dependencies, not only the fakes.** The suite replaces PostgreSQL, the
   mail server and the cloud storage with in-process fakes, which proves the logic but not the
   adapters. So the finished application was also driven end to end against PostgreSQL, a real SMTP
   server (a local mail catcher) and both storage emulators (S3 and Azure Blob), and through the
   browser at phone and desktop widths.

## 4. What I corrected or improved

Real issues found in this project while reviewing and running the output:

| Found by | Problem in the generated code | Fix |
|---|---|---|
| Compiler warning (CS8776) | `Result<T>` inherited from `Result` and re-declared `IsSuccess` with nullability attributes pointing at a base member, which the compiler cannot honour, callers would have lost null-safety on `Error`. | Made `Result` and `Result<T>` independent types, each owning its `Error`. |
| Reasoning about a real user | "Due date cannot be in the past" compared against **UTC** today. A user in the Americas choosing *today* in the evening would be rejected, because it is already tomorrow in UTC. Every test passed, the tests shared the same blind spot. | One day of tolerance on the server (it cannot know the caller's time zone), the date picker limited to the user's local today, and a test that pins the behaviour. |
| Code review | Login normalised the email through a domain method that **throws** when the email is too long, turning bad input into an exception path instead of a validation error. | Added a max-length rule to the login validator so it fails as a normal 400. |
| Code review | After login the frontend redirected to the `returnUrl` query parameter as-is, an open redirect (`?returnUrl=//evil.example.com`). | Only in-app paths are accepted; covered by a test. |
| Build error | `ValidateDataAnnotations()` used without its package; an ambiguous `DependencyInjection` class name between two layers. | Added the package; simplified the CORS setup so the name is no longer needed. |
| Design review | A missing package reference was "fixed" in a first draft by referencing a package the SDK already provides, producing a NuGet warning. | Removed the redundant reference. |
| Real browser | The task dialog opened with keyboard focus on its close button, so pressing Enter closed it instead of saving. Unit tests could not see it: jsdom does not implement dialog focus. | The first field takes focus when a dialog opens. |
| Frontend test | "Not you?" on the login page called `form.reset()`, which on a non-nullable form restores the *initial* value, the remembered email came straight back. | Reset to explicit empty values; the test that caught it stays. |
| Design review | First idea for "show the photo on the login page": look the photo up by the typed email. That is an account-enumeration endpoint. | The browser remembers the last signed-in user instead; nothing is looked up by email. |
| Design review | The upload trusted the content type sent by the browser, which is then served back to other users. | The format is detected from the file's first bytes; the client's claim is ignored. |
| Design review | Adding "who/when" stamps by passing a timestamp into every entity method works, but every new use case has to remember it. | One `AuditableEntity` base class and one hook in `SaveChangesAsync`; the entities lost their timestamp parameters. |
| Reading the migration | The scaffolded migration dropped `tasks.updated_at` and added an empty `modified_at`, and would have locked every existing account out (no confirmed email). | Hand-written data steps in the migration: carry the dates over and mark existing accounts as confirmed. |
| End-to-end testing | A user deleted by an administrator kept a valid token: listing tasks still worked and creating one failed with a 500 (the owner no longer existed). A demoted administrator kept administrator access until the token expired. Every unit and integration test passed. | The account is re-checked on every request and the role is read from the database; three HTTP tests pin it. |
| End-to-end testing | After editing an unconfirmed user's name, the page said "A confirmation email was sent". None was: the message was derived from "is unconfirmed" instead of "the address changed". | The message now depends on the address actually changing; covered by a test. |
| Compile error | The email code was written for an older MailKit API (`SendAsync(MimeMessage)`); version 5 changed it. | Checked the installed package's API instead of trusting memory. |

The time-zone bug is the one I would highlight: it is the kind of defect that compiles, passes its
tests and reads fine, and is only caught by thinking about who actually uses the feature.

## 5. Edge cases, authentication and validation

**Authentication**
- JWT signed with HMAC-SHA256; issuer, audience, signature and lifetime are validated, with the
  validation settings derived from the same options used to issue tokens so they cannot drift apart.
- The API fails at start-up if the signing key is missing or shorter than 32 characters.
- Passwords: salted PBKDF2 through the framework's hasher; a malformed stored hash verifies as
  `false` instead of throwing.
- Login answers identically for "unknown email" and "wrong password".
- The user id always comes from the validated token (`sub` claim), never from the request body or URL.

- An account cannot sign in until its email is confirmed. The "not confirmed" answer is only given
  after the password was verified, and the confirmation token is stored hashed, expires and is
  replaced by a newer one.

**Authorization**
- Ownership is checked in the Application layer for read, update and delete; another user's task is
  indistinguishable from a missing one (404).
- Covered end to end by `TasksOfAnotherUser_AreInvisibleAndCannotBeChanged`.
- User administration requires the administrator role, checked on the controller and again in the use
  cases. An administrator cannot delete themselves or change their own role
  (`RegularUser_CannotReachUserManagement`, `Administrator_CannotDeleteThemselvesOrChangeTheirOwnRole`).

**Validation**
- Two levels: request validators (friendly per-field messages, 400) and entity invariants (the last
  line of defence).
- Unknown enum values are rejected both as JSON strings (`"status": "Archived"`) and as out-of-range
  numbers.
- Titles and descriptions are trimmed; a whitespace-only description is stored as `null`.
- Emails are trimmed and lower-cased before comparison and storage; a unique index backs the check.

**Other edge cases**
- Updating a task that is already overdue is allowed; only creation validates the due date.
- Saving a task whose values did not change does not stamp a modification (the audit fields follow
  EF Core's change tracking).
- An upload that claims to be a PNG but is not one, or that is larger than its declared size, is
  rejected before it reaches the storage.
- Opening a confirmation link twice is harmless; an expired or superseded link gives one generic error.
- Deleting a user cascades to their tasks.
- Unexpected exceptions return a generic 500 problem response; details go to the log, not the client.

**Known limitations** (deliberately out of scope, and I would say so in review)
- Two simultaneous registrations with the same email: the unique index prevents the duplicate, but the
  loser gets a 500 instead of a 409.
- No refresh tokens, lockout or rate limiting on the auth endpoints.
- Data-layer tests run on SQLite, so PostgreSQL-specific behaviour is not exercised by the suite (it
  was exercised by hand against PostgreSQL).
- Emails are sent inside the request rather than through a queue with retries.
