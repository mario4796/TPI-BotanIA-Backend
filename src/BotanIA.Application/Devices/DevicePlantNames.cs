using System.Globalization;
using System.Text;

namespace BotanIA.Application.Devices;

public sealed record DeviceNameSync(bool Pending, IReadOnlyList<string> LcdNames, IReadOnlyList<bool> Enabled);

public static class DevicePlantNames
{
    public static DeviceNameSync Describe(DeviceDto device)
    {
        var names = Enumerable.Range(0, 4).Select(channel =>
        {
            var assignment = device.Assignments?.SingleOrDefault(a => a.Channel == channel);
            return Label(assignment?.PlantName, channel);
        }).ToArray();
        var enabled = Enumerable.Range(0, 4).Select(channel =>
            device.Assignments?.Any(a => a.Channel == channel) == true).ToArray();
        return new(device.State is null || !names.SequenceEqual(device.State.Settings.Names)
            || device.State.Settings.Enabled is not { } reported || !enabled.SequenceEqual(reported), names, enabled);
    }

    public static string Label(string? name, int channel)
    {
        var clean = string.Concat((name ?? "").Where(c => !char.IsControl(c))).Trim();
        if (clean.Length == 0) return $"Planta {channel + 1}";
        if (Encoding.UTF8.GetByteCount(clean) <= 24) return clean;
        var result = new StringBuilder();
        var elements = StringInfo.GetTextElementEnumerator(clean);
        while (elements.MoveNext())
        {
            var element = elements.GetTextElement();
            if (Encoding.UTF8.GetByteCount(result.ToString()) + Encoding.UTF8.GetByteCount(element) > 21) break;
            result.Append(element);
        }
        return result.Length == 0 ? $"Planta {channel + 1}" : result.ToString().TrimEnd() + "…";
    }
}
