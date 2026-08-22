using System;
using System.IO;
using System.Text.Json;

namespace Battleship;

public static class NetConfig
{
    private static readonly string ConfigFile = Path.Combine(AppContext.BaseDirectory, "network_config.json");

    public static string LoadRelayAddress()
    {
        try
        {
            var json = File.ReadAllText(ConfigFile);
            var data = JsonSerializer.Deserialize<ConfigData>(json);
            if (data?.relay_address != null) return data.relay_address;
        }
        catch (IOException) { }
        catch (JsonException) { }
        catch (UnauthorizedAccessException) { }
        return "";
    }

    public static void SaveRelayAddress(string address)
    {
        try
        {
            var data = new ConfigData { relay_address = address };
            File.WriteAllText(ConfigFile, JsonSerializer.Serialize(data));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private class ConfigData
    {
        public string relay_address { get; set; } = "";
    }
}
