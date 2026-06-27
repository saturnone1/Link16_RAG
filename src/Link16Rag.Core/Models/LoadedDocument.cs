using System.Security.Cryptography;
using System.Text;

namespace Link16Rag.Core.Models;

public sealed record LoadedDocument(
    string Source,
    string Text,
    IReadOnlyDictionary<string, string> Metadata)
{
    public string DocumentId
    {
        get
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{Source}\n{Text}"));
            return Convert.ToHexString(bytes).ToLowerInvariant()[..24];
        }
    }
}
