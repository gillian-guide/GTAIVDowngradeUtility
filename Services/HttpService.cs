using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace GTAIVDowngradeUtilityWPF.Services;

/// <summary>
/// One shared <see cref="HttpClient"/> for every network call. Creating a client per request
/// exhausts sockets and loses connection pooling, so all downloads/API calls go through here.
/// </summary>
internal static class HttpService
{
    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            AutomaticDecompression = DecompressionMethods.All
        };

        var client = new HttpClient(handler)
        {
            // Release assets are large; the per-call cancellation token still aborts hung requests.
            Timeout = TimeSpan.FromMinutes(15)
        };

        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "GTAIVDowngradeUtilityWPF/4.0 (+https://github.com/gillian-guide/GTAIVDowngradeUtilityWPF)");
        return client;
    }

    public static async Task<T?> GetJsonAsync<T>(
        string url,
        JsonTypeInfo<T> typeInfo,
        CancellationToken cancellationToken = default)
    {
        using HttpResponseMessage response = await Client
            .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        await using Stream stream = await response.Content
            .ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);

        return await JsonSerializer
            .DeserializeAsync(stream, typeInfo, cancellationToken)
            .ConfigureAwait(false);
    }

    public static async Task DownloadFileAsync(
        string url,
        string destination,
        IProgress<int>? progress,
        CancellationToken cancellationToken = default)
    {
        using HttpResponseMessage response = await Client
            .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        long total = response.Content.Headers.ContentLength ?? -1;

        await using Stream source = await response.Content
            .ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);

        string? destinationDirectory = Path.GetDirectoryName(Path.GetFullPath(destination));
        if (!string.IsNullOrEmpty(destinationDirectory))
            Directory.CreateDirectory(destinationDirectory);

        string partialPath = destination + ".partial";
        try
        {
            await using (var target = new FileStream(
                             partialPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                byte[] buffer = new byte[81920];
                long readTotal = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    readTotal += read;

                    if (total > 0)
                        progress?.Report((int)Math.Clamp(readTotal * 100 / total, 0, 100));
                }
            }

            // Publish the completed file atomically; an interrupted download leaves no partial target.
            File.Move(partialPath, destination, overwrite: true);
        }
        finally
        {
            try
            {
                if (File.Exists(partialPath))
                    File.Delete(partialPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                NLog.LogManager.GetCurrentClassLogger().Debug(ex, $" Could not remove partial download {partialPath}.");
            }
        }

        progress?.Report(100);
    }
}
