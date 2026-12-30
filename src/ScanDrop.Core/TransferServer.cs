using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ScanDrop.Core;

/// <summary>
/// Telefonun açtığı sayfayı sunan küçük sunucu. Yalnızca verilen yerel ağ adresini dinler;
/// karekoddaki gizli kodu bilmeyen hiçbir istek dosyalara ulaşamaz.
/// </summary>
public sealed class TransferServer(TransferHub hub, Func<string> folder, string? helperPage = null) : IAsyncDisposable
{
    private const string CookieName = "aktar";
    private const int MaxTextLength = 100_000;
    private const string PartialExtension = ".aktariliyor";

    private WebApplication? _app;
    private string _authority = "";

    public bool IsRunning => _app is not null;
    public IPAddress? Address { get; private set; }
    public int Port { get; private set; }

    /// <summary>Karekoda yazılan adres.</summary>
    public string ConnectUrl => $"http://{_authority}/b/{hub.Token}";

    public async Task StartAsync(IPAddress address, int preferredPort = AppInfo.PreferredPort)
    {
        await StopAsync();
        try { await StartOnAsync(address, preferredPort); }
        catch (IOException) when (preferredPort != 0) { await StartOnAsync(address, 0); } // Kapı dolu, boş olanı al.
    }

    public async Task StopAsync()
    {
        if (_app is not { } app) return;
        _app = null;
        Address = null;
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await app.StopAsync(limit.Token);
        await app.DisposeAsync();
    }

    public async ValueTask DisposeAsync() => await StopAsync();

