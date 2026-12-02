# Architecture

How Punchlist is built. The diagrams are Mermaid, which GitHub renders as pictures.

- [The big picture](#the-big-picture)
- [Backend layers](#backend-layers)
- [A request, start to finish](#a-request-start-to-finish)
- [Accounts: sign-up, confirmation, forgotten passwords](#accounts-sign-up-confirmation-forgotten-passwords)
- [Profile photos and the storage factory](#profile-photos-and-the-storage-factory)
- [Audit fields and the activity log](#audit-fields-and-the-activity-log)
- [Database](#database)
- [API](#api)
- [Frontend](#frontend)
- [Testing](#testing)
- [Security](#security)
- [Trade-offs](#trade-offs)
- [What I would do next](#what-i-would-do-next)

## The big picture

```mermaid
flowchart LR
    user([Browser])

    subgraph app [Angular app]
        pages[Pages]
        http[HTTP client + auth interceptor]
    end

    subgraph api [ASP.NET Core API]
        controllers[Controllers]
        usecases[Use cases]
        adapters[Adapters]
    end

    db[(PostgreSQL)]
    mail[SMTP server]
    files[S3 or Azure Blob]

    user --> pages --> http
    http -- JSON + JWT --> controllers
    controllers --> usecases --> adapters
    adapters --> db
    adapters --> mail
    adapters --> files
```

The browser only talks to the API. Only the API talks to the database, the mail server and the file
storage.

## Backend layers

Clean Architecture, four projects. Dependencies point inwards: the business rules do not know that
HTTP, PostgreSQL, SMTP or AWS exist.

```mermaid
flowchart TB
    api["<b>TaskManager.Api</b><br/>controllers, JWT, error mapping"]
    infra["<b>TaskManager.Infrastructure</b><br/>EF Core, email, storage, hashing"]
    application["<b>TaskManager.Application</b><br/>use cases, validation, interfaces"]
    domain["<b>TaskManager.Domain</b><br/>entities and their rules"]

    api --> application
    api -. "registers at start-up" .-> infra
    infra --> application
    application --> domain
```

| Project | Contains | Depends on |
|---|---|---|
| **Domain** | `User`, `TaskItem`, `ActivityLogEntry`. Private setters, entities guard their own rules. | nothing |
| **Application** | One service per area, validators, DTOs, and an interface for everything external. | Domain |
| **Infrastructure** | The implementations of those interfaces. | Application |
| **Api** | Thin controllers and `Program.cs`, which wires it all together. | Application |

The Application project is organised by feature, with one type per file:

```text
Application/
  Abstractions/     what the application needs from outside: repositories, email, storage, the clock
  Exceptions/       the expected failures: NotFound, Conflict, Forbidden, Unauthorized, BadRequest, Validation
  Features/
    Tasks/          TaskService, TaskErrors
      Interfaces/   ITaskService
      Models/       CreateTaskRequest, UpdateTaskRequest, TaskDto
      Validators/   FluentValidation validators, one per request
    Auth/  Users/  Activity/      same shape
```

Interfaces are never in the same file as the class that implements them. The implementations are in
the feature folder (`TaskService`) or in Infrastructure (`TaskRepository`).

The interfaces Application defines, and what implements them:

| Interface | Implementation |
|---|---|
| `ITaskRepository`, `IUserRepository`, `IActivityLogRepository`, `IUnitOfWork` | EF Core |
| `IPasswordHasher` | PBKDF2 (ASP.NET Core Identity hasher) |
| `IJwtTokenGenerator`, `ISecureTokenGenerator` | HMAC-SHA256 JWT; random token + SHA-256 |
| `IAccountEmailSender` | SMTP through MailKit |
| `IFileStorage` | `S3FileStorage` or `AzureBlobFileStorage` |
| `ICurrentUser`, `IRequestContext` | Read from the HTTP request, in the Api project |

## A request, start to finish

Updating a task:

```mermaid
sequenceDiagram
    actor U as User
    participant A as Angular app
    participant C as TasksController
    participant S as TaskService
    participant D as AppDbContext
    participant DB as PostgreSQL

    U->>A: edits a task, clicks Save
    A->>C: PUT /api/tasks/{id} + token
    Note over C: token valid?<br/>account still exists?
    C->>S: UpdateAsync(id, request)
    S->>S: validate
    S->>DB: load the task
    S->>S: is it the caller's? if not, "not found"
    S->>D: SaveChangesAsync()
    Note over D: stamps modified_at / modified_by<br/>adds an activity log row
    D->>DB: one transaction
    S-->>C: TaskDto, or throws
    C-->>A: 200 + JSON
```

- **A failed use case throws.** The service throws one of the exceptions in `Application/Exceptions`,
  and `GlobalExceptionHandler` in the Api turns it into the response. Controllers only describe the
  successful path.
- **Validation is FluentValidation**, one validator per request, run by the service before anything
  else. A failure becomes a `ValidationException` with the messages grouped by field.
- **Ownership is a business rule**, checked in the service. Someone else's task is reported as 404,
  not 403, so ids cannot be probed.

| Exception | Status | Example |
|---|---|---|
| `ValidationException` | 400, with messages per field | Empty title, weak password |
| `BadRequestException` | 400 | A request that cannot be processed as sent |
| `UnauthorizedException` | 401 | Wrong email or password |
| `ForbiddenException` | 403 | Email not confirmed yet, not an administrator |
| `NotFoundException` | 404 | No such task, or not yours |
| `ConflictException` | 409 | Email already registered, deleting your own account |
| a database unique or concurrency failure | 409 | Two requests racing for the same email or the same row |
| anything else | 500, logged, no details sent | A bug |

Every response also carries a stable `code` (`task.not_found`, `auth.email_not_confirmed`), which is
what the web app reacts to.

## Accounts: sign-up, confirmation, forgotten passwords

A new account cannot sign in until the owner of the mailbox opens the link.

```mermaid
sequenceDiagram
    actor U as Visitor
    participant A as Angular app
    participant API as API
    participant M as Mail server

    U->>A: registers
    A->>API: POST /auth/register
    API->>M: email with a confirmation link
    API-->>A: 201, no token
    U->>A: tries to sign in
    API-->>A: 403 email not confirmed
    U->>A: opens the link
    A->>API: POST /auth/confirm-email
    U->>A: signs in
    API-->>A: 200 + token
```

A forgotten password works the same way: `POST /auth/forgot-password` emails a link, the page asks
for the new password, `POST /auth/reset-password` sets it.

| | Confirmation link | Reset link |
|---|---|---|
| Valid for | 24 hours | 1 hour |
| Works | until used | once |
| Stored as | SHA-256 hash only | SHA-256 hash only |
| A new one | cancels the old | cancels the old |

- Neither endpoint says whether an email has an account.
- Using a reset link also confirms the email, since it proves the person can read that mailbox.
- Emails go out after the user is saved. If sending fails the account still exists and the user can
  ask again.
- Sign-in is two steps in the UI (email, then password). The first step asks the server nothing.

## Profile photos and the storage factory

Use cases know one interface, `IFileStorage`. A factory picks the cloud from configuration.
Amazon S3 is the default.

```mermaid
classDiagram
    class IFileStorage {
        <<interface>>
        UploadAsync(key, content, contentType)
        OpenReadAsync(key)
        DeleteAsync(key)
    }
    class IFileStorageFactory {
        <<interface>>
        Create() IFileStorage
    }
    class FileStorageFactory
    class S3FileStorage
    class AzureBlobFileStorage
    class UserPhotoService

    IFileStorage <|.. S3FileStorage
    IFileStorage <|.. AzureBlobFileStorage
    IFileStorageFactory <|.. FileStorageFactory
    FileStorageFactory ..> S3FileStorage : creates
    FileStorageFactory ..> AzureBlobFileStorage : creates
    UserPhotoService --> IFileStorage : uses
```

```csharp
public IFileStorage Create(StorageProvider provider) => provider switch
{
    StorageProvider.Aws => CreateS3Storage(_options.Aws),
    StorageProvider.Azure => CreateAzureBlobStorage(_options.Azure),
    _ => throw new NotSupportedException($"Storage provider '{provider}' is not supported.")
};
```

A third provider is one new class and one line here.

- The image type is read from the file's first bytes, not from its name or the browser's claim.
  JPEG, PNG and WebP up to 2 MB.
- The bucket stays private. The API serves the photos.
- Every upload gets a new key, so a photo URL can be cached forever.
- The login page shows the photo of the last person who signed in on that browser. It never looks a
  photo up by email.

## Audit fields and the activity log

Both are written in one place, `AppDbContext.SaveChangesAsync`. No use case has to remember them.

```mermaid
flowchart TB
    save["any use case calls SaveChangesAsync()"]
    tracker{"EF change tracker:<br/>new, changed, deleted?"}
    audit["stamp created / modified<br/>at and by"]
    log["add an activity_log row"]
    commit[("one transaction")]

    save --> tracker
    tracker --> audit --> commit
    tracker --> log --> commit
```

- **Audit fields.** `users` and `tasks` carry `created_at`, `created_by`, `modified_at`,
  `modified_by`. A record only counts as modified when a value really changed.
- **Activity log.** One row per created, updated or deleted record, plus sign-ins: who, what, which
  fields (names only, never values), and from where (IP, country, browser, device).

More in [ACTIVITY_LOG.md](ACTIVITY_LOG.md), including how to reuse it in another app.

## Database

```mermaid
erDiagram
    users ||--o{ tasks : owns
    users {
        uuid id PK
        string email UK
        string full_name
        string password_hash
        string role
        timestamp email_confirmed_at
        string email_confirmation_token_hash
        string password_reset_token_hash
        string photo_key
        timestamp created_at
        uuid created_by
        timestamp modified_at
        uuid modified_by
    }
    tasks {
        uuid id PK
        uuid owner_id FK
        string title
        string description
        string status
        date due_date
        timestamp created_at
        uuid created_by
        timestamp modified_at
        uuid modified_by
    }
    activity_log {
        uuid id PK
        timestamp occurred_at
        string action
        string entity_type
        uuid entity_id
        string summary
        string changes
        uuid actor_id
        string actor_name
        string ip_address
        string country_code
        string browser
        string operating_system
        string device_type
    }
```

Deleting a user deletes their tasks. `activity_log` has no foreign keys on purpose, so it survives
the deletion of what it describes. The schema comes from EF Core migrations.

## API

Errors are `application/problem+json` with a `code`. The full reference is at `/scalar` when the API
runs.

**Public**

| Method | Route | Does |
|---|---|---|
| POST | `/api/auth/register` | Create an account, email the confirmation link |
| POST | `/api/auth/confirm-email` | Confirm the email |
| POST | `/api/auth/resend-confirmation` | Send the confirmation link again |
| POST | `/api/auth/login` | Get an access token |
| POST | `/api/auth/forgot-password` | Email a reset link |
| POST | `/api/auth/reset-password` | Set a new password |
| GET | `/api/users/{id}/photo` | The photo image |
| GET | `/api/status` | Health check |

**Signed in**

| Method | Route | Does |
|---|---|---|
| GET, PUT | `/api/users/me` | Read or rename your account |
| PUT, DELETE | `/api/users/{id}/photo` | Upload or remove a photo |
| GET, POST | `/api/tasks` | List (optional `?status=`) or create |
| GET, PUT, DELETE | `/api/tasks/{id}` | One of your tasks |

**Administrators**

| Method | Route | Does |
|---|---|---|
| GET, POST | `/api/users` | List or create users |
| GET, PUT, DELETE | `/api/users/{id}` | One user |
| GET | `/api/activity-log` | The activity log, paged, with filters |

## Frontend

```mermaid
flowchart TB
    login["/login · /register<br/>/forgot-password · /reset-password<br/>/confirm-email"]
    shell["shell with side menu"]
    tasks["/tasks"]
    profile["/profile"]
    users["/users (admin)"]
    activity["/activity (admin)"]
    auth["AuthService<br/>session in a signal"]
    stores["TasksStore, UsersStore"]
    gateways["TasksApi, UsersApi, ActivityApi"]
    interceptor["auth interceptor<br/>adds the token, handles 401"]
    apiBox[("API")]

    login --> auth
    shell --> tasks & profile & users & activity
    tasks & users --> stores --> gateways
    profile & activity --> gateways
    auth --> interceptor
    gateways --> interceptor --> apiBox
```

- Standalone components, signals, no zone.js, `OnPush`, lazy routes.
- Pages never call `HttpClient`. They use a store or a small API gateway.
- Guards only tidy the UI. The API checks every request itself.
- Bootstrap for CSS only. Dialogs are native `<dialog>`, the menu is a signal plus CSS.
- **Responsive.** The side menu is fixed from 992 px up and a drawer below. Lists are grids on wide
  screens and cards on phones, from the same markup. Checked from 360 to 2560 px wide.

## Testing

| Layer | How |
|---|---|
| Domain | Unit tests on the entities |
| Application | Use cases with the interfaces mocked |
| Infrastructure | Repositories, audit stamps and the activity log on SQLite in memory, so real SQL and constraints run |
| Api | Controllers alone, plus HTTP tests of the whole pipeline with the database, mail and storage faked |
| Frontend | Services, guards, stores and every page (Vitest) |

I also ran everything by hand against PostgreSQL, a real SMTP inbox and S3, and walked every screen
in the browser at phone, tablet and desktop sizes.

## Security

- Passwords: salted PBKDF2. Login gives the same error for an unknown email and a wrong password.
- On every request the account behind the token is looked up again. A deleted account is refused at
  once, and the role comes from the database, so removing admin rights applies on the next request.
- Administrators cannot delete themselves or change their own role, so one always remains.
- Confirmation and reset tokens are stored hashed, expire, and work once.
- Uploads are identified by content, size-limited, and stored under server-generated keys.
- `X-Forwarded-For` is only believed from proxies listed in the configuration.
- The activity log holds field names, never values.

## Trade-offs

- **Plain services, no MediatR.** For this many use cases the extra layer costs more than it gives.
- **Validation twice.** Validators give friendly messages. Entities still guard their own rules.
- **Repositories on top of EF Core.** Keeps EF out of the business logic and makes it testable
  without a database.
- **Time is injected**, so date rules, token expiry and audit stamps are deterministic in tests.
- **Due dates and time zones.** The server is in UTC and does not know the user's zone, so the "not
  in the past" rule allows one day of slack and the date picker limits to the user's local today.
- **SQLite for data tests.** No Docker needed, but PostgreSQL-specific behaviour is not covered.
- **Token in `localStorage`.** Fine for a demo. For production I would use an HttpOnly cookie.

## What I would do next

- Send emails from a background queue with retries.
- Rate limiting and lockout on sign-in and forgot-password.
- Sign out other sessions when a password is reset.
- Run the data tests against real PostgreSQL with Testcontainers.
- Pagination on the task and user lists.
- A retention policy for the activity log, which holds IP addresses.
- A CI pipeline that builds and runs both test suites.
