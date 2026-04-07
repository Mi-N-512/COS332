/*
HttpServer.cs
Raw TCP socket server that manually speaks the HTTP/1.1 protocol.
The same TcpListener approach used in Prac 2 and Prac 3.
Supports GET and POST requests and sends back either HTML or a 302 redirect.
*/

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

public class HttpServer
{
    private readonly int _port;
    private readonly AppointmentController _controller;

    public HttpServer(int port, AppointmentController controller)
    {
        _port       = port;
        _controller = controller;
    }

    // Opens the socket and accepts connections in an infinite loop.
    // Each connection gets its own background thread so multiple tabs work at the same time.
    public void Start()
    {
        TcpListener listener = new TcpListener(IPAddress.Any, _port);
        listener.Start();

        Console.WriteLine("\n");
        Console.WriteLine("  COS332 Prac 4 - Appointment HTTP Server ");
        Console.WriteLine("\n");
        Console.WriteLine($"  Listening : http://127.0.0.1:{_port}");
        Console.WriteLine("  Stop      : Ctrl+C");
        Console.WriteLine("\n");

        while (true)
        {
            TcpClient client = listener.AcceptTcpClient();
            new Thread(() => HandleClient(client)) { IsBackground = true }.Start();
        }
    }

    // Handles one TCP connection from start to finish.
    // Reads the request, routes it through the controller, and writes the response.
    private void HandleClient(TcpClient client)
    {
        try
        {
            using NetworkStream stream = client.GetStream();
            stream.ReadTimeout = 10_000;

            // Step 1: read the raw bytes off the socket
            (string headerText, string formBody) = ReadRequest(stream);
            if (string.IsNullOrEmpty(headerText)) return;

            // Step 2: pull the method and path out of the first line
            // A request line looks like:  GET /edit?id=3 HTTP/1.1
            string   requestLine = headerText.Split("\r\n")[0];
            string[] tokens      = requestLine.Split(' ');
            if (tokens.Length < 2) return;

            string method   = tokens[0].ToUpperInvariant();
            string fullPath = tokens[1];

            // Separate the path from the query string at the question mark
            string path  = fullPath;
            string qsRaw = "";
            int    qi    = fullPath.IndexOf('?');
            if (qi >= 0)
            {
                path  = fullPath[..qi];
                qsRaw = fullPath[(qi + 1)..];
            }

            // Step 3: handle HEAD, which the HTTP spec requires us to support.
            // It works exactly like GET but the body is omitted from the response.
            if (method == "HEAD")
            {
                SendResponse(stream, 200, "OK", "text/html", "");
                return;
            }

            // Step 4: parse the query string into a usable dictionary
            Dictionary<string, string> queryParams = ParseQueryString(qsRaw);

            // Step 5: hand everything to the controller and get back a response object
            HttpResponse response = _controller.HandleRequest(
                method, path, queryParams, formBody);

            // Step 6: write the appropriate HTTP response back to the socket
            if (response.RedirectUrl != null)
                SendRedirect(stream, response.RedirectUrl);
            else
                SendResponse(stream, response.StatusCode,
                             response.StatusCode == 200 ? "OK" : "Error",
                             response.ContentType,
                             response.Html ?? "");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Server error] {ex.Message}");
        }
        finally
        {
            client.Close();
        }
    }

    /* Reads bytes from the stream until it finds the blank line that marks the end
    of the HTTP headers, then reads the body if a Content-Length header is present.
    Returns the header block as a string and the body as a decoded string. */
    private static (string headers, string body) ReadRequest(NetworkStream stream)
    {
        var    allBytes  = new List<byte>();
        byte[] chunk     = new byte[4096];
        byte[] separator = { 13, 10, 13, 10 }; // the \r\n\r\n that ends HTTP headers
        int    headerEnd = -1;

        try
        {
            while (headerEnd < 0)
            {
                int n = stream.Read(chunk, 0, chunk.Length);
                if (n == 0) break;
                allBytes.AddRange(chunk.Take(n));
                headerEnd = IndexOfBytes(allBytes.ToArray(), separator, 0);
            }
        }
        catch (IOException) { }

        if (headerEnd < 0)
            return (Encoding.ASCII.GetString(allBytes.ToArray()), "");

        string headers   = Encoding.ASCII.GetString(allBytes.ToArray(), 0, headerEnd);
        int    bodyStart = headerEnd + 4;

        // Read any remaining body bytes indicated by the Content-Length header
        int contentLength = 0;
        foreach (string line in headers.Split("\r\n"))
        {
            if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
            {
                int.TryParse(line.Split(':', 2)[1].Trim(), out contentLength);
                break;
            }
        }

        try
        {
            while (allBytes.Count < bodyStart + contentLength)
            {
                int needed = bodyStart + contentLength - allBytes.Count;
                int n      = stream.Read(chunk, 0, Math.Min(chunk.Length, needed));
                if (n == 0) break;
                allBytes.AddRange(chunk.Take(n));
            }
        }
        catch (IOException) { }

        string body = allBytes.Count > bodyStart
            ? Encoding.UTF8.GetString(allBytes.ToArray(), bodyStart, contentLength)
            : "";

        return (headers, body);
    }

    /* Writes a complete HTTP/1.1 response to the socket.
    The format is: status line, headers, a blank line, then the body.
    Every part is written manually as raw bytes with no library assistance. */
    private static void SendResponse(NetworkStream stream,
                                     int    code,   string status,
                                     string cType,  string body)
    {
        byte[] bodyBytes = Encoding.UTF8.GetBytes(body);

        string headerBlock =
            $"HTTP/1.1 {code} {status}\r\n"                 +
            $"Content-Type: {cType}; charset=utf-8\r\n"     +
            $"Content-Length: {bodyBytes.Length}\r\n"       +
             "Connection: close\r\n"                         +
             "\r\n"; // the blank line that separates headers from the body

        byte[] headerBytes = Encoding.ASCII.GetBytes(headerBlock);
        stream.Write(headerBytes, 0, headerBytes.Length);
        if (bodyBytes.Length > 0)
            stream.Write(bodyBytes, 0, bodyBytes.Length);
        stream.Flush();
    }

    // Sends a 302 redirect, used after a successful add, edit, or delete
    private static void SendRedirect(NetworkStream stream, string location)
    {
        string response =
            "HTTP/1.1 302 Found\r\n"       +
            $"Location: {location}\r\n"    +
             "Content-Length: 0\r\n"       +
             "Connection: close\r\n"       +
             "\r\n";

        byte[] bytes = Encoding.ASCII.GetBytes(response);
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
    }

    // Parses a query string like "action=add&date=2026-03-25" into a dictionary
    private static Dictionary<string, string> ParseQueryString(string qs)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(qs)) return result;

        foreach (string pair in qs.Split('&'))
        {
            int eq = pair.IndexOf('=');
            if (eq < 0) continue;

            string key = UrlDecode(pair[..eq]);
            string val = UrlDecode(pair[(eq + 1)..]);

            if (!string.IsNullOrEmpty(key)) result[key] = val;
        }

        return result;
    }

    // Decodes a URL-encoded value, turning + into space and handling %xx sequences
    private static string UrlDecode(string s) =>
        Uri.UnescapeDataString(s.Replace("+", " "));

    // Searches a byte array for the first occurrence of a byte sequence
    private static int IndexOfBytes(byte[] haystack, byte[] needle, int start)
    {
        for (int i = start; i <= haystack.Length - needle.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < needle.Length; j++)
                if (haystack[i + j] != needle[j]) { match = false; break; }
            if (match) return i;
        }
        return -1;
    }
}