/*
COS332 - Practical Assignment 8 (FTP)

Monitors a local directory for file changes (new or modified .txt files).
When a change is detected, the file is uploaded to an FTP server using
raw FTP over TCP sockets — no FTP libraries used anywhere.

Uses ACTIVE mode FTP (RFC 959) FTP:
  - Control connection: client  →  server port 21  (commands/responses)
  - Data connection:    server  →  client           (file bytes flow here)
    The client opens a listening port, tells the server via PORT,
    and the server connects back to transfer the data.
___________________________________________________________________________________
 HOW TO SHOWCASE THE DEMO:
  Terminal 1 — Start the monitor:
    cd ~/Networks332/Practical8
    export FTP_PASSWORD="your-password"
    dotnet run

  Terminal 2 — Watch the backup folder on the server (keep this open):
    watch -n 2 ls -lh ~/backup

  SCENARIO A — Upload a NEW file:
    echo "Brand new file C." > ~/Networks332/Practical8/watched/fileC.txt
    

  SCENARIO B — Upload a MODIFIED file:
    echo "File A — version 2 (edited)." > ~/Networks332/Practical8/watched/fileA.txt
  
  SCENARIO C — Confirm backup contents match local files:
    diff ~/Networks332/Practical8/watched/fileA.txt ~/backup/fileA.txt

  After the demo:
    Ctrl+C in Terminal 1 to stop the monitor.
____________________________________________________________________________________
 MD5 DIGEST FOR SUBMISSION

    dotnet build
    md5sum bin/Debug/net8.0/Practical8
*/

using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Collections.Generic;
using System.Threading;

class FTPMonitor
{
    // Configuration
    const string FTP_HOST       = "127.0.0.1";
    const int    FTP_PORT       = 21;
    const string FTP_USER       = "miche";
    static readonly string FTP_PASS =
        Environment.GetEnvironmentVariable("FTP_PASSWORD") ?? "";
    const string FTP_REMOTE_DIR = "/home/miche/backup";    // must exist on server
    const string WATCH_DIR      = "./watched";              // local folder to monitor
    const int    POLL_SECONDS   = 10;                       // check every 10 seconds

    // Tracks the last-known modification timestamp of every file we've seen
    Dictionary<string, DateTime> _lastSeen = new Dictionary<string, DateTime>();

    // Entry Point
    static void Main()
    {
        Console.WriteLine("  COS332 Prac 8  ─  FTP File Monitor ");

        if (FTP_PASS == "")
        {
            Console.WriteLine("[!] ERROR: Set the FTP_PASSWORD environment variable.");
            return;
        }

        new FTPMonitor().Run();
    }

    void Run()
    {
        // Create the watch directory locally if it doesn't exist
        if (!Directory.Exists(WATCH_DIR))
        {
            Directory.CreateDirectory(WATCH_DIR);
            Console.WriteLine($"[+] Created watch directory: {WATCH_DIR}");
        }

        // Seed the dictionary with the current state so we don't upload
        // every existing file the moment the program starts
        foreach (string f in Directory.GetFiles(WATCH_DIR, "*.txt"))
            _lastSeen[f] = File.GetLastWriteTime(f);

        Console.WriteLine($"[+] Tracking {_lastSeen.Count} existing file(s). Seeded — no upload on first run.");
        Console.WriteLine($"[+] Polling every {POLL_SECONDS}s. Press Ctrl+C to stop.\n");

        while (true)
        {
            Thread.Sleep(POLL_SECONDS * 1000);
            CheckForChanges();
        }
    }

    // Scans the watch directory and uploads anything new or modified
    void CheckForChanges()
    {
        bool anyChange = false;

        foreach (string filePath in Directory.GetFiles(WATCH_DIR, "*.txt"))
        {
            DateTime modified = File.GetLastWriteTime(filePath);

            bool isNew      = !_lastSeen.ContainsKey(filePath);
            bool isModified = !isNew && _lastSeen[filePath] != modified;

            if (!isNew && !isModified) continue;

            anyChange = true;
            string label = isNew ? "NEW" : "MODIFIED";
            Console.WriteLine($"[*] [{label}] {Path.GetFileName(filePath)} — uploading...");

            try
            {
                UploadFile(filePath);
                _lastSeen[filePath] = modified;   // only record success
                Console.WriteLine($"[+] Upload complete: {Path.GetFileName(filePath)}\n");
            }
            catch (Exception ex)
            {
                // Don't update _lastSeen — program will retry on next poll cycle
                Console.WriteLine($"[-] Upload failed: {ex.Message}\n");
            }
        }

        if (!anyChange)
            Console.WriteLine($"[~] {DateTime.Now:HH:mm:ss} — No changes detected.");
    }

