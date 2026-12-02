# Punchlist

A small task manager I built for the .NET technical exercise. A punch list is the list of what is
still open before a job gets signed off, which is pretty much what a task list is.

- **API**: .NET 11, ASP.NET Core, EF Core, PostgreSQL, Clean Architecture
- **Web app**: Angular 22, Bootstrap 5
- **Tests**: 409 on the backend (xUnit), 269 on the frontend (Vitest)

What it does:

- Sign up, confirm your email, sign in, and reset a forgotten password by email
- Create, edit, complete, filter and delete your own tasks
- Upload a profile photo (stored in S3 or Azure Blob Storage)
- Administrators manage users and can read an activity log: who did what, when, and from which
  address, country, browser and device
- Works from a phone up to a wide monitor

How it is put together is in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md), with diagrams.
The activity log, and how to reuse it in another app, is in [docs/ACTIVITY_LOG.md](docs/ACTIVITY_LOG.md).
The write-up for the "Generative AI tools" part of the exercise is in [docs/GENAI.md](docs/GENAI.md).

## User story

> As a registered user, I want to sign in and manage my own tasks (title, description, status, due
> date), so I can keep track of my work knowing nobody else can see or change it.

> As an administrator, I want to add, edit and remove users, and I want every new account to confirm
> its email before it can sign in, so only real, reachable people use the system.

## Run it locally

### What you need

| Tool | Version | Check with |
|---|---|---|
| .NET SDK | 11 | `dotnet --version` |
| Node.js | 24.15 or newer | `node --version` |
| Docker Desktop | any recent | `docker --version` |

If you use nvm, `nvm install 24.22.3` and `nvm use 24.22.3` gets you the Node version in `.nvmrc`.

### 1. Start the database, mail inbox and file storage

```bash
cd api
docker compose up -d
```

This starts three containers. Nothing else needs configuring, the API's development settings already
point at them.

| Container | What it is | Where |
|---|---|---|
| PostgreSQL 18 | the database | `localhost:5432` |
| Mailpit | catches the emails the API sends | inbox at <http://localhost:8025> |
| LocalStack | a local stand-in for Amazon S3 | `localhost:4566` |

### 2. Start the API

```bash
cd api
dotnet run --project src/TaskManager.Api
```

The first run creates the tables, adds a demo user with a few tasks, and creates the photo bucket.
The API listens on <http://localhost:5191>. There is a browsable API reference at
<http://localhost:5191/scalar>.

### 3. Start the web app

In a second terminal:

```bash
cd app
npm install
npm start
```

Open <http://localhost:4200>.

### 4. Sign in

| Email | Password | Role |
|---|---|---|
| `demo@taskmanager.dev` | `Demo123!` | Administrator |

Or just press **Use demo account** on the login page.

To see the email confirmation: register a new account, open the inbox at <http://localhost:8025>,
click **Confirm email** in the message, then sign in with the new account.

Forgot a password? Use **Forgot password?** on the login page. The reset email lands in the same
inbox.

### Stopping and resetting

- Stop the API and the web app with `Ctrl+C`.
- `docker compose down` stops the containers and keeps the data.
- `docker compose down -v` also deletes the data, so the next start is a clean database.

### If something does not work

| Problem | Likely cause |
|---|---|
| The API stops at start-up with a database error | Docker is not running, or the containers are not up yet. Run `docker ps` and check that `taskmanager-postgres` says *healthy*. |
| `port is already allocated` from Docker | Something else uses 5432, 8025, 1025 or 4566. Stop it, or change the port on the left side in `api/docker-compose.yml` (and in `appsettings.Development.json` for the database). |
| `npm start` complains about the Node version | Angular 22 needs Node 24.15 or newer. |
| The app says it cannot reach the server | The API is not running, or not on port 5191. |
| Photo upload fails | The LocalStack container is not running. Everything else works without it. |
| No confirmation email arrives | Look in the Mailpit inbox, not your real one. In development nothing is sent to the outside. |

## Run the tests

```bash
cd api
dotnet test

cd ../app
npm test -- --watch=false
```

The tests do not need Docker. The backend tests use an in-memory SQLite database and fake versions
of the mail server and the file storage.

## Project layout

```
api/
  src/
    TaskManager.Domain          entities and their rules, no dependencies
    TaskManager.Application     use cases, validation, interfaces for everything external
    TaskManager.Infrastructure  EF Core, email, S3 / Azure storage, JWT, password hashing
    TaskManager.Api             controllers and start-up
  tests/                        one test project per layer
  docker-compose.yml
app/
  src/app/
    core/                       auth, API error handling, shared models
    features/                   auth, tasks, users, activity, profile
    shared/                     reusable UI pieces
    layout/                     the side menu and page frame
docs/
  ARCHITECTURE.md               diagrams and design notes
  ACTIVITY_LOG.md               the activity log and how to reuse it
  GENAI.md                      the generative AI section of the exercise
```

## Settings you might want to change

Everything lives in `api/src/TaskManager.Api/appsettings.Development.json`, and any value can be
overridden with an environment variable (`Section__Key`).

**Use Azure Blob Storage instead of S3**

```bash
docker compose --profile azure up -d      # adds the Azurite emulator
```

Then start the API with `Storage__Provider=Azure`. S3 is the default.

**Send real email instead of using the local inbox**

The API speaks plain SMTP, so any provider works. For example with SendGrid:

```powershell
dotnet user-secrets set "Email:Password" "<api key>" --project src/TaskManager.Api
$env:Email__Host = "smtp.sendgrid.net"; $env:Email__Port = "587"; $env:Email__UseTls = "true"
$env:Email__Username = "apikey"; $env:Email__FromAddress = "<a verified sender>"
```

**Run behind a proxy, or show countries in the activity log**

Locally the log shows "Local network", because every request comes from your own machine. Behind a
proxy, list it under `ClientInfo:KnownProxies` so the visitor's real address is recorded, and set
`ClientInfo:CountryHeader` (for a CDN) or `GeoIp:DatabasePath` (for a MaxMind database file) to get
countries and flags. Details in [docs/ACTIVITY_LOG.md](docs/ACTIVITY_LOG.md).

**Secrets**

The passwords and keys in the development settings and in `docker-compose.yml` only work against the
local containers. They are there so the project runs straight after cloning. A real deployment has to
supply its own through environment variables or a secret store, and the API refuses to start without
a JWT signing key of at least 32 characters.
