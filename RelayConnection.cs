using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;

namespace Battleship;

/// A newline-delimited-JSON TCP connection to the relay server. Wire-compatible
/// with relay_server.py / the Python client's network.py protocol.
public class RelayConnection
{
    private readonly TcpClient _client;
    private readonly NetworkStream _stream;
    private readonly ConcurrentQueue<JsonObject> _incoming = new();
    private volatile bool _alive = true;
    private readonly object _writeLock = new();

    private RelayConnection(TcpClient client)
    {
        _client = client;
        _stream = client.GetStream();
        var reader = new Thread(ReadLoop) { IsBackground = true };
        reader.Start();
    }

    private void ReadLoop()
    {
        var chunk = new byte[4096];
        var buf = new List<byte>();
        try
        {
            while (true)
            {
                int n = _stream.Read(chunk, 0, chunk.Length);
                if (n == 0) break;
                for (int i = 0; i < n; i++) buf.Add(chunk[i]);

                int newlineIdx;
                while ((newlineIdx = buf.IndexOf((byte)'\n')) >= 0)
                {
                    var lineBytes = buf.GetRange(0, newlineIdx).ToArray();
                    buf.RemoveRange(0, newlineIdx + 1);
                    if (lineBytes.Length == 0) continue;
                    string line = Encoding.UTF8.GetString(lineBytes).Trim();
                    if (line.Length == 0) continue;
                    try
                    {
                        if (JsonNode.Parse(line) is JsonObject obj)
                            _incoming.Enqueue(obj);
                    }
                    catch (System.Text.Json.JsonException) { }
                    catch (FormatException) { }
                }
            }
        }
        catch (IOException) { }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
        finally
        {
            _alive = false;
            _incoming.Enqueue(new JsonObject { ["type"] = "_disconnected" });
        }
    }

    public void Send(JsonObject obj)
    {
        if (!_alive) return;
        try
        {
            var bytes = Encoding.UTF8.GetBytes(obj.ToJsonString() + "\n");
            lock (_writeLock)
            {
                _stream.Write(bytes, 0, bytes.Length);
            }
        }
        catch (IOException) { _alive = false; }
        catch (SocketException) { _alive = false; }
        catch (ObjectDisposedException) { _alive = false; }
    }

    public void SendGameMessage(JsonObject payload)
    {
        Send(new JsonObject { ["type"] = "relay", ["payload"] = payload });
    }

    public List<JsonObject> Poll()
    {
        var messages = new List<JsonObject>();
        while (_incoming.TryDequeue(out var msg)) messages.Add(msg);
        return messages;
    }

    public void Close()
    {
        _alive = false;
        try { _client.Close(); } catch (Exception) { }
    }

    public static (string host, int port) ParseAddress(string text, int defaultPort = 5555)
    {
        text = text.Trim();
        int idx = text.LastIndexOf(':');
        if (idx >= 0 && int.TryParse(text[(idx + 1)..], out int port))
            return (text[..idx], port);
        return (text, defaultPort);
    }

    public static void ConnectAsync(string addressText, Action<RelayConnection?, string?> onDone, int defaultPort = 5555)
    {
        var thread = new Thread(() =>
        {
            try
            {
                var (host, port) = ParseAddress(addressText, defaultPort);
                var client = new TcpClient();
                if (!client.ConnectAsync(host, port).Wait(8000))
                {
                    client.Close();
                    throw new SocketException((int)SocketError.TimedOut);
                }
                onDone(new RelayConnection(client), null);
            }
            catch (Exception ex) when (ex is SocketException or ArgumentException or FormatException or AggregateException)
            {
                string message = ex is AggregateException agg && agg.InnerException != null
                    ? agg.InnerException.Message
                    : ex.Message;
                onDone(null, message);
            }
        }) { IsBackground = true };
        thread.Start();
    }
}
