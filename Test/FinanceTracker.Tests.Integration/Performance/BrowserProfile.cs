using System.Text.Json;
using Microsoft.Playwright;

namespace FinanceTracker.Tests.Integration.Performance;

/// <summary>
/// Profiles a page's CPU in Chromium, saving the profile to open in the browser's developer tools and summing the
/// time by script.
/// </summary>
public static class BrowserProfile
{
    /// <summary>
    /// What a profile's time outside any script is called, by the name Chromium gives it.
    /// </summary>
    private static readonly Dictionary<string, string> Unscripted = new()
    {
        ["(idle)"] = "Idle, waiting on the server or a timer",
        ["(program)"] = "The browser itself, e.g. layout and paint",
        ["(garbage collector)"] = "JavaScript garbage collection",
        ["(root)"] = "The browser itself, e.g. layout and paint"
    };

    /// <summary>
    /// Starts profiling.
    /// </summary>
    /// <param name="cdp">The page's DevTools session.</param>
    public static async Task StartAsync(ICDPSession cdp)
    {
        await cdp.SendAsync("Profiler.enable");
        await cdp.SendAsync("Profiler.start");
    }

    /// <summary>
    /// Stops profiling, saves the profile to <paramref name="file"/> and sums its time by script.
    /// </summary>
    /// <param name="cdp">The page's DevTools session.</param>
    /// <param name="name">The page.</param>
    /// <param name="file">Where to save the profile, a <c>.cpuprofile</c>.</param>
    public static async Task<PageProfile> StopAsync(ICDPSession cdp, string name, string file)
    {
        JsonElement? stopped = await cdp.SendAsync("Profiler.stop");
        await cdp.SendAsync("Profiler.disable");
        JsonElement profile = stopped!.Value.GetProperty("profile");
        await File.WriteAllTextAsync(file, profile.GetRawText());

        return new PageProfile(name, Summarise(profile));
    }

    /// <summary>
    /// Each sample's time, added to the script the function it was in comes from.
    /// </summary>
    private static List<KeyValuePair<string, TimeSpan>> Summarise(JsonElement profile)
    {
        Dictionary<int, string> scriptOf = [];

        foreach (JsonElement node in profile.GetProperty("nodes").EnumerateArray())
        {
            JsonElement frame = node.GetProperty("callFrame");

            scriptOf[node.GetProperty("id").GetInt32()] =
                ScriptName(frame.GetProperty("url").GetString(), frame.GetProperty("functionName").GetString());
        }

        Dictionary<string, double> microseconds = [];
        List<JsonElement> samples = profile.GetProperty("samples").EnumerateArray().ToList();
        List<JsonElement> deltas = profile.GetProperty("timeDeltas").EnumerateArray().ToList();

        // Each delta is the time before its sample, so it's counted against the sample before
        for (int index = 1; index < samples.Count; index++)
        {
            string script = scriptOf[samples[index - 1].GetInt32()];
            microseconds[script] = microseconds.GetValueOrDefault(script) + deltas[index].GetDouble();
        }

        return microseconds
            .OrderByDescending(static x => x.Value)
            .Select(static x => KeyValuePair.Create(x.Key, TimeSpan.FromMicroseconds(x.Value)))
            .ToList();
    }

    /// <summary>
    /// A short name for where a function comes from, its file or what the browser calls time outside scripts.
    /// </summary>
    private static string ScriptName(string? url, string? functionName)
    {
        if (string.IsNullOrEmpty(url))
        {
            return Unscripted.GetValueOrDefault(functionName ?? string.Empty, "Other browser work");
        }

        // The runtime and the app's code, interpreted by it unless compiled ahead of time
        if (url.StartsWith("wasm://", StringComparison.Ordinal) ||
            url.EndsWith(".wasm", StringComparison.OrdinalIgnoreCase))
        {
            return ".NET in WebAssembly";
        }

        string path = new Uri(url).AbsolutePath;
        string file = path[(path.LastIndexOf('/') + 1)..];
        // Fingerprinted files, e.g. dotnet.runtime.abc123.js, are named without the fingerprint
        string[] parts = file.Split('.');

        return parts.Length > 2 && parts[^2].Length >= 8 && parts[^2].All(char.IsLetterOrDigit)
            ? string.Join('.', parts[..^2]) + "." + parts[^1]
            : file;
    }
}
