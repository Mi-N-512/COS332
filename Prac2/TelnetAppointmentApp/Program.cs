using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Linq; // Needed for Skip()
using System.Collections.Generic; // Needed for StringBuilder

class Program
{
    //Program runs telnet terminal and uses ANSI escape sequences
    static async Task Main(string[] args)
    {
        // Remember to run with sudo see commands at bottom
        // Create a TCP listener
        TcpListener listener = new TcpListener(IPAddress.Any, 23);
        listener.Start();
        Console.WriteLine("Server started. Listening on port 23");

        while (true)
        {
            TcpClient client = await listener.AcceptTcpClientAsync();
            Console.WriteLine("Client connected.");
            _ = HandleClientAsync(client);
        }
    }

    static async Task HandleClientAsync(TcpClient client)
    {
        // Instantiate the database for this connection
        AppointmentDatabase db = new AppointmentDatabase();

        using (client)
        using (NetworkStream stream = client.GetStream())
        {
            byte[] buffer = new byte[1024];
            
            // Initial Welcome as well as send / recive data
            string welcome = "\u001B[2J\u001B[HWelcome to Appointment Server\n\r> ";
            byte[] welcomeBytes = Encoding.ASCII.GetBytes(welcome);
            await stream.WriteAsync(welcomeBytes, 0, welcomeBytes.Length);

            while (true)
            {
                try
                {
                    // STEP 1: Read data first
                    int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                    if (bytesRead == 0) break; // Client disconnected

                    // STEP 2: Process received data 
                    string received = Encoding.ASCII.GetString(buffer, 0, bytesRead).Trim();
                    
                    // Echo back for functionality (as per instructions)
                    await stream.WriteAsync(buffer, 0, bytesRead);

                    string[] commandParts = received.Split(' ');
                    if (commandParts.Length == 0 || string.IsNullOrWhiteSpace(commandParts[0])) continue;

                    // STEP 3: Simple command handling 
                    //Add
                    if (commandParts[0].Equals("ADD", StringComparison.OrdinalIgnoreCase))
                    {
                        
                        if (commandParts.Length >= 4)
                        {
                            var appt = new Appointment 
                            { 
                                Date = commandParts[1], 
                                Time = commandParts[2], 
                                Description = string.Join(" ", commandParts.Skip(3))
                            };
                            db.AddAppointment(appt);
                            await stream.WriteAsync(Encoding.ASCII.GetBytes("\n\rAppointment Added\n\r> "));
                        }
                    }
                    //Delete
                    else if (commandParts[0].Equals("DELETE", StringComparison.OrdinalIgnoreCase))
                    {
                        
                        if (commandParts.Length >= 2)
                        {
                            string desc = string.Join(" ", commandParts.Skip(1));
                            db.DeleteAppointment(desc);
                            await stream.WriteAsync(Encoding.ASCII.GetBytes("\n\rAppointment Deleted\n\r> "));
                        }
                    }
                    //Edit
                    else if (commandParts[0].Equals("EDIT", StringComparison.OrdinalIgnoreCase))
                    {
                        if (commandParts.Length >= 5)
                        {
                            string oldDesc = commandParts[1];
                            db.DeleteAppointment(oldDesc);
                            
                            var appt = new Appointment 
                            { 
                                Date = commandParts[2], 
                                Time = commandParts[3], 
                                Description = string.Join(" ", commandParts.Skip(4))
                            };
                            db.AddAppointment(appt);
                            await stream.WriteAsync(Encoding.ASCII.GetBytes("\n\rAppointment Updated\n\r> "));
                        }
                    }
                    //VIEW
                    else if (commandParts[0].Equals("VIEW", StringComparison.OrdinalIgnoreCase))
                    {
                        // List all appointments in Terminal UI format
                        var appts = db.GetAllAppointments();
                        StringBuilder sb = new StringBuilder();
                        
                        // Clear screen and hide cursor
                        sb.Append("\n\r\u001B[2J\u001B[H\u001B[?25l");
                        
                        // Draw Title green (32m), (- left aligned with characters for dispaly)
                        sb.AppendLine("\u001B[32m+-------------------------------------------+");
                        sb.AppendLine("|            APPOINTMENT MANAGER            |");
                        sb.AppendLine("+-------------------------------------------+\u001B[0m");
                        sb.AppendLine(string.Format("| {0,-12} | {1,-5} | {2,-15} |", "DATE", "TIME", "DESCRIPTION"));
                        sb.AppendLine("+-------------------------------------------+");
                        
                        // List appointments
                        foreach (var a in appts)
                        {
                            sb.AppendLine(string.Format("| {0,-12} | {1,-5} | {2,-15} |", a.Date, a.Time, a.Description));
                        }
                        
                        // Bottom border and prompt
                        sb.AppendLine("\u001B[32m+-------------------------------------------+\u001B[0m");
                        sb.AppendLine("\n \n \n \nHelp Commands: ADD <date> <time> <desc> | VIEW | EDIT <oldDesc> <newDate> <newTime> <newDesc> | DELETE <desc> | QUIT");
                        sb.Append("Enter command: ");
                        
                        // Show cursor again
                        sb.Append("\u001B[?25h");
                        
                        await stream.WriteAsync(Encoding.ASCII.GetBytes(sb.ToString()));
                    }
                    else if (commandParts[0].Equals("QUIT", StringComparison.OrdinalIgnoreCase) ||
                             commandParts[0].Equals("EXIT", StringComparison.OrdinalIgnoreCase)
                             ||
                             commandParts[0].Equals("0", StringComparison.OrdinalIgnoreCase))
                    {
                        await stream.WriteAsync(Encoding.ASCII.GetBytes("\n\rGoodbye!\n\r"));
                        // Exit the application with code 0
                        Environment.Exit(0);
                    }
                    else
                    {
                        await stream.WriteAsync(Encoding.ASCII.GetBytes("\n\rUnknown Command\n\r> "));
                    }
                }
                catch (Exception)
                {
                    break;
                }
            }
        }
        Console.WriteLine("Client disconnected.");
    }
}

//To run
// cd /home/miche/Networks332/Prac2/TelnetAppointmentApp
// sudo dotnet run

// Open new terminal and add
// telnet localhost 23
// ADD 2026-03-03 14:30 Mark
// VIEW
// EDIT Mark 2026-03-03 14:36 Mark2
// DELETE Mark2
// QUIT