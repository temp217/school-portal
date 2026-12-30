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
5. Log in as the teacher to add pupils (one at a time or from Excel) and invite parents.

## What every answer looks like

Check `status` first. Then read `data`, or show `message`. The HTTP code is still correct too, such as
401 when the login has ended.

```json
{ "status": true, "message": "Success", "data": { "name": "Hope School" } }
{ "status": false, "message": "Some fields are wrong. Correct them and try again.", "data": null, "errors": { "Phone": ["..."] } }
```

`errors` is only there when fields are wrong. Files (photos and the Excel templates) are sent as they are.
Endpoints return only their data. `Shared/Responses` adds the rest, for Swagger too.

## When somebody forgets their password

The person who resets it gets a temporary password, such as `HopeSchool30122026` (the school and today's date),
and passes it on. It works for 24 hours. At login the person must choose their own before anything else opens.

- **A parent:** the class teacher, on the pupil's page.
- **Staff:** the proprietor, on the Staff page.
- **A proprietor, or somebody who belongs to two schools:** only you, on the server. Be sure who is asking first:

  ```bash
  dotnet run --project src/SchoolPortal.Api -- reset-password --phone +2348012345678
  ```

Anybody who knows the school can work out what a temporary password looks like, so reset one only when the
person asks, and tell them to log in soon. Every reset is on the History page.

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
| `Modules/*/Models.cs` | The 29 tables, as C# classes |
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
| Platform owner | Create a school and reset a proprietor's password, with the commands above |
| Proprietor | Staff and their passwords, the report card template, terms, classes and their teachers, logo and colours. Sees pupils and results, but cannot change them |
| Head | Terms, subjects, the subjects of each class, grades and the test/exam split, classes and their teachers, moving pupils and moving classes up, marking them as left, notices. Comments on, approves, reopens and shows results |
| Office | See all pupils and classes, scan at the gate, send notices |
| Gate | Scan pupils in and out |
| Class teacher | Everything for their own class this term: picking and adding pupils, parents and their passwords, photos, register, scores, results, comments and behaviour. Shows each test, and the approved results, to parents |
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

Tests count for 40 and the exam for 60, unless the head changes it with `PUT /school/grading`. All of a
child's tests in a subject are added up and scaled to the test part. A test the child has no score for is left out, and does not count as zero. Grades: A from 70,
B from 60, C from 50, D from 45, E from 40, and F below. The head can change these too.

- The split cannot change once the current term has exam scores, because they were given out of the old number.
- Results that are not approved are worked out again at once. Approved ones do not change. Each result keeps the
  split it was worked out with, so old terms still read correctly.

## Report cards

Each school has one template, an HTML page with blanks such as `{{StudentName}}`. The proprietor downloads our
sample (`Modules/Results/ReportCards/SampleReportCard.html`), changes it and uploads it. Until then the sample is
used. `GET /school/report-template` lists every blank. A wrong blank is refused with the reason.

- `GET /students/{id}/results/{termId}/report` fills it in. The app turns the page into a PDF, so the server needs no
  extra program. Parents get it only after the release. Before that, staff see it marked as a draft.
- The class teacher's exam Excel file has a last sheet, "Comments and behaviour". One upload saves the exam scores,
  the comments and the ratings from 1 to 5. The head's comment is typed in the app.
- The ratings are the same five for every school. They are in `TermBehaviour.Traits`. Changing a name there leaves
  the old ratings under the old name.
- Attendance counts confirmed registers between the first and last day of the term.
- A template cannot run scripts or load anything from outside. The logo is put inside the page. `ReportFiller` adds that rule to
  every page, and escapes everything that people typed. Keep both when changing it.

## Add many pupils from Excel

The class teacher adds pupils one at a time, or all together for their own class:

1. `GET /classes/{id}/student-template` gives the empty file. Admission number, first name and last name are needed.
   Gender and date of birth (day/month/year) can be left empty.
2. `POST /classes/{id}/student-uploads/preview` checks the filled file and shows the problems of each row. Nothing is
   saved. One wrong row stops the whole file.
3. `POST /classes/{id}/student-uploads` with the same file and the `confirmCode` of the preview adds the pupils to
   the class for the current term, each with a card code.

A pupil who is in the school already, with the same number and name, is skipped and not changed. Photos and parents
are added later, on the pupil's page.

## A new school year

Add its first term and make it the current one. The head then opens each class and moves it up: everybody who was
in it in the last term goes to the next class, except those marked as repeating. The last class is marked as
finished with school. Pupils who already have a class stay there, so it is safe to run again. `POST
/students/{id}/return` takes back a pupil who was marked as finished or left by mistake.

## What parents see

Saved test scores are hidden. The class teacher opens one test, in all its subjects, with `POST
/classes/{id}/tests/show`, and parents get the alert then. `/tests/hide` closes it again. The head approves the
term results, and then the class teacher or the head opens them with `/results/release`. Only the head can
reopen them, which hides them too. Results of earlier terms stay open.

## Put it on a server (Render)

The `Dockerfile` builds the API. Render has no .NET of its own, so choose **Docker** as the language of
the web service. Set the health check path to `/health`, and add these environment variables:

| Name | Value |
|---|---|
| `ConnectionStrings__Database` | The address of the database, such as `postgresql://user:password@host/name` |
| `Authentication__Schemes__Bearer__SigningKeys__0__Issuer` | `school-portal` |
| `Authentication__Schemes__Bearer__SigningKeys__0__Value` | A new key from `openssl rand -base64 32`. Not the one on your computer |
| `Cloudinary__CloudName`, `Cloudinary__ApiKey`, `Cloudinary__ApiSecret` | From Cloudinary |
| `Cors__Origins__0` | The address of the web app, such as `https://app.example.com` |
| `Swagger__Enabled` | `true` to open `/swagger` on the live server. Leave it out to hide it |
| `RateLimits__AddressHeader` | `CF-Connecting-IP`, so that each person has their own login limit |

Do not change the signing key later. Everybody would be logged out, and waiting invite codes would stop
working. Leave `ASPNETCORE_ENVIRONMENT` out, so that it is Production.

**Tables.** The API does not change them when it starts. Run `migrate` before the first start, and again
before each version with a new migration. From your computer, use the database's *external* address:

```bash
ConnectionStrings__Database="<external address>" dotnet run --project src/SchoolPortal.Api -- migrate
```

**The first school.** Use the live signing key too, or the invite code will not work on the server:

```bash
ConnectionStrings__Database="<external address>" \
Authentication__Schemes__Bearer__SigningKeys__0__Value="<live key>" \
dotnet run --project src/SchoolPortal.Api -- create-school --name "Hope School" --owner "Ada Obi" --phone +2348012345678
```

**Check the login limit once it is live.** This pretends to be a new person each time. The last answers
must not be 401. If they all are, the header can be faked: remove `RateLimits__AddressHeader`.

```bash
for i in $(seq 1 40); do curl -s -o /dev/null -w '%{http_code} ' https://<your service>/auth/login \
  -H "CF-Connecting-IP: 203.0.113.$i" -H 'Content-Type: application/json' \
  -d "{\"phone\":\"+23480000010$((i + 10))\",\"password\":\"wrong-one\"}"; done
```

Errors are in the service's **Logs** page. Search for `fail:`.

## Before going live

- **Push alerts are off.** In development they are written to the log. Elsewhere they wait in the
  database, and parents read them with `GET /alerts`. To send real ones, set up the app first (see its
  README), then set `Push__Sender=Expo`, and `Push__ExpoAccessToken` if the Expo account asks for one.
  Alerts name the child, and pass through Expo, Google and Apple. Say so to parents. Alerts already
  waiting go out at once when this is turned on. We do not read Expo's delivery receipts yet, so
  "sent" means that Expo took it.
- **SMS and email are not built**, so invite codes and temporary passwords are passed on by hand.
- **Pupil photos are held by Cloudinary**, an outside company. Say so when asking parents for consent.
- **More than one server:** rate limits are counted per server, and the data protection keys that
  photo links use must be shared.
- **Behind another proxy than Render's:** set `RateLimits__AddressHeader` to the header that the proxy
  always sets itself, or everybody shares one rate limit.
- **The web app's address:** browsers may call the API only from addresses in `Cors:Origins`. Development
  allows `http://localhost:8081`. Set the real one, such as `Cors__Origins__0=https://app.example.com`.
- **Swagger** is off on a live server unless `Swagger__Enabled` is `true`. It opens no data without a login,
  but shows every endpoint to anybody. Turn it off when the apps are finished.