    //  FTP UPLOAD  (raw socket — no library)
    // Full FTP session for one file:
    //   Connect → Login → Binary mode → CWD → PORT → STOR → transfer → QUIT
    void UploadFile(string localPath)
    {
        string fileName  = Path.GetFileName(localPath);
        byte[] fileBytes = File.ReadAllBytes(localPath);

        // Control connection: all FTP commands and responses travel here
        using TcpClient     control = new TcpClient(FTP_HOST, FTP_PORT);
        using NetworkStream ctrl    = control.GetStream();

        // Login 
        ReadCtrl(ctrl);                        // 220 service ready

        SendCtrl(ctrl, $"USER {FTP_USER}");
        ReadCtrl(ctrl);                        // 331 password required

        SendCtrl(ctrl, $"PASS {FTP_PASS}");
        string loginResp = ReadCtrl(ctrl);     // 230 logged in
        if (!loginResp.TrimStart().StartsWith("230"))
            throw new Exception($"Login failed: {loginResp.Trim()}");

        // Binary (Image) mode prevents newline translation corrupting files 
        SendCtrl(ctrl, "TYPE I");
        ReadCtrl(ctrl);                        // 200 type set to I

        //  Navigate to the remote backup directory 
        SendCtrl(ctrl, $"CWD {FTP_REMOTE_DIR}");
        string cwdResp = ReadCtrl(ctrl);       // 250 directory changed
        if (!cwdResp.TrimStart().StartsWith("250"))
            throw new Exception($"CWD failed — does '{FTP_REMOTE_DIR}' exist? {cwdResp.Trim()}");

        //  Active mode: bind a local listening port, tell the server via PORT 
        TcpListener dataListener = BindDataListener(out int dataPort);
        dataListener.Start();

        SendCtrl(ctrl, BuildPortCommand(dataPort));
        string portResp = ReadCtrl(ctrl);      // 200 PORT command successful
        if (!portResp.TrimStart().StartsWith("200"))
            throw new Exception($"PORT failed: {portResp.Trim()}");

        //  STOR tells the server the filename we're about to send 
        SendCtrl(ctrl, $"STOR {fileName}");
        string storResp = ReadCtrl(ctrl);      // 150 opening data connection
        if (!storResp.TrimStart().StartsWith("150") &&
            !storResp.TrimStart().StartsWith("125"))
            throw new Exception($"STOR rejected: {storResp.Trim()}");

        //  Server connects back to our listener — send the file bytes 
        using TcpClient     dataConn   = dataListener.AcceptTcpClient();
        using NetworkStream dataStream = dataConn.GetStream();

        dataStream.Write(fileBytes, 0, fileBytes.Length);
        dataStream.Flush();
        dataStream.Close();   // closing signals EOF to the server

        ReadCtrl(ctrl);       // 226 transfer complete

        //  Close session gracefully 
        SendCtrl(ctrl, "QUIT");
        ReadCtrl(ctrl);       // 221 goodbye
    }

    //  ACTIVE MODE HELPERS

    // Lets the OS pick a free port by binding to port 0, reads the assigned
    // port number, then re-creates the listener on that exact port.
    TcpListener BindDataListener(out int port)
    {
        var temp = new TcpListener(IPAddress.Any, 0);
        temp.Start();
        port = ((IPEndPoint)temp.LocalEndpoint).Port;
        temp.Stop();
        return new TcpListener(IPAddress.Any, port);
    }

    // Builds the RFC 959 PORT command:
    //   PORT h1,h2,h3,h4,p1,p2
    //   p1 = high byte of port (port / 256)
    //   p2 = low  byte of port (port % 256)
    //   e.g. port 54321 on 127.0.0.1 → PORT 127,0,0,1,212,49
    string BuildPortCommand(int port)
    {
        // A UDP connect (no data sent) resolves which local IP reaches FTP_HOST
        using Socket probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        probe.Connect(FTP_HOST, 80);
        string localIp = ((IPEndPoint)probe.LocalEndPoint!).Address.ToString();

        string ipPart   = localIp.Replace('.', ',');
        int    portHigh = port / 256;
        int    portLow  = port % 256;

        return $"PORT {ipPart},{portHigh},{portLow}";
    }

    
    //  CONTROL CHANNEL HELPERS
    

    // Send an FTP command — RFC 959 requires CRLF line endings
    void SendCtrl(NetworkStream stream, string command)
    {
        string display = command.StartsWith("PASS ") ? "PASS ****" : command;
        Console.WriteLine($"  C: {display}");

        byte[] data = Encoding.ASCII.GetBytes(command + "\r\n");
        stream.Write(data, 0, data.Length);
        stream.Flush();
    }

    // Read server response(s) from the control channel.
    // FTP multi-line responses use "XYZ-" prefix lines until a final "XYZ " line.
    string ReadCtrl(NetworkStream stream)
    {
        Thread.Sleep(150);  // short wait for the local server to respond

        var    sb  = new StringBuilder();
        byte[] buf = new byte[4096];

        while (stream.DataAvailable)
        {
            int n = stream.Read(buf, 0, buf.Length);
            sb.Append(Encoding.ASCII.GetString(buf, 0, n));
        }

        string response = sb.ToString();
        foreach (string line in response.Split('\n'))
        {
            string trimmed = line.TrimEnd('\r');
            if (!string.IsNullOrEmpty(trimmed))
                Console.WriteLine($"  S: {trimmed}");
        }
        return response;
    }
}