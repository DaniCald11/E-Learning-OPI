using System.Security.Cryptography;
using EduLearning.Domain.Catalog;
using EduLearning.Domain.Commerce;
using EduLearning.Infrastructure.Commerce;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduLearning.API.Controllers;

public sealed partial class CommerceAccessController
{
    // Caller holds the same student lock used by purchases and academic progress.
    private async Task IssueEligibleDocuments(CancellationToken ct)
    {
        var products = await Products(ct);
        var rooms = (await Rooms(products, ct)).ToDictionary(r => r.Course.CourseVersionId);
        var issued = (await db.Set<IssuedDocument>().Where(d => d.UserId == Owner)
            .Select(d => new { d.Kind, d.AcademicVersionId }).ToListAsync(ct))
            .Select(d => (d.Kind, d.AcademicVersionId)).ToHashSet();
        var templates = await db.Set<DocumentTemplate>().Where(t => t.IsActive).AsNoTracking().ToDictionaryAsync(t => t.Kind, ct);
        foreach (var product in products)
        {
            if (product.Type == ProductType.CertificationProgram) continue;
            var required = product.Courses.Where(c => c.IsRequired).Select(c => rooms[c.CourseVersionId]).ToArray();
            if (product.Type == ProductType.Workshop)
            {
                if (required.Length > 0 && required.All(r => r.Passed))
                    await Issue("WorkshopCertificate", product.ProductVersionId, product.Version, product.Title, required.Average(r => r.Best));
                continue;
            }
            foreach (var c in product.Courses)
            {
                var room = rooms[c.CourseVersionId];
                if (room.Lessons.Where(l => l.IsRequired).All(room.Finished))
                    await Issue("IndividualCourseDiploma", c.CourseVersionId, c.Version, c.Title, null);
            }
        }
        await db.SaveChangesAsync(ct);

        async Task Issue(string kind, Guid versionId, int version, string title, decimal? average)
        {
            if (!issued.Add((kind, versionId))) return;
            var template = templates[kind];
            var d = new IssuedDocument {
                UserId = Owner, AcademicVersionId = versionId, AcademicVersion = version, Kind = kind,
                Code = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)), IssuedAtUtc = DateTime.UtcNow,
                Recipient = await db.Users.Where(u => u.Id == Owner).Select(u => u.FullName).SingleAsync(ct),
                Title = title, Issuer = template.Issuer, TemplateId = template.Id, TemplateVersion = template.Version,
                Average = average
            };
            d.Pdf = await academicPdf.Render(d, template, ct);
            db.Add(d);
        }
    }

    [HttpGet("student/documents")]
    public async Task<IActionResult> Documents(CancellationToken ct)
    {
        // Reconcile pre-existing completions and purchases of an already completed course.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await PaymentSettlement.LockStudent(db, Owner, ct);
        await IssueEligibleDocuments(ct);
        await tx.CommitAsync(ct);
        Response.Headers.CacheControl = "private, no-store";
        return Ok(await db.Set<IssuedDocument>().Where(d => d.UserId == Owner).OrderByDescending(d => d.IssuedAtUtc)
            .Select(d => new { d.Id, d.Title, d.Code, d.Kind, d.IssuedAtUtc, revoked = d.RevokedAtUtc != null }).ToArrayAsync(ct));
    }

    [HttpGet("student/documents/{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var d = await db.Set<IssuedDocument>().Where(d => d.Id == id && d.UserId == Owner && d.RevokedAtUtc == null)
            .Select(d => new { d.Code, d.Pdf }).SingleOrDefaultAsync(ct);
        Response.Headers.CacheControl = "private, no-store";
        return d == null ? NotFound() : File(d.Pdf, "application/pdf", $"Documento-{d.Code}.pdf");
    }
}
