/*
COS332 - Practical Assignment 7 (POP3)

Connects to POP3 on port 110
Authenticates using the local system credentials.
Retrieves and displays the first email in the mailbox.

How to run:
rm ~/Networks332/Practical7/replied_to.txt
  cd ~/Networks332/Practical7
  export POP3_PASSWORD="your-password"
  dotnet run

How to get the MD5 digest for submission:
  dotnet build
  md5sum bin/Debug/net8.0/Practical7
*/ 

using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Collections.Generic;
using System.Threading;

class MailManagerApp
{
    // Configuration
    const string HOST = "127.0.0.1";
    const int POP3_PORT = 110;
    const int SMTP_PORT = 25;
    
    const string USERNAME = "miche";
    static readonly string PASSWORD =
        Environment.GetEnvironmentVariable("POP3_PASSWORD") ?? "";
    
    const string MY_EMAIL = "miche@localhost";
    const string REPLIED_LOG = "replied_to.txt";

    TcpClient? _pop3Tcp;
    NetworkStream? _pop3Stream;
    byte[] _buffer = new byte[8192];

    HashSet<string> _repliedTo = new HashSet<string>();

    class EmailHeader
    {
        public int Id { get; set; }
        public string From { get; set; } = "Unknown";
        public string Subject { get; set; } = "No Subject";
        public int Size { get; set; }
    }

    static void Main()
    {
        if (PASSWORD == "")
        {
            Console.WriteLine("[!] ERROR: Set the POP3_PASSWORD environment variable.");
            return;
        }

        Console.WriteLine(" COS332 Prac 7 ─ Mail Manager & Auto-Responder \n");
        var app = new MailManagerApp();
        app.Run();
    }