    private async Task StartOnAsync(IPAddress address, int port)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
        builder.Logging.ClearProviders();
        builder.WebHost.UseSetting(WebHostDefaults.ServerUrlsKey, "");
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = null;
            // Telefon ekranı kısa süre kilitlenirse aktarım kopmasın, ama giden telefon da sonsuza dek beklenmesin.
            kestrel.Limits.MinRequestBodyDataRate = new MinDataRate(100, TimeSpan.FromSeconds(30));
            kestrel.Limits.MinResponseDataRate = new MinDataRate(100, TimeSpan.FromSeconds(30));
            kestrel.Listen(address, port, listen => listen.Protocols = HttpProtocols.Http1);
        });

        var app = builder.Build();
        app.Use(GuardAsync);
        app.MapGet("/b/{token}", ConnectAsync);
        app.MapGet("/", c => WritePageAsync(c, "index.html"));
        app.MapGet("/app.css", c => WriteAssetAsync(c, "app.css", "text/css; charset=utf-8"));
        app.MapGet("/app.js", c => WriteAssetAsync(c, "app.js", "text/javascript; charset=utf-8"));
        app.MapGet("/dil.js", c => WriteAssetAsync(c, "dil.js", "text/javascript; charset=utf-8"));
        app.MapGet("/favicon.ico", c => { c.Response.StatusCode = StatusCodes.Status204NoContent; return Task.CompletedTask; });
        app.MapGet("/api/durum", StatusAsync);
        app.MapPost("/api/yukle", UploadAsync);
        app.MapPost("/api/metin", TextAsync);
        app.MapPost("/api/temizle", ClearAsync);
        app.MapGet("/dosya/{id:long}", DownloadAsync);

        try { await app.StartAsync(); }
        catch { await app.DisposeAsync(); throw; }

        _app = app;
        Address = address;
        Port = new Uri(app.Urls.First()).Port;
        _authority = $"{address}:{Port}";
    }

    private async Task GuardAsync(HttpContext context, RequestDelegate next)
    {
        var headers = context.Response.Headers;
        headers.ContentSecurityPolicy =
            "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; connect-src 'self'; " +
            "base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "no-referrer";
        headers.CacheControl = "no-store";

        // Başka bir alan adını bu bilgisayara yönlendirip sayfaya ulaşmayı (DNS rebinding) engeller.
        if (!string.Equals(context.Request.Host.Value, _authority, StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        var path = context.Request.Path;
        if (path.StartsWithSegments("/b") || path == "/app.css" || path == "/app.js" || path == "/dil.js")
        {
            await next(context);
            return;
        }

        if (!hub.IsValid(context.Request.Cookies[CookieName]))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            if (path == "/") await WritePageAsync(context, "gecersiz.html");
            return;
        }

        // Telefonda açık başka bir site bu sayfa adına dosya gönderemesin.
        if (HttpMethods.IsPost(context.Request.Method) &&
            (context.Request.Headers["X-Aktar"] != "1" ||
             (context.Request.Headers.Origin is { Count: > 0 } origin && origin != $"http://{_authority}")))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        await next(context);
    }

    private async Task ConnectAsync(HttpContext context)
    {
        var token = (string?)context.Request.RouteValues["token"];
        if (!hub.IsValid(token))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await WritePageAsync(context, "gecersiz.html");
            return;
        }
        context.Response.Cookies.Append(CookieName, token!, new CookieOptions
        {
            HttpOnly = true, SameSite = SameSiteMode.Strict, Path = "/",
        });
        hub.DeviceSeen(DeviceName.From(context.Request.Headers.UserAgent));
        await WritePageAsync(context, "index.html");
    }

    private async Task StatusAsync(HttpContext context)
    {
        hub.DeviceSeen(DeviceName.From(context.Request.Headers.UserAgent));
        var shared = hub.Snapshot().Transfers.Where(t => t.Direction == TransferDirection.ToPhone).Reverse();
        await context.Response.WriteAsJsonAsync(new
        {
            bilgisayar = Environment.MachineName,
            yardimci = helperPage,
            gelenler = shared.Select(t => new
            {
                id = t.Id,
                ad = t.Name,
                boyut = t.Size,
                metin = t.Text,
                tur = t.Path is null ? null : MediaTypes.Of(t.Path),
                resim = t.Path is not null && MediaTypes.CanPreview(t.Path),
                galeri = t.Path is not null && MediaTypes.GoesToGallery(t.Path),
            }),
        });
    }

    private async Task TextAsync(HttpContext context)
    {
        using var reader = new StreamReader(context.Request.Body, Encoding.UTF8);
        var buffer = new char[MaxTextLength + 1];
        var length = await reader.ReadBlockAsync(buffer, context.RequestAborted);
        var text = new string(buffer, 0, Math.Min(length, MaxTextLength)).Trim();
        if (length > MaxTextLength || text.Length == 0)
        {
            await RefuseAsync(context, StatusCodes.Status400BadRequest, length > MaxTextLength ? "metin-uzun" : "metin-bos");
            return;
        }
        hub.ReceiveText(text);
        context.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    private Task ClearAsync(HttpContext context)
    {
        var valid = long.TryParse(context.Request.Query["son"], out var lastSeenId);
        if (valid) hub.ClearShared(lastSeenId);
        context.Response.StatusCode = valid ? StatusCodes.Status204NoContent : StatusCodes.Status400BadRequest;
        return Task.CompletedTask;
    }

    private async Task UploadAsync(HttpContext context)
    {
        if (context.Request.ContentLength is not { } size)
        {
            await RefuseAsync(context, StatusCodes.Status411LengthRequired, "boyut-yok");
            return;
        }

        var name = SafeName.Clean(context.Request.Query["ad"]);
        var target = folder();
        var transfer = hub.BeginReceive(name, size);
        string? partial = null;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, hub.Session);
        try
        {
            Directory.CreateDirectory(target);
            if (FreeSpace(target) is { } free && free < size)
            {
                hub.Fail(transfer.Id, TransferError.NoSpace);
                await RefuseAsync(context, StatusCodes.Status507InsufficientStorage, "yer-yok");
                return;
            }

            // Yarım kalan dosya gerçek adıyla görünmesin diye önce geçici adla yazılır.
            partial = Path.Combine(target, Guid.NewGuid().ToString("N") + PartialExtension);
            long written = 0;
            await using (var file = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, useAsync: true))
            {
                var buffer = new byte[256 * 1024];
                int read;
                while ((read = await context.Request.Body.ReadAsync(buffer, stop.Token)) > 0)
                {
                    await file.WriteAsync(buffer.AsMemory(0, read), stop.Token);
                    written += read;
                    hub.Progress(transfer.Id, written);
                }
            }
            if (written != size) throw new IOException("Dosya eksik geldi.");

            var final = SafeName.MoveWithoutOverwriting(partial, target, name);
            partial = null;
            hub.Complete(transfer.Id, final);
            await context.Response.WriteAsJsonAsync(new { ad = Path.GetFileName(final) });
        }
        catch (Exception e) when (e is OperationCanceledException or Microsoft.AspNetCore.Http.BadHttpRequestException or Microsoft.AspNetCore.Connections.ConnectionResetException)
        {
            hub.Fail(transfer.Id, TransferError.Interrupted);
            context.Abort();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            hub.Fail(transfer.Id, TransferError.NotSaved);
            await RefuseAsync(context, StatusCodes.Status500InternalServerError, "kaydedilemedi");
        }
        finally
        {
            if (partial is not null) try { File.Delete(partial); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private async Task DownloadAsync(HttpContext context)
    {
        var id = long.Parse((string)context.Request.RouteValues["id"]!, System.Globalization.CultureInfo.InvariantCulture);
        if (hub.FindShared(id) is not { Path: { } path } || !File.Exists(path))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            context.Response.ContentType = "text/plain; charset=utf-8";
            await context.Response.WriteAsync(context.Request.Headers.AcceptLanguage.ToString().StartsWith("tr", StringComparison.OrdinalIgnoreCase)
                ? "Bu dosya artık bilgisayarda paylaşılmıyor."
                : "This file is no longer shared on the computer.");
            return;
        }

        var preview = context.Request.Query.ContainsKey("goster") && MediaTypes.CanPreview(path);
        // Safari, türünü tanıdığı dosyayı (ör. PDF) indirmek yerine açabiliyor; türü söylenmeyince indiriyor.
        var type = !preview && IsApple(context.Request) ? "application/octet-stream" : MediaTypes.Of(path);

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, hub.Session);
        using var cut = hub.Session.Register(context.Abort);
        try
        {
            await Results.File(path, type, preview ? null : Path.GetFileName(path), enableRangeProcessing: true).ExecuteAsync(context);
            if (!stop.IsCancellationRequested && !preview && ReachedEnd(context.Response)) hub.Complete(id);
        }
        catch (Exception e) when (e is OperationCanceledException or IOException or UnauthorizedAccessException)
        {
            if (!context.Response.HasStarted) context.Response.StatusCode = StatusCodes.Status404NotFound;
        }
    }

    /// <summary>Program zorla kapandıysa kalan yarım dosyaları siler. Yalnızca bu programın verdiği adlara dokunur.</summary>
    public static void DeleteLeftovers(string folder)
    {
        if (!Directory.Exists(folder)) return;
        try
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*" + PartialExtension))
                if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out _)) File.Delete(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Telefon dosyayı parça parça isteyebilir; son parça gidince bitmiş sayılır.</summary>
    private static bool ReachedEnd(HttpResponse response) => response.StatusCode switch
    {
        StatusCodes.Status200OK => true,
        StatusCodes.Status206PartialContent =>
            response.GetTypedHeaders().ContentRange is { To: { } to, Length: { } length } && to + 1 == length,
        _ => false,
    };

    private static long? FreeSpace(string folder)
    {
        try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!).AvailableFreeSpace; }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException) { return null; } // Ağ klasörü
    }

    private static bool IsApple(HttpRequest request)
    {
        var userAgent = request.Headers.UserAgent.ToString();
        return userAgent.Contains("iPhone") || userAgent.Contains("iPad") || userAgent.Contains("Macintosh");
    }

    /// <summary>Telefon hatayı kendi dilinde yazsın diye cümle değil kod gider; karşılıkları dil.js içindedir.</summary>
    private static async Task RefuseAsync(HttpContext context, int status, string code)
    {
        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new { hata = code });
    }

    private static Task WritePageAsync(HttpContext context, string name) =>
        WriteAssetAsync(context, name, "text/html; charset=utf-8");

    private static async Task WriteAssetAsync(HttpContext context, string name, string type)
    {
        await using var stream = typeof(TransferServer).Assembly.GetManifestResourceStream("Web/" + name)!;
        context.Response.ContentType = type;
        context.Response.ContentLength = stream.Length;
        await stream.CopyToAsync(context.Response.Body);
    }
}
