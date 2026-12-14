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

        // 2) Petit contrôleur web : ouvrir l'URL de pairing dans un navigateur
        //    (ordi, tablette) donne des boutons et un saut de diapositive.
        app.MapGet("/", (HttpContext context) =>
        {
            if (context.Request.Query["token"].ToString() != _token)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Results.Text("Token manquant ou invalide.", "text/plain");
            }
            return Results.Content(ControllerPage(), "text/html; charset=utf-8");
        });

        // 3) Contrôle temps réel.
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

    /// <summary>Page HTML autonome : flèches, noir, saut direct (sans réseau externe).</summary>
    private string ControllerPage() => """
<!doctype html>
<html lang="mg">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1" />
<title>Baiboly — Contrôle</title>
<style>
  :root { color-scheme: dark; }
  body { margin: 0; font-family: system-ui, sans-serif; background: #101418; color: #F4EFE4;
         display: flex; flex-direction: column; gap: 12px; padding: 16px; }
  h1 { font-size: 16px; margin: 0; letter-spacing: .08em; color: #E9A15B; }
  #pos { font-size: 13px; color: #B4B2A9; }
  .row { display: flex; gap: 8px; flex-wrap: wrap; }
  button { flex: 1; min-width: 84px; padding: 14px; font-size: 16px; border-radius: 12px;
           border: 1px solid #3A423F; background: #1B2226; color: #F4EFE4; }
  button:active { background: #2A3438; }
  input { flex: 1; padding: 12px; font-size: 16px; border-radius: 12px;
          border: 1px solid #3A423F; background: #1B2226; color: #F4EFE4; }
  #state { font-size: 12px; color: #7b8a85; }
</style>
</head>
<body>
  <h1>BAIBOLY — PROJECTION</h1>
  <div id="pos">Miandry…</div>
  <div class="row">
    <button onclick="send('first')">⏮</button>
    <button onclick="send('previous')">◀ Teo aloha</button>
    <button onclick="send('next')">Manaraka ▶</button>
    <button onclick="send('last')">⏭</button>
  </div>
  <div class="row">
    <input id="n" type="number" min="1" placeholder="Numéro" />
    <button onclick="jump()">Mankany</button>
  </div>
  <div class="row">
    <button onclick="send('blank')">Mainty</button>
  </div>
  <div id="state">Tsy mifandray…</div>
<script>
  const token = new URLSearchParams(location.search).get('token') || '';
  const state = document.getElementById('state');
  let ws;
  function connect() {
    ws = new WebSocket((location.protocol === 'https:' ? 'wss://' : 'ws://') + location.host + '/ws?token=' + encodeURIComponent(token));
    ws.onopen = () => { state.textContent = 'Mifandray ✓'; };
    ws.onclose = () => { state.textContent = 'Tsy mifandray — mamerina…'; setTimeout(connect, 1500); };
    ws.onmessage = (e) => {
      try {
        const m = JSON.parse(e.data);
        if (m && m.position) document.getElementById('pos').textContent = m.position;
      } catch (_) { }
    };
  }
  function send(action, extra) {
    if (!ws || ws.readyState !== 1) return;
    ws.send(JSON.stringify(Object.assign({ action: action }, extra || {})));
  }
  function jump() {
    const n = parseInt(document.getElementById('n').value, 10);
    if (n > 0) send('select', { verse_index: n - 1 });
  }
  connect();
</script>
</body>
</html>
""";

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
