using Link16Rag.Core.Configuration;
using Link16Rag.Core.Documents;
using Link16Rag.Core.Embeddings;
using Link16Rag.Core.Services;
using Link16Rag.Core.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Link16Rag.Core;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddLink16RagCore(this IServiceCollection services, RagOptions options)
    {
        Directory.CreateDirectory(options.DocsDir);
        Directory.CreateDirectory(options.DataDir);
        var dbParent = Path.GetDirectoryName(options.DbPath);
        if (!string.IsNullOrWhiteSpace(dbParent))
        {
            Directory.CreateDirectory(dbParent);
        }

        services.AddSingleton(options);
        services.AddSingleton<IDocumentLoader, DocumentLoader>();
        services.AddSingleton<IDocumentChunker, DocumentChunker>();
        services.AddSingleton(_ => EmbedderFactory.Create(options.EmbeddingProvider, options.EmbeddingDim));
        services.AddSingleton<IVectorStore>(_ => new SqliteVectorStore(options.DbPath));
        services.AddSingleton<RagService>();
        return services;
    }
}
