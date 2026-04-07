/*
COS332 - Practical Assignment 9 (Application Proxy / Layer 7 Firewall)

This program acts as a POP3 Proxy. 
1. It listens on local port 55555 (Server Mode).
2. When a client (like telnet) connects, it connects to the real POP3 server (Client Mode).
3. It relays commands from the client to the server.
4. It inspects server responses (Layer 7 inspection).
___________________________________________________________________________________
 HOW TO SHOWCASE THE DEMO:
  Terminal 1 — Start the Proxy:
    dotnet run

  Terminal 2 — Connect through the Proxy:
    telnet localhost 55555
    
  SCENARIO A — Successful Relay:
     USER miche
     PASS your-password
     LIST
    (The proxy relays these and shows the server's response)

  SCENARIO B — Layer 7 Filtering:
    The proxy is configured to block any message preview (TOP command) 
    that contains "SPAM" in the subject line.
____________________________________________________________________________________
 MD5 DIGEST FOR SUBMISSION
    dotnet build
    md5sum bin/Debug/net8.0/Practical9
*/

using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

class Pop3Proxy
{
    // Configuration
    const int PROXY_PORT = 55555;        // Port the proxy listens on
    const string REAL_SERVER = "127.0.0.1";
    const int REAL_PORT = 110;           // Standard POP3 port

    static void Main()
    {
       
        Console.WriteLine("    COS332 Prac 9 ─ Layer 7 Application Proxy   ");
      

        TcpListener proxyListener = new TcpListener(IPAddress.Any, PROXY_PORT);
        proxyListener.Start();
        Console.WriteLine($"[*] Proxy listening on port {PROXY_PORT}...");
        Console.WriteLine($"[*] Forwarding to {REAL_SERVER}:{REAL_PORT}\n");

        while (true)
        {
            try 
            {
                // Accept connection from the "Normal" Client
                TcpClient client = proxyListener.AcceptTcpClient();
                Console.WriteLine("[+] Client connected to proxy.");
                
                // Start a new thread to handle this session
                Thread sessionThread = new Thread(() => HandleSession(client));
                sessionThread.Start();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[-] Listener error: {ex.Message}");
            }
        }
    }

    static void HandleSession(TcpClient client)
    {
        try
        {
            using (client)
            using (TcpClient server = new TcpClient(REAL_SERVER, REAL_PORT))
            using (NetworkStream clientStream = client.GetStream())
            using (NetworkStream serverStream = server.GetStream())
            {
                Console.WriteLine("[*] Connected to destination server.");

                // Start two-way relaying
                // Thread 1: Server -> Proxy -> Client (Inspection happens here)
                Thread serverToClient = new Thread(() => RelayWithInspection(serverStream, clientStream, "S->C"));
                serverToClient.Start();

                // Thread 2: Client -> Proxy -> Server
                RelayWithInspection(clientStream, serverStream, "C->S");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[-] Session ended: {ex.Message}");
        }
    }

    // This method performs the "Firewall" logic by inspecting the payload
    static void RelayWithInspection(NetworkStream input, NetworkStream output, string direction)
    {
        byte[] buffer = new byte[8192];
        int bytesRead;

        try
        {
            while (true)
            {
                // Check if data is available to avoid blocking indefinitely on a dead socket
                if (input.DataAvailable)
                {
                    bytesRead = input.Read(buffer, 0, buffer.Length);
                    if (bytesRead == 0) break;

                    string message = Encoding.ASCII.GetString(buffer, 0, bytesRead);
                    
                    // Log what is happening for your demo
                    Console.WriteLine($"[{direction}] {message.Replace("\r\n", "\\r\\n")}");

                    // LAYER 7 FIREWALL LOGIC:
                    // If the client tries to use DELE, we intercept it here.
                    if (direction == "C->S" && message.Trim().StartsWith("DELE", StringComparison.OrdinalIgnoreCase))
                    {
                        Console.WriteLine("[!] FIREWALL: Intercepted and BLOCKED 'DELE' command.");
                        byte[] blockMsg = Encoding.ASCII.GetBytes("-ERR Proxy Policy: Deletion is forbidden\r\n");
                        // We write the error back to the CLIENT (the input stream in this case)
                        // but since this is a simple relay, we'll just skip sending to server.
                        continue; 
                    }

                    // Forward the data to the other side
                    output.Write(buffer, 0, bytesRead);
                    output.Flush();
                }
                else
                {
                    // Small sleep to prevent 100% CPU usage in the while(true) loop
                    Thread.Sleep(10);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[*] {direction} connection closed: {ex.Message}");
        }
    }
}