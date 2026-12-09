using System.Security.Claims;
using EduLearning.Infrastructure.Catalog;
using EduLearning.Infrastructure.Commerce;
using EduLearning.Domain.Catalog;
using System.Text.Json;
using System.Text.Json.Serialization;
using EduLearning.Application.Catalog;
using EduLearning.Domain.Commerce;
using EduLearning.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduLearning.API.Controllers;

[ApiController, Route("api/v1"), Authorize(Policy = "Student")]
public sealed partial class CommerceAccessController(ApplicationDbContext db, PrivateMediaStorage storage, EduLearning.API.Documents.AcademicPdf academicPdf) : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private async Task<PublishedProduct[]> Products(CancellationToken ct)
    {
        var owner = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var snapshots = await (from right in db.Set<PurchaseEntitlement>()
            join order in db.Set<Order>() on right.Item.OrderId equals order.Id
            join version in db.ProductVersions on right.Item.ProductVersionId equals version.Id
            where order.UserId == owner && right.RevokedAtUtc == null && right.RevokedBy == null
            select new {version.Id, version.SnapshotJson}).Distinct().ToListAsync(ct);
        return snapshots.Select(row => JsonSerializer.Deserialize<PublishedProduct>(row.SnapshotJson, Json)!).ToArray();
    }

    [Authorize(Policy = "Student"), HttpGet("student/products")]
    public async Task<IActionResult> Mine(CancellationToken ct) => Ok(await Products(ct));

    private Guid Owner => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    internal sealed record Classroom(PublishedCourse Course, CourseDraft Draft, Guid EnrollmentId,
        List<LessonProgress> Progress, List<QuizAttempt> Attempts, Dictionary<Guid, MediaFile> Files)
    {
        public bool Allowed { get; set; }
        public CourseLesson[] Lessons => Draft.Topics.SelectMany(t => t.Modules).SelectMany(m => m.Lessons).ToArray();
        public bool Watched(CourseLesson lesson) => lesson.MediaIds.Where(id => Files[id].ContentType.StartsWith("video/"))
            .All(id => Progress.Any(p => p.LessonId == lesson.Id && p.MediaId == id && p.CompletedAt != null));
        public bool VideosDone => Lessons.Where(l => l.IsRequired).All(Watched);
        public decimal? Best => Attempts.Max(a => a.Score);
        public bool Passed => VideosDone && Best >= 80;
        public bool Finished(CourseLesson lesson) => lesson.Type == "Document"
            ? lesson.MediaIds.All(id => Progress.Any(p => p.LessonId == lesson.Id && p.MediaId == id && p.CompletedAt != null)) : Watched(lesson);
    }

    private async Task<List<Classroom>> Rooms(PublishedProduct[] products, CancellationToken ct)
    {
        var purchased = products.SelectMany(p => p.Courses).DistinctBy(c => c.CourseVersionId).ToArray();
        var ids = purchased.Select(c => c.CourseVersionId).ToArray();
        var snapshots = await db.CourseVersions.Where(v => ids.Contains(v.Id)).ToDictionaryAsync(v => v.Id, v => v.SnapshotJson, ct);
        var drafts = snapshots.ToDictionary(row => row.Key, row => JsonSerializer.Deserialize<CourseDraft>(row.Value, Json)!);
        var materials = drafts.Values.SelectMany(d => d.Topics).SelectMany(t => t.Modules).SelectMany(m => m.Lessons)
            .SelectMany(l => l.MediaIds).Distinct().ToArray();
        var files = await db.MediaFiles.AsNoTracking().Where(f => materials.Contains(f.Id)).ToDictionaryAsync(f => f.Id, ct);
        var enrollments = await db.Set<Enrollment>().Where(e => e.UserId == Owner).ToDictionaryAsync(e => e.CourseId, ct);
        var progress = await db.Set<LessonProgress>().Where(p => p.Enrollment.UserId == Owner && ids.Contains(p.CourseVersionId)).ToListAsync(ct);
        var attempts = await db.Set<QuizAttempt>().Where(a => a.Enrollment.UserId == Owner && ids.Contains(a.CourseVersionId)).ToListAsync(ct);
        var rooms = purchased.ToDictionary(c => c.CourseVersionId, c => new Classroom(c, drafts[c.CourseVersionId],
            enrollments[c.CourseId].Id, progress.Where(p => p.CourseVersionId == c.CourseVersionId).ToList(),
            attempts.Where(a => a.CourseVersionId == c.CourseVersionId).ToList(), files));
        foreach (var product in products)
        {
            var unlocked = true;
            foreach (var course in product.Courses.OrderBy(c => c.Position))
            {
                var room = rooms[course.CourseVersionId];
                room.Allowed |= unlocked;
                if (product.Type == ProductType.Workshop && course.IsRequired) unlocked &= room.Passed;
            }
        }
        return rooms.Values.OrderByDescending(r => r.Course.Version).ToList();
    }

    private async Task<Classroom> Room(Guid courseId, CancellationToken ct, Guid? version = null)
    {
        var rooms = (await Rooms(await Products(ct), ct)).Where(r => r.Course.CourseId == courseId &&
            (!version.HasValue || r.Course.CourseVersionId == version)).ToArray();
        if (rooms.Length == 0) throw new CatalogException("Curso no disponible.", 404);
        return rooms.FirstOrDefault(r => r.Allowed) ?? throw new CatalogException("Completa el curso anterior del taller.", 403);
    }

    [HttpGet("student/courses")]
    public async Task<IActionResult> Courses(CancellationToken ct) => Ok((await Rooms(await Products(ct), ct))
        .GroupBy(r => r.Course.CourseId).Select(g => new { CourseId = g.Key, g.First().Course.Title, CanStart = g.Any(r => r.Allowed) }));

    [HttpGet("student/courses/{id:guid}")]
    public async Task<IActionResult> Course(Guid id, CancellationToken ct) => Ok((await Room(id, ct)).Course);

    [HttpGet("student/courses/{id:guid}/progress")]
    public async Task<IActionResult> Progress(Guid id, Guid? version, CancellationToken ct)
    {
        var r = await Room(id, ct, version);
        return Ok(new { r.Course.Title, r.Course.CourseVersionId, topics = r.Draft.Topics.Select(t => new { t.Id, t.Title, modules = t.Modules.Select(m =>
            new { m.Id, m.Title, lessons = m.Lessons.Select(l => new { l.Id, l.Title, l.IsRequired, complete = r.Finished(l),
                materials = l.MediaIds.Select(mid => {
                    var f = r.Files[mid];
                    var p = r.Progress.Find(x => x.LessonId == l.Id && x.MediaId == mid);
                    return new { f.Id, name = f.OriginalFileName, f.ContentType, position = p?.Position ?? 0,
                        complete = p?.CompletedAt != null, stream = f.Provider == "CloudflareStream" };
                }) }) }) }), hasQuiz = r.Draft.Quiz != null, quizReady = r.VideosDone, best = r.Best,
                attempts = r.Attempts.Count(a => a.SubmittedAt != null) });
    }

    [HttpGet("student/lessons/{lessonId:guid}")]
    public async Task<IActionResult> Lesson(Guid lessonId, Guid courseId, CancellationToken ct)
    {
        var room = await Room(courseId, ct);
        var lesson = room.Lessons.SingleOrDefault(l => l.Id == lessonId);
        return lesson == null ? NotFound() : Ok(lesson);
    }

    [HttpGet("student/courses/{id:guid}/learning-path")]
    public async Task<IActionResult> PathForCourse(Guid id, CancellationToken ct)
    {
        var products = await Products(ct);
        var rooms = await Rooms(products, ct);
        var paths = products.Where(p => p.Courses.Any(c => c.CourseId == id)).Select(p => new {
            p.Id, p.Title, courses = p.Courses.OrderBy(c => c.Position).Select(c => new {
                c.CourseId, c.Title, canStart = rooms.Single(r => r.Course.CourseVersionId == c.CourseVersionId).Allowed
            })
        }).ToArray();
        return paths.Length == 0 ? NotFound() : Ok(paths);
    }

    [HttpGet("student/products/{id:guid}/progress")]
    [HttpGet("student/workshops/{id:guid}/progress")]
    public async Task<IActionResult> ProductProgress(Guid id, Guid? version, CancellationToken ct)
    {
        var products = await Products(ct);
        var product = products.Where(p => p.Id == id && (version == null || p.ProductVersionId == version))
            .OrderByDescending(p => p.Version).FirstOrDefault();
        if (product == null) return NotFound();
        var rooms = await Rooms(products, ct);
        var courses = product.Courses.OrderBy(c => c.Position).Select(c => {
            var r = rooms.Single(room => room.Course.CourseVersionId == c.CourseVersionId);
            return new { c.CourseId, c.Title, c.IsRequired, canStart = r.Allowed, score = r.Best,
                completed = product.Type == ProductType.Workshop ? r.Passed : r.Lessons.Where(l => l.IsRequired).All(r.Finished) };
        }).ToArray();
        var required = courses.Where(c => c.IsRequired).ToArray();
        var finished = product.Type != ProductType.CertificationProgram && required.Length > 0 && required.All(c => c.completed);
        return Ok(new { product.ProductVersionId, courses, completed = finished,
            finalAverage = finished && product.Type == ProductType.Workshop ? required.Average(c => c.score) : null });
    }
    [HttpGet("student/media/{mediaId:guid}/access")]
    public async Task<IActionResult> Media(Guid mediaId, Guid courseId, Guid? version, CancellationToken ct)
    {
        var r = await Room(courseId, ct, version);
        if (!r.Lessons.Any(l => l.MediaIds.Contains(mediaId))) return NotFound();
        var f = r.Files[mediaId];
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        if (f.Provider == "CloudflareStream") return Ok(new { url = storage.PlaybackUrl(f, manifest: true) });
        return File(await storage.OpenAsync(f, ct), f.ContentType, enableRangeProcessing: true);
    }

    public sealed record LessonEvent(Guid CourseId, Guid MediaId, double Position, Guid? Version);
    [HttpPost("student/lessons/{lessonId:guid}/{actionName:regex(^(position|video-ended|complete)$)}")]
    public async Task<IActionResult> Track(Guid lessonId, string actionName, LessonEvent input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await PaymentSettlement.LockStudent(db, Owner, ct);
        var r = await Room(input.CourseId, ct, input.Version);
        var lesson = r.Lessons.SingleOrDefault(l => l.Id == lessonId);
        if (lesson == null || !lesson.MediaIds.Contains(input.MediaId)) return NotFound();
        var video = r.Files[input.MediaId].ContentType.StartsWith("video/");
        if (video != (actionName != "complete") || !double.IsFinite(input.Position) || input.Position < 0) return BadRequest();
        var p = r.Progress.Find(x => x.LessonId == lessonId && x.MediaId == input.MediaId);
        if (p == null)
        {
            p = new LessonProgress { EnrollmentId = r.EnrollmentId, CourseVersionId = r.Course.CourseVersionId, LessonId = lessonId, MediaId = input.MediaId };
            db.Add(p);
        }
        p.Position = input.Position;
        if (actionName != "position") p.CompletedAt ??= DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        if (actionName != "position") await IssueEligibleDocuments(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private static CourseQuiz AvailableQuiz(Classroom room)
    {
        if (!room.VideosDone) throw new CatalogException("Termina los videos obligatorios para abrir el cuestionario.", 403);
        return room.Draft.Quiz ?? throw new CatalogException("Este curso no tiene cuestionario.", 404);
    }

    [HttpGet("student/courses/{id:guid}/quiz")]
    public async Task<IActionResult> Quiz(Guid id, Guid? version, CancellationToken ct)
    {
        var quiz = AvailableQuiz(await Room(id, ct, version));
        return Ok(new { quiz.Title, questions = quiz.Questions.Select(q => new { q.Id, q.Prompt, options = q.Options.Select(o => new { o.Id, o.Text }) }) });
    }

    [HttpPost("student/courses/{id:guid}/quiz/attempts")]
    public async Task<IActionResult> Start(Guid id, Guid? version, CancellationToken ct)
    {
        var r = await Room(id, ct, version);
        AvailableQuiz(r);
        var attempt = new QuizAttempt { EnrollmentId = r.EnrollmentId, CourseVersionId = r.Course.CourseVersionId, StartedAt = DateTime.UtcNow };
        db.Add(attempt);
        await db.SaveChangesAsync(ct);
        return Ok(new { attempt.Id });
    }

    [HttpPost("student/quiz-attempts/{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, Dictionary<Guid, Guid> answers, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await PaymentSettlement.LockStudent(db, Owner, ct);
        var a = await db.Set<QuizAttempt>().Include(x => x.Enrollment).SingleOrDefaultAsync(x => x.Id == id && x.Enrollment.UserId == Owner, ct);
        if (a == null) return NotFound();
        var quiz = AvailableQuiz(await Room(a.Enrollment.CourseId, ct, a.CourseVersionId));
        if (a.SubmittedAt != null) return Ok(new { a.Score });
        if (answers.Count != quiz.Questions.Length || quiz.Questions.Any(q => !answers.TryGetValue(q.Id, out var opt) || !q.Options.Any(o => o.Id == opt)))
            throw new CatalogException("Selecciona una respuesta por pregunta.");
        var responses = quiz.Questions.Select(q => new { questionId = q.Id, optionId = answers[q.Id],
            earned = q.Options.Single(o => o.Id == answers[q.Id]).IsCorrect ? q.Points : 0 }).ToArray();
        a.Score = decimal.Floor(10000000m * responses.Sum(x => x.earned) / quiz.Questions.Sum(q => q.Points)) / 100000m;
        a.Responses = JsonSerializer.Serialize(responses);
        a.SubmittedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await IssueEligibleDocuments(ct);
        await tx.CommitAsync(ct);
        return Ok(new { a.Score });
    }
}
