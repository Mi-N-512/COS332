// COS332 - Practical Assignment 6 (SMTP)

/* Connects to SMTP on port 25
Reads a file with format: dd/mm name or event
Sends an e-mail listing all the events that occur six days later.

How to run:
  cd ~/Networks332/Practical6
  dotnet run
  Once complete do this to view email
  tail -n 20 /var/mail/miche

How to get the MD5 digest for submission:
  dotnet build
  md5sum bin/Debug/net8.0/Practical6
*/ 

using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Collections.Generic;

class SMTPClientApp
{
    // Configuration
    const string HOST = "127.0.0.1";
    const int PORT = 25;
    const string SENDER = "miche@localhost";
    const string RECIPIENT = "miche@localhost";
    const string FILE_NAME = "events.txt";

    TcpClient? _tcp;
    NetworkStream? _stream;
    byte[] _buffer = new byte[1024];

    static void Main()
    {
        Console.WriteLine("  COS332 Prac 6  ─  SMTP Reminder ");
        
        var app = new SMTPClientApp();
        app.Run();
    }

    void Run()
    {
        try
        {
            // 1. Parse the events file
            List<string> upcomingEvents = GetEventsSixDaysAway(FILE_NAME);

            // 2. If nothing is found, terminate simply
            if (upcomingEvents.Count == 0)
            {
                Console.WriteLine("[-] No events found 6 days from now. Terminating.");
                return;
            }

            Console.WriteLine($"[+] Found {upcomingEvents.Count} event(s). Connecting to SMTP...");

            // 3. Connect to the server
            Connect();

            // 4. Execute SMTP Protocol Steps
            ReadResponse(); // Initial 220 greeting

            SendCommand($"HELO {System.Net.Dns.GetHostName()}");
            ReadResponse(); // 250

            SendCommand($"MAIL FROM:<{SENDER}>");
            ReadResponse(); // 250

            SendCommand($"RCPT TO:<{RECIPIENT}>");
            ReadResponse(); // 250

            SendCommand("DATA");
            ReadResponse(); // 354 Start mail input

            // 5. Build and send the email payload
            SendEmailData(upcomingEvents);
            ReadResponse(); // 250 OK

            // 6. Graceful exit
            SendCommand("QUIT");
            ReadResponse(); // 221

            Disconnect();
            
            Console.WriteLine("[+] Reminder email sent successfully!");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[ERROR] {ex.Message}");
        }
    }

    // Reads the file and looks for events exactly 6 days from today
    List<string> GetEventsSixDaysAway(string filePath)
    {
        var foundEvents = new List<string>();

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Cannot find {filePath}. Please create it.");
        }

        DateTime targetDate = DateTime.Now.AddDays(6);
        string targetDayStr = targetDate.Day.ToString("D2"); // e.g. "06"
        string targetMonthStr = targetDate.Month.ToString("D2"); // e.g. "04"
        
        // Also support single digits (e.g., '6/4')
        string targetDaySingle = targetDate.Day.ToString();
        string targetMonthSingle = targetDate.Month.ToString();

        string[] lines = File.ReadAllLines(filePath);
        foreach (string line in lines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            int spaceIndex = line.IndexOf(' ');
            if (spaceIndex > 0)
            {
                string datePart = line.Substring(0, spaceIndex);
                string eventName = line.Substring(spaceIndex + 1);

                string[] parts = datePart.Split('/');
                if (parts.Length == 2)
                {
                    string d = parts[0].Trim();
                    string m = parts[1].Trim();

                    if ((d == targetDayStr || d == targetDaySingle) &&
                        (m == targetMonthStr || m == targetMonthSingle))
                    {
                        foundEvents.Add(eventName);
                    }
                }
            }
        }

        return foundEvents;
    }

    void Connect()
    {
        _tcp = new TcpClient(HOST, PORT);
        _stream = _tcp.GetStream();
        Console.WriteLine($"[+] Connected → {HOST}:{PORT}");
    }

    void Disconnect()
    {
        _stream?.Close();
        _tcp?.Close();
        Console.WriteLine("[+] Disconnected.");
    }

    void SendCommand(string command)
    {
        Console.WriteLine($"C: {command}");
        byte[] data = Encoding.ASCII.GetBytes(command + "\r\n");
        _stream!.Write(data, 0, data.Length);
        _stream.Flush();
    }

    void SendEmailData(List<string> events)
    {
        var sb = new StringBuilder();
        
        // Headers (RFC 822 format for better readability in mail clients)
        sb.Append($"From: {SENDER}\r\n");
        sb.Append($"To: {RECIPIENT}\r\n");
        sb.Append("Subject: Upcoming Event Reminders\r\n");
        sb.Append("\r\n"); // Blank line separates headers from body
        
        // Body
        sb.Append("This is a reminder for the following events occurring in exactly 6 days:\r\n\r\n");
        foreach (var ev in events)
        {
            sb.Append($"- {ev}\r\n");
        }
        sb.Append("\r\n.\r\n"); // The crucial CRLF.CRLF to end the DATA stream

        Console.WriteLine("C: [Sending Email Headers and Body...]");
        byte[] data = Encoding.ASCII.GetBytes(sb.ToString());
        _stream!.Write(data, 0, data.Length);
        _stream.Flush();
    }

    void ReadResponse()
    {
        int bytesRead = _stream!.Read(_buffer, 0, _buffer.Length);
        if (bytesRead > 0)
        {
            string response = Encoding.ASCII.GetString(_buffer, 0, bytesRead);
            Console.Write($"S: {response}"); // Server already includes \r\n
        }
    }
}