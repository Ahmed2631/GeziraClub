using System.Text;
using System.Text.Json;
using GeziraClubDine.Models;

namespace GeziraClubDine.Services;

public interface IOdooIntegrationService
{
    Task<(bool Success, string Reference, string Message)> SyncOrderToOdooAsync(ClubOrder order);
    object BuildOdooPosPayload(ClubOrder order);
}

public class OdooIntegrationService : IOdooIntegrationService
{
    private readonly IConfiguration _config;
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<OdooIntegrationService> _logger;

    public OdooIntegrationService(IConfiguration config, IHttpClientFactory httpFactory, ILogger<OdooIntegrationService> logger)
    {
        _config = config;
        _httpFactory = httpFactory;
        _logger = logger;
    }

    public object BuildOdooPosPayload(ClubOrder order)
    {
        var orderLines = order.Items.Select(i => (object)new object[]
        {
            0, 0, new
            {
                name = i.ItemName,
                product_uom_qty = i.Quantity,
                price_unit = i.UnitPriceEGP
            }
        }).ToList();

        if (order.ServiceFeeEGP > 0)
        {
            orderLines.Add(new object[]
            {
                0, 0, new
                {
                    name = "Club Delivery & Service Fee",
                    product_uom_qty = 1,
                    price_unit = order.ServiceFeeEGP
                }
            });
        }

        var orderValues = new Dictionary<string, object>
        {
            ["client_order_ref"] = order.OrderNumber,
            ["note"] = $"GSC Member #{order.MemberId} ({order.MemberName}) | Zone: {order.DeliveryLocation} | Commission: {order.ClubCommissionEGP} EGP",
            ["order_line"] = orderLines.ToArray()
        };

        if (order.Restaurant?.OdooPartnerId is > 0)
            orderValues["partner_id"] = order.Restaurant.OdooPartnerId.Value;

        var uid = _config.GetValue<int>("OdooIntegration:Uid", 2);

        return new
        {
            jsonrpc = "2.0",
            method = "call",
            @params = new
            {
                service = "object",
                method = "execute_kw",
                args = new object[]
                {
                    _config["OdooIntegration:Database"] ?? "gsc_prod",
                    uid,
                    _config["OdooIntegration:ApiKey"] ?? "API_KEY",
                    "sale.order",
                    "create",
                    new object[] { orderValues }
                }
            }
        };
    }

    public async Task<(bool Success, string Reference, string Message)> SyncOrderToOdooAsync(ClubOrder order)
    {
        var enabled = _config.GetValue<bool>("OdooIntegration:Enabled");
        if (!enabled)
        {
            var simulatedRef = $"ACC-GSC-{order.Id:D5}";
            return (true, simulatedRef, $"Order {order.OrderNumber} has been recorded for club accounting (Reference: {simulatedRef}).");
        }

        var baseUrl = _config["OdooIntegration:BaseUrl"]?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl) ||
            !Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return (false, string.Empty, "Accounting integration address is not configured yet.");
        }

        try
        {
            var client = _httpFactory.CreateClient();
            var payload = BuildOdooPosPayload(order);
            using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var response = await client.PostAsync($"{baseUrl}/jsonrpc", content);
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadAsStringAsync();

            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var errorElement))
            {
                var errMsg = errorElement.TryGetProperty("message", out var msgEl)
                    ? msgEl.GetString()
                    : errorElement.ToString();
                _logger.LogError("Odoo JSON-RPC error for order {OrderNumber}: {Error}", order.OrderNumber, errMsg);
                return (false, string.Empty, $"Odoo ERP rejected order: {errMsg}");
            }

            var resultId = doc.RootElement.TryGetProperty("result", out var resultEl)
                ? resultEl.ToString()
                : order.OrderNumber;

            return (true, $"ODOO-LIVE-{resultId}", $"Synced to Odoo ERP (Ref: ODOO-LIVE-{resultId}).");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to sync order {OrderNumber} to Odoo", order.OrderNumber);
            return (false, string.Empty, ex.Message);
        }
    }
}
