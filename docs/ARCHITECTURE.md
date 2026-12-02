# Architecture

How Punchlist is built and why. The diagrams are Mermaid, GitHub renders them as pictures.

- [The big picture](#the-big-picture)
- [Backend layers](#backend-layers)
- [What happens on a request](#what-happens-on-a-request)
- [Sign-up and email confirmation](#sign-up-and-email-confirmation)
- [Profile photos and the storage factory](#profile-photos-and-the-storage-factory)
- [Audit fields and the activity log](#audit-fields-and-the-activity-log)
- [Database](#database)
- [API endpoints](#api-endpoints)
- [Frontend](#frontend)
- [Testing](#testing)
- [Security](#security)
- [Decisions and trade-offs](#decisions-and-trade-offs)
- [What I would do next](#what-i-would-do-next)

## The big picture

```mermaid
flowchart LR
    user([Browser])

    subgraph app [Angular app]
        pages[Pages and components]
        http[HTTP client + auth interceptor]
    end

    subgraph api [ASP.NET Core API]
        controllers[Controllers]
        usecases[Use cases]
        adapters[Adapters]
    end

    db[(PostgreSQL)]
    mail[SMTP server<br/>Mailpit locally]
    files[File storage<br/>S3 or Azure Blob]

    user --> pages --> http
    http -- JSON over HTTP, JWT --> controllers
    controllers --> usecases --> adapters
    adapters --> db
    adapters --> mail
    adapters --> files
```

The browser only ever talks to the API. The API is the only thing that talks to the database, the
mail server and the file storage.

## Backend layers

The backend follows Clean Architecture. There are four projects and the dependencies only point
inwards: the business rules do not know that HTTP, PostgreSQL, SMTP or AWS exist.

```mermaid
flowchart TB
    api["<b>TaskManager.Api</b><br/>controllers, JWT setup, error mapping<br/><i>composition root</i>"]
    infra["<b>TaskManager.Infrastructure</b><br/>EF Core, repositories, email,<br/>S3 / Azure storage, JWT, hashing"]
    application["<b>TaskManager.Application</b><br/>use cases, validation,<br/>interfaces (ports)"]
    domain["<b>TaskManager.Domain</b><br/>entities and their rules"]

    api --> application
    api -. "registers at start-up" .-> infra
    infra --> application
    application --> domain
```

| Project | What is in it | Depends on |
|---|---|---|
| **Domain** | `User`, `TaskItem`, `ActivityLogEntry`, `AuditableEntity`. Entities have private setters and guard their own rules. | nothing |
| **Application** | One service per area (`AuthService`, `TaskService`, `UserService`, `UserManagementService`, `UserPhotoService`, `ActivityLogService`), FluentValidation validators, DTOs, and the interfaces for everything external. | Domain |
| **Infrastructure** | The implementations of those interfaces. | Application |
| **Api** | Thin controllers. Turns results into HTTP responses. Wires it all together in `Program.cs`. | Application, Infrastructure (for registration only) |

The interfaces the Application layer defines, and who implements them:

```mermaid
flowchart LR
    subgraph application [Application defines]
        r1[ITaskRepository<br/>IUserRepository<br/>IActivityLogRepository<br/>IUnitOfWork]
        r2[IPasswordHasher<br/>IJwtTokenGenerator<br/>IEmailConfirmationTokenGenerator]
        r3[IAccountEmailSender]
        r4[IFileStorage]
        r5[ICurrentUser]
    end

    subgraph infrastructure [Infrastructure implements]
        i1[EF Core repositories<br/>AppDbContext]
        i2[PBKDF2 hasher<br/>JWT generator<br/>random token + SHA-256]
        i3[AccountEmailSender<br/>+ SmtpEmailSender]
        i4[S3FileStorage<br/>AzureBlobFileStorage]
    end

    subgraph apilayer [Api implements]
        i5[CurrentUser<br/>reads the JWT]
    end

    r1 --> i1
    r2 --> i2
    r3 --> i3
    r4 --> i4
    r5 --> i5
```

## What happens on a request

Updating a task, start to finish:

```mermaid
sequenceDiagram
    actor U as User
    participant A as Angular app
    participant C as TasksController
    participant S as TaskService
    participant R as TaskRepository
    participant D as AppDbContext
    participant DB as PostgreSQL

    U->>A: edits a task, clicks Save
    A->>C: PUT /api/tasks/{id} + Bearer token
    Note over C: token checked,<br/>account still exists?,<br/>role read from the database
    C->>S: UpdateAsync(id, request)
    S->>S: validate the request
    S->>R: GetByIdAsync(id)
    R->>DB: SELECT
    S->>S: is it the caller's task?<br/>if not: "not found"
    S->>S: task.UpdateDetails(...)
    S->>D: SaveChangesAsync()
    Note over D: stamps modified_at / modified_by<br/>adds an activity log entry
    D->>DB: UPDATE + INSERT, one transaction
    S-->>C: Result with the task
    C-->>A: 200 + JSON
    A-->>U: card updates, toast
```

Two things worth pointing out:

- **Expected failures are values, not exceptions.** Services return `Result<T>`. "Not found",
  "email taken" and validation errors are normal outcomes, and `ApiController.Problem` maps them to
  status codes in one place. Exceptions are kept for real bugs and handled by one global handler.
- **Ownership is a business rule.** It is checked in the service, not in the controller. A task that
  belongs to someone else is reported as 404 rather than 403, so ids cannot be probed.

## Sign-up and email confirmation

A new account cannot sign in until the owner of the mailbox opens the link.

```mermaid
sequenceDiagram
    actor U as Visitor
    participant A as Angular app
    participant API as API
    participant DB as PostgreSQL
    participant M as Mail server

    U->>A: fills in the register form
    A->>API: POST /api/auth/register
    API->>DB: save user (unconfirmed) + hash of a random token
    API->>M: email with link /confirm-email?userId=..&token=..
    API-->>A: 201, no access token
    A-->>U: "Check your inbox"

    U->>A: tries to sign in anyway
    A->>API: POST /api/auth/login
    API-->>A: 403 auth.email_not_confirmed
    A-->>U: "Confirm your email first" + resend button

    U->>A: opens the link from the email
    A->>API: POST /api/auth/confirm-email
    API->>DB: token matches and not expired: mark confirmed
    API-->>A: 204
    U->>A: signs in
    A->>API: POST /api/auth/login
    API-->>A: 200 + access token
```

- The token is 256 random bits. Only its SHA-256 hash is stored. It lasts 24 hours and asking for a
  new one cancels the old one.
- The same flow covers users created by an administrator, and users whose email an administrator
  changes.
- The email goes out after the user is saved. If the mail server is down the account still exists,
  the failure is logged, and the user can ask for the email again.
- "Email not confirmed" is only answered after the password was checked, and "resend" always answers
  the same, so neither can be used to find out which emails have accounts.

## Profile photos and the storage factory

The use cases know one interface, `IFileStorage`. Which cloud is behind it is decided by a factory
from configuration. Amazon S3 is the default.

```mermaid
classDiagram
    class IFileStorage {
        <<interface>>
        UploadAsync(key, content, contentType)
        OpenReadAsync(key) StoredFile
        DeleteAsync(key)
    }
    class IFileStorageFactory {
        <<interface>>
        Create() IFileStorage
        Create(provider) IFileStorage
    }
    class FileStorageFactory
    class S3FileStorage
    class AzureBlobFileStorage
    class UserPhotoService
    class StorageOptions {
        Provider = Aws
        Aws
        Azure
    }

    IFileStorage <|.. S3FileStorage
    IFileStorage <|.. AzureBlobFileStorage
    IFileStorageFactory <|.. FileStorageFactory
    FileStorageFactory ..> S3FileStorage : creates
    FileStorageFactory ..> AzureBlobFileStorage : creates
    FileStorageFactory --> StorageOptions : reads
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

Adding a third provider is one new class and one line in the factory.

- The image type is read from the **first bytes of the file**. The file name and the content type the
  browser sends are ignored, because both are easy to fake. Only JPEG, PNG and WebP up to 2 MB get
  through.
- The bucket stays private. Photos are served by the API (`GET /api/users/{id}/photo`), so the same
  code works for both providers.
- Every upload gets a new key and the photo URL carries that version, so browsers can cache a photo
  forever and still see a new one immediately.
- The login page shows the photo of the last person who signed in on that browser. It does not look a
  photo up by email, because that would tell anyone which emails have an account.

## Audit fields and the activity log

Both are written in one place: `AppDbContext.SaveChangesAsync`. No use case has to remember them.

```mermaid
flowchart TB
    save["any use case calls SaveChangesAsync()"]
    tracker{"EF Core change tracker:<br/>what is new, changed, deleted?"}
    audit["stamp the record<br/>created_at / created_by<br/>modified_at / modified_by"]
    log["add an activity_log row<br/>who, what, which fields"]
    commit[("one transaction")]

    save --> tracker
    tracker -- "Added / Modified" --> audit
    tracker -- "Added / Modified / Deleted" --> log
    audit --> commit
    log --> commit
```

**Audit fields.** `User` and `TaskItem` inherit `AuditableEntity`. On save, new records get the
"created" stamps and changed records get the "modified" stamps. EF only reports a record as modified
when a value really changed, so saving an untouched record does not fake an edit. The author is the
signed-in user, or empty when nobody is signed in (someone registering).

**Activity log.** The same hook writes a line per created, updated or deleted record: who, what,
which fields changed (names only, never values), and where the request came from (IP address,
country, browser, operating system, device). Which records are followed is configuration
(`TrackedEntities`), so the log itself knows nothing about tasks or users. Sign-ins are the one thing
logged by hand, since they change no record. The log keeps plain ids instead of foreign keys, and
copies the actor's email, so it still reads correctly after the user or the task is deleted.

The details, including how the real address is found behind a proxy and how to reuse the log in
another application, are in [ACTIVITY_LOG.md](ACTIVITY_LOG.md).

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
        timestamp email_confirmation_token_expires_at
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
        string user_agent
    }
```

Deleting a user deletes their tasks. `activity_log` has no foreign keys on purpose.

The schema is created by EF Core migrations, applied automatically when the API starts in
Development.

## API endpoints

Errors come back as `application/problem+json` with a `code`, and validation errors list the fields.

**Public**

| Method | Route | What it does |
|---|---|---|
| POST | `/api/auth/register` | Create an account, email the confirmation link |
| POST | `/api/auth/confirm-email` | Confirm with the `userId` and `token` from the link |
| POST | `/api/auth/resend-confirmation` | Send the link again |
| POST | `/api/auth/login` | Get an access token |
| GET | `/api/users/{id}/photo` | The photo image |
| GET | `/api/status` | Health check |

**Signed in**

| Method | Route | What it does |
|---|---|---|
| GET, PUT | `/api/users/me` | Read or rename your own account |
| PUT, DELETE | `/api/users/{id}/photo` | Upload or remove a photo (your own; anyone's for admins) |
| GET | `/api/tasks?status=Pending` | Your tasks, optional filter |
| GET, PUT, DELETE | `/api/tasks/{id}` | One of your tasks |
| POST | `/api/tasks` | Create a task |

**Administrators only**

| Method | Route | What it does |
|---|---|---|
| GET, POST | `/api/users` | List or create users |
| GET, PUT, DELETE | `/api/users/{id}` | One user |
| GET | `/api/activity-log?page=1&action=Deleted&entityType=User` | The activity log, newest first |

The full reference with request and response shapes is at `/scalar` when the API is running.

## Frontend

```mermaid
flowchart TB
    subgraph routes [Routes]
        direction LR
        login["/login<br/>/register<br/>/confirm-email"]
        shell["shell with side menu"]
    end

    subgraph features [Feature pages]
        direction LR
        tasks["/tasks"]
        profile["/profile"]
        users["/users<br/><i>admin</i>"]
        activity["/activity<br/><i>admin</i>"]
    end

    subgraph state [State and data]
        direction LR
        auth["AuthService<br/>session in a signal"]
        stores["TasksStore, UsersStore<br/>signal stores"]
        gateways["TasksApi, UsersApi, ActivityApi<br/>thin HTTP gateways"]
    end

    interceptor["auth interceptor<br/>adds the token, handles 401"]
    apiBox[("API")]

    login --> auth
    shell --> tasks & profile & users & activity
    tasks & users --> stores
    profile & activity --> gateways
    stores --> gateways
    auth --> interceptor
    gateways --> interceptor --> apiBox
```

- Standalone components, signals, no zone.js, `OnPush` everywhere, lazy-loaded routes.
- Pages do not call `HttpClient`. They use a store (for lists that change) or a small API gateway.
- Guards keep signed-out users on the login pages and regular users out of the admin pages. That is
  only for tidiness, the API checks every request itself.
- Bootstrap is used for its CSS only. Dialogs are native `<dialog>` elements and the menu is a signal
  plus CSS, so no Bootstrap JavaScript is shipped.
- **Responsive**: the side menu is fixed from 992 px up (and can collapse to icons) and becomes a
  drawer below that. The user list is a grid on wide screens and cards on phones, from the same
  markup. Checked from 360 px to 2560 px wide.

## Testing

| Layer | How it is tested |
|---|---|
| Domain | Plain unit tests on the entities |
| Application | Use cases with the interfaces mocked (NSubstitute) |
| Infrastructure | Repositories, audit stamping and the activity log against SQLite in memory, so real SQL, constraints and indexes run. The S3 adapter against a mocked AWS client. |
| Api | Controllers alone, plus end-to-end HTTP tests with `WebApplicationFactory`: the real pipeline with the database, mail server and storage swapped for in-process fakes |
| Frontend | Services, guards, the interceptor, stores and every page (Vitest + jsdom) |

I also ran the whole thing by hand against PostgreSQL, a real SMTP server and both storage emulators,
and walked every screen in the browser at phone, tablet and desktop sizes.

## Security

- Passwords are hashed with salted PBKDF2 (the ASP.NET Core Identity hasher).
- Login gives the same error for an unknown email and a wrong password.
- JWTs are signed with HMAC-SHA256. On every request the account behind the token is looked up again:
  a deleted account is refused straight away, and the role comes from the database, not the token, so
  removing someone's admin rights takes effect on their next request.
- Administrators cannot delete themselves or change their own role, so there is always one left.
- Uploads are identified by content, limited in size, stored under server-generated keys and served
  with `nosniff`.
- The activity log never contains field values.

## Decisions and trade-offs

- **Plain services instead of MediatR/CQRS.** For this number of use cases the extra layer would cost
  more than it gives. One service method is one use case.
- **Validation in two places.** Validators give friendly per-field messages. The entities still guard
  their own rules, so nothing can put them in a bad state by skipping validation.
- **Repositories and a unit of work on top of EF Core.** The Application layer depends on small
  interfaces, which keeps EF types out of the business logic and makes it testable without a database.
- **Time is injected** (`IDateTimeProvider`), so due-date rules, token expiry and audit stamps are
  deterministic in tests.
- **Due dates and time zones.** The server works in UTC and does not know the user's time zone. A
  strict "not in the past" check would reject someone in the Americas picking today in the evening,
  so the rule allows one day of slack and the date picker limits to the user's local today.
- **SQLite for data tests.** No Docker needed and constraints really run. The cost is that
  PostgreSQL-specific behaviour is not covered by the suite.
- **Token in `localStorage`.** Simple, and fine for a demo. For production I would move to an
  HttpOnly cookie or a small backend-for-frontend.

## What I would do next

- Send emails from a background queue with retries instead of inside the request.
- Password reset, lockout after failed sign-ins, rate limiting on the public endpoints.
- Run the data tests against real PostgreSQL with Testcontainers.
- Pagination on the task and user lists.
- A retention policy for the activity log, which now holds IP addresses.
- A CI pipeline that builds and runs both test suites.
