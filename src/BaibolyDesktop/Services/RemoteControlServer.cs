using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BaibolyDesktop.Services;

/// <summary>
/// Commande recevable envoyée par le mobile via le WebSocket.
/// JSON : {"action":"next","verse_index":null,...}
/// </summary>
public class RemoteCommand
{
    public string Action { get; set; } = "";
    public int? VerseIndex { get; set; }
    public string? Reference { get; set; }
}

/// <summary>
/// Équivalent desktop du WiFi Transfert Android (nanohttpd + QR ZXing),
/// mais pour le CONTRÔLE de la projection :
///
///   Mobile (app existante, rx_okhttp/WebSocket)  ──►  ce serveur (Kestrel)
///        vérification de token (pairing /ping)
///        puis WebSocket /ws  { action: next | previous | blank | select }
///              │
///              ▼ (via Dispatcher.UIThread)
///        ProjectionViewModel partagé ──► fenêtre de projection (écran 2)
///
/// TODO.md : le QR code de pairing sera généré avec QRCoder.
/// </summary>
public sealed class RemoteControlServer
{
    public const int DefaultPort = 8085;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private WebApplication? _app;
    private readonly Action<RemoteCommand> _onCommand;
    private readonly string _token = Guid.NewGuid().ToString("N")[..10];

    public string PairingUrl { get; private set; } = "(serveur arrêté)";
    public int Port { get; private set; } = DefaultPort;

    public RemoteControlServer(Action<RemoteCommand> onCommand)
    {
        _onCommand = onCommand;
    }

    public async Task StartAsync(int port = DefaultPort)
    {
        Port = port;
        PairingUrl = $"http://{GetLocalIp()}:{port}?token={_token}";

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            // Empêcher Kestrel de lire la ligne de commande de l'app.
            Args = Array.Empty<string>()
        });
        builder.Logging.ClearProviders(); // pas de logs de framework dans la console UI
        builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

        var app = builder.Build();
        _app = app;

        app.UseWebSockets();

        // 1) Pairing : le mobile vérifie le token scanné dans le QR code.
        app.MapGet("/ping", () => Results.Json(new
        {
            ok = true,
            app = "baiboly-desktop",
            token = _token
        }));

        // 2) Contrôle temps réel.
        app.MapGet("/ws", async (HttpContext context) =>
        {
            if (string.IsNullOrEmpty(context.Request.Query["token"]) ||
                context.Request.Query["token"].ToString() != _token)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            using var ws = await context.WebSockets.AcceptWebSocketAsync();
            var buffer = new byte[8192];
            while (ws.State == System.Net.WebSockets.WebSocketState.Open)
            {
                var result = await ws.ReceiveAsync(buffer, context.RequestAborted);
                if (result.MessageType == System.Net.WebSockets.WebSocketMessageType.Close)
                    break;
                if (!result.EndOfMessage)
                    continue; // TODO : messages fragmentés le cas échéant

                var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
                RemoteCommand? command;
                try
                {
                    var doc = JsonDocument.Parse(json);
                    // Tolérer {"action":"next"} et {"payload":{"action":...}}
                    var root = doc.RootElement.ValueKind == JsonValueKind.Object &&
                               doc.RootElement.TryGetProperty("payload", out var payload)
                        ? payload
                        : doc.RootElement;
                    var action = root.TryGetProperty("action", out var a) ? a.GetString() : null;
                    command = new RemoteCommand
                    {
                        Action = action ?? "",
                        VerseIndex = root.TryGetProperty("verse_index", out var v) && v.ValueKind == JsonValueKind.Number
                            ? v.GetInt32()
                            : null,
                        Reference = root.TryGetProperty("reference", out var r) ? r.GetString() : null
                    };
                }
                catch (JsonException)
                {
                    command = null;
                }

                if (command is { Action.Length: > 0 })
                    _onCommand(command);
            }
        });

        await app.StartAsync();
    }

    public async Task StopAsync()
    {
        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
            _app = null;
        }
    }

    /// <summary>Première adresse IPv4 locale non-boucle (celle du Wi-Fi/LAN).</summary>
    private static string GetLocalIp()
    {
        try
        {
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up ||
                    ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
                    continue;

                var ip = ni.GetIPProperties().UnicastAddresses
                    .FirstOrDefault(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    ?.Address;
                if (ip is not null && !System.Net.IPAddress.IsLoopback(ip))
                    return ip.ToString();
            }
        }
        catch
        {
            // Pas grave : l'IP locale sert juste au QR code / manual pairing.
        }
        return "127.0.0.1";
    }
}
