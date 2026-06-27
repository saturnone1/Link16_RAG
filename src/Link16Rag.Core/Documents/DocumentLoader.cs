using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Link16Rag.Core.Models;
using UglyToad.PdfPig;

namespace Link16Rag.Core.Documents;

public interface IDocumentLoader
{
    IReadOnlyList<string> DiscoverFiles(string path);

    LoadedDocument Load(string path);
}

public sealed partial class DocumentLoader : IDocumentLoader
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt",
        ".md",
        ".csv",
        ".json",
        ".html",
        ".htm",
        ".pdf",
        ".docx",
    };

    public IReadOnlyList<string> DiscoverFiles(string path)
    {
        if (File.Exists(path))
        {
            return SupportedExtensions.Contains(Path.GetExtension(path))
                ? [path]
                : [];
        }

        if (!Directory.Exists(path))
        {
            return [];
        }

        return Directory
            .EnumerateFiles(path, "*", SearchOption.AllDirectories)
            .Where(file => SupportedExtensions.Contains(Path.GetExtension(file)))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public LoadedDocument Load(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        var text = extension switch
        {
            ".pdf" => LoadPdf(path),
            ".docx" => LoadDocx(path),
            ".json" => LoadJson(path),
            ".html" or ".htm" => LoadHtml(path),
            _ => File.ReadAllText(path, Encoding.UTF8),
        };

        var normalized = NormalizeText(text);
        return new LoadedDocument(
            path,
            normalized,
            new Dictionary<string, string>
            {
                ["source"] = path,
                ["filename"] = Path.GetFileName(path),
                ["extension"] = extension,
            });
    }

    public static string NormalizeText(string text)
    {
        var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        normalized = HorizontalWhitespacePattern().Replace(normalized, " ");
        normalized = ExcessiveNewlinePattern().Replace(normalized, "\n\n");
        return normalized.Trim();
    }

    private static string LoadPdf(string path)
    {
        var pages = new List<string>();
        using var document = PdfDocument.Open(path);
        foreach (var page in document.GetPages())
        {
            if (!string.IsNullOrWhiteSpace(page.Text))
            {
                pages.Add($"[page {page.Number}]\n{page.Text}");
            }
        }

        // TODO(Link16 docs): Add OCR for scanned PDFs and preserve section/table/page metadata once real documents are available.
        return string.Join("\n\n", pages);
    }

    private static string LoadDocx(string path)
    {
        using var document = WordprocessingDocument.Open(path, false);
        var body = document.MainDocumentPart?.Document?.Body;
        if (body is null)
        {
            return string.Empty;
        }

        // TODO(Link16 docs): Preserve tables, captions, and numbered clauses instead of flattening all paragraphs.
        return string.Join("\n", body.Descendants<Paragraph>().Select(paragraph => paragraph.InnerText));
    }

    private static string LoadJson(string path)
    {
        var raw = File.ReadAllText(path, Encoding.UTF8);
        try
        {
            using var document = JsonDocument.Parse(raw);
            return JsonSerializer.Serialize(document.RootElement, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (JsonException)
        {
            return raw;
        }
    }

    private static string LoadHtml(string path)
    {
        var raw = File.ReadAllText(path, Encoding.UTF8);
        var withoutScripts = ScriptOrStylePattern().Replace(raw, " ");
        var withoutTags = HtmlTagPattern().Replace(withoutScripts, " ");
        return WhitespacePattern().Replace(withoutTags, " ");
    }

    [GeneratedRegex("[ \\t]+")]
    private static partial Regex HorizontalWhitespacePattern();

    [GeneratedRegex("\\n{3,}")]
    private static partial Regex ExcessiveNewlinePattern();

    [GeneratedRegex("<(script|style).*?</\\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ScriptOrStylePattern();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex HtmlTagPattern();

    [GeneratedRegex("\\s+")]
    private static partial Regex WhitespacePattern();
}
