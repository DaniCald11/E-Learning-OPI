using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using EduLearning.Domain.Commerce;
using EduLearning.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EduLearning.API.Documents;

namespace EduLearning.API.Controllers;

[ApiController, Route("api/v1"), Authorize(Policy = "Admin")]
public sealed class DocumentsController(ApplicationDbContext db, AcademicPdf pdf) : ControllerBase
{
    [HttpGet("certificates/verify/{code}"), AllowAnonymous]
    public async Task<IActionResult> Verify(string code, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        if (code.Length != 24 || !code.All(Uri.IsHexDigit)) return NotFound();
        var doc = await db.Set<IssuedDocument>().Where(d => d.Code == code.ToUpper())
            .Select(d => new { d.Title, d.Recipient, d.IssuedAtUtc, revoked = d.RevokedAtUtc != null }).SingleOrDefaultAsync(ct);
        return doc == null ? NotFound() : Ok(doc);
    }

    [HttpGet("admin/issued-documents")]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await db.Set<IssuedDocument>().OrderByDescending(d => d.IssuedAtUtc)
        .Select(d => new { d.Id, d.Title, d.Recipient, d.Code, d.IssuedAtUtc, d.RevokedAtUtc, d.RevocationReason }).ToArrayAsync(ct));

    public sealed record Reason([Required, MaxLength(500)] string ReasonText);
    [HttpPost("admin/issued-documents/{id:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid id, Reason input, CancellationToken ct)
    {
        var actor = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var count = await db.Set<IssuedDocument>().Where(d => d.Id == id && d.RevokedAtUtc == null)
            .ExecuteUpdateAsync(x => x.SetProperty(d => d.RevokedAtUtc, DateTime.UtcNow)
                .SetProperty(d => d.RevokedBy, actor).SetProperty(d => d.RevocationReason, input.ReasonText.Trim()), ct);
        return count == 1 ? NoContent() : Conflict();
    }

    [HttpGet("admin/document-templates")]
    public async Task<IActionResult> Templates(CancellationToken ct) => Ok(await db.Set<DocumentTemplate>().OrderBy(t => t.Kind).ToArrayAsync(ct));

    public sealed record TemplateInput([Required, MaxLength(100)] string Issuer, [Required, MaxLength(80)] string Heading,
        [Required, RegularExpression("^#[0-9a-fA-F]{6}$")] string Accent,
        [Required, RegularExpression("^#[0-9a-fA-F]{6}$")] string Paper, [Required, RegularExpression("^#[0-9a-fA-F]{6}$")] string Ink, [MaxLength(180)] string Note, int Version, Guid? LogoId, Guid? SignatureId);

    public sealed record NewTemplate(Guid SourceId, [Required, MaxLength(80)] string Heading, int Version);

    [HttpPost("admin/document-templates")]
    public async Task<IActionResult> Create(NewTemplate input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var source = await db.Set<DocumentTemplate>().AsNoTracking().SingleOrDefaultAsync(t => t.Id == input.SourceId, ct);
        if (source == null) return NotFound();
        var changed = await db.Set<DocumentTemplate>().Where(t => t.Id == input.SourceId && t.IsActive && t.Version == input.Version)
            .ExecuteUpdateAsync(update => update.SetProperty(t => t.IsActive, false), ct);
        if (changed != 1) return Conflict();
        source.Id = Guid.NewGuid();
        source.Heading = input.Heading.Trim();
        source.Version = 1;
        db.Add(source);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(source);
    }
    [HttpPut("admin/document-templates/{id:guid}")]
    public async Task<IActionResult> Edit(Guid id, TemplateInput input, CancellationToken ct)
    {
        var t = await db.Set<DocumentTemplate>().FindAsync([id], ct);
        if (t == null) return NotFound();
        if (!t.IsActive || t.Version != input.Version) return Conflict();
        var ids = new[] { input.LogoId, input.SignatureId }.OfType<Guid>().Distinct().ToArray();
        if (await db.MediaFiles.CountAsync(f => ids.Contains(f.Id) && f.Kind == "Library" &&
            (f.ContentType == "image/jpeg" || f.ContentType == "image/png"), ct) != ids.Length)
            return BadRequest();
        t.Heading = input.Heading.Trim(); t.Issuer = input.Issuer.Trim(); t.Accent = input.Accent;
        t.Paper = input.Paper; t.Ink = input.Ink;
        t.Note = input.Note.Trim(); t.LogoId = input.LogoId; t.SignatureId = input.SignatureId; t.Version++;
        try { await db.SaveChangesAsync(ct); } catch (DbUpdateConcurrencyException) { return Conflict(); }
        return Ok(t);
    }

    [HttpGet("admin/document-templates/{id:guid}/preview")]
    public async Task<IActionResult> Preview(Guid id, CancellationToken ct)
    {
        var t = await db.Set<DocumentTemplate>().FindAsync([id], ct);
        if (t == null) return NotFound();
        var sample = new IssuedDocument { Kind = t.Kind, Issuer = t.Issuer, Recipient = "Nombre del alumno", Title = "Formación de ejemplo",
            Code = "VISTA-PREVIA", IssuedAtUtc = DateTime.UtcNow, Average = t.Kind == "WorkshopCertificate" ? 90 : null };
        return File(await pdf.Render(sample, t, ct), "application/pdf");
    }
}
