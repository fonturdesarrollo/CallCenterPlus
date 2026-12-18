using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Options;

namespace CallCenterPlus.Core;

// Settings bound from the "Telegram" section of appsettings.json.
// Changes are picked up without restarting the app (IOptionsMonitor).
public class TelegramOptions
{
	public const string SectionName = "Telegram";

	// Master switch: no messages are sent while false.
	public bool Enabled { get; set; }

	// Token issued by @BotFather, e.g. "123456789:AA...".
	public string BotToken { get; set; } = string.Empty;

	// Id of the support group the bot was added to (group ids are negative, e.g. "-1001234567890").
	public string ChatId { get; set; } = string.Empty;

	// Scheme and host agents use to open the panel, e.g. "https://soporte.example.gob.ve".
	// Leave empty to use the host the employee reached the portal on.
	public string PanelBaseUrl { get; set; } = string.Empty;

	public bool IsActive => Enabled && !string.IsNullOrWhiteSpace(BotToken) && !string.IsNullOrWhiteSpace(ChatId);
}

// What agents are told when a ticket enters the queue (status 1). Never add
// the cédula: the message leaves the institution's network. Note is the
// employee's own text (request description, or the observation on reopen).
public record TicketQueuedNotification(
	string TicketNumber,
	string? RequesterName,
	string? Phone,
	string? ManagementName,
	string? Note,
	bool Reopened,
	string LoginPath,
	string RequestBaseUrl);

public interface ITicketNotifier
{
	// Queues the notification and returns at once; never throws.
	void NotifyTicketQueued(TicketQueuedNotification notification);
}

// Sends queued-ticket notices to a Telegram group from a background loop, so
// the employee's request never waits on (or fails because of) Telegram.
public class TelegramTicketNotifier : BackgroundService, ITicketNotifier
{
	public const string HttpClientName = "Telegram";

	// Keep the group message short; the full note is in the system.
	private const int MaxNoteLength = 200;

	private readonly Channel<TicketQueuedNotification> _queue =
		Channel.CreateBounded<TicketQueuedNotification>(new BoundedChannelOptions(200)
		{
			SingleReader = true,
			FullMode = BoundedChannelFullMode.DropWrite,
		});

	private readonly IHttpClientFactory _httpClientFactory;
	private readonly IOptionsMonitor<TelegramOptions> _options;
	private readonly ILogger<TelegramTicketNotifier> _logger;

	public TelegramTicketNotifier(IHttpClientFactory httpClientFactory, IOptionsMonitor<TelegramOptions> options, ILogger<TelegramTicketNotifier> logger)
	{
		_httpClientFactory = httpClientFactory;
		_options = options;
		_logger = logger;
	}

	public void NotifyTicketQueued(TicketQueuedNotification notification)
	{
		if (!_options.CurrentValue.IsActive)
		{
			return;
		}

		if (!_queue.Writer.TryWrite(notification))
		{
			_logger.LogWarning("Cola de notificaciones de Telegram llena; se descartó el aviso del ticket {TicketNumber}", notification.TicketNumber);
		}
	}

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		try
		{
			await foreach (var notification in _queue.Reader.ReadAllAsync(stoppingToken))
			{
				await SendAsync(notification, stoppingToken);
			}
		}
		catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
		{
			// App shutting down.
		}
	}

	private async Task SendAsync(TicketQueuedNotification notification, CancellationToken cancellationToken)
	{
		var options = _options.CurrentValue;
		if (!options.IsActive)
		{
			return;
		}

		var form = new Dictionary<string, string>
		{
			["chat_id"] = options.ChatId.Trim(),
			["text"] = BuildMessage(notification, options),
			["parse_mode"] = "HTML",
			["link_preview_options"] = "{\"is_disabled\":true}",
		};

		// Never log this URL: it contains the bot token.
		var url = $"https://api.telegram.org/bot{options.BotToken.Trim()}/sendMessage";

		try
		{
			var client = _httpClientFactory.CreateClient(HttpClientName);
			using var response = await client.PostAsync(url, new FormUrlEncodedContent(form), cancellationToken);
			if (!response.IsSuccessStatusCode)
			{
				var body = await response.Content.ReadAsStringAsync(cancellationToken);
				_logger.LogError("Telegram rechazó el aviso del ticket {TicketNumber}: {StatusCode} {Description}",
					notification.TicketNumber, (int)response.StatusCode, ReadDescription(body));
			}
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception ex)
		{
			_logger.LogError("No se pudo enviar a Telegram el aviso del ticket {TicketNumber}: {Error}",
				notification.TicketNumber, ex.Message);
		}
	}

	private static string BuildMessage(TicketQueuedNotification n, TelegramOptions options)
	{
		var baseUrl = string.IsNullOrWhiteSpace(options.PanelBaseUrl) ? n.RequestBaseUrl : options.PanelBaseUrl;
		var link = baseUrl.TrimEnd('/') + n.LoginPath;

		var sb = new StringBuilder();
		sb.AppendLine(n.Reopened ? "🔁 <b>Ticket reabierto</b>" : "🆕 <b>Nuevo ticket en cola</b>");
		sb.AppendLine($"<b>{Encode(n.TicketNumber)}</b>");
		if (!string.IsNullOrWhiteSpace(n.RequesterName))
		{
			sb.AppendLine($"Solicitante: {Encode(n.RequesterName)}");
		}
		if (!string.IsNullOrWhiteSpace(n.Phone))
		{
			sb.AppendLine($"Teléfono: {Encode(n.Phone)}");
		}
		if (!string.IsNullOrWhiteSpace(n.ManagementName))
		{
			sb.AppendLine($"Gerencia: {Encode(n.ManagementName)}");
		}
		if (!string.IsNullOrWhiteSpace(n.Note))
		{
			sb.AppendLine();
			sb.AppendLine(n.Reopened ? "<b>Observación del solicitante:</b>" : "<b>Nota del solicitante:</b>");
			sb.AppendLine(Encode(Truncate(n.Note.Trim(), MaxNoteLength)));
		}
		// Shown as plain text, not hidden behind a link label: Telegram drops
		// links it can't open (localhost, some internal hosts), and agents need
		// to see the address to reach the panel anyway.
		sb.AppendLine();
		sb.AppendLine("Entrar al sistema:");
		sb.Append(Encode(link));
		return sb.ToString();
	}

	private static string Encode(string value) => WebUtility.HtmlEncode(value);

	private static string Truncate(string value, int maxLength)
	{
		if (value.Length <= maxLength)
		{
			return value;
		}

		var cut = char.IsHighSurrogate(value[maxLength - 1]) ? maxLength - 1 : maxLength;
		return value[..cut].TrimEnd() + "… (ver completo en el sistema)";
	}

	private static string ReadDescription(string body)
	{
		try
		{
			using var doc = JsonDocument.Parse(body);
			return doc.RootElement.TryGetProperty("description", out var d) ? d.GetString() ?? body : body;
		}
		catch (JsonException)
		{
			return body;
		}
	}
}
