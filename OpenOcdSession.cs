using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace DAPLinkLibrary;

public sealed class OpenOcdSession : IDisposable
{

    private Process? _process;
    private TcpClient? _tcpClient;
    private StreamReader? _streamReader;
    private StreamWriter? _streamWriter;


    public bool Open(uint speed,int port, string targetCfg, string interfaceCfg, string pathOpenocd, string[] launchCommands, string[] postRestartCommands, out string err)
    {
        err = string.Empty;

        try
        {
            var args = new StringBuilder();

            args.Append($"-f interface/{interfaceCfg} ");
            args.Append($"-f target/{targetCfg} ");

            args.Append($"-c \"adapter speed {speed}\" ");

            foreach (var cmd in launchCommands)
                args.Append($"-c \"{cmd}\" ");


            args.Append("-c init ");

            //var psi = new ProcessStartInfo
            //{
            //    FileName = Path.Combine(pathOpenocd, "openocd.exe"),
            //    WorkingDirectory = pathOpenocd,
            //    Arguments = args.ToString(),
            //    RedirectStandardOutput = true,
            //    RedirectStandardError = true,
            //    UseShellExecute = false,
            //    CreateNoWindow = true
            //};

            var psi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/k \"\"{Path.Combine(pathOpenocd, "openocd.exe")}\" {args}\"",
                WorkingDirectory = pathOpenocd,
                UseShellExecute = true,
                CreateNoWindow = false
            };

            _process = new Process
            {
                StartInfo = psi,
                EnableRaisingEvents = true
            };

            _process.Start();

            if (!WaitForPort("127.0.0.1", port, speed))
            {
                err = $"Failed to connect to OpenOCD on port {port}.";
                Stop();
                return false;
            }

            _tcpClient = new TcpClient();
            _tcpClient.Connect("127.0.0.1", port);

            var ns = _tcpClient.GetStream();
            _streamReader = new StreamReader(ns, Encoding.ASCII);
            _streamWriter = new StreamWriter(ns, Encoding.ASCII) { AutoFlush = true };

            foreach (var cmd in postRestartCommands)
            {
                SendCommand(cmd);
            }

            return true;

        }
        catch (Exception ex)
        {
            err = ex.Message;
            Stop();
            return false;
        }
    }

    public string SendCommand(string command, int timeout = 250)
    {
        if (_streamWriter == null || _streamReader == null)
            throw new InvalidOperationException("OpenOCD session is not initialized.");

        _streamWriter.WriteLine(command);

        Thread.Sleep(25);

        return ReadResponse(timeout);
    }

    private string ReadResponse(int timeout)
    {
        var sb = new StringBuilder();
        var ns = _tcpClient?.GetStream();
        ns?.ReadTimeout = timeout;
        ns?.WriteTimeout = timeout;
        try
        {
            while (true)
            {
                string line;

                try
                {
                    line = _streamReader.ReadLine();
                }
                catch (IOException)
                {
                    return sb.ToString();
                }

                if (line == null)
                    break;

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                sb.AppendLine(line);

                if (line.TrimEnd().EndsWith(">"))
                    break;
            }
        }
        catch
        {
        }

        return sb.ToString();
    }

    public void Stop()
    {
        try
        {
            _streamWriter?.WriteLine("shutdown");
        }
        catch
        {
            // Ignore exceptions when trying to send shutdown command
        }

        try
        {
            _tcpClient?.Close();
        }
        catch
        {
            // Ignore exceptions when trying to close the TCP client
        }

        _streamWriter = null;
        _streamReader = null;
        _tcpClient = null;
        _process = null;

    }


    private bool WaitForPort(string host, int port, uint timeout)
    {
        var sw = Stopwatch.StartNew();

        while (sw.ElapsedMilliseconds < timeout)
        {
            try
            {
                using var client = new TcpClient();
                var task = client.ConnectAsync(host, port);
                if (task.Wait(200) && client.Connected)
                    return true;
            }
            catch
            {
                // Ignore exceptions and continue trying
            }

            Thread.Sleep(100);
        }

        return false;
    }


    public void Dispose() => Stop();
}

