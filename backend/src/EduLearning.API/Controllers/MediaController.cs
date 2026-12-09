using System.Data;
using EduLearning.Application.Catalog;
using EduLearning.Infrastructure.Catalog;
using EduLearning.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduLearning.API.Controllers;

[ApiController, Route("api/v1/admin/media"), Authorize(Policy = "Admin")]
public sealed class MediaController(
    ICatalogService catalog,
    PrivateMediaStorage storage,
    ApplicationDbContext db
) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List() =>
        Ok(
            (await catalog.MediaAsync()).Select(m => new
            {
                m.Id,
                m.OriginalFileName,
                m.ContentType,
                m.SizeBytes,
                m.Folder,
                m.CreatedAtUtc,
                m.ProcessingStatus,
                m.Provider,
            })
        );

    [
        HttpPost,
        RequestSizeLimit(105 * 1024 * 1024),
        RequestFormLimits(MultipartBodyLengthLimit = 105 * 1024 * 1024)
    ]
    public async Task<IActionResult> Upload(
        [FromForm] IFormFile file,
        [FromForm] string? folder,
        CancellationToken cancellationToken
    )
    {
        var selectedFolder = await MediaFoldersController.FindAsync(db, folder);
        var folderId = selectedFolder?.Id;
        folder = selectedFolder?.Name ?? "";
        await using var source = file.OpenReadStream();
        var media = await storage.SaveAsync(
            source,
            file.FileName,
            file.Length,
            file.ContentType,
            folder,
            cancellationToken
        );
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable
            );
            media.Folder = folderId is null
                ? ""
                : await db
                    .MediaFolders.Where(x => x.Id == folderId)
                    .Select(x => x.Name)
                    .SingleOrDefaultAsync()
                    ?? "";
            await catalog.AddMediaAsync(media);
            await transaction.CommitAsync();
        }
        catch
        {
            await storage.DeleteAsync(media);
            throw;
        }
        return Ok(
            new
            {
                media.Id,
                media.OriginalFileName,
                media.ContentType,
                media.SizeBytes,
                media.Folder,
                media.ProcessingStatus,
                media.Provider,
            }
        );
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var media = await db.MediaFiles.SingleOrDefaultAsync(f => f.Id == id && f.Kind == "Library", ct);
        if (media is null) return NotFound();
        if (await db.Set<EduLearning.Domain.Commerce.DocumentTemplate>().AnyAsync(t => t.LogoId == id || t.SignatureId == id, ct))
            throw new CatalogException("La imagen está en uso en una plantilla de documentos.", 409);
        var reference = id.ToString();
        if (await db.Products.AnyAsync(p => p.CoverMediaId == id, ct)
            || await db.PublishedProducts().AnyAsync(p => p.CoverMediaId == id, ct)
            || await db.Courses.AnyAsync(c => c.DraftJson.Contains(reference), ct)
            || await db.CourseVersions.AnyAsync(c => c.SnapshotJson.Contains(reference), ct))
            throw new CatalogException("Este archivo se usa en un curso o como portada de una formación. Se conserva para proteger ese contenido.", 409);
        if (await db.ProductVersions.AnyAsync(p => p.CoverMediaId == id, ct))
        {
            // Previous editions retain their cover even after it leaves the library.
            media.Kind = "ArchivedCover";
            media.Folder = string.Empty;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return NoContent();
        }
        db.MediaFiles.Remove(media);
        await db.SaveChangesAsync(ct);
        await storage.DeleteAsync(media);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpPatch("{id:guid}")]
    public async Task<IActionResult> Move(Guid id, MoveMediaRequest input)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable
        );
        var media = await db.MediaFiles.SingleOrDefaultAsync(x => x.Id == id && x.Kind == "Library")
            ?? throw new CatalogException("Archivo no encontrado.", 404);
        media.Folder = await MediaFoldersController.ResolveAsync(db, input.Folder);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return NoContent();
    }

    [HttpPost("{id:guid}/refresh")]
    public async Task<IActionResult> Refresh(Guid id)
    {
        var media = await db.MediaFiles.SingleOrDefaultAsync(x => x.Id == id && x.Kind == "Library")
            ?? throw new CatalogException("Archivo no encontrado.", 404);
        await storage.RefreshAsync(media);
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("{id:guid}/content")]
    public async Task<IActionResult> Content(Guid id)
    {
        var media = await db.MediaFiles.SingleOrDefaultAsync(x => x.Id == id && x.Kind == "Library")
            ?? throw new CatalogException("Archivo no encontrado.", 404);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        if (media.Provider == "CloudflareStream")
            return Redirect(storage.PlaybackUrl(media));
        return File(
            await storage.OpenAsync(media, HttpContext.RequestAborted),
            media.ContentType,
            enableRangeProcessing: true
        );
    }
}

[ApiController, Route("api/v1/media")]
public sealed class PublicCoverController(ApplicationDbContext db, PrivateMediaStorage storage)
    : ControllerBase
{
    [HttpGet("{id:guid}/cover")]
    public async Task<IActionResult> Cover(Guid id)
    {
        var file = await db.MediaFiles.SingleOrDefaultAsync(x =>
            x.Id == id && x.Kind == "Library" && x.ContentType.StartsWith("image/")
        ) ?? throw new CatalogException("Portada no encontrada.", 404);
        if (
            !await db.ProductVersions.AnyAsync(v =>
                v.CoverMediaId == id
                && db.Products.Any(p =>
                    p.Id == v.ProductId
                    && p.Status == EduLearning.Domain.Catalog.PublicationStatus.Published
                )
                && v.Number
                    == db.ProductVersions.Where(x => x.ProductId == v.ProductId).Max(x => x.Number)
            )
        )
            return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(await storage.OpenAsync(file, HttpContext.RequestAborted), file.ContentType);
    }
}
