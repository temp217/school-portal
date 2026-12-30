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

3. Add your Cloudinary details, where logos and pupil photos are kept. They are on the API Keys page of
   the Cloudinary console. The key needs permission to create and delete files:

   ```bash
   dotnet user-secrets set "Cloudinary:CloudName" "<cloud name>" --project src/SchoolPortal.Api
   dotnet user-secrets set "Cloudinary:ApiKey" "<api key>" --project src/SchoolPortal.Api
   dotnet user-secrets set "Cloudinary:ApiSecret" "<api secret>" --project src/SchoolPortal.Api
   ```

4. Start the database, create the tables and run the API:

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
3. Copy `accessToken` from `data` in the answer, press **Authorize** and paste it. It lasts 15 minutes. Then
   use `POST /auth/refresh`, or log in again.
4. As the proprietor, add a term and make it current, then add a class, and invite the head and
   a teacher. When the teacher has accepted, assign them to the class with their user id from
   `GET /staff`. The head adds the subjects.
5. Log in as the teacher to add pupils and invite parents.

## What every answer looks like

Check `status` first. Then read `data`, or show `message`. The HTTP code is still correct too, such as
401 when the login has ended.

```json
{ "status": true, "message": "Success", "data": { "name": "Hope School" } }
{ "status": false, "message": "Some fields are wrong. Correct them and try again.", "data": null, "errors": { "Phone": ["..."] } }
```

`errors` is only there when fields are wrong. Files (photos and the Excel template) are sent as they are.
Endpoints return only their data. `Shared/Responses` adds the rest, for Swagger too.

## See the errors

In development, every warning and error goes to `src/SchoolPortal.Api/App_Data/errors.log`, with the time, the
address that was called and the reason. The newest is at the bottom. To watch it while you use the app:

```bash
tail -f src/SchoolPortal.Api/App_Data/errors.log
```

It can name people, so git ignores it. Who changed scores, results and parent links is on the History page.

## Logo, colours and files

- The proprietor uses `PUT /school/logo` and `PUT /school/theme`. `GET /school` gives everybody in the
  school `logoUrl` and `theme`, which are empty until set. The apps use the logo as the background too.
- `GET /branding/{joinCode}` needs no login. It gives the login page the school's name, logo and colours,
  and nothing private.
- Each school has one folder in Cloudinary, such as `hope-school-AB12CD`, with the join code at the end
  because two schools can have the same name. It stays the same if the school is renamed.
- Logos are public. Pupil photos are `authenticated` and open only through our own 10-minute links.
- Tests use `FakeFileStore`, so they never touch Cloudinary.

## Where things are

| Look in | For |
|---|---|
| `Endpoints.cs` | The list of every endpoint group |
| `Modules/<module>/<feature>` | One feature: its endpoints, requests and responses in separate files |
| `Modules/*/Models.cs` | The 27 tables, as C# classes |
| `Shared/Database/AppDbContext.cs` | The database, and the rule that keeps schools apart |
| `Shared/Database/Configurations` | Unique rules, text lengths, indexes |
| `Shared/Security/Policies.cs` | Who may use an endpoint, such as `ClassTeacher` or `ChildParent` |
| `Shared/Responses` | The shape of every answer and error |
| `Shared/Files` | Cloudinary, and the folder of each school |
| `Shared/Validation` | Checks for requests, such as `[ExistsInSchool<Student>]` |
| `tests/SchoolPortal.Tests` | Tests against a real PostgreSQL |
| `CLAUDE.md` | The project rules and decisions |

## Who can do what

| Person | Can |
|---|---|
| Platform owner | Create a school, with the command above |
| Proprietor | Staff, terms, classes and their teachers, logo and colours. Sees pupils and results, but cannot change them |
| Head | Terms, subjects, the subjects of each class, classes and their teachers, moving pupils, marking them as left, notices. Comments on, approves and releases results |
| Office | See all pupils and classes, scan at the gate, send notices |
| Gate | Scan pupils in and out |
| Class teacher | Everything for their own class this term: picking and adding pupils, parents, photos, register, scores, results |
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

- **Push alerts are off.** In development they are written to the log. Elsewhere they wait in the
  database, and parents read them with `GET /alerts`. To send real ones, set up the app first (see its
  README), then set `Push__Sender=Expo`, and `Push__ExpoAccessToken` if the Expo account asks for one.
  Alerts name the child, and pass through Expo, Google and Apple. Say so to parents. Alerts already
  waiting go out at once when this is turned on. We do not read Expo's delivery receipts yet, so
  "sent" means that Expo took it.
- **SMS is not built**, so there is no "forgot password". Invite codes are passed on by hand.
- **Pupil photos are held by Cloudinary**, an outside company. Say so when asking parents for consent.
- **More than one server:** rate limits are counted per server, and the data protection keys that
  photo links use must be shared.
- **Behind a proxy:** set up forwarded headers, or everybody shares one rate limit.
- **The web app's address:** browsers may call the API only from addresses in `Cors:Origins`. Development
  allows `http://localhost:8081`. Set the real one, such as `Cors__Origins__0=https://app.example.com`.
- Swagger is on in development only.
