# School Portal backend

.NET 11, EF Core 11 (code first), PostgreSQL. A modular monolith: one API, split into modules.

## Run it the first time

You need the .NET 11 SDK and Docker Desktop. Run these in the VS Code terminal, in this folder:

First choose a password for your local database. It stays on your machine and never goes in git:

```bash
cp .env.example .env    # then edit .env
dotnet user-secrets set "ConnectionStrings:Database" "Host=localhost;Port=5432;Database=school_portal;Username=portal;Password=<the same password>" --project src/SchoolPortal.Api
```

Then:

```bash
docker compose up -d
dotnet tool restore
dotnet build
dotnet ef database update --project src/SchoolPortal.Api
dotnet run --project src/SchoolPortal.Api
```

Then open http://localhost:5080/health. It should say `"database":"connected"`.

If port 5432 is in use, stop the other database first (`docker ps` shows it).

No Docker? Install PostgreSQL 15 or newer, then use its details in the
`dotnet user-secrets set` command above.

## Where things are

| Look in | For |
|---|---|
| `Modules/*/Models.cs` | The 24 tables, as C# classes |
| `Shared/Database/AppDbContext.cs` | The database, and the rule that keeps schools apart |
| `Shared/Database/Configurations` | Unique rules, text lengths, indexes |
| `Shared/Security/CurrentSchool.cs` | Which school the logged-in person is in |
| `Shared/Validation/ExistsInSchoolAttribute.cs` | The check that an id in a request belongs to the current school |
| `Modules/Students/AddParent.cs` | The first endpoint. Copy its shape for the next ones |
| `tests/SchoolPortal.Tests` | Tests against a real PostgreSQL |
| `CLAUDE.md` | The project rules and the seven build phases |

## Run the tests

Docker must be running. The tests start their own PostgreSQL and remove it afterwards, so they never
touch your data.

```bash
dotnet test
```

## Change a table

Edit the class in `Models.cs`, then:

```bash
dotnet ef migrations add DescribeTheChange --project src/SchoolPortal.Api
dotnet ef database update --project src/SchoolPortal.Api
```

Never edit a migration that has already run on a live database. Add a new one.

## Rules to know

- Every query on school data is filtered to the current school. With no login, it returns nothing.
- Saving a row that belongs to another school throws an error.
- That check covers the row itself, not the ids inside it. Endpoints must load a pupil, class or
  parent through `AppDbContext` before linking to it.
- `Users`, `Devices` and `Schools` are not filtered, because one person can belong to two schools.
  Endpoints that read them must check access themselves.
- Deleting a row that other rows use is blocked. Set its status to `Left` or `Removed` instead.

## Adding an endpoint

- Put `[ExistsInSchool<Student>]` (or another table) on every id in the request. It runs before the
  endpoint starts, and a bad id gets a 400.
- ASP.NET Core checks properties at the same time. An async attribute that reads the database must
  make its own scope, as `ExistsInSchoolAttribute` does, or two checks will share one `DbContext`.
- Always add `RequireAuthorization`. It runs before the checks, so strangers cannot use them to
  look up phone numbers.
- A check can pass for two requests at once. Keep the unique index, and handle the save failing.
- Return a `union` when an action can end in several ways. A case that is not handled stops the build.

## Try it without a login

There is no login yet, so make a token by hand. The user must be an active `Teacher` in
`SchoolMembers` for that school, and the child's class teacher this term (a `ClassTeachers` row with
no subject):

```bash
dotnet user-jwts create --project src/SchoolPortal.Api --name <user id> --claim school_id=<school id>
```

Then use the token in `SchoolPortal.http`.

## Not built yet

Logins, sending invites and all endpoints except `/health` and `POST /parents`.
