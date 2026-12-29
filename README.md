# School Portal backend

.NET 11, EF Core 11 (code first), PostgreSQL. A modular monolith: one API, split into modules.

## Run it the first time

You need the .NET 11 SDK and Docker Desktop. Run these in the VS Code terminal, in this folder.

1. Choose a password for your local database. It stays on your machine and never goes in git:

   ```bash
   cp .env.example .env    # then edit .env
   dotnet user-secrets set "ConnectionStrings:Database" "Host=localhost;Port=5432;Database=school_portal;Username=portal;Password=<the same password>" --project src/SchoolPortal.Api
   ```

2. Make a key for signing login tokens:

   ```bash
   dotnet user-secrets set "Authentication:Schemes:Bearer:SigningKeys:0:Issuer" "school-portal" --project src/SchoolPortal.Api
   dotnet user-secrets set "Authentication:Schemes:Bearer:SigningKeys:0:Value" "$(openssl rand -base64 32)" --project src/SchoolPortal.Api
   ```

3. Start the database, create the tables and run the API:

   ```bash
   docker compose up -d
   dotnet tool restore
   dotnet ef database update --project src/SchoolPortal.Api
   dotnet run --project src/SchoolPortal.Api
   ```

Then open http://localhost:5080/swagger. http://localhost:5080/health should say
`"database":"connected"`.

If port 5432 is in use, stop the other database first (`docker ps` shows it).

## Try it in Swagger

1. Create a school. This is a command and not an endpoint, so only somebody on the server can do it:

   ```bash
   dotnet run --project src/SchoolPortal.Api -- create-school --name "Hope School" --owner "Ada Obi" --phone +2348012345678
   ```

2. In Swagger, call `POST /auth/accept-invite` with the code it prints, the phone and a new password.
3. Copy `accessToken` from the answer, press **Authorize** and paste it. It lasts 15 minutes. Then
   use `POST /auth/refresh`, or log in again.
4. As the proprietor, add a term and make it current, then add subjects, a class, and invite a
   teacher. When the teacher has accepted, assign them to the class with their user id from
   `GET /staff`.
5. Log in as the teacher to add pupils and invite parents.

## Where things are

| Look in | For |
|---|---|
| `Endpoints.cs` | The list of every endpoint group |
| `Modules/<module>/<feature>` | One feature: its endpoints, requests and responses in separate files |
| `Modules/*/Models.cs` | The 26 tables, as C# classes |
| `Shared/Database/AppDbContext.cs` | The database, and the rule that keeps schools apart |
| `Shared/Database/Configurations` | Unique rules, text lengths, indexes |
| `Shared/Security/Policies.cs` | Who may use an endpoint, such as `ClassTeacher` or `ChildParent` |
| `Shared/Validation` | Checks for requests, such as `[ExistsInSchool<Student>]` |
| `tests/SchoolPortal.Tests` | Tests against a real PostgreSQL |
| `CLAUDE.md` | The project rules and decisions |

## Who can do what

| Person | Can |
|---|---|
| Platform owner | Create a school, with the command above |
| Proprietor | Invite and remove staff, and everything a head does except comment on, approve and release results |
| Head | Terms, subjects, classes, moving pupils. Comments on, approves and releases results |
| Office | See all pupils and classes, scan at the gate, send notices |
| Gate | Scan pupils in and out |
| Class teacher | Everything for their own class: pupils, parents, photos, register, scores, results |
| Subject teacher | Scores for their own subject in that class |
| Parent | See their own children, answer notices |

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
- `Users`, `Devices`, `RefreshTokens` and `Schools` are not filtered, because one person can belong
  to two schools. Endpoints that read them must check access themselves.
- Give every endpoint a policy. `AccessTests` calls every route that has a class or child id, and
  fails if a teacher or parent can reach somebody else's.
- Put `[ExistsInSchool<Student>]` (or another table) on ids in a request. Properties are checked at
  the same time, so a check that reads the database must make its own scope, as this one does.
- A check can pass for two requests at once. Keep the unique index. The API turns it into a 409.
- Return a `union` when an action can end in several ways. A case that is not handled stops the build.
- Deleting a row that other rows use is blocked. Set its status to `Left` or `Removed` instead.

## How results are worked out

Tests count for 40 and the exam for 60. All of a child's tests in a subject are added up and scaled
to 40. A test the child has no score for is left out, and does not count as zero. Grades: A from 70,
B from 60, C from 50, D from 45, E from 40, and F below. Change them in `GradeScale.cs`.

## Before going live

- **Push alerts are fake.** In development they are written to the log. Elsewhere they wait in the
  database, and parents read them with `GET /alerts`. Write a real `IPushSender` and register it.
- **SMS is not built**, so there is no "forgot password". Invite codes are passed on by hand.
- **Photos are in a folder** (`Storage:PhotoFolder`). Use cloud storage by writing another `IPhotoStore`.
- **More than one server:** rate limits are counted per server, and the data protection keys that
  photo links use must be shared.
- **Behind a proxy:** set up forwarded headers, or everybody shares one rate limit.
- Swagger is on in development only.