    void Run()
    {
        LoadRepliedLog();

        try
        {
            Console.WriteLine("[*] Connecting to POP3 Server (Port 110)...");
            ConnectPOP3();
            ReadSingleLine(); // +OK

            // 1. Authentication
            SendCommand($"USER {USERNAME}");
            ReadSingleLine();

            SendCommand($"PASS {PASSWORD}");
            string authResp = ReadSingleLine();
            if (authResp.StartsWith("-ERR")) throw new Exception("Login failed. Check your password.");
            Console.WriteLine("[+] Authenticated successfully.\n");

            // 2. Get Mailbox Status
            SendCommand("STAT");
            string statResponse = ReadSingleLine();
            
            string[] statParts = statResponse.Split(' ');
            if (statParts.Length < 2 || !int.TryParse(statParts[1], out int msgCount) || msgCount == 0)
            {
                Console.WriteLine("[-] Mailbox is currently empty. Enjoy your vacation!");
                QuitPOP3();
                return;
            }

            Console.WriteLine($"[+] Found {msgCount} message(s). Scanning headers...");
            List<EmailHeader> emails = new List<EmailHeader>();

            // 3. Process each message using TOP (Headers only)
            for (int i = 1; i <= msgCount; i++)
            {
                // Get size
                SendCommand($"LIST {i}");
                string listResp = ReadSingleLine();
                int size = 0;
                if (listResp.StartsWith("+OK")) size = int.Parse(listResp.Split(' ')[2]);

                // Get headers using TOP i 0
                SendCommand($"TOP {i} 0");
                string topResp = ReadMultiLine();

                var header = ParseHeaders(i, size, topResp);
                emails.Add(header);

                // --- VACATION LOGIC ---
                if (header.Subject.Contains("prac7", StringComparison.OrdinalIgnoreCase))
                {
                    string senderEmail = ExtractEmail(header.From);
                    Console.WriteLine($"\n  >>> IMPORTANT: Message {i} has subject 'prac7'.");
                    
                    if (!_repliedTo.Contains(senderEmail))
                    {
                        Console.WriteLine($"  >>> Action: Sending SMTP Auto-Reply to {senderEmail}...");
                        SendVacationReply(senderEmail);
                        _repliedTo.Add(senderEmail);
                        SaveRepliedLog();
                        Console.WriteLine($"  >>> Action: Auto-Reply sent and logged.");
                    }
                    else
                    {
                        Console.WriteLine($"  >>> Action: Skipped! We already sent a vacation reply to {senderEmail} previously.");
                    }
                }
            }

            // 4. Mail Manager UI
            Console.WriteLine("\n════════════ MAILBOX CONTENTS ════════════");
            foreach (var email in emails)
            {
                Console.WriteLine($" [{email.Id}] From: {email.From}");
                Console.WriteLine($"     Subj: {email.Subject}  |  Size: {email.Size} bytes");
                Console.WriteLine(" ─────────────────────────────────────────");
            }

            Console.WriteLine("\nINSTRUCTIONS: Enter the message numbers you want to DELETE from the server.");
            Console.WriteLine("Example: 1,3 (Or simply press Enter to keep all messages for later reading)");
            Console.Write("\nDelete Messages: ");
            string? input = Console.ReadLine();

            if (!string.IsNullOrWhiteSpace(input))
            {
                string[] toDelete = input.Split(',');
                foreach (string idStr in toDelete)
                {
                    if (int.TryParse(idStr.Trim(), out int id))
                    {
                        SendCommand($"DELE {id}");
                        ReadSingleLine();
                        Console.WriteLine($"[+] Message {id} deleted without downloading the body.");
                    }
                }
            }
            else
            {
                Console.WriteLine("[+] No messages deleted. They remain on the server for your regular email client.");
            }

            // 5. Commit deletions and exit
            QuitPOP3();
            Console.WriteLine("\n[+] Session closed successfully.");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"\n[ERROR] {ex.Message}");
        }
    }

    // --- POP3 Networking ---
    void ConnectPOP3()
    {
        _pop3Tcp = new TcpClient(HOST, POP3_PORT);
        _pop3Stream = _pop3Tcp.GetStream();
    }

    void QuitPOP3()
    {
        SendCommand("QUIT");
        ReadSingleLine();
        _pop3Stream?.Close();
        _pop3Tcp?.Close();
    }

    void SendCommand(string command)
    {
        byte[] data = Encoding.ASCII.GetBytes(command + "\r\n");
        _pop3Stream!.Write(data, 0, data.Length);
        _pop3Stream.Flush();
    }

    string ReadSingleLine()
    {
        Thread.Sleep(100); 
        if (!_pop3Stream!.DataAvailable) return "";
        int bytesRead = _pop3Stream.Read(_buffer, 0, _buffer.Length);
        return Encoding.ASCII.GetString(_buffer, 0, bytesRead).TrimEnd();
    }

    string ReadMultiLine()
    {
        StringBuilder sb = new StringBuilder();
        do
        {
            Thread.Sleep(50);
            if (!_pop3Stream!.DataAvailable) break;
            int bytesRead = _pop3Stream.Read(_buffer, 0, _buffer.Length);
            sb.Append(Encoding.ASCII.GetString(_buffer, 0, bytesRead));
        } while (!sb.ToString().EndsWith("\r\n.\r\n"));
        return sb.ToString();
    }

    // --- Parsing Helpers ---
    EmailHeader ParseHeaders(int id, int size, string headerData)
    {
        var email = new EmailHeader { Id = id, Size = size };
        string[] lines = headerData.Split(new[] { "\r\n" }, StringSplitOptions.None);
        foreach (string line in lines)
        {
            if (line.StartsWith("From: ", StringComparison.OrdinalIgnoreCase))
                email.From = line.Substring(6).Trim();
            else if (line.StartsWith("Subject: ", StringComparison.OrdinalIgnoreCase))
                email.Subject = line.Substring(9).Trim();
        }
        return email;
    }

    string ExtractEmail(string fromHeader)
    {
        int start = fromHeader.IndexOf('<');
        int end = fromHeader.IndexOf('>');
        if (start != -1 && end != -1) return fromHeader.Substring(start + 1, end - start - 1);
        return fromHeader;
    }

    // --- SMTP Auto-Responder ---
    void SendVacationReply(string recipient)
    {
        try
        {
            using (TcpClient smtpTcp = new TcpClient(HOST, SMTP_PORT))
            using (NetworkStream smtpStream = smtpTcp.GetStream())
            {
                byte[] recvBuf = new byte[1024];
                Action<string> smtpSend = (cmd) => {
                    byte[] data = Encoding.ASCII.GetBytes(cmd + "\r\n");
                    smtpStream.Write(data, 0, data.Length);
                    smtpStream.Flush();
                    Thread.Sleep(50);
                    if (smtpStream.DataAvailable) smtpStream.Read(recvBuf, 0, recvBuf.Length);
                };

                if (smtpStream.DataAvailable) smtpStream.Read(recvBuf, 0, recvBuf.Length); 

                smtpSend("HELO localhost");
                smtpSend($"MAIL FROM:<{MY_EMAIL}>");
                smtpSend($"RCPT TO:<{recipient}>");
                smtpSend("DATA");

                string body = $"From: {MY_EMAIL}\r\nTo: {recipient}\r\nSubject: Re: prac7 (Auto-Reply)\r\n\r\n" +
                              "Hello,\nI am currently on vacation and will reply to your prac7 query when I return.\n\r\n.\r\n";
                
                smtpSend(body);
                smtpSend("QUIT");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[-] Failed to send auto-reply via SMTP: {ex.Message}");
        }
    }

    // --- State Management ---
    void LoadRepliedLog()
    {
        if (File.Exists(REPLIED_LOG))
        {
            string[] lines = File.ReadAllLines(REPLIED_LOG);
            foreach (var line in lines) _repliedTo.Add(line.Trim());
        }
    }

    void SaveRepliedLog()
    {
        File.WriteAllLines(REPLIED_LOG, _repliedTo);
    }
}