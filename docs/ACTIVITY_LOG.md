# Activity log

Records who did what, when and from where, and shows it. It is built so it can be lifted into
another application: the backend does not know about tasks or users, and the frontend view does not
know about this app's API.

## What one entry holds

| Field | Example | Notes |
|---|---|---|
| When | `2026-12-02 19:04:11 UTC` | |
| User | `jane@example.com` | Empty when nobody was signed in (someone registering) |
| Action | `Updated` | `Created`, `Updated`, `Deleted`, `SignedIn` |
| Record | `Task` · `Buy paint and brushes` | Kind, id and a readable name |
| Fields changed | `title, status` | Names only, never the values |
| IP address | `203.0.113.24` | The visitor's, not the proxy's (see below) |
| Country | `CR` | Shown with its flag and name |
| Browser | `Safari 17` | |
| Operating system | `iOS 17` | |
| Device | `Mobile` | `Desktop`, `Mobile`, `Tablet`, `Bot`, `Other` |
| User agent | the raw header | Kept so it can be re-read later |

## How an entry gets written

```mermaid
flowchart LR
    req[HTTP request] --> fwd[Forwarded headers<br/>middleware]
    fwd --> ctx[HttpRequestContext<br/>IP, user agent, country]
    ctx --> save[AppDbContext<br/>SaveChangesAsync]
    tracker[EF change tracker<br/>what was added, changed, deleted] --> save
    cfg[ActivityLogTracking<br/>which entities, which fields] --> rec[ActivityRecorder]
    save --> rec
    rec --> row[(activity_log)]
```

Nothing in a use case writes to the log. On every save, `ActivityRecorder` looks at what Entity
Framework is about to write and adds a log row for each tracked record, in the same transaction.
Sign-ins are the exception, because they change no record: `AuthService` adds that one itself.

### The real IP address behind a proxy

Behind a load balancer or reverse proxy, the connection comes from the proxy. The proxy passes the
visitor's address in `X-Forwarded-For`, and ASP.NET Core's forwarded-headers middleware swaps it in.

That header is only believed when it comes from a proxy you list. Otherwise anyone could put any
address they like in the log by sending the header themselves.

```jsonc
"ClientInfo": {
  "KnownProxies":  [ "10.0.0.5" ],        // the proxy's address
  "KnownNetworks": [ "10.0.0.0/8" ],      // or a whole range
  "ForwardLimit":  1                       // how many proxies are chained
}
```

The machine the API runs on is always trusted, which covers a proxy on the same host.

### The country

Two ways, tried in this order:

1. **The proxy says so.** CDNs add a header with the visitor's country. Set its name and it is used:
   `"ClientInfo": { "CountryHeader": "CF-IPCountry" }` (Cloudflare) or `CloudFront-Viewer-Country`.
2. **A local database.** Point `GeoIp:DatabasePath` at a MaxMind country database
   (`GeoLite2-Country.mmdb`, free with a MaxMind account) and the address is looked up there. No
   address is sent to any outside service.

With neither, the country stays empty and the page says "Unknown location". Private and loopback
addresses are never looked up; the page shows "Local network" for them, which is what you see when
running everything on one machine.

### Browser and device

`UserAgentParser` reads the browser, operating system and kind of device out of the `User-Agent`
header. It knows the common browsers and says nothing about the ones it does not recognise. The
header is whatever the client sends, so treat it as a description, not as proof.

## Using it in another application

### Backend (.NET, EF Core)

The pieces, by layer:

| Layer | Files |
|---|---|
| Domain | `ActivityLogEntry`, `ActivityClient`, `ActivityAction` |
| Application | `Features/Activity/` (`ActivityLogService`, `UserAgentParser`, and its `Interfaces/`, `Models/`, `Validators/`) and, in `Abstractions/`, `IRequestContext`, `IIpCountryLookup`, `IActivityLogRepository` |
| Infrastructure | `Activity/` (`ActivityLogTracking`, `ActivityRecorder`, `CountryLookup`), `ActivityLogRepository`, `ActivityLogEntryConfiguration` |
| Api | `HttpRequestContext`, `ActivityLogController`, the forwarded-headers set-up |

To follow your own entities, say which ones and which fields. This is the only place that connects
the log to an application's entities:

```csharp
services.AddSingleton(new ActivityLogTracking()
    .Track<Invoice>(
        "Invoice",                               // what the log calls it
        invoice => invoice.Number,               // what identifies one to a person
        (nameof(Invoice.Status), "status"),      // fields worth mentioning, and how to name them
        (nameof(Invoice.Total), "total")));
```

Fields you leave out are never mentioned, and an update that only touches those is not logged.
This app's own list is in `Infrastructure/Persistence/TrackedEntities.cs`.

Then call the recorder from your `DbContext`, as `AppDbContext` does:

```csharp
public override Task<int> SaveChangesAsync(bool accept, CancellationToken ct = default)
{
    ActivityLog.AddRange(recorder.Describe(ChangeTracker, clock.UtcNow, currentUser, requestContext.Client));
    return base.SaveChangesAsync(accept, ct);
}
```

For events that change no record, add an entry yourself:

```csharp
activityLog.Add(ActivityLogEntry.Create(
    ActivityAction.SignedIn, "User", user.Id, user.Email, changes: null,
    user.Id, user.Email, clock.UtcNow, ActivityClients.Describe(requestContext.Client)));
```

### Frontend (Angular)

Everything is in `app/src/app/shared/activity-log/`. That folder imports nothing from the rest of the
app, so it can be copied as is or moved into an Angular library.

```html
<app-activity-log-view
  [entries]="page.items"
  [totalCount]="page.totalCount"
  [page]="page.page"
  [totalPages]="page.totalPages"
  [loading]="loading"
  [error]="error"
  [filter]="filter"
  [entityTypes]="['Invoice', 'Customer']"
  (filterChange)="reload($event)"
  (pageChange)="goTo($event)"
  (refresh)="reload(filter)"
/>
```

The component only displays. It is handed the records and tells you what the user asked for; your
page does the loading. In this app that is `features/activity/`, about sixty lines.

| Input | What it is |
|---|---|
| `entries` | The records of the current page, or `null` while the first page loads |
| `totalCount`, `page`, `totalPages` | For the counter and the pager |
| `loading`, `error` | Dims the list while loading; shows a message with a retry on error |
| `filter`, `entityTypes` | The current filter, and the record kinds to offer in it |
| `locale` | Language for country names and "5 minutes ago" (default `en`) |
| `flagsUrl` | Folder the flag images are served from (default `flags`) |

What it needs from the host application:

- Bootstrap 5 and Bootstrap Icons loaded globally.
- The flag images served at `flags/<country code>.svg`. This app copies them from the `flag-icons`
  package in `angular.json`.
- Optionally, the CSS variables `--al-surface`, `--al-border`, `--al-muted` and `--al-font-mono` to
  match your theme.

## Privacy

IP addresses and user agents are personal data in many jurisdictions. Before using this with real
users, decide how long entries are kept (there is no automatic clean-up yet), who may read them
(administrators only, here), and say so in your privacy notice.
