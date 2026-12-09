using System.Globalization;
using EduLearning.Domain.Commerce;
using EduLearning.Infrastructure.Persistence;
using EduLearning.Infrastructure.Catalog;
using Microsoft.EntityFrameworkCore;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace EduLearning.API.Documents;

internal sealed class DiplomaFonts : IFontResolver
{
    public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic) => new(bold ? "bold" : "regular");
    public byte[] GetFont(string faceName)
    {
        var bold = faceName == "bold";
        var path = OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), bold ? "arialbd.ttf" : "arial.ttf")
            : "/usr/share/fonts/truetype/dejavu/DejaVuSans" + (bold ? "-Bold.ttf" : ".ttf");
        return File.ReadAllBytes(path);
    }
}

public sealed class AcademicPdf(ApplicationDbContext db, PrivateMediaStorage storage, IConfiguration config)
{
    static AcademicPdf() => GlobalFontSettings.FontResolver = new DiplomaFonts();

    public async Task<byte[]> Render(IssuedDocument issued, DocumentTemplate template, CancellationToken ct)
    {
        using var pdf = new PdfDocument();
        pdf.Info.Title = template.Heading + " · " + issued.Title;
        pdf.Info.Author = template.Issuer;
        var page = pdf.AddPage();
        page.Width = XUnit.FromPoint(842);
        page.Height = XUnit.FromPoint(595);
        using var g = XGraphics.FromPdfPage(page);
        static XSolidBrush Brush(string hex) => new(XColor.FromArgb(Convert.ToInt32(hex[1..], 16) | unchecked((int)0xff000000)));
        var accent = Brush(template.Accent);
        var ink = Brush(template.Ink);
        g.DrawRectangle(Brush(template.Paper), 0, 0, 842, 595);
        g.DrawRectangle(accent, 0, 0, 18, 595);
        g.DrawRectangle(new XPen(XColor.FromArgb(196, 209, 219)), 37, 31, 770, 533);
        void Line(string text, int y, double size, bool bold = false, XBrush? color = null, int width = 696)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var style = bold ? XFontStyleEx.Bold : XFontStyleEx.Regular;
            var font = new XFont("Diploma", size, style);
            while (g.MeasureString(text, font).Width > width)
                font = new XFont("Diploma", size *= .95, style);
            g.DrawString(text, font, color ?? ink, new XRect(72, y, width, 50), XStringFormats.TopLeft);
        }
        async Task Image(Guid? id, int x, int y, int w, int h)
        {
            if (id == null) return;
            var file = await db.MediaFiles.SingleAsync(f => f.Id == id, ct);
            await using var source = await storage.OpenAsync(file, ct);
            using var bytes = new MemoryStream();
            await source.CopyToAsync(bytes, ct);
            bytes.Position = 0;
            using var image = XImage.FromStream(bytes);
            var ratio = Math.Min((double)w / image.PixelWidth, (double)h / image.PixelHeight);
            g.DrawImage(image, x, y, image.PixelWidth * ratio, image.PixelHeight * ratio);
        }
        await Image(template.LogoId, 645, 54, 120, 46);
        Line(issued.Issuer, 65, 17, true, accent, 545);
        Line(template.Heading, 140, 36, true);
        Line("Se otorga a", 211, 14);
        Line(issued.Recipient, 237, 34, true, accent);
        Line(issued.Kind == "WorkshopCertificate" ? "por haber completado el taller" : "por haber completado el curso", 302, 14);
        Line(issued.Title, 327, 26, true);
        if (issued.Average.HasValue) Line($"Promedio final: {issued.Average:0.##}/100", 374, 15);
        Line(template.Note, 409, 13, width: 510);
        await Image(template.SignatureId, 630, 384, 130, 56);
        g.DrawLine(new XPen(accent.Color, 1), 72, 464, 766, 464);
        Line(issued.IssuedAtUtc.ToString("d 'de' MMMM 'de' yyyy", CultureInfo.GetCultureInfo("es-MX")), 480, 13);
        Line("Folio  " + issued.Code, 508, 12, true);
        var address = (config["App:PublicUrl"] ?? "http://localhost:5173").TrimEnd('/') + "/verificar-certificado/" + issued.Code;
        Line(address, 531, 10, color: accent);
        page.AddWebLink(new PdfRectangle(new XPoint(72, 48), new XPoint(765, 69)), address);
        using var output = new MemoryStream();
        pdf.Save(output);
        return output.ToArray();
    }
}
