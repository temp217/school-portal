# School Portal backend

An app that tells parents when their child arrives at school, and sends attendance, notices, test
scores and term results. See README.md for how to run it and where things are.

## Stack

.NET 11, C# 15, minimal APIs, EF Core 11 code first, PostgreSQL. Modular monolith: one API, with one
folder per feature inside its module, such as `Modules/Results/UploadScores`. No microservices, no
MediatR, no generic repositories. The clients will be a React Native (Expo) app and a React web
dashboard.

## Rules

1. Every school's data stays apart. Use the SchoolId query filter in AppDbContext. Never call
   `IgnoreQueryFilters` unless you explain why and the owner agrees.
2. Take the school from the login token, never from the URL or the request body.
3. A role is not enough. A parent can only see a child linked to them in StudentParents. A teacher
   can only act on classes and subjects in ClassTeachers.
4. Load a pupil, class or parent through AppDbContext before linking to it, so an id from another
   school is rejected.
5. Return DTOs, never EF entities. Never return PasswordHash, CodeHash or FileKey.
6. Save an Alert in the same transaction as the event that caused it. Send it later in a background
   job, with retries.
7. Write an AuditLog row for changes to scores, results and parent links.
8. Keep secrets in user-secrets or environment variables, never in git.
9. Use DateTimeOffset in UTC. A school day is a date in Africa/Lagos.
10. Never edit a migration that has already been applied. Add a new one.

## Way of working

- Do one phase at a time. Before each phase, give a short plan and ask any questions. Wait for a yes.
- Every phase needs tests, including these: a parent cannot open another child's record, a teacher
  cannot change another class, and nobody can reach another school's data.
- Check current official docs before using a package or a .NET 11 API you are not sure of.
- At the end of each phase, run the build and all tests, show the real results, update README.md,
  and say what to check by hand. Then stop.
- Say plainly if something fails or is untested.

## Phases

1. **Setup:** restore, build, fix errors, create the InitialCreate migration, show the SQL, apply it,
   and prove `/health` says "connected". Add a test project that runs against real PostgreSQL with
   Testcontainers.
2. **Logins and invites:** phone and password login, short-lived access tokens, refresh tokens, and
   rate limits on login and invite codes. A person in two schools picks one after login. The platform
   owner creates a school and its proprietor. The proprietor adds the head, teachers, office and gate
   staff. A teacher adds pupils and parents for their own class. Invites are one-use and expire.
3. **Pupils:** classes, terms, subjects, enrolments, parent links and photos. Photos go in private
   storage and are opened with short-lived links. Parents see only their own child's photos.
4. **Attendance:** gate scan in and out, the daily register, and arrival, departure and absence
   alerts. An absence alert goes out only after the teacher confirms the register.
5. **Test scores:** one Excel file per class, with one sheet per subject. The sheet name is the
   subject name. Columns are Name, Score, Comment. First return a preview showing unknown sheets,
   unknown or repeated names, missing scores and scores above the maximum. Save only after the
   teacher confirms. Parents see a test, and get one alert per child covering all subjects, only when
   the class teacher shows it. Also add a template
   download with the subjects and pupil names filled in. Use ClosedXML.
6. **Term results:** calculate totals, averages and grades, then the head approves, and the
   class teacher or the head releases. Parents see nothing before release.
7. **Notices**, yes/no replies, push alerts and SMS backup. Put SMS and push behind interfaces, with
   a fake sender for development. Do not send real messages.

## Decisions by the owner

- Only teachers add parents. The office cannot.
- The class teacher takes the pupil photos. Parents can only view them.
- A teacher works in one school only. The same name in two schools means two different people.
- A parent is linked to the child only after accepting the invite, which can be edited one time.
- SMS is not used yet. Invite codes are shown once to the person who invites, who passes them on.
- The proprietor adds staff, terms and classes, and sets the logo and colours. They may look at pupils,
  registers, scores and results, but not change them. Subjects, moving pupils and marking them as left are for
  the head. Notices are for the head, the office and class teachers.
- Teachers are given to a class for one term. A new term copies them from the term before it.
- The head chooses the subjects of each class. A class with none chosen does every subject. Excel templates
  have one sheet for each subject of the class, for tests and for the exam. The exam template also shows the test
  scores so far, only to look at.
- In a new term the class teacher picks pupils who have no class yet. Only the head moves one from another class.
- In a new school year the head moves each class up, one class at a time, and marks who repeats.
- Each school has one set of grades and one test/exam split. Only the head changes them. The usual ones are A to F
  and 40/60. Approved results never change.
- Each school has its own report card, an HTML template that only the proprietor uploads. The app fills it in and
  makes the PDF. The class teacher gives comments and behaviour ratings in the exam Excel file, on the last sheet.
- A forgotten password is reset by the class teacher (parents) or the proprietor (staff). The temporary password is
  the school's name and the date, works for 24 hours, and must be changed at login. A proprietor, and anybody in two
  schools, is reset only by the platform owner's command. Never add a reset that needs only a phone number.
- `IgnoreQueryFilters` is agreed in two places only: `SessionService.SchoolsOf` and
  `InviteService.Accept`.
- Every JSON answer is `status`, `message`, `data`, with real HTTP codes. `Shared/Responses` adds this, so
  endpoints return only their data.
- `GET /branding/{joinCode}` is open without a login, so the login page can show the school's name, logo
  and colours. It is the one place where the school comes from the URL. Never add private data to it.
- Files go to Cloudinary, in one folder per school. Pupil photos are always `FileAccessLevel.Private`.
- The logo is also the background image. Only the proprietor changes the logo and the five theme colours.
- The owner asked for all seven phases in one go (29 December 2026). Later changes follow the way of
  working above.

## Code layout

One folder per feature inside its module, with separate files: `XEndpoints.cs`, `XRequests.cs`,
`XResponses.cs`, and a service or outcome file when needed. Namespaces stop at the module, such as
`SchoolPortal.Api.Modules.Results`. New endpoints are added in `Endpoints.cs`.
