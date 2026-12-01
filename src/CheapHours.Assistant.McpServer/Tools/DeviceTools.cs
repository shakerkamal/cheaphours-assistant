using System.ComponentModel;
using System.Globalization;
using CheapHours.Assistant.Api;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace CheapHours.Assistant.McpServer.Tools;

/// <summary><c>list_devices</c> and <c>get_device_status</c>: read-only, on the read key.</summary>
[McpServerToolType]
internal static class DeviceTools
{
    /// <summary>At most this many pages of devices are read (2,000 devices).</summary>
    public const int MaxPages = 10;

    [McpServerTool(Name = "list_devices", Title = "List devices", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Lists every device of the API key's owner: vehicles, chargers and heat pumps, one line each, with id, type, " +
        "status, provider, capabilities, charge level when known, battery capacity (vehicles) and maximum power " +
        "(chargers). Use the ids with get_device_status and propose_charging_plan. Reads only; changes nothing.")]
    public static async Task<CallToolResult> ListDevices(CheapHoursReadClient cheapHours, CancellationToken cancellationToken)
    {
        var result = await Paging.ReadAllAsync<Device>(
            cursor => cheapHours.ListDevicesAsync(cursor, Paging.PageSize, cancellationToken), MaxPages).ConfigureAwait(false);
        if (result is ApiResult<AllPages<Device>>.Failed failed)
        {
            return ToolResults.Problem(failed.Problem);
        }

        var (devices, cut) = ((ApiResult<AllPages<Device>>.Ok)result).Value;
        if (devices.Count == 0)
        {
            return ToolResults.Success(["The owner of this API key has no devices in CheapHours."]);
        }

        var lines = new List<string> { devices.Count == 1 ? "1 device:" : string.Create(CultureInfo.InvariantCulture, $"{devices.Count} devices:") };
        lines.AddRange(devices.Select(d => "- " + Summary(d)));
        if (cut)
        {
            lines.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"The list was cut after {MaxPages} pages ({devices.Count} devices); the owner has more devices."));
        }

        return ToolResults.Success(lines);
    }

    [McpServerTool(Name = "get_device_status", Title = "Get device status", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Reports one device: type, status, when CheapHours last saw it, its last reading (time, power, energy, charge " +
        "level) and its battery capacity or maximum power. Reads only; changes nothing.")]
    public static async Task<CallToolResult> GetDeviceStatus(
        CheapHoursReadClient cheapHours,
        [Description("The device id from list_devices, for example dev_car1.")] string deviceId,
        CancellationToken cancellationToken)
    {
        if (!ToolArguments.TryDeviceId(deviceId, nameof(deviceId), out var id, out var error))
        {
            return error;
        }

        return await cheapHours.GetDeviceAsync(id, cancellationToken).ConfigureAwait(false) switch
        {
            ApiResult<Device>.Ok ok => ToolResults.Success(Status(ok.Value)),
            ApiResult<Device>.Failed failed => ToolResults.Problem(
                failed.Problem, notFound: $"No device {id} was found for this API key's owner."),
            _ => throw new InvalidOperationException("Unknown result."),
        };
    }

    private static string Summary(Device device)
    {
        var parts = new List<string>
        {
            $"{device.Id}: {device.Type}, {device.Status}, provider {device.ProviderId}",
            "capabilities " + Capabilities(device),
        };
        if (device.LastReading?.SocPercent is { } soc)
        {
            parts.Add("charge " + ToolText.Percent(soc));
        }

        if (device.BatteryCapacityWh is { } capacity)
        {
            parts.Add("battery " + ToolText.Kwh(capacity));
        }

        if (device.MaxPowerW is { } maxPower)
        {
            parts.Add("max power " + ToolText.Kw(maxPower));
        }

        return string.Join("; ", parts);
    }

    private static IEnumerable<string> Status(Device device)
    {
        yield return $"Device {device.Id}: {device.Type} from provider {device.ProviderId}.";
        yield return $"Status: {device.Status}.";
        yield return "Last seen: " + (device.LastSeenAt is { } seen ? ToolText.When(seen) : "never") + ".";
        if (device.LastReading is { } reading)
        {
            var parts = new List<string>
            {
                "at " + ToolText.When(reading.Ts),
                reading.PowerW is { } power ? "power " + ToolText.Kw(power) : "power not reported",
                "energy meter " + ToolText.Kwh(reading.EnergyWh),
            };
            if (reading.SocPercent is { } soc)
            {
                parts.Add("charge " + ToolText.Percent(soc));
            }

            yield return "Last reading: " + string.Join(", ", parts) + ".";
        }
        else
        {
            yield return "Last reading: none yet.";
        }

        if (device.BatteryCapacityWh is { } capacity)
        {
            yield return "Battery capacity: " + ToolText.Kwh(capacity) + ".";
        }

        if (device.MaxPowerW is { } maxPower)
        {
            yield return "Maximum power: " + ToolText.Kw(maxPower) + ".";
        }

        yield return "Capabilities: " + Capabilities(device) + ".";
    }

    private static string Capabilities(Device device) =>
        device.Capabilities.Count == 0 || device.Capabilities.All(c => c == Capability.None)
            ? "none"
            : string.Join(", ", device.Capabilities.Where(c => c != Capability.None));
}
